using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Depth-scoped encounter definitions; runtime budget state stays local to each call. Each floor spends the budget its
/// level's <see cref="ThreatProfile"/> gives its depth on packs, and each pack costs what its members' threat levels are
/// worth there as a group. The level owns the profile and passes it in, so realms never repeat it.
/// <para>
/// Realms chain through <see cref="Fallback"/>, from the level's first realm down. A pack whose depth window reaches past
/// its realm (no <see cref="MobSpawnEntry.MaximumDepth"/>, or one beyond the realm) returns on the later realms' floors:
/// introduced on one floor, it stays available on every floor after it, drawn there at the later realm's
/// <see cref="ReturningWeight"/>. Gatekeepers are not packs, so they never return.
/// </para>
/// </summary>
[Tool, GlobalClass]
public partial class RealmEncounterFactory : MobFactory
{
	[Export] public string RealmName { get; set; } = "";
	[Export] public uint FirstDepth { get; set; } = 1;
	/// <summary>Floors in the realm, from <see cref="FirstDepth"/>; the last is the gatekeeper's.</summary>
	[Export(PropertyHint.Range, "1,10")] public uint FloorCount { get; set; } = 3;
	[Export] public MobSpawnEntry[] Entries { get; set; } = [];
	[Export] public MobFactory Fallback { get; set; }
	/// <summary>
	/// Share of its own weight a pack returning from an earlier realm is drawn with here, so the realm's own packs keep
	/// the upper hand. Zero keeps returning packs out of this realm.
	/// </summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float ReturningWeight { get; set; } = 0.33f;
	[Export] public PackedScene NestScene { get; set; }
	/// <summary>
	/// Whether the realm ends on a gatekeeper. A realm without one builds its last floor like any other; one with a
	/// gatekeeper whose scene is missing keeps that floor's descent sealed instead of opening it.
	/// </summary>
	[Export] public bool HasGatekeeper { get; set; } = true;
	[Export] public PackedScene GatekeeperScene { get; set; }
	[Export] public LargeActorFitProfile GatekeeperFit { get; set; }
	[Export] public string GatekeeperName { get; set; } = "Gatekeeper";
	/// <summary>The monster a placed chest may turn out to be; without one every chest is a chest.</summary>
	[Export] public PackedScene MimicScene { get; set; }
	/// <summary>Chance that each chest placed on the realm's floors is a mimic, rolled per chest on its own seeded stream.</summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float MimicChance { get; set; }

	public bool ContainsDepth(uint depth) => depth >= FirstDepth && depth - FirstDepth < FloorCount;
	public int FloorIndex(uint depth) => ContainsDepth(depth) ? (int)(depth - FirstDepth) : -1;
	/// <summary>Realm floor index whose first two encounter slots become destructible nests.</summary>
	public const int NestFloorIndex = 1;
	/// <summary>Realm floor index whose descent is sealed by the gatekeeper encounter: the realm's last.</summary>
	public int GatekeeperFloorIndex => (int)FloorCount - 1;

	/// <summary>Standard fights the ordinary monsters of the floor at <paramref name="depth"/> add up to.</summary>
	public float FloorBudget(uint depth, ThreatProfile threat) => threat.FloorBudget(depth, IsGatekeeperFloor(depth));

	/// <summary>Whether the floor at <paramref name="depth"/> holds the realm's gatekeeper: its last, when it has one.</summary>
	public bool IsGatekeeperFloor(uint depth) => HasGatekeeper && FloorIndex(depth) == GatekeeperFloorIndex;

	/// <summary>One pack the floor may draw: its weight there (reduced for a returning pack) and what it costs there.</summary>
	private readonly record struct Candidate(MobSpawnEntry Entry, float Weight, float Cost, MonsterSpawnProfile[] SpawnProfiles = null);

	/// <summary>What <paramref name="entry"/>'s pack spends of a floor budget at <paramref name="depth"/>.</summary>
	public static float Cost(MobSpawnEntry entry, uint depth, ThreatProfile threat) => Cost(entry, depth, threat, new Loaded());

	private static float Cost(MobSpawnEntry entry, uint depth, ThreatProfile threat, Loaded loaded) =>
		threat.PackCost(loaded.Definitions(entry).Select(definition => definition.ThreatLevel).ToArray(), depth);

	/// <summary>Every realm floor has a plan, so its level runs the realm's encounter controller; floors outside defer to the fallback.</summary>
	public override EncounterPlan PlanEncounters(uint depth)
	{
		int floor = FloorIndex(depth);
		if (floor < 0) return Fallback?.PlanEncounters(depth);
		bool gatekeeper = IsGatekeeperFloor(depth);
		return new EncounterPlan(this, floor == NestFloorIndex ? NestScene : null, gatekeeper ? GatekeeperScene : null,
			gatekeeper ? GatekeeperFit : null, gatekeeper ? $"depth:{depth}:gatekeeper" : null);
	}

	/// <summary>
	/// The realm down the <see cref="Fallback"/> chain whose floors hold <paramref name="depth"/>, with the packs the realms
	/// before it pass down to it (those whose depth windows still reach it); or, past every realm, the factory the chain
	/// ends on.
	/// </summary>
	private (RealmEncounterFactory Realm, MobSpawnEntry[] Returning, MobFactory Beyond) Resolve(uint depth)
	{
		var returning = new List<MobSpawnEntry>();
		MobFactory link = this;
		while (link is RealmEncounterFactory realm)
		{
			if (realm.ContainsDepth(depth)) return (realm, returning.ToArray(), null);
			returning.AddRange(realm.Entries.Where(entry => entry != null && entry.EligibleAt(depth)));
			link = realm.Fallback;
		}
		return (null, [], link);
	}

	/// <summary>One monster on its own (a summon): a random member of a pack drawn by weight, so no budget prices it.</summary>
	public override PackedScene CreateEnemy(uint depth, RandomNumberGenerator rng)
	{
		var (realm, returning, beyond) = Resolve(depth);
		if (realm == null) return beyond?.CreateEnemy(depth, rng);
		var loaded = new Loaded();
		Require(realm.ValidateEntries(realm.Entries.Concat(returning), loaded));
		// Every pack is affordable on an unlimited budget, so only the weights decide. A summon stands on the floor.
		var entry = Pick(realm.Candidates(depth, returning, loaded, priced: null).Where(candidate => !LivesInWater(loaded.Definitions(candidate.Entry))).ToArray(),
			float.PositiveInfinity, rng).Entry;
		return entry == null ? null : loaded.Scene(entry.Members[rng.RandiRange(0, entry.Members.Length - 1)]);
	}

	/// <summary>
	/// Spend the floor's budget on packs. Before each weighted draw it drops the entries the floor can no longer afford,
	/// those that would take a member past its <see cref="MonsterDefinition.MaximumPerFloor"/>, so the cheapest monster
	/// cannot fill the end of every budget, and water packs once the floor's pools are taken.
	/// </summary>
	public override List<EncounterPack> CreatePacks(uint depth, ThreatProfile threat, RandomNumberGenerator rng,
		int waterSites = 0, IReadOnlySet<string> landRoomTypes = null)
	{
		var (realm, returning, beyond) = Resolve(depth);
		if (realm == null) return beyond?.CreatePacks(depth, threat, rng, waterSites, landRoomTypes) ?? [];
		var loaded = new Loaded();
		var candidates = realm.ValidPool(depth, threat, returning, loaded, out var errors);
		Require(errors);
		for (int i = 0; i < candidates.Length; i++)
			candidates[i] = ApplySpawnProfiles(candidates[i], loaded.Definitions(candidates[i].Entry), landRoomTypes);
		var spawned = new Dictionary<string, int>();
		var result = new List<EncounterPack>();
		float remaining = realm.FloorBudget(depth, threat);
		int monsters = 0;
		while (remaining > 0 && monsters < MaximumMonsters)
		{
			var drawn = Pick(candidates.Where(candidate => WithinLimits(loaded.Definitions(candidate.Entry), spawned)
				&& (waterSites > 0 || !LivesInWater(loaded.Definitions(candidate.Entry)))).ToArray(), remaining, rng);
			var entry = drawn.Entry;
			if (entry == null) break;
			var members = loaded.Definitions(entry);
			bool inWater = LivesInWater(members);
			result.Add(new EncounterPack(entry.Members.Select(loaded.Scene).ToArray(), inWater, drawn.SpawnProfiles));
			foreach (var definition in members) spawned[definition.Id] = spawned.GetValueOrDefault(definition.Id) + 1;
			if (inWater) waterSites--;
			monsters += entry.Members.Length;
			remaining -= drawn.Cost;
		}
		return result;
	}

	/// <summary>Each monster type scales its pack once. Only the strongest missing-habitat penalty applies.</summary>
	private static Candidate ApplySpawnProfiles(Candidate candidate, MonsterDefinition[] members, IReadOnlySet<string> landRoomTypes)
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
			if (landRoomTypes != null && profile.PreferredRooms.Length > 0
				&& !profile.PreferredRooms.Any(room => landRoomTypes.Contains(room.Id)))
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

	/// <summary>A floor never spawns more ordinary monsters than this, however cheap they are.</summary>
	public const int MaximumMonsters = 32;

	/// <summary>
	/// Check authoring before the first random draw; invalid pools do not silently lose encounters. The floor is priced
	/// with <paramref name="threat"/>, its level's profile. Only this realm's own packs: those returning from earlier
	/// realms are checked when the chain passes them down.
	/// </summary>
	public string[] ValidatePool(uint depth, ThreatProfile threat)
	{
		ValidPool(depth, threat, [], new Loaded(), out var errors);
		return errors.ToArray();
	}

	/// <summary>
	/// The floor's priced candidates, after checking its pool: its entries and member scenes, and that some pack fits the
	/// budget. <paramref name="errors"/> lists what is wrong; the candidates are only meaningful without errors.
	/// </summary>
	private Candidate[] ValidPool(uint depth, ThreatProfile threat, MobSpawnEntry[] returning, Loaded loaded, out List<string> errors)
	{
		errors = [];
		if (!ContainsDepth(depth)) return [];
		if (threat == null)
		{
			errors.Add("ThreatProfile: assign the level the profile that sets floor budgets and monster costs.");
			return [];
		}
		errors.AddRange(ValidateEntries(Entries.Concat(returning), loaded));
		if (errors.Count > 0) return [];
		var candidates = Candidates(depth, returning, loaded, threat);
		float budget = FloorBudget(depth, threat);
		if (budget > 0 && !candidates.Any(candidate => candidate.Cost <= budget))
			errors.Add($"Depth {depth} has no affordable eligible pack.");
		return candidates;
	}

	// Entries and monster scenes this factory already validated, with the monster ID each scene claims. Authored entries
	// do not change while the game runs, so each validates once per loaded factory, not on every floor.
	private readonly HashSet<MobSpawnEntry> _validEntries = [];
	private readonly HashSet<string> _validScenes = [];
	private readonly Dictionary<string, string> _scenesById = [];

	/// <summary>Checks every entry not yet validated and its member scenes.</summary>
	private List<string> ValidateEntries(IEnumerable<MobSpawnEntry> entries, Loaded loaded)
	{
		var errors = new List<string>();
		foreach (var entry in entries.Where(entry => entry == null || !_validEntries.Contains(entry)).Distinct())
		{
			if (entry == null)
			{
				errors.Add("Encounter entry cannot be empty.");
				continue;
			}
			var problems = ValidateEntry(entry, loaded);
			if (problems.Count == 0) _validEntries.Add(entry);
			errors.AddRange(problems);
		}
		return errors;
	}

	private List<string> ValidateEntry(MobSpawnEntry entry, Loaded loaded)
	{
		var errors = new List<string>();
		string name = string.Join(", ", entry.Members ?? []);
		if (entry.Weight <= 0 || entry.MinimumDepth < 1 || (entry.MaximumDepth != 0 && entry.MaximumDepth < entry.MinimumDepth))
			errors.Add($"{name}: invalid weight or depth bounds.");
		if (entry.Members is not { Length: > 0 })
		{
			errors.Add("Encounter entry: list its pack's members.");
			return errors;
		}
		foreach (string path in entry.Members.Distinct().Where(path => !_validScenes.Contains(path ?? "")))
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
		var members = loaded.Definitions(entry);
		if (!WithinLimits(members, new Dictionary<string, int>()))
			errors.Add($"{name}: holds more of a monster than its MaximumPerFloor, so the pack can never spawn.");
		if (members.Length > 1 && LivesInWater(members)) errors.Add($"{name}: a water monster lurks alone; give it a pack of its own.");
		return errors;
	}

	private static void Require(IReadOnlyCollection<string> errors)
	{
		if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors));
	}

	/// <summary>
	/// Every pack that may spawn at <paramref name="depth"/>, in authored order: the realm's own at their weight, then
	/// those returning from earlier realms at <see cref="ReturningWeight"/> of theirs. Priced with
	/// <paramref name="priced"/>; without a profile every pack is free.
	/// </summary>
	private Candidate[] Candidates(uint depth, MobSpawnEntry[] returning, Loaded loaded, ThreatProfile priced) =>
		Entries.Select(entry => (Entry: entry, Share: 1f)).Concat(returning.Select(entry => (Entry: entry, Share: ReturningWeight)))
			.Where(pair => pair.Entry != null && pair.Entry.EligibleAt(depth) && pair.Entry.Weight > 0 && pair.Share > 0 && pair.Entry.Members is { Length: > 0 })
			.Select(pair => new Candidate(pair.Entry, pair.Entry.Weight * pair.Share, priced == null ? 0 : Cost(pair.Entry, depth, priced, loaded)))
			.ToArray();

	private static Candidate Pick(Candidate[] candidates, float budget, RandomNumberGenerator rng)
	{
		var affordable = candidates.Where(candidate => candidate.Cost <= budget).ToArray();
		int index = Weighted.PickIndex(affordable.Select(candidate => candidate.Weight).ToArray(), rng);
		return index < 0 ? default : affordable[index];
	}

	/// <summary>The definition a monster scene's root is saved with, read without instantiating the scene.</summary>
	internal static MonsterDefinition DefinitionOf(PackedScene scene)
	{
		var state = scene.GetState();
		for (int i = 0; i < state.GetNodePropertyCount(0); i++)
			if (state.GetNodePropertyName(0, i) == EnemyBase.PropertyName.Definition)
				return state.GetNodePropertyValue(0, i).As<MonsterDefinition>();
		throw new InvalidOperationException($"{scene.ResourcePath}: the root saves no MonsterDefinition.");
	}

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

		public MonsterDefinition[] Definitions(MobSpawnEntry entry) => entry.Members.Select(Definition).ToArray();
	}
}
