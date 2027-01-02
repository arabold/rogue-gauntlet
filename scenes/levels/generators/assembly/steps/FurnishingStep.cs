using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Furnishing strategy: where a room type puts things. Each step picks from its weighted <see cref="Content"/> and
/// places up to its <see cref="Limit"/> through the blueprint's checks: a fixed <see cref="MaximumCount"/>, or a
/// <see cref="Density"/> that grows with the room. A step with a minimum is required: the attempt fails (and retries
/// with a new shape) when it places fewer.
/// </summary>
[Tool, GlobalClass]
public abstract partial class FurnishingStep : Resource
{
	[Export] public string Id { get; set; } = "";
	[Export] public Placeable[] Content { get; set; } = [];
	[Export(PropertyHint.Range, "0,32")] public int MinimumCount { get; set; }
	[Export(PropertyHint.Range, "0,64")] public int MaximumCount { get; set; } = 4;
	/// <summary>
	/// Pieces per floor tile, in place of <see cref="MaximumCount"/>: the step keeps the same fill however large the room
	/// rolls, so resizing a room never needs new counts. A density above what fits fills the room as tightly as the
	/// step's gaps and spacing allow. Zero uses <see cref="MaximumCount"/>.
	/// </summary>
	[Export(PropertyHint.Range, "0,2,0.01")]
	public float Density
	{
		get;
		set
		{
			field = value;
			NotifyPropertyListChanged();
		}
	}
	/// <summary>Chance this step runs at all; a skipped step is never required.</summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float Chance { get; set; } = 1;
	/// <summary>
	/// Runs only in rooms whose narrow side is at least this wide, so a line of braziers keeps its walkway; a step a room
	/// is too narrow for is skipped and never required. Zero runs in every room.
	/// </summary>
	[Export(PropertyHint.Range, "0,40,0.5,suffix:m")] public float MinimumWidth { get; set; }
	/// <summary>One content choice for the whole room (a single banner colour, one kind of table); variants still vary.</summary>
	[Export] public bool Uniform { get; set; }
	/// <summary>Relative chance when this step is one option of a <see cref="ChoiceStep"/>.</summary>
	[Export(PropertyHint.Range, "0.01,10,0.01")] public float Weight { get; set; } = 1;
	/// <summary>Looks this appears in; none means every look.</summary>
	[Export] public WorldTag[] Looks { get; set; } = [];
	/// <summary>Optional wall-style IDs for furnishing that belongs to a particular structural layout.</summary>
	[Export] public string[] WallStyles { get; set; } = [];
	/// <summary>Floor motifs (<see cref="Realm.Motifs"/>) this step needs, any one of them; none means every floor.</summary>
	[Export] public WorldTag[] Motifs { get; set; } = [];

	/// <summary>Realm tags: the step runs only in a stairs room whose stairs lead into one of these realms from another,
	/// such as a broken drain on the jail's way down to the sewer; none means every room.</summary>
	[Export] public WorldTag[] Borders { get; set; } = [];

	/// <summary>Places content and returns how many were placed; never throws on misfit.</summary>
	public abstract int Furnish(RoomBlueprint room, RandomNumberGenerator rng);

	public virtual string[] Validate()
	{
		var errors = new List<string>();
		if (string.IsNullOrWhiteSpace(Id)) errors.Add($"{GetType().Name}: assign a stable ID.");
		if (Content.Length == 0 || Content.Any(entry => entry == null)) errors.Add($"Step {Id}: assign content.");
		if (!float.IsFinite(Density) || Density < 0) errors.Add($"Step {Id}: density must be zero or positive.");
		else if (Density == 0 && MinimumCount > MaximumCount) errors.Add($"Step {Id}: the minimum exceeds the maximum.");
		if (Borders.Any(tag => tag?.Kind != WorldTagKind.Realm)) errors.Add($"Step {Id}: borders name realm tags.");
		errors.AddRange(Content.Where(entry => entry != null).SelectMany(entry => entry.Validate()));
		return errors.ToArray();
	}

	/// <summary>How many this step may place in <paramref name="room"/>: its density's share of the floor, or its maximum.</summary>
	protected int Limit(RoomBlueprint room) =>
		Density > 0 ? Mathf.Max(MinimumCount, Mathf.RoundToInt(Density * room.Footprint.Count)) : MaximumCount;

	/// <summary>Hides <see cref="MaximumCount"/> while a density sets the limit.</summary>
	public override void _ValidateProperty(Godot.Collections.Dictionary property)
	{
		if (property["name"].AsStringName() == PropertyName.MaximumCount && Density > 0)
			property["usage"] = (int)PropertyUsageFlags.NoEditor;
	}

	/// <summary>The next content to place: balanced over the room, or the room's one choice when <see cref="Uniform"/>.</summary>
	protected Placeable Choose(RoomBlueprint room, RandomNumberGenerator rng) =>
		Uniform ? room.Remember(this, () => room.Pick(Content, rng)) : room.Pick(Content, rng);

	protected PlacementPlan Next(RoomBlueprint room, RandomNumberGenerator rng, out Placeable choice)
	{
		choice = Choose(room, rng);
		return choice?.Compose(room, rng) ?? new PlacementPlan();
	}

	protected static bool TryPlace(RoomBlueprint room, Placeable choice, PlacementPlan plan, Transform3D at, Rect2? landing = null,
		bool overPools = false)
	{
		if (!room.TryPlace(plan, at, landing, allowPitOverhang: overPools)) return false;
		room.RecordUse(choice);
		return true;
	}

	/// <summary>Stands a plan against a wall run at <paramref name="along"/>; wall-mounted plans and those that
	/// <see cref="Prop.NeedsPlainWall"/> also need decor support.</summary>
	protected static bool TryPlaceAgainstWall(RoomBlueprint room, Placeable choice, PlacementPlan plan, WallRun run, float along)
	{
		var at = room.AgainstWall(plan, run, along);
		if (plan.Pieces[0].Prop is { Mount: PropMount.Wall } or { NeedsPlainWall: true } && !room.HasWallSupport(at * plan.Bounds(), run)) return false;
		return TryPlace(room, choice, plan, at);
	}

	protected static void Shuffle<T>(IList<T> items, RandomNumberGenerator rng) =>
		GenerationRandom.Shuffle(items, rng);
}