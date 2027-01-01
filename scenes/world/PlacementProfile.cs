using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>How a floor comes by a room placed on it.</summary>
public enum RoomRole
{
	/// <summary>Drawn by weight among the floor's ordinary rooms, as often as its limits allow.</summary>
	Ordinary,
	/// <summary>A headline candidate: the special room of at most one floor per run, never drawn as an ordinary room.</summary>
	Headline,
	/// <summary>One of the few rooms a run draws for itself across all realms (<see cref="WorldAtlas.RareRooms"/>), beside
	/// its floor's headline.</summary>
	Rare,
	/// <summary>A room around a great nest (<see cref="BroodNest"/>), of which a run draws a few, never two in a realm
	/// (<see cref="WorldAtlas.MinimumDens"/>).</summary>
	Den,
}

/// <summary>
/// Where one piece of content belongs and how often: the tags a floor must carry (a realm, a motif), the floors of the
/// realm it spans, its weight, the chance a run includes it at all and, for content that keeps turning up after it was
/// introduced (monster packs), how its weight fades after its window to the share it keeps on every deeper floor. Content
/// that spans realms, such as
/// loot, takes a band from one realm floor to another instead. Content lists one placement per realm or role it appears
/// in, so adding a room or a pack is one file and no realm lists it. Questions it does not set stay open: no tags means
/// any floor, a last floor of 0 means the realm's last, and no band means any depth.
/// </summary>
[Tool, GlobalClass]
public partial class PlacementProfile : Resource
{
	/// <summary>Tags the floor must all carry, such as a realm and a motif.</summary>
	[Export] public WorldTag[] Requires { get; set; } = [];
	/// <summary>The first floor of the realm it can appear on, from 1.</summary>
	[Export(PropertyHint.Range, "1,10")] public int FirstFloor { get; set; } = 1;
	/// <summary>The last floor of the realm it can appear on; 0 for the realm's last.</summary>
	[Export(PropertyHint.Range, "0,10")] public int LastFloor { get; set; }
	/// <summary>Ordinary rooms: multiplies the room's own weight. Headlines, rare rooms and dens: the draw weight among the candidates.</summary>
	[Export(PropertyHint.Range, "0.01,10,0.01")] public float Weight { get; set; } = 1f;
	/// <summary>The chance a run includes this placement at all, drawn once per run; 1 includes it in every run.</summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float RunChance { get; set; } = 1f;
	/// <summary>How a floor comes by the room; other content stays ordinary.</summary>
	[Export] public RoomRole Role { get; set; }
	/// <summary>
	/// Share of <see cref="Weight"/> the content keeps on every floor deeper than its window, in later realms too, such as
	/// a realm's monsters returning below it; 0 ends it with its window. Needs exactly one realm among <see cref="Requires"/>,
	/// whose window it continues.
	/// </summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float AfterwardsWeight { get; set; }
	/// <summary>
	/// Floors after the window over which the weight falls in even steps to the <see cref="AfterwardsWeight"/> share, across
	/// realm borders too; 0 drops it there at once. Needs exactly one realm among <see cref="Requires"/>, like the
	/// afterwards share.
	/// </summary>
	[Export(PropertyHint.Range, "0,25")] public int FadeFloors { get; set; }

	[ExportGroup("Band across realms")]
	/// <summary>The realm, by its place in the descent from 1, whose floor <see cref="FromFloor"/> starts the band; 0 leaves it open at the top.</summary>
	[Export(PropertyHint.Range, "0,10")] public int FromTier { get; set; }
	[Export(PropertyHint.Range, "1,10")] public int FromFloor { get; set; } = 1;
	/// <summary>The realm whose floor <see cref="UntilFloor"/> ends the band (0 for that realm's last); a tier of 0 leaves it open-ended.</summary>
	[Export(PropertyHint.Range, "0,10")] public int UntilTier { get; set; }
	[Export(PropertyHint.Range, "0,10")] public int UntilFloor { get; set; }

	/// <summary>
	/// Whether the content can appear at <paramref name="place"/> in its run: the floor carries every required tag, lies
	/// in the window, and the run includes the placement. The run's draw comes from its own stream keyed by
	/// <paramref name="key"/>, so every floor of a run agrees and adding content reshuffles nothing else.
	/// </summary>
	public bool Admits(FloorPlace place, string key) => AdmitsAtAnyDepth(place, key) && InBand(place.Atlas, place.Depth);

	/// <summary><see cref="Admits"/> apart from the band: content that measures its own depths, such as an affix tier
	/// climbed by its family's ladder (<see cref="AffixFamily"/>).</summary>
	public bool AdmitsAtAnyDepth(FloorPlace place, string key) =>
		place != null && Fits(place.Tags, place.Floor, place.Realm.FloorCount) && InRun(place.RunSeed, key);

	/// <summary>
	/// Whether <paramref name="depth"/> lies in the band in <paramref name="atlas"/>: from floor <see cref="FromFloor"/> of
	/// the realm at <see cref="FromTier"/> to floor <see cref="UntilFloor"/> of the realm at <see cref="UntilTier"/>. Always
	/// without a band; never for a tier the atlas has no realm at.
	/// </summary>
	public bool InBand(WorldAtlas atlas, uint depth)
	{
		if (FromTier <= 0 && UntilTier <= 0) return true;
		if (atlas == null) return false;
		if (FromTier > 0 && (FromTier > atlas.Realms.Length || depth < atlas.DepthOf(atlas.Realms[FromTier - 1], FromFloor))) return false;
		if (UntilTier <= 0) return true;
		if (UntilTier > atlas.Realms.Length) return false;
		var until = atlas.Realms[UntilTier - 1];
		return depth <= atlas.DepthOf(until, UntilFloor > 0 ? UntilFloor : until.FloorCount);
	}

	/// <summary>The first depth of the band in <paramref name="atlas"/>: floor <see cref="FromFloor"/> of the realm at
	/// <see cref="FromTier"/>, or 1 when the band is open at the top.</summary>
	public uint FirstDepthIn(WorldAtlas atlas) =>
		FromTier > 0 && atlas != null && FromTier <= atlas.Realms.Length ? atlas.DepthOf(atlas.Realms[FromTier - 1], FromFloor) : 1;

	/// <summary>
	/// Whether the content may appear on floor <paramref name="floor"/> of a realm of <paramref name="floorCount"/> floors
	/// carrying <paramref name="tags"/> in some run: every required tag is there and the floor lies in the window.
	/// </summary>
	public bool Fits(IReadOnlySet<WorldTag> tags, int floor, int floorCount) =>
		Requires.All(tag => tag != null && tags.Contains(tag)) && Spans(floor, floorCount);

	/// <summary>Whether the window spans floor <paramref name="floor"/> of a realm of <paramref name="floorCount"/> floors.</summary>
	public bool Spans(int floor, int floorCount) => floor >= FirstFloor && floor <= LastFloorIn(floorCount);

	/// <summary>The window's last floor in a realm of <paramref name="floorCount"/> floors: the realm's last for a <see cref="LastFloor"/> of 0.</summary>
	public int LastFloorIn(int floorCount) => LastFloor > 0 ? LastFloor : floorCount;

	/// <summary>
	/// The content's weight at <paramref name="place"/> deeper than its window, when the floor carries its other required
	/// tags and its run includes it: the fade's steps, then the afterwards share (<see cref="ShareBelow"/>); otherwise 0.
	/// </summary>
	public float AfterwardsAt(FloorPlace place, string key) =>
		place != null && Requires.All(tag => tag != null && (tag.Kind == WorldTagKind.Realm || place.Tags.Contains(tag)))
		&& ShareBelow(place.Atlas, place.Depth) is > 0 and var share && InRun(place.RunSeed, key) ? Weight * share : 0;

	/// <summary>
	/// The share of <see cref="Weight"/> the content keeps at <paramref name="depth"/> below the last floor of its window in
	/// the realm it requires: on the <see cref="FadeFloors"/> floors after it, fade floor k (from 0) keeps
	/// A + (1 − A) × (F − k) / (F + 1) of an <see cref="AfterwardsWeight"/> A, then A on every deeper floor. 0 on and above
	/// the window's last floor, outside the band (an <see cref="UntilTier"/> keeps a creature out of realms it would never enter)
	/// and without exactly one realm to continue.
	/// </summary>
	public float ShareBelow(WorldAtlas atlas, uint depth)
	{
		if ((AfterwardsWeight <= 0 && FadeFloors <= 0) || atlas == null) return 0;
		var realm = Requires.Select(atlas.RealmTagged).FirstOrDefault(realm => realm != null);
		if (realm == null || !InBand(atlas, depth)) return 0;
		long past = depth - (long)atlas.DepthOf(realm, LastFloorIn(realm.FloorCount));
		if (past <= 0) return 0;
		return past > FadeFloors ? AfterwardsWeight : AfterwardsWeight + (1 - AfterwardsWeight) * (FadeFloors - past + 1) / (FadeFloors + 1f);
	}

	/// <summary>Whether <paramref name="place"/> lies in the realm the placement requires, where a fading pack is at home.</summary>
	public bool InOwnRealm(FloorPlace place) => place?.Realm?.Tag != null && Requires.Contains(place.Realm.Tag);

	/// <summary>Whether the run of <paramref name="runSeed"/> includes this placement; always with a run chance of 1.</summary>
	private bool InRun(ulong runSeed, string key) => RunChance > 0f && Rarity(runSeed, key) < 1f;

	/// <summary>
	/// How far the run's draw misses including this placement: below 1 the run has it, and above 1 the lower of two is the
	/// one the run came closer to having. Always 0 with a run chance of 1.
	/// </summary>
	public float Rarity(ulong runSeed, string key)
	{
		if (RunChance >= 1f) return 0;
		if (RunChance <= 0f) return float.PositiveInfinity;
		using var rng = GenerationRandom.Create(runSeed, GenerationRandom.RealmContent, $"placement:{key}");
		return rng.Randf() / RunChance;
	}

	public string[] Validate(string owner)
	{
		var errors = new List<string>();
		if (Requires.Any(tag => tag == null)) errors.Add($"{owner}: remove empty required tags.");
		if (FirstFloor < 1 || (LastFloor > 0 && LastFloor < FirstFloor)) errors.Add($"{owner}: a placement's window must start at floor 1 or later and not end before it starts.");
		if (FromTier < 0 || UntilTier < 0 || FromFloor < 1 || (UntilTier > 0 && FromTier > UntilTier))
			errors.Add($"{owner}: a placement's band must start at floor 1 or later and not end in an earlier realm than it starts.");
		if (!float.IsFinite(Weight) || Weight <= 0) errors.Add($"{owner}: a placement's weight must be positive.");
		if (!float.IsFinite(RunChance) || RunChance < 0 || RunChance > 1) errors.Add($"{owner}: a placement's run chance must be between zero and one.");
		if (!float.IsFinite(AfterwardsWeight) || AfterwardsWeight < 0 || AfterwardsWeight > 1)
			errors.Add($"{owner}: a placement's afterwards weight must be between zero and one.");
		else if ((AfterwardsWeight > 0 || FadeFloors > 0) && Requires.Count(tag => tag?.Kind == WorldTagKind.Realm) != 1)
			errors.Add($"{owner}: a placement that fades or continues after its window must require exactly one realm.");
		if (FadeFloors < 0) errors.Add($"{owner}: a placement's fade must not be negative.");
		return errors.ToArray();
	}
}