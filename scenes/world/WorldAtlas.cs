using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The world in one place: the realms from the surface down and the run's one-off floors. A realm's depths follow from
/// the floors of the realms above it, so lengthening or reordering a realm moves the rest with it, and the deepest realm
/// carries on below the last floor. Every floor learns where it lies from <see cref="Place"/>, never from depths of its
/// own. A resource the generator and the harnesses export, not a registry.
/// </summary>
[Tool, GlobalClass]
public partial class WorldAtlas : Resource
{
	/// <summary>The realms from the surface down.</summary>
	[Export] public Realm[] Realms { get; set; } = [];
	/// <summary>Plans a run meets exactly once each, on a floor its seed picks; earlier entries claim their floor first.</summary>
	[Export] public UniqueFloorPlan[] UniqueFloorPlans { get; set; } = [];
	/// <summary>The run's trap gauntlets; none without.</summary>
	[Export] public GauntletProfile Gauntlets { get; set; }
	/// <summary>The run's fountains; none without.</summary>
	[Export] public FountainProfile Fountains { get; set; }
	/// <summary>The finds a run is owed among its loose items; none without, which leaves them all random.</summary>
	[Export] public LootPityProfile LootPity { get; set; }
	/// <summary>The Unique sets, one of which each run holds; none without.</summary>
	[Export] public UniqueSetProfile UniqueSets { get; set; }
	/// <summary>How many rare rooms a run holds (<see cref="RoomRole.Rare"/>), each in another realm.</summary>
	[Export(PropertyHint.Range, "0,6")] public int RareRooms { get; set; } = 2;
	/// <summary>The fewest dens a run holds (<see cref="RoomRole.Den"/>), each in another realm; the run rolls how many.</summary>
	[Export(PropertyHint.Range, "0,6")] public int MinimumDens { get; set; } = 2;
	[Export(PropertyHint.Range, "0,6")] public int MaximumDens { get; set; } = 3;
	/// <summary>
	/// The equipment tiers, one introduced by each realm from the surface down. The last keeps dropping to the bottom of
	/// the run, through any realm past it (the Sanctum) and below (<see cref="GearBand"/>).
	/// </summary>
	[Export(PropertyHint.Range, "1,10")] public int GearTiers { get; set; } = 5;
	/// <summary>Floors a realm's gear tier keeps dropping into the realm below (<see cref="GearBand"/>).</summary>
	[Export(PropertyHint.Range, "0,10")] public int GearOverlapFloors { get; set; } = 3;
	/// <summary>The first floors of a gear tier's realm its pieces debut over (<see cref="GearDebut"/>); 1 debuts the whole
	/// tier on the realm's first floor.</summary>
	[Export(PropertyHint.Range, "1,10")] public int GearDebutFloors { get; set; } = 4;

	/// <summary>Weight multiplier for the gear the hero's class favors, against <see cref="OtherGearLean"/>: with four
	/// classes, a class's own share of the gear rises from about 20% to 35% and each other class's falls to 15%.</summary>
	[Export(PropertyHint.Range, "1,5,0.05")] public float FavoredGearLean { get; set; } = 1.75f;
	/// <summary>Weight multiplier for the gear the hero's class does not favor.</summary>
	[Export(PropertyHint.Range, "0.05,1,0.05")] public float OtherGearLean { get; set; } = 0.75f;

	/// <summary>The first depth of <paramref name="realm"/>: one below the floors of every realm above it.</summary>
	public uint FirstDepthOf(Realm realm) => FirstDepthAt(Math.Max(0, Array.IndexOf(Realms, realm)));

	public uint LastDepthOf(Realm realm) => FirstDepthOf(realm) + (uint)Math.Max(1, realm.FloorCount) - 1;

	/// <summary>The run's last depth: the deepest realm's last floor.</summary>
	public uint LastDepth => FirstDepthAt(Realms.Length) - 1;

	/// <summary>The depth of floor <paramref name="floor"/> of <paramref name="realm"/>.</summary>
	public uint DepthOf(Realm realm, int floor) => FirstDepthOf(realm) + (uint)Math.Max(0, floor - 1);

	/// <summary>The realm covering <paramref name="depth"/>; the deepest realm carries on below the last floor.</summary>
	public Realm RealmAt(uint depth)
	{
		for (int index = 0; index < Realms.Length; index++)
			if (Realms[index] != null && depth < FirstDepthAt(index + 1)) return Realms[index];
		return Realms.LastOrDefault(realm => realm != null);
	}

	/// <summary>The floor within its realm that <paramref name="depth"/> is, from 1; depths below the last realm keep its last floor.</summary>
	public int FloorOf(uint depth) =>
		RealmAt(depth) is { } realm ? Math.Clamp((int)depth - (int)FirstDepthOf(realm) + 1, 1, realm.FloorCount) : 0;

	/// <summary>The shops standing on <paramref name="depth"/>; none below the last realm's floors, where it carries on.</summary>
	public IEnumerable<ShopPlacementProfile> ShopsAt(uint depth) =>
		RealmAt(depth) is { } realm && depth <= LastDepthOf(realm) ? realm.ShopsOn(FloorOf(depth)) : [];

	/// <summary>
	/// Where <paramref name="depth"/> lies in the run of <paramref name="runSeed"/>: its realm, realm floor, look and
	/// motifs, and the realm its stairs lead to where that is another one.
	/// Drawn from the run seed alone, so every floor and every layout attempt of a run agree on it; null without realms.
	/// <paramref name="hero"/> is whom the floor's loot leans towards; none leaves it the same for every class.
	/// </summary>
	public FloorPlace Place(uint depth, ulong runSeed, HeroKit hero = null) =>
		RealmAt(depth) is { } realm ? Place(depth, realm, FloorOf(depth), realm.MotifsByFloor(runSeed), runSeed, hero) : null;

	/// <summary>The place of every floor of <paramref name="realm"/> in the run, indexed by floor (0 unused), its motifs drawn once.</summary>
	public FloorPlace[] PlacesOf(Realm realm, ulong runSeed)
	{
		var motifs = realm.MotifsByFloor(runSeed);
		var places = new FloorPlace[realm.FloorCount + 1];
		for (int floor = 1; floor <= realm.FloorCount; floor++) places[floor] = Place(DepthOf(realm, floor), realm, floor, motifs, runSeed);
		return places;
	}

	private FloorPlace Place(uint depth, Realm realm, int floor, HashSet<WorldTag>[] motifs, ulong runSeed,
		HeroKit hero = null)
	{
		return new FloorPlace(this, depth, floor, realm, motifs[floor], runSeed, hero);
	}

	/// <summary>The realm above (-1) or below (1) <paramref name="realm"/>; null past either end of the run.</summary>
	public Realm Neighbour(Realm realm, int step) => Realms.ElementAtOrDefault(Array.IndexOf(Realms, realm) + step);

	/// <summary>
	/// The depths equipment of <paramref name="tier"/> drops at: the floors of the realm at that position in the descent
	/// and <see cref="GearOverlapFloors"/> more below it, open-ended for the last tier (<see cref="GearTiers"/>, or the
	/// deepest realm's when fewer realms hold tiers). (0, 0) for tier 0, which drops at every depth, and for a tier no
	/// realm holds. X is the first depth, Y the last (0 for no upper bound).
	/// </summary>
	public Vector2I GearBand(int tier)
	{
		int last = Math.Min(GearTiers, Realms.Length);
		if (tier < 1 || tier > last || Realms[tier - 1] is not { } realm) return Vector2I.Zero;
		return new((int)FirstDepthOf(realm), tier == last ? 0 : (int)LastDepthOf(realm) + GearOverlapFloors);
	}

	/// <summary>The newest equipment tier on <paramref name="depth"/>: its realm's own, or the last tier where no realm
	/// introduces another. Older tiers may still overlap it (<see cref="GearBand"/>).</summary>
	public int NewestGearTier(uint depth) => Math.Min(GearTiers, Array.IndexOf(Realms, RealmAt(depth)) + 1);

	/// <summary>
	/// How far <paramref name="depth"/> lies through <paramref name="tier"/>'s gear band (<see cref="GearBand"/>): 0 at its
	/// first depth, 1 at its last, which rolled equipment leans along (<see cref="QualityLadder.Lean"/>). The last tier's band
	/// never ends, so past the floors it is measured over (its realm's and <see cref="GearOverlapFloors"/> more) it keeps
	/// growing at the same pace; every other tier stops at 1. Tier 0 drops at every depth and is measured over the run.
	/// </summary>
	public float GearProgress(int tier, uint depth)
	{
		Vector2I band = GearBand(tier);
		bool open = band.X == 0 || band.Y == 0;
		uint first = band.X > 0 ? (uint)band.X : 1;
		uint last = band.X == 0 ? LastDepth : band.Y > 0 ? (uint)band.Y : LastDepthOf(Realms[tier - 1]) + (uint)GearOverlapFloors;
		float progress = Progress(depth, first, last);
		return open ? progress : Math.Min(1f, progress);
	}

	/// <summary>How far <paramref name="depth"/> lies from <paramref name="first"/> (0) to <paramref name="last"/> (1); 0
	/// above the first, past 1 below the last.</summary>
	public static float Progress(uint depth, uint first, uint last) => Math.Max(0f, ((float)depth - first) / Math.Max(1f, (float)last - first));

	/// <summary>
	/// The depth the piece at <paramref name="rank"/> of <paramref name="count"/> of one kind of <paramref name="tier"/>'s
	/// equipment debuts at: the run's deal spreads them in order over the first <see cref="GearDebutFloors"/> floors of
	/// the tier's realm, so the first always debuts on the realm's first floor. 0 for a tier no realm holds.
	/// </summary>
	public uint GearDebut(int tier, int rank, int count)
	{
		if (tier < 1 || tier > Realms.Length || Realms[tier - 1] is not { } realm || count < 1) return 0;
		int floors = Math.Clamp(GearDebutFloors, 1, Math.Max(1, realm.FloorCount));
		return DepthOf(realm, 1 + Math.Clamp(rank, 0, count - 1) * floors / count);
	}

	/// <summary>The realm whose tag is <paramref name="tag"/>; null when no realm carries it.</summary>
	public Realm RealmTagged(WorldTag tag) => tag?.Kind == WorldTagKind.Realm ? Realms.FirstOrDefault(realm => tag.Equals(realm?.Tag)) : null;

	/// <summary>
	/// Whether <paramref name="depth"/> is an ordinary floor of the run: neither a gatekeeper (as <paramref name="encounters"/>
	/// plans it) nor a shop holds it, so a one-off plan, a gauntlet, a headline room, a rare room or a den may take it.
	/// </summary>
	public bool IsOrdinaryFloor(uint depth, MobFactory encounters, ulong runSeed) =>
		encounters?.PlanEncounters(Place(depth, runSeed))?.GatekeeperId == null && !ShopsAt(depth).Any();

	public string[] Validate()
	{
		var errors = new List<string>();
		string name = string.IsNullOrEmpty(ResourcePath) ? nameof(WorldAtlas) : ResourcePath;
		if (Realms.Length == 0 || Realms.Any(realm => realm == null)) errors.Add($"{name}: list the realms from the surface down, without empty entries.");
		foreach (var twice in Realms.Where(realm => realm != null).GroupBy(realm => realm).Where(group => group.Count() > 1))
			errors.Add($"{name}: realm {twice.Key.Id} is listed more than once.");
		errors.AddRange(Realms.Where(realm => realm != null).SelectMany(realm => realm.Validate()));
		errors.AddRange(ValidateRunContent());
		return errors.ToArray();
	}

	/// <summary>The run's one-off floors, gauntlets, owed finds and Unique sets, which generation checks before every floor.</summary>
	public string[] ValidateRunContent() =>
		[.. UniqueFloorPlans.SelectMany(plan => plan?.Validate() ?? [$"{(string.IsNullOrEmpty(ResourcePath) ? nameof(WorldAtlas) : ResourcePath)}: remove empty unique floor plan entries."]),
			.. Gauntlets?.Validate() ?? [], .. LootPity?.Validate() ?? [], .. UniqueSets?.Validate() ?? []];

	/// <summary>The first depth of the realm at <paramref name="index"/>; past the last realm, one below its floors.</summary>
	private uint FirstDepthAt(int index) => 1 + (uint)Realms.Take(index).Sum(realm => realm?.FloorCount ?? 0);
}