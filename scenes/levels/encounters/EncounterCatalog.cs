using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Every monster pack in the world and the floors' draws from them. Each floor spends the budget its level's
/// <see cref="ThreatProfile"/> gives its depth on packs, and each pack costs what its members' threat levels are worth
/// there as a group. Packs come by their placements (<see cref="MonsterPack.Placements"/>): at their weight on the floors
/// a placement admits, fading over its <see cref="PlacementProfile.FadeFloors"/> after them, and at its afterwards share on
/// every deeper floor, so a realm's monsters keep returning below it until the hero has outgrown them
/// (<see cref="ReturningReach"/>). A pack fading in its own realm is still at home
/// there; in later realms it returns. Together the returning packs hold at most <see cref="ReturningShare"/> of a floor's
/// draw weight, so each realm's own cast keeps the upper hand however many realms lie above it. Gatekeepers and mimics stay with their realm
/// (<see cref="Realm.Encounters"/>) and never return. A member's escort (<see cref="MonsterDefinition.Escort"/>) joins its
/// pack right after it, in its cost, its slots and the monsters' per-floor limits.
/// <para>
/// A floor draws its packs by weight before it places any, so a pack's odds of appearing follow its weight, not its cost:
/// the expensive ones are placed first and the cheap ones fill around them. Packs that reside
/// (<see cref="PackResidence.Resides"/>) join that draw while the floor offers a lair they suit, one pack per lair.
/// </para>
/// <para>
/// A floor where no pack is at home, such as a realm without its own cast yet, draws from <see cref="Fallback"/>
/// instead. Runtime budget state stays local to each call.
/// </para>
/// </summary>
[Tool, GlobalClass]
public partial class EncounterCatalog : MobFactory
{
	/// <summary>Every pack, in draw order: each floor lists the packs at home there first, then the returning ones.</summary>
	[Export] public MonsterPack[] Packs { get; set; } = [];
	/// <summary>What floors without a pack at home draw from; none leaves them empty.</summary>
	[Export] public MobFactory Fallback { get; set; }
	/// <summary>
	/// The most of a floor's draw weight the returning packs hold together; below it they keep their own weights. Without
	/// a ceiling every realm above would add its whole cast, until earlier monsters outweigh the realm's own.
	/// </summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float ReturningShare { get; set; } = .25f;
	/// <summary>
	/// How many levels a returning pack's <see cref="MonsterPack.ThreatLevel"/> may lie below the floor's depth. Monsters
	/// never grow with depth, so one the hero has outgrown stays behind: a lone monster soon, a horde of the same kind
	/// later. At 6 a returning pack is worth at least about a third of a standard fight. Packs at home are never cut, and
	/// thieves always return (<see cref="MonsterPack.AlwaysReturns"/>).
	/// </summary>
	[Export(PropertyHint.Range, "0,25,0.5")] public float ReturningReach { get; set; } = 6;

	/// <summary>
	/// One pack the floor may draw: its weight there (reduced for a returning pack), what it costs there, the scenes it
	/// spawns, its members each followed by their escorts, and for a resident the room tags its lair needs.
	/// </summary>
	private readonly record struct Candidate(MonsterPack Pack, float Weight, float Cost, string[] Party = null,
		MonsterSpawnProfile[] SpawnProfiles = null, WorldTag[] LairTags = null);

	/// <summary>What <paramref name="pack"/>, escorts included, spends of a floor budget at <paramref name="depth"/>.</summary>
	public static float Cost(MonsterPack pack, uint depth, ThreatProfile threat) => threat.Cost(pack.ThreatLevel, depth);

	/// <summary>
	/// The scenes that spawn around <paramref name="leader"/> wherever generation places it (<see cref="MonsterDefinition.Escort"/>),
	/// such as a gatekeeper's guard. Each loads apart from the resource cache, like the catalog's member scenes.
	/// </summary>
	public static PackedScene[] EscortOf(PackedScene leader)
	{
		var loaded = new Loaded([]);
		return leader == null ? [] : [.. DefinitionOf(leader).Escort.Select(loaded.Scene)];
	}

	/// <summary>Standard fights the ordinary monsters of the floor at <paramref name="place"/> add up to.</summary>
	public static float FloorBudget(FloorPlace place, ThreatProfile threat) =>
		threat.FloorBudget(place.Depth, place.Realm.Encounters?.IsGatekeeperFloor(place) == true);

	/// <summary>
	/// Every floor of a realm with encounters has a plan, so its level runs the realm's encounter controller, with the
	/// gatekeeper on its last. Floors of realms without defer to the fallback.
	/// </summary>
	public override EncounterPlan PlanEncounters(FloorPlace place)
	{
		var realm = place?.Realm.Encounters;
		if (realm == null) return Fallback?.PlanEncounters(place);
		bool gatekeeper = realm.IsGatekeeperFloor(place);
		return new EncounterPlan(realm, gatekeeper ? realm.GatekeeperScene : null, gatekeeper ? $"depth:{place.Depth}:gatekeeper" : null);
	}

	/// <summary>Whether some pack is at home on <paramref name="place"/>, so the floor draws from the catalog rather than the fallback.</summary>
	public bool HasCastAt(FloorPlace place) => place != null && PacksAtHome(place).Any();

	/// <summary>One monster on its own (a summon): a random member of a pack drawn by weight, so no budget prices it.</summary>
	public override PackedScene CreateEnemy(FloorPlace place, RandomNumberGenerator rng)
	{
		if (!HasCastAt(place)) return Fallback?.CreateEnemy(place, rng);
		var loaded = new Loaded(_facts);
		var candidates = Candidates(place);
		Require(ValidatePacks(candidates.Select(candidate => candidate.Pack), loaded));
		candidates = DealtTo(place, candidates, loaded);
		// Every pack is affordable on an unlimited budget, so only the weights decide. A summon stands on the floor.
		var pack = Pick(candidates.Where(candidate => !LivesInWater(loaded.MembersOf(candidate.Pack))).ToArray(), float.PositiveInfinity, rng).Pack;
		return pack == null ? null : loaded.Scene(pack.Members[rng.RandiRange(0, pack.Members.Length - 1)]);
	}

	/// <summary>
	/// Spend the floor's budget on packs. A pack fits the floor while it keeps each member within its
	/// <see cref="MonsterDefinition.MaximumPerFloor"/>, so the cheapest monster cannot fill the end of every budget, while
	/// the run deals its members to this floor (<see cref="MonsterDefinition.FloorsPerRun"/>), while
	/// the monster slots left under <see cref="ThreatProfile.MaximumMonsters"/> hold it, for a water pack while a pool is
	/// free, and for a resident while a lair in <paramref name="sites"/> it suits is free (the first in room order); a lair
	/// no resident takes stays an ordinary room.
	/// <para>
	/// The floor first plans its packs: it draws by weight among those that fit, whatever they cost up to the whole
	/// budget, until the plan covers the budget. Each draw prefers the packs whose monsters each cost at least
	/// <see cref="ThreatProfile.SlotShare"/> of the budget left per free slot, and takes any that fits only when none
	/// does, so cheap monsters cannot take the slots the budget means for stronger ones. It then places the plan most
	/// expensive first, each pack the budget left still affords, so a drawn pack is never priced out by cheaper ones drawn
	/// before it. Whatever budget the plan leaves goes to the roaming and preferring packs the same way, by weight among
	/// those it still affords.
	/// </para>
	/// </summary>
	public override List<EncounterPack> CreatePacks(FloorPlace place, ThreatProfile threat, RandomNumberGenerator rng, FloorSites sites = null)
	{
		if (!HasCastAt(place)) return Fallback?.CreatePacks(place, threat, rng, sites) ?? [];
		var loaded = new Loaded(_facts);
		var candidates = ValidPool(place, threat, loaded, out var errors);
		Require(errors);
		candidates = DealtTo(place, candidates, loaded);
		for (int i = 0; i < candidates.Length; i++)
			candidates[i] = ApplySpawnProfiles(candidates[i], candidates[i].Party.Select(loaded.Facts).ToArray(), sites?.LandRoomTags);
		float budget = FloorBudget(place, threat);
		IReadOnlyList<Lair> lairs = sites?.Lairs ?? [];

		// The plan: packs drawn by weight, each with the lair it takes (-1 for none), as if the whole budget were still free.
		var plan = new List<(Candidate Pack, int Lair)>();
		var planned = new Dictionary<string, int>();
		var claimed = new HashSet<int>();
		float planCost = 0;
		int planMonsters = 0, planWater = sites?.WaterSites ?? 0;
		int FreeLair(Candidate candidate) => lairs.FirstOrDefault(lair => !claimed.Contains(lair.RoomId)
			&& candidate.LairTags.Any(lair.Tags.Contains), new Lair(-1, [])).RoomId;
		while (planCost < budget && planMonsters < threat.MaximumMonsters)
		{
			var fitting = candidates.Where(candidate => candidate.Cost <= budget
				&& Fits(candidate, threat.MaximumMonsters - planMonsters, planned, planWater, loaded)
				&& (candidate.Pack.Residence != PackResidence.Resides || FreeLair(candidate) >= 0)).ToArray();
			var drawn = PickStrong(fitting, budget - planCost, threat.MaximumMonsters - planMonsters, threat, float.PositiveInfinity, rng);
			if (drawn.Pack == null) break;
			int lair = drawn.Pack.Residence == PackResidence.Resides ? FreeLair(drawn) : -1;
			if (lair >= 0) claimed.Add(lair);
			plan.Add((drawn, lair));
			Count(drawn, planned, loaded);
			if (LivesInWater(loaded.MembersOf(drawn.Pack))) planWater--;
			planCost += drawn.Cost;
			planMonsters += drawn.Party.Length;
		}

		var spawned = new Dictionary<string, int>();
		var result = new List<EncounterPack>();
		float remaining = budget;
		int monsters = 0, waterSites = sites?.WaterSites ?? 0;
		void Take(Candidate drawn, int lairRoomId)
		{
			bool inWater = LivesInWater(loaded.MembersOf(drawn.Pack));
			result.Add(new EncounterPack([.. drawn.Party.Select(loaded.Scene)], inWater, drawn.SpawnProfiles, lairRoomId,
				string.IsNullOrEmpty(drawn.Pack.AmbushScene) ? null : loaded.Scene(drawn.Pack.AmbushScene),
				string.IsNullOrEmpty(drawn.Pack.BuriedScene) ? null : loaded.Scene(drawn.Pack.BuriedScene),
				string.IsNullOrEmpty(drawn.Pack.NestScene) ? null : loaded.Scene(drawn.Pack.NestScene)));
			Count(drawn, spawned, loaded);
			if (inWater) waterSites--;
			monsters += drawn.Party.Length;
			remaining -= drawn.Cost;
		}

		// The plan respected every limit, so any part of it does too; only the budget can leave a cheaper pack out.
		foreach (var (pack, lair) in plan.OrderByDescending(entry => entry.Pack.Cost))
			if (pack.Cost <= remaining) Take(pack, lair);

		var roaming = candidates.Where(candidate => candidate.Pack.Residence != PackResidence.Resides).ToArray();
		while (remaining > 0 && monsters < threat.MaximumMonsters)
		{
			var fitting = roaming.Where(candidate => Fits(candidate, threat.MaximumMonsters - monsters, spawned, waterSites, loaded)).ToArray();
			var drawn = PickStrong(fitting, remaining, threat.MaximumMonsters - monsters, threat, remaining, rng);
			if (drawn.Pack == null) break;
			Take(drawn, -1);
		}
		return result;
	}

	/// <summary>Whether <paramref name="candidate"/> fits the free <paramref name="slots"/>, the monsters' limits given <paramref name="spawned"/>, and a free pool if it lives in water.</summary>
	private static bool Fits(Candidate candidate, int slots, IReadOnlyDictionary<string, int> spawned, int waterSites, Loaded loaded) =>
		candidate.Party.Length <= slots && WithinLimits(candidate.Party.Select(loaded.Facts), spawned)
			&& (waterSites > 0 || !LivesInWater(loaded.MembersOf(candidate.Pack)));

	private static void Count(Candidate candidate, Dictionary<string, int> spawned, Loaded loaded)
	{
		foreach (var definition in candidate.Party.Select(loaded.Facts)) spawned[definition.Id] = spawned.GetValueOrDefault(definition.Id) + 1;
	}

	/// <summary>
	/// A pack drawn by weight among <paramref name="fitting"/> packs within <paramref name="affordable"/>: among those
	/// whose monsters each cost at least <see cref="ThreatProfile.SlotShare"/> of the <paramref name="left"/> budget per
	/// free slot, and among them all only when none does.
	/// </summary>
	private static Candidate PickStrong(Candidate[] fitting, float left, int slots, ThreatProfile threat, float affordable, RandomNumberGenerator rng)
	{
		float perSlot = threat.SlotShare * left / slots;
		var drawn = Pick([.. fitting.Where(candidate => candidate.Cost >= perSlot * candidate.Party.Length)], affordable, rng);
		return drawn.Pack != null ? drawn : Pick(fitting, affordable, rng);
	}

	/// <summary>Every pack valid on its own, with a unique ID; scenes and budgets are checked per floor (<see cref="ValidatePool"/>).</summary>
	public string[] Validate()
	{
		var errors = new List<string>();
		if (Packs.Any(pack => pack == null)) errors.Add("Encounter catalog: remove empty pack entries.");
		foreach (var twice in Packs.Where(pack => pack != null).GroupBy(pack => pack.Id).Where(group => group.Count() > 1))
			errors.Add($"Encounter catalog: pack ID '{twice.Key}' is used {twice.Count()} times.");
		errors.AddRange(Packs.Where(pack => pack != null).SelectMany(pack => pack.Validate()));
		return errors.ToArray();
	}

	/// <summary>The packs at home on <paramref name="place"/>, in catalog order, each once: in their window, or fading in their own realm.</summary>
	public IEnumerable<MonsterPack> PacksAtHome(FloorPlace place) =>
		Packs.Where(pack => pack != null && pack.Placements.Where((placement, index) => placement != null && AtHome(placement, place, pack.PlacementKey(index))).Any());

	/// <summary>Whether <paramref name="pack"/> is still a threat at <paramref name="depth"/>, so it may return there (<see cref="ReturningReach"/>); thieves always may.</summary>
	public bool MayReturn(MonsterPack pack, uint depth) => pack.AlwaysReturns || pack.ThreatLevel >= depth - ReturningReach;

	/// <summary>
	/// Whether the run of <paramref name="place"/> may hold the monster of scene <paramref name="monster"/> on that floor.
	/// One limited by <see cref="MonsterDefinition.FloorsPerRun"/> is dealt that many of the floors its packs reach, from
	/// the run seed, so every floor agrees on the deal without knowing what the others drew.
	/// </summary>
	internal bool MeetsThisRun(string monster, MonsterFacts facts, FloorPlace place)
	{
		if (facts.FloorsPerRun <= 0) return true;
		var packs = Packs.Where(pack => pack?.Members?.Contains(monster) == true).ToArray();
		return Enumerable.Range(1, (int)place.Atlas.LastDepth).Select(depth => (uint)depth)
			.Where(depth => packs.Any(pack => Reaches(pack, place.Atlas, depth)))
			.OrderBy(depth => GenerationRandom.OrderKey(place.RunSeed, GenerationRandom.MonsterRuns, $"{facts.Id}:{depth}"))
			.Take(facts.FloorsPerRun).Contains(place.Depth);
	}

	/// <summary>Whether <paramref name="pack"/> can appear at <paramref name="depth"/> in some run, at home or returning.</summary>
	private bool Reaches(MonsterPack pack, WorldAtlas atlas, uint depth)
	{
		var realm = atlas.RealmAt(depth);
		return pack.Placements.Any(placement =>
		{
			if (placement == null) return false;
			bool own = placement.Requires.All(tag => tag?.Kind != WorldTagKind.Realm || tag.Equals(realm.Tag));
			return (own && placement.Spans(atlas.FloorOf(depth), realm.FloorCount) && placement.InBand(atlas, depth))
				|| (placement.ShareBelow(atlas, depth) > 0 && (own || MayReturn(pack, depth)));
		});
	}

	/// <summary>The <paramref name="candidates"/> whose every member the run deals to this floor (<see cref="MeetsThisRun"/>).</summary>
	private Candidate[] DealtTo(FloorPlace place, Candidate[] candidates, Loaded loaded)
	{
		var met = new Dictionary<string, bool>();
		bool Meets(string path) => met.TryGetValue(path, out bool meets) ? meets : met[path] = MeetsThisRun(path, loaded.Facts(path), place);
		return [.. candidates.Where(candidate => candidate.Pack.Members.All(Meets))];
	}

	private static bool AtHome(PlacementProfile placement, FloorPlace place, string key) =>
		placement.Admits(place, key) || (placement.InOwnRealm(place) && placement.AfterwardsAt(place, key) > 0);

	/// <summary>
	/// What the members' spawn profiles make of a pack by its <see cref="MonsterPack.Residence"/>: a pack that prefers
	/// rooms carries each member type's profile for placement, and on a floor without a usable room one of them prefers
	/// (<paramref name="landRoomTags"/>, null when unknown) it takes the strongest such profile's
	/// <see cref="MonsterSpawnProfile.OutsideHabitatWeight"/>. A resident carries the room tags its lair needs instead;
	/// roaming and water packs carry nothing.
	/// </summary>
	private static Candidate ApplySpawnProfiles(Candidate candidate, MonsterFacts[] party, IReadOnlySet<WorldTag> landRoomTags)
	{
		if (LivesInWater(party) || candidate.Pack.Residence == PackResidence.Roams) return candidate with { SpawnProfiles = [] };
		if (candidate.Pack.Residence == PackResidence.Resides) return candidate with { SpawnProfiles = [], LairTags = ResidenceTags(party) };
		var profiles = party.DistinctBy(member => member.Id).Select(member => member.SpawnProfile).Where(profile => profile != null).ToArray();
		float outside = landRoomTags == null ? 1 : profiles
			.Where(profile => profile.PreferredRoomTags.Length > 0 && !profile.PreferredRoomTags.Any(landRoomTags.Contains))
			.Select(profile => profile.OutsideHabitatWeight).DefaultIfEmpty(1).Min();
		return candidate with { Weight = candidate.Weight * outside, SpawnProfiles = profiles };
	}

	/// <summary>
	/// The room tags a lair of <paramref name="pack"/>'s may carry: those every profiled member, escorts included,
	/// prefers, in the first one's order. Empty for a pack without profiled members.
	/// </summary>
	public static WorldTag[] ResidenceTags(MonsterPack pack)
	{
		var loaded = new Loaded([]);
		return ResidenceTags(loaded.Party(pack).Select(loaded.Facts));
	}

	private static WorldTag[] ResidenceTags(IEnumerable<MonsterFacts> party)
	{
		var profiles = party.Select(member => member.SpawnProfile).Where(profile => profile is { PreferredRoomTags.Length: > 0 }).Distinct().ToArray();
		return profiles.Length == 0 ? [] : [.. profiles[0].PreferredRoomTags.Where(tag => profiles.All(profile => profile.PreferredRoomTags.Contains(tag)))];
	}

	/// <summary>Whether a pack lives in water: its (only) member does.</summary>
	public static bool LivesInWater(IEnumerable<MonsterFacts> members) => members.Any(definition => definition.Habitat == MonsterHabitat.Water);

	/// <summary>
	/// Whether a pack of <paramref name="members"/> keeps each within its per-floor limit on a floor that already holds
	/// <paramref name="spawned"/> (counts by monster ID).
	/// </summary>
	public static bool WithinLimits(IEnumerable<MonsterFacts> members, IReadOnlyDictionary<string, int> spawned) =>
		members.GroupBy(definition => definition.Id).All(kind => kind.First().MaximumPerFloor == 0
			|| spawned.GetValueOrDefault(kind.Key) + kind.Count() <= kind.First().MaximumPerFloor);

	/// <summary>
	/// Check authoring before the first random draw; invalid pools do not silently lose encounters. The floor is priced
	/// with <paramref name="threat"/>, its level's profile. Floors without a pack at home have no pool to check.
	/// </summary>
	public string[] ValidatePool(FloorPlace place, ThreatProfile threat)
	{
		if (!HasCastAt(place)) return [];
		ValidPool(place, threat, new Loaded(_facts), out var errors);
		return errors.ToArray();
	}

	/// <summary>
	/// The floor's priced candidates, after checking its pool: its packs and member scenes, and that some pack fits the
	/// budget. <paramref name="errors"/> lists what is wrong; the candidates are only meaningful without errors.
	/// </summary>
	private Candidate[] ValidPool(FloorPlace place, ThreatProfile threat, Loaded loaded, out List<string> errors)
	{
		errors = [];
		if (threat == null)
		{
			errors.Add("ThreatProfile: assign the level the profile that sets floor budgets and monster costs.");
			return [];
		}
		var candidates = Candidates(place);
		errors.AddRange(ValidatePacks(candidates.Select(candidate => candidate.Pack), loaded));
		if (errors.Count > 0) return [];
		for (int i = 0; i < candidates.Length; i++)
			candidates[i] = candidates[i] with { Cost = Cost(candidates[i].Pack, place.Depth, threat), Party = loaded.Party(candidates[i].Pack) };
		float budget = FloorBudget(place, threat);
		if (budget > 0 && !candidates.Any(candidate => candidate.Cost <= budget))
			errors.Add($"Depth {place.Depth} has no affordable eligible pack.");
		return candidates;
	}

	// Packs and monster scenes this catalog already validated, with the monster ID each scene claims. Authored packs do
	// not change while the game runs, so each validates once per loaded catalog, not on every floor.
	private readonly HashSet<MonsterPack> _validPacks = [];
	private readonly HashSet<string> _validScenes = [];
	private readonly Dictionary<string, string> _scenesById = [];
	// What draws need to know of each monster, by scene path. The catalog outlives floors, so a floor loads the scenes of
	// the packs it spawns, not of every pack it could have drawn.
	private readonly Dictionary<string, MonsterFacts> _facts = [];

	/// <summary>Checks every pack not yet validated and its member scenes.</summary>
	private List<string> ValidatePacks(IEnumerable<MonsterPack> packs, Loaded loaded)
	{
		var errors = new List<string>();
		foreach (var pack in packs.Where(pack => !_validPacks.Contains(pack)).Distinct())
		{
			var problems = ValidatePack(pack, loaded);
			if (problems.Count == 0) _validPacks.Add(pack);
			errors.AddRange(problems);
		}
		return errors;
	}

	private List<string> ValidatePack(MonsterPack pack, Loaded loaded)
	{
		var errors = new List<string>(pack.Validate());
		if (pack.Members is not { Length: > 0 }) return errors;
		if (!string.IsNullOrEmpty(pack.AmbushScene) && !ResourceLoader.Exists(pack.AmbushScene))
			errors.Add($"Missing ambush scene: {pack.AmbushScene}");
		if (!string.IsNullOrEmpty(pack.BuriedScene) && !ResourceLoader.Exists(pack.BuriedScene))
			errors.Add($"Missing buried scene: {pack.BuriedScene}");
		if (!string.IsNullOrEmpty(pack.NestScene) && !ResourceLoader.Exists(pack.NestScene))
			errors.Add($"Missing nest scene: {pack.NestScene}");
		foreach (string path in pack.Members.Distinct()) ValidateScene(path, "monster", loaded, errors);
		// Read definitions only once every member scene loads and validates; then their escorts' scenes.
		if (errors.Count > 0) return errors;
		foreach (string path in pack.Members.Distinct().SelectMany(path => loaded.Facts(path).Escort).Distinct())
			ValidateScene(path, "escort", loaded, errors);
		if (errors.Count > 0) return errors;
		var members = loaded.MembersOf(pack);
		if (!string.IsNullOrEmpty(pack.AmbushScene))
		{
			var variant = loaded.Scene(pack.AmbushScene).Instantiate<Node>();
			try
			{
				if (variant is not EnemyBase { AmbushComponent: not null } guard || guard.Definition != DefinitionOf(loaded.Scene(pack.Members[0]))
					|| members[0].Escort.Length != 0)
					errors.Add($"Monster pack {pack.Id}: the ambush needs a disguised guard with the same definition and no escort.");
			}
			finally { variant.Free(); }
		}
		if (!string.IsNullOrEmpty(pack.BuriedScene))
		{
			var variant = loaded.Scene(pack.BuriedScene);
			var buried = variant.Instantiate<Node>();
			try
			{
				if (buried is not EnemyBase { AmbushComponent.Buried: true } || pack.Residence != PackResidence.Resides
					|| !pack.Members.Any(path => EncounterPack.IsVariantOf(variant, path)))
					errors.Add($"Monster pack {pack.Id}: only a resident pack buries its members, in a buried variant that inherits a member's scene.");
			}
			finally { buried.Free(); }
		}
		if (!string.IsNullOrEmpty(pack.NestScene))
		{
			var nest = loaded.Scene(pack.NestScene).Instantiate<Node>();
			try
			{
				if (nest is not HatchingNest || members[0].Escort.Length != 0 || LivesInWater(members))
					errors.Add($"Monster pack {pack.Id}: only a hatching nest holds a pack, of land monsters without an escort.");
			}
			finally { nest.Free(); }
		}
		if (!WithinLimits(loaded.Party(pack).Select(loaded.Facts), new Dictionary<string, int>()))
			errors.Add($"Monster pack {pack.Id}: holds more of a monster, escorts included, than its MaximumPerFloor, so the pack can never spawn.");
		if (loaded.Party(pack).Length > 1 && LivesInWater(members))
			errors.Add($"Monster pack {pack.Id}: a water monster lurks alone; give it a pack of its own and no escort.");
		if (pack.Residence == PackResidence.Resides && LivesInWater(members))
			errors.Add($"Monster pack {pack.Id}: water monsters lurk in pools; only land packs reside in lairs.");
		else if (pack.Residence == PackResidence.Resides && ResidenceTags(loaded.Party(pack).Select(loaded.Facts)).Length == 0)
			errors.Add($"Monster pack {pack.Id}: resides, but its members' spawn profiles share no preferred room tag, so no lair suits it.");
		return errors;
	}

	/// <summary>Checks one member or escort scene once per loaded catalog: it exists, validates and claims a unique monster ID.</summary>
	private void ValidateScene(string path, string role, Loaded loaded, List<string> errors)
	{
		if (_validScenes.Contains(path ?? "")) return;
		if (string.IsNullOrWhiteSpace(path) || !ResourceLoader.Exists(path))
		{
			errors.Add($"Missing {role} scene: {path}");
			return;
		}
		var problems = MonsterSceneValidator.ValidateScene(loaded.Scene(path), out string id);
		errors.AddRange(problems.Select(error => $"{path}: {error}"));
		if (_scenesById.TryGetValue(id, out string previous) && previous != path) errors.Add($"Duplicate monster ID '{id}': {previous} and {path}");
		else if (problems.Length == 0)
		{
			_scenesById[id] = path;
			_validScenes.Add(path);
		}
	}

	private static void Require(IReadOnlyCollection<string> errors)
	{
		if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors));
	}

	/// <summary>
	/// Every pack that may spawn at <paramref name="place"/>, in catalog order: those at home there (in their window, or
	/// fading in their own realm) at their weight there, then those returning from shallower realms at their faded or
	/// afterwards share while they are still a threat (<see cref="MayReturn"/>), scaled down together to at most
	/// <see cref="ReturningShare"/> of the floor's weight. A pack placed in several realms appears once per placement that
	/// reaches the floor. Unpriced: <see cref="ValidPool"/> prices them once their packs validate.
	/// </summary>
	private Candidate[] Candidates(FloorPlace place)
	{
		var home = new List<(MonsterPack Pack, float Weight)>();
		var returning = new List<(MonsterPack Pack, float Weight)>();
		foreach (var pack in Packs.Where(pack => pack?.Members is { Length: > 0 }))
		{
			for (int index = 0; index < pack.Placements.Length; index++)
			{
				var placement = pack.Placements[index];
				if (placement == null || placement.Weight <= 0) continue;
				string key = pack.PlacementKey(index);
				if (placement.Admits(place, key)) home.Add((pack, placement.Weight));
				else if (placement.AfterwardsAt(place, key) is > 0 and var weight)
				{
					if (placement.InOwnRealm(place)) home.Add((pack, weight));
					else if (MayReturn(pack, place.Depth)) returning.Add((pack, weight));
				}
			}
		}
		float homeWeight = home.Sum(entry => entry.Weight), returningWeight = returning.Sum(entry => entry.Weight);
		float scale = returningWeight <= 0 || ReturningShare >= 1 ? 1
			: Math.Min(1, ReturningShare / (1 - ReturningShare) * homeWeight / returningWeight);
		return home.Concat(returning.Select(entry => (entry.Pack, Weight: entry.Weight * scale)))
			.Where(entry => entry.Weight > 0)
			.Select(entry => new Candidate(entry.Pack, entry.Weight, 0))
			.ToArray();
	}

	private static Candidate Pick(Candidate[] candidates, float budget, RandomNumberGenerator rng)
	{
		var affordable = candidates.Where(candidate => candidate.Cost <= budget).ToArray();
		int index = Weighted.PickIndex(affordable.Select(candidate => candidate.Weight).ToArray(), rng);
		return index < 0 ? default : affordable[index];
	}

	/// <summary>The definition a monster scene's root is saved with, read without instantiating the scene.</summary>
	internal static MonsterDefinition DefinitionOf(PackedScene scene) =>
		scene.RootProperty(EnemyBase.PropertyName.Definition).As<MonsterDefinition>()
		?? throw new InvalidOperationException($"{scene.ResourcePath}: the root saves no MonsterDefinition.");

	/// <summary>
	/// What the draw reads of a monster's definition, kept apart from it: holding definitions would keep every monster's
	/// behavior and drops loaded.
	/// </summary>
	public sealed record MonsterFacts(string Id, int MaximumPerFloor, int FloorsPerRun, MonsterHabitat Habitat,
		MonsterSpawnProfile SpawnProfile, string[] Escort)
	{
		public static MonsterFacts Of(MonsterDefinition definition) => new(definition.Id, definition.MaximumPerFloor,
			definition.FloorsPerRun, definition.Habitat, definition.SpawnProfile, definition.Escort);
	}

	/// <summary>
	/// Monster scenes, loaded on first use within one call and shared after it, and what <paramref name="facts"/> knows of
	/// them, read from a scene only the first time.
	/// </summary>
	private sealed class Loaded(Dictionary<string, MonsterFacts> facts)
	{
		private readonly Dictionary<string, PackedScene> _scenes = [];

		public PackedScene Scene(string path)
		{
			if (!_scenes.TryGetValue(path, out var scene))
				_scenes[path] = scene = ResourceLoader.Load<PackedScene>(path, cacheMode: ResourceLoader.CacheMode.Ignore)
					?? throw new InvalidOperationException($"Missing encounter scene: {path}");
			return scene;
		}

		public MonsterFacts Facts(string path)
		{
			if (!facts.TryGetValue(path, out var known)) facts[path] = known = MonsterFacts.Of(DefinitionOf(Scene(path)));
			return known;
		}

		public MonsterFacts[] MembersOf(MonsterPack pack) => pack.Members.Select(Facts).ToArray();

		/// <summary>The scenes <paramref name="pack"/> spawns: each member followed by its escort; an escort's own escort is ignored.</summary>
		public string[] Party(MonsterPack pack) => [.. pack.Members.SelectMany(path => Facts(path).Escort.Prepend(path))];
	}
}