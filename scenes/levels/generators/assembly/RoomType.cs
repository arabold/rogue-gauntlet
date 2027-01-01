using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Where a room type puts its entrances.</summary>
public enum DoorwayPlacement
{
	Any,
	LongAxisEnds,
	LongSides,
	SingleEnd,
	/// <summary>
	/// A gatekeeper's room: the way in at the middle of the near end, the way out through a side wall near the far one. The
	/// far end and the wall of the way out face the camera on every floor, so neither landmark nor door hides the fight, and
	/// a group's next room joins at the way out.
	/// </summary>
	Arena,
}

/// <summary>What floor area a room type keeps clear of furniture before furnishing.</summary>
public enum CirculationMode { DoorwayApproaches, DoorToDoorSpine, None }

/// <summary>
/// One kind of room, composed from a strategy (or weighted palette of strategies) per axis: shape and size, doorways,
/// wall style, floor style, columns and an ordered list of furnishing steps. <see cref="RoomAssembler"/> runs them.
/// New behaviour is a new strategy Resource, never a new room-type class.
/// </summary>
[Tool, GlobalClass]
public partial class RoomType : RoomDefinition
{
	[ExportGroup("Structure")]
	[Export] public RoomShape[] Shapes { get; set; } = [];
	[Export(PropertyHint.Range, "1,4")] public int MinDoorways { get; set; } = 1;
	[Export(PropertyHint.Range, "1,4")] public int MaxDoorways { get; set; } = 3;
	[Export] public DoorwayPlacement DoorwayPlacement { get; set; }
	/// <summary>The door in an <see cref="DoorwayPlacement.Arena"/>'s way out, instead of the wall style's.</summary>
	[Export] public PackedScene WayOutDoor { get; set; }
	/// <summary>Chance per non-secret doorway of the wall style's door; the rest get a frame or open walkway.
	/// Access locks only lock rooms whose doorways all have doors.</summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float DoorChance { get; set; }
	/// <summary>Independent chance per doorway to create a concealed door instead of the ordinary door/frame choice.</summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float SecretDoorChance { get; set; }
	/// <summary>Detection policy for room-owned secret doors; required when their chance is nonzero.</summary>
	[Export] public SecretDetectionProfile SecretDetection { get; set; }
	/// <summary>Chance per doorway without a door of the wall style's opening frame; the rest stay open walkways. The boundary fitter joins frames to adjacent walls.</summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float FrameChance { get; set; } = .5f;
	/// <summary>Keeps generated locks off the room, for a danger to walk away from rather than a prize. In a group, its member decides.</summary>
	[Export] public bool ReserveAccess { get; set; }
	[Export] public CirculationMode Circulation { get; set; }
	/// <summary>Largest share of standable floor that may end up inaccessible. Small pockets behind furniture read naturally;
	/// sealing off half a room does not. Nothing ever spawns in a pocket either way.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float MaxPocketShare { get; set; } = .1f;

	[ExportGroup("Surfaces")]
	[Export] public WallStyle[] Walls { get; set; } = [];
	[Export] public FloorStyle[] Floors { get; set; } = [];

	[ExportGroup("Content")]
	[Export] public ColumnPattern[] Columns { get; set; } = [];
	[Export(PropertyHint.Range, "0,1,0.05")] public float ColumnChance { get; set; }
	/// <summary>Run in order against the same room; earlier steps get first choice of space.</summary>
	[Export] public FurnishingStep[] Steps { get; set; } = [];
	/// <summary>Fills the open floor the steps leave, after the floor is laid; none keeps it open (arenas, yards, passages).</summary>
	[Export] public InteriorProfile Interior { get; set; }
	/// <summary>Shape rerolls allowed when a required step cannot fit.</summary>
	/// <summary>Seeded probability that each placed light fixture starts lit.</summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float FixtureLitChance { get; set; } = .85f;

	[Export(PropertyHint.Range, "1,16")] public int Attempts { get; set; } = 8;

	/// <summary>
	/// The wall styles a room built in <paramref name="look"/> draws from on a floor carrying <paramref name="motifs"/>
	/// (<see cref="WorldTag.Suits"/>); a null look or null motifs (previews) take every style.
	/// </summary>
	public WallStyle[] WallsIn(WorldTag look, IReadOnlySet<WorldTag> motifs = null) =>
		Walls.Where(style => WorldTag.Allows(style.Looks, look) && WorldTag.Suits(style.Motifs, motifs)).ToArray();
	public FloorStyle[] FloorsIn(WorldTag look, IReadOnlySet<WorldTag> motifs = null) =>
		Floors.Where(style => WorldTag.Allows(style.Looks, look) && WorldTag.Suits(style.Motifs, motifs)).ToArray();
	public FurnishingStep[] StepsIn(WorldTag look) => Steps.Where(step => WorldTag.Allows(step.Looks, look)).ToArray();

	private static readonly IReadOnlySet<WorldTag> NoMotifs = new HashSet<WorldTag>();

	public override string[] Validate()
	{
		var errors = new List<string>();
		if (string.IsNullOrWhiteSpace(Id)) errors.Add("Room type: assign a stable ID.");
		if (Looks.Length == 0 || Looks.Any(look => look == null)) errors.Add($"Room type {Id}: name the looks it is built in.");
		if (Shapes.Length == 0 || Shapes.Any(shape => shape == null)) errors.Add($"Room type {Id}: assign shapes.");
		if (Walls.Length == 0 || Walls.Any(style => style == null)) errors.Add($"Room type {Id}: assign wall styles.");
		if (Floors.Length == 0 || Floors.Any(style => style == null)) errors.Add($"Room type {Id}: assign floor styles.");
		if (Columns.Any(column => column == null) || Steps.Any(step => step == null)) errors.Add($"Room type {Id}: remove empty column or step entries.");
		if (!float.IsFinite(FixtureLitChance) || FixtureLitChance < 0 || FixtureLitChance > 1)
			errors.Add($"Room type {Id}: fixture lit chance must be between zero and one.");
		if (MinDoorways > MaxDoorways) errors.Add($"Room type {Id}: the doorway minimum exceeds the maximum.");
		if (DoorwayPlacement == DoorwayPlacement.LongAxisEnds && MinDoorways < 2)
			errors.Add($"Room type {Id}: long-axis ends need at least two doorways.");
		if (DoorwayPlacement == DoorwayPlacement.Arena && (MinDoorways != 2 || MaxDoorways != 2))
			errors.Add($"Room type {Id}: an arena has exactly two doorways.");
		if (WayOutDoor != null && DoorwayPlacement != DoorwayPlacement.Arena)
			errors.Add($"Room type {Id}: only an arena has a way out.");
		if (!float.IsFinite(SecretDoorChance) || SecretDoorChance < 0 || SecretDoorChance > 1)
			errors.Add($"Room type {Id}: secret door chance must be between zero and one.");
		if (SecretDoorChance > 0 && SecretDetection == null) errors.Add($"Room type {Id}: assign secret detection when secret doors are enabled.");
		if (DoorChance > 0 || SecretDoorChance > 0)
			foreach (var style in Walls.Where(style => style != null && style.DoorScene == null))
				errors.Add($"Room type {Id}: wall style {style.Id} has no door scene; assign one or disable both door chances.");
		// A floor carrying no motif must still build the room in each of its looks, so motif styles only ever add variety.
		if (Walls.All(style => style != null) && Floors.All(style => style != null))
			foreach (var look in Looks.Where(look => look != null && (WallsIn(look, NoMotifs).Length == 0 || FloorsIn(look, NoMotifs).Length == 0)))
				errors.Add($"Room type {Id}: no wall or floor style without motifs is tagged for the {look} look.");
		errors.AddRange(Shapes.Where(shape => shape != null).SelectMany(shape => shape.Validate()));
		errors.AddRange(Walls.Where(style => style != null).SelectMany(style => style.Validate()));
		errors.AddRange(Floors.Where(style => style != null).SelectMany(style => style.Validate()));
		errors.AddRange(Columns.Where(column => column != null).SelectMany(column => column.Validate()));
		errors.AddRange(Steps.Where(step => step != null).SelectMany(step => step.Validate()));
		if (Interior != null) errors.AddRange(Interior.Validate().Select(error => $"Room type {Id}: {error}"));
		foreach (var step in Steps.Where(step => step != null))
		foreach (string wallId in step.WallStyles.Where(id => !Walls.Any(wall => wall != null && wall.Id == id)))
			errors.Add($"Room type {Id}: step {step.Id} references unknown wall style {wallId}.");
		foreach (var step in Steps.OfType<PoolStep>().Where(step => step.Edge?.Banks.Length > 0))
		foreach (var material in Floors.Where(style => style != null && step.Looks.All(look => WorldTag.Allows(style.Looks, look)))
			.SelectMany(style => style.Materials).Where(material => !step.Edge.Banks.Any(bank => FloorMaterial.Same(bank, material))).Distinct())
			errors.Add($"Room type {Id}: step {step.Id}'s banks do not match the {material?.Id} floor.");
		errors.AddRange(ValidatePlacements());
		return errors.Distinct().ToArray();
	}
}