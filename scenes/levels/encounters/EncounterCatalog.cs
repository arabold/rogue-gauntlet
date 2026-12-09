using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Every monster pack in the world and the floors' draws from them. Each floor spends the budget its level's
/// <see cref="ThreatProfile"/> gives its depth on packs, and each pack costs what its members' threat levels are worth
/// there as a group. Packs come by their placements (<see cref="MonsterPack.Placements"/>): at their weight on the floors
/// a placement admits, fading over its <see cref="PlacementProfile.FadeFloors"/> after them, and at its afterwards share on
/// every deeper floor, so a realm's monsters keep returning below it. A pack fading in its own realm is still at home
/// there; in later realms it returns. Together the returning packs hold at most <see cref="ReturningShare"/> of a floor's
/// draw weight, so each realm's own cast keeps the upper hand however many realms lie above it. Gatekeepers, nests and mimics stay with their realm
/// (<see cref="Realm.Encounters"/>) and never return.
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

	/// <summary>One pack the floor may draw: its weight there (reduced for a returning pack) and what it costs there.</summary>
	private readonly record struct Candidate(MonsterPack Pack, float Weight, float Cost, MonsterSpawnProfile[] SpawnProfiles = null);

	/// <summary>What <paramref name="pack"/> spends of a floor budget at <paramref name="depth"/>.</summary>
	public float Cost(MonsterPack pack, uint depth, ThreatProfile threat) => Cost(pack, depth, threat, new Loaded());

	private static float Cost(MonsterPack pack, uint depth, ThreatProfile threat, Loaded loaded) =>
		threat.PackCost(loaded.Definitions(pack).Select(definition => definition.ThreatLevel).ToArray(), depth);

	/// <summary>Standard fights the ordinary monsters of the floor at <paramref name="place"/> add up to.</summary>
	public static float FloorBudget(FloorPlace place, ThreatProfile threat) =>
		threat.FloorBudget(place.Depth, place.Realm.Encounters?.IsGatekeeperFloor(place) == true);

	/// <summary>
	/// Every floor of a realm with encounters has a plan, so its level runs the realm's encounter controller: the nest on
	/// its second floor and the gatekeeper on its last. Floors of realms without defer to the fallback.
	/// </summary>
	public override EncounterPlan PlanEncounters(FloorPlace place)
	{
		var realm = place?.Realm.Encounters;
		if (realm == null) return Fallback?.PlanEncounters(place);
		bool gatekeeper = realm.IsGatekeeperFloor(place);
		return new EncounterPlan(realm, place.Floor == RealmEncounterProfile.NestFloor ? realm.NestScene : null,
			gatekeeper ? realm.GatekeeperScene : null, gatekeeper ? realm.GatekeeperFit : null,
			gatekeeper ? $"depth:{place.Depth}:gatekeeper" : null);
	}

	/// <summary>Whether some pack is at home on <paramref name="place"/>, so the floor draws from the catalog rather than the fallback.</summary>
	public bool HasCastAt(FloorPlace place) => place != null && PacksAtHome(place).Any();

	/// <summary>One monster on its own (a summon): a random member of a pack drawn by weight, so no budget prices it.</summary>
	public override PackedScene CreateEnemy(FloorPlace place, RandomNumberGenerator rng)
	{
		if (!HasCastAt(place)) return Fallback?.CreateEnemy(place, rng);
		var loaded = new Loaded();
		var candidates = Candidates(place);
		Require(ValidatePacks(candidates.Select(candidate => candidate.Pack), loaded));
		// Every pack is affordable on an unlimited budget, so only the weights decide. A summon stands on the floor.
		var pack = Pick(candidates.Where(candidate => !LivesInWater(loaded.Definitions(candidate.Pack))).ToArray(), float.PositiveInfinity, rng).Pack;
		return pack == null ? null : loaded.Scene(pack.Members[rng.RandiRange(0, pack.Members.Length - 1)]);
	}

	/// <summary>
	/// Spend the floor's budget on packs. Before each weighted draw it drops the packs the floor can no longer afford,
	/// those that would take a member past its <see cref="MonsterDefinition.MaximumPerFloor"/>, so the cheapest monster
	/// cannot fill the end of every budget, water packs once the floor's pools are taken, and packs larger than the
	/// monster slots left under <see cref="ThreatProfile.MaximumMonsters"/>. Of the rest it draws among the packs whose
	/// monsters each cost at least <see cref="ThreatProfile.SlotShare"/> of the budget left per free slot, and only when
	/// none does among them all, so cheap monsters cannot take the slots the budget means for stronger ones.
	/// </summary>
	public override List<EncounterPack> CreatePacks(FloorPlace place, ThreatProfile threat, RandomNumberGenerator rng,
		int waterSites = 0, IReadOnlySet<WorldTag> landRoomTags = null)
	{
		if (!HasCastAt(place)) return Fallback?.CreatePacks(place, threat, rng, waterSites, landRoomTags) ?? [];
		var loaded = new Loaded();
		var candidates = ValidPool(place, threat, loaded, out var errors);
		Require(errors);
		for (int i = 0; i < candidates.Length; i++)
			candidates[i] = ApplySpawnProfiles(candidates[i], loaded.Definitions(candidates[i].Pack), landRoomTags);
		var spawned = new Dictionary<string, int>();
		var result = new List<EncounterPack>();
		float remaining = FloorBudget(place, threat);
		int monsters = 0;
		while (remaining > 0 && monsters < threat.MaximumMonsters)
		{
			int slots = threat.MaximumMonsters - monsters;
			var fitting = candidates.Where(candidate => candidate.Pack.Members.Length <= slots
				&& WithinLimits(loaded.Definitions(candidate.Pack), spawned)
				&& (waterSites > 0 || !LivesInWater(loaded.Definitions(candidate.Pack)))).ToArray();
			float perSlot = threat.SlotShare * remaining / slots;
			var drawn = Pick(fitting.Where(candidate => candidate.Cost >= perSlot * candidate.Pack.Members.Length).ToArray(), remaining, rng);
			if (drawn.Pack == null) drawn = Pick(fitting, remaining, rng);
			var pack = drawn.Pack;
			if (pack == null) break;
			var members = loaded.Definitions(pack);
			bool inWater = LivesInWater(members);
			result.Add(new EncounterPack(pack.Members.Select(loaded.Scene).ToArray(), inWater, drawn.SpawnProfiles));
			foreach (var definition in members) spawned[definition.Id] = spawned.GetValueOrDefault(definition.Id) + 1;
			if (inWater) waterSites--;
			monsters += pack.Members.Length;
			remaining -= drawn.Cost;
		}
		return result;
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

	private static bool AtHome(PlacementProfile placement, FloorPlace place, string key) =>
		placement.Admits(place, key) || (placement.InOwnRealm(place) && placement.AfterwardsAt(place, key) > 0);

	/// <summary>Each monster type scales its pack once. Only the strongest missing-habitat penalty applies.</summary>
	private static Candidate ApplySpawnProfiles(Candidate candidate, MonsterDefinition[] members, IReadOnlySet<WorldTag> landRoomTags)
	{
		if (LivesInWater(members)) return candidate with { SpawnProfiles = [] };
		var profiles = members.DistinctBy(member => member.Id).Select(member => member.SpawnProfile)
			.Where(profile => profile != null).ToArray();
		if (profiles.Length == 0) return candidate with { SpawnProfiles = profiles };

		double weight = candidate.Weight;
		float outside = 1;
		foreach (var profile in profiles)
		{
			weight *= profile.SpawnWeightMultiplier;
			if (landRoomTags != null && profile.PreferredRoomTags.Length > 0 && !profile.PreferredRoomTags.Any(landRoomTags.Contains))
				outside = Math.Min(outside, profile.OutsideHabitatWeight);
		}
		float adjustedWeight = (float)(weight * outside);
		if (!MonsterValidationContext.IsPositive(adjustedWeight))
			throw new InvalidOperationException($"{string.Join(", ", members.Select(member => member.Id))}: combined land pack weight must be positive and finite.");
		return candidate with { Weight = adjustedWeight, SpawnProfiles = profiles };
	}

	/// <summary>Whether a pack lives in water: its (only) member does.</summary>
	public static bool LivesInWater(IEnumerable<MonsterDefinition> members) => members.Any(definition => definition.Habitat == MonsterHabitat.Water);

	/// <summary>
	/// Whether a pack of <paramref name="members"/> keeps each within its per-floor limit on a floor that already holds
	/// <paramref name="spawned"/> (counts by monster ID).
	/// </summary>
	public static bool WithinLimits(IEnumerable<MonsterDefinition> members, IReadOnlyDictionary<string, int> spawned) =>
		members.GroupBy(definition => definition.Id).All(kind => kind.First().MaximumPerFloor == 0
			|| spawned.GetValueOrDefault(kind.Key) + kind.Count() <= kind.First().MaximumPerFloor);

	/// <summary>
	/// Check authoring before the first random draw; invalid pools do not silently lose encounters. The floor is priced
	/// with <paramref name="threat"/>, its level's profile. Floors without a pack at home have no pool to check.
	/// </summary>
	public string[] ValidatePool(FloorPlace place, ThreatProfile threat)
	{
		if (!HasCastAt(place)) return [];
		ValidPool(place, threat, new Loaded(), out var errors);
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
		for (int i = 0; i < candidates.Length; i++) candidates[i] = candidates[i] with { Cost = Cost(candidates[i].Pack, place.Depth, threat, loaded) };
		float budget = FloorBudget(place, threat);
		if (budget > 0 && !candidates.Any(candidate => candidate.Cost <= budget))
			errors.Add($"Depth {place.Depth} has no affordable eligible pack.");
		return candidates;
	}

	// Packs and monster scenes this catalog already validated, with the monster ID each scene claims. Authored packs do
	// not change while the game runs, so each validates once per loaded catalog, not on every floor. Definitions are read
	// per call, never kept: the catalog outlives floors, and holding them would keep every monster's definition alive.
	private readonly HashSet<MonsterPack> _validPacks = [];
	private readonly HashSet<string> _validScenes = [];
	private readonly Dictionary<string, string> _scenesById = [];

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
		foreach (string path in pack.Members.Distinct().Where(path => !_validScenes.Contains(path ?? "")))
		{
			if (string.IsNullOrWhiteSpace(path) || !ResourceLoader.Exists(path))
			{
				errors.Add($"Missing monster scene: {path}");
				continue;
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
		// Read definitions only once every member scene loads and validates.
		if (errors.Count > 0) return errors;
		var members = loaded.Definitions(pack);
		if (!WithinLimits(members, new Dictionary<string, int>()))
			errors.Add($"Monster pack {pack.Id}: holds more of a monster than its MaximumPerFloor, so the pack can never spawn.");
		if (members.Length > 1 && LivesInWater(members)) errors.Add($"Monster pack {pack.Id}: a water monster lurks alone; give it a pack of its own.");
		return errors;
	}

	private static void Require(IReadOnlyCollection<string> errors)
	{
		if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors));
	}

	/// <summary>
	/// Every pack that may spawn at <paramref name="place"/>, in catalog order: those at home there (in their window, or
	/// fading in their own realm) at their weight there, then those returning from shallower realms at their faded or
	/// afterwards share, scaled down together to at most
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
				else if (placement.AfterwardsAt(place, key) is > 0 and var weight) (placement.InOwnRealm(place) ? home : returning).Add((pack, weight));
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
	/// Member scenes and their definitions, loaded on first use within one call and shared after it, so a floor loads and
	/// reads each kind of monster once.
	/// </summary>
	private sealed class Loaded
	{
		private readonly Dictionary<string, PackedScene> _scenes = [];
		private readonly Dictionary<string, MonsterDefinition> _definitions = [];

		public PackedScene Scene(string path)
		{
			if (!_scenes.TryGetValue(path, out var scene))
				_scenes[path] = scene = ResourceLoader.Load<PackedScene>(path, cacheMode: ResourceLoader.CacheMode.Ignore)
					?? throw new InvalidOperationException($"Missing encounter scene: {path}");
			return scene;
		}

		public MonsterDefinition Definition(string path)
		{
			if (!_definitions.TryGetValue(path, out var definition)) _definitions[path] = definition = DefinitionOf(Scene(path));
			return definition;
		}

		public MonsterDefinition[] Definitions(MonsterPack pack) => pack.Members.Select(Definition).ToArray();
	}
}