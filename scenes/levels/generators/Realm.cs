using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// One act of the run, a run of floors in the <see cref="WorldAtlas"/>. Room types, wall and floor styles and furnishing
/// steps name the looks they are built in (<see cref="WorldTag.Allows"/>), and a realm builds with the content of its
/// <see cref="Look"/>, so realms that share a look share that content. Rooms come to its floors through placements that
/// require its <see cref="Tag"/> (<see cref="RoomDefinition.Placements"/>, drawn by <see cref="RealmFloor"/>). The realm
/// adds its motifs, corridor tiles, the floor plans its floors build from, its boss floor, the shops on its floors and its
/// special encounters. Its ordinary monsters come by their placements from the generator's <see cref="EncounterCatalog"/>.
/// </summary>
[Tool, GlobalClass]
public partial class Realm : Resource
{
	[Export] public string Id { get; set; } = "";
	[Export] public string DisplayName { get; set; } = "";
	/// <summary>The realm's tag: placements that require it put content on this realm's floors.</summary>
	[Export] public WorldTag Tag { get; set; }
	/// <summary>The look the realm's rooms, styles and furnishing steps name; realms that share a look share it.</summary>
	[Export] public WorldTag Look { get; set; }
	/// <summary>The realm's floors; its depths follow from its place in the <see cref="WorldAtlas"/>.</summary>
	[Export(PropertyHint.Range, "1,100")] public int FloorCount { get; set; } = 5;
	/// <summary>
	/// Fewest kinds of ordinary room a floor offers, as far as enough are placed on it: when a run's chances
	/// (<see cref="PlacementProfile.RunChance"/>) leave out more, the ones it came closest to having return, so no floor
	/// repeats a few rooms over and over. 0 leaves the draw alone.
	/// </summary>
	[Export(PropertyHint.Range, "0,12")] public int MinimumRoomTypes { get; set; }
	[Export] public DungeonTileFactory Corridors { get; set; }
	/// <summary>The stairs up from the realm's floors; none keeps the entrance room's own.</summary>
	[Export] public Prop StairsUp { get; set; }
	/// <summary>The stairs down to the realm's floors, from the last floor of the realm above too; none keeps the exit room's own.</summary>
	[Export] public Prop StairsDown { get; set; }
	/// <summary>Optional scene-composed floor atmosphere; presentation only, independent of generation streams.</summary>
	[Export] public AtmosphereProfile Atmosphere { get; set; }
	/// <summary>Multiplies the shared fill (overhead and ambient light) on the realm's floors, so a realm built from
	/// darker walls and floors reads as well as the others; presentation only.</summary>
	[Export(PropertyHint.Range, "0,4,0.05,or_greater")] public float FillScale { get; set; } = 1f;
	/// <summary>Multiplies the shared fill's color (overhead and ambient light) on the realm's floors, warming the cool
	/// dungeon fill where it would leave earthen surfaces murky; presentation only.</summary>
	[Export] public Color FillTint { get; set; } = Colors.White;
	/// <summary>The mood over the finished picture of the realm's floors, which no light can give: what hue its shadows,
	/// middle and highlights lean to; none shows the picture as lit. Presentation only.</summary>
	[Export] public ColorGrade Grade { get; set; }
	/// <summary>How wet the realm's stone and earth are, from dry (0) to soaked (1): how much of them is damp and how
	/// it shines (<see cref="DungeonSurfaceFinish.Wetness"/>); presentation only.</summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float Wetness { get; set; } = .35f;
	/// <summary>Keepers the generator stands on the realm's floors, each on the floor its placement names.</summary>
	[Export] public ShopPlacementProfile[] Shops { get; set; } = [];
	/// <summary>The realm's nest, gatekeeper and mimic; none leaves its floors without special encounters.</summary>
	[Export] public RealmEncounterProfile Encounters { get; set; }
	/// <summary>Themes some of the realm's floors carry; rooms and furnishing steps that name one appear only there.</summary>
	[Export] public RealmMotif[] Motifs { get; set; } = [];

	[ExportGroup("Floor plans")]
	/// <summary>The weighted plans the realm's ordinary floors build from.</summary>
	[Export] public FloorPlanChoice[] FloorPlans { get; set; } = [];
	/// <summary>The plan a gatekeeper floor builds from: a boss room sized for the gatekeeper that the descent lies behind.</summary>
	[Export] public FloorProfile BossProfile { get; set; }
	/// <summary>The room the realm's gatekeeper guards, built around how it fights; the boss plan's gatekeeper slot takes it.</summary>
	[Export] public RoomDefinition GatekeeperRoom { get; set; }

	/// <summary>
	/// One of the <see cref="FloorPlans"/> open on realm floor <paramref name="floor"/>, by weight, drawing once from
	/// <paramref name="rng"/>; only plans that hold a trap gauntlet when the floor has one; null without plans.
	/// </summary>
	public FloorProfile PickFloorPlan(RandomNumberGenerator rng, int floor, bool gauntlet = false) =>
		Weighted.Pick(FloorPlans, plan => Opens(plan, floor, gauntlet) ? plan.Weight : 0, rng)?.Profile;

	/// <summary>Whether a plan open on realm floor <paramref name="floor"/> holds a trap gauntlet.</summary>
	public bool HoldsGauntletOn(int floor) => FloorPlans.Any(plan => Opens(plan, floor, gauntlet: true));

	private static bool Opens(FloorPlanChoice plan, int floor, bool gauntlet) =>
		plan.Profile != null && plan.Spans(floor) && (!gauntlet || plan.Profile.Layout?.HoldsGauntlets == true);

	/// <summary>The shops standing on realm floor <paramref name="floor"/>.</summary>
	public IEnumerable<ShopPlacementProfile> ShopsOn(int floor) => Shops.Where(shop => shop?.Floor == floor);

	/// <summary>The motifs floor <paramref name="floor"/> carries in some run, whatever a run draws.</summary>
	public WorldTag[] MotifsPossibleOn(int floor) =>
		[.. Motifs.Where(motif => motif?.Tag != null && motif.Spans(floor)).Select(motif => motif.Tag).Distinct()];

	/// <summary>The motifs floor <paramref name="floor"/> carries in some run, with those a den or rare room of
	/// <paramref name="rooms"/> that can stand there brings along (<see cref="RoomDefinition.FloorMotif"/>).</summary>
	public WorldTag[] MotifsPossibleOn(int floor, IEnumerable<RoomDefinition> rooms)
	{
		var own = MotifsPossibleOn(floor);
		var tags = own.Append(Tag).Append(Look).Where(tag => tag != null).ToHashSet();
		return [.. own.Concat(rooms.Where(room => room?.FloorMotif != null && room.Placements.Any(placement =>
			placement is { Role: RoomRole.Den or RoomRole.Rare, RunChance: > 0 } && placement.Fits(tags, floor, FloorCount)))
			.Select(room => room.FloorMotif)).Distinct()];
	}

	/// <summary>The motifs each floor of the realm carries in the run of <paramref name="runSeed"/>, indexed by floor number (index 0 unused).</summary>
	public HashSet<WorldTag>[] MotifsByFloor(ulong runSeed)
	{
		var motifs = Enumerable.Range(0, FloorCount + 1).Select(_ => new HashSet<WorldTag>()).ToArray();
		for (int entry = 0; entry < Motifs.Length; entry++)
		{
			var motif = Motifs[entry];
			if (motif?.Tag == null) continue;
			foreach (int floor in motif.FloorsIn(this, runSeed, entry).Where(floor => floor >= 1 && floor <= FloorCount))
				motifs[floor].Add(motif.Tag);
		}
		return motifs;
	}

	public string[] Validate()
	{
		var errors = new List<string>();
		if (string.IsNullOrWhiteSpace(Id) || Tag == null || Look == null || Corridors == null)
			errors.Add($"Realm {Id}: assign an ID, its tag, a look and its corridor tiles.");
		foreach (var plan in FloorPlans)
			if (plan?.Profile == null) errors.Add($"Realm {Id}: every floor plan needs a profile.");
			else errors.AddRange(plan.Profile.Validate());
		for (int floor = 1; floor <= FloorCount && FloorPlans.Length > 0; floor++)
			if (!FloorPlans.Any(plan => plan?.Profile != null && plan.Spans(floor))) errors.Add($"Realm {Id}: floor {floor} has no floor plan.");
		errors.AddRange(ValidateMotifs());
		if (BossProfile != null) errors.AddRange(BossProfile.Validate());
		if (Encounters?.GatekeeperScene != null && GatekeeperRoom == null) errors.Add($"Realm {Id}: give its gatekeeper a room.");
		if (Encounters?.GatekeeperScene != null && Encounters.GatekeeperFit == null) errors.Add($"Realm {Id}: give its gatekeeper a fit profile.");
		var shopIds = new HashSet<string>();
		foreach (ShopPlacementProfile shop in Shops)
		{
			if (shop == null || string.IsNullOrWhiteSpace(shop.Id) || shop.KeeperScene == null || !shopIds.Add(shop.Id))
				errors.Add($"Realm {Id}: every shop needs a unique ID and a keeper scene.");
			else if (shop.Floor < 1 || shop.Floor > FloorCount)
				errors.Add($"Realm {Id}: shop {shop.Id} stands outside the realm's floors.");
		}
		return errors.ToArray();
	}

	/// <summary>Every motif has a tag and a count that fits its window inside the realm's floors.</summary>
	private IEnumerable<string> ValidateMotifs()
	{
		foreach (var motif in Motifs)
		{
			if (motif?.Tag == null) yield return $"Realm {Id}: every motif needs a tag.";
			else if (!motif.FitsIn(FloorCount) || motif.MinimumFloors > motif.MaximumFloors
				|| motif.MaximumFloors > motif.LastFloor - motif.FirstFloor + 1)
				yield return $"Realm {Id}: motif {motif.Tag} needs a window inside floors 1-{FloorCount} and a count that fits it.";
		}
	}
}