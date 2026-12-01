using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Godot;

/// <summary>What a <see cref="WorldFinding"/> reports.</summary>
public enum WorldFindingKind
{
	/// <summary>A floor that cannot be built as authored: no plan, no rooms, no styles for a room's look, no packs.</summary>
	Gap,
	/// <summary>Authored content no floor can ever draw.</summary>
	Dead,
	/// <summary>Floors that still run on development stand-ins.</summary>
	Placeholder,
}

public readonly record struct WorldFinding(WorldFindingKind Kind, string Subject, string Message)
{
	public override string ToString() => $"{Kind}: {Subject}: {Message}";
}

/// <summary>
/// Sweeps the world as authored, without generating a floor: for every realm floor it works out which plans, rooms,
/// looks and motifs can occur, then reports floors that cannot be built (<see cref="WorldFindingKind.Gap"/>), content no
/// floor can draw (<see cref="WorldFindingKind.Dead"/>) and floors still on stand-ins. <see cref="Report"/> lays the same
/// survey out per realm floor. Plain C# over the authored resources, so tests and the map harness share it.
/// </summary>
public sealed class WorldAudit
{
	private readonly WorldAtlas _atlas;
	private readonly RoomPool _rooms;
	private readonly MobFactory _encounters;
	private readonly ThreatProfile _threat;
	private readonly LootPool[] _loot;
	private readonly RoomDefinition[] _catalog;
	/// <summary>Every look each definition is built in, with each motif a floor that draws it can carry (null: built at all).</summary>
	private readonly Dictionary<RoomDefinition, HashSet<(WorldTag Look, WorldTag Motif)>> _uses = [];
	private readonly Dictionary<Resource, RoomDefinition[]> _reachable = [];
	/// <summary>Placements some realm floor can admit; the rest are dead.</summary>
	private readonly HashSet<PlacementProfile> _possible = [];
	/// <summary>Every motif a floor whose realm uses each corridor factory can carry.</summary>
	private readonly Dictionary<DungeonTileFactory, HashSet<WorldTag>> _corridorMotifs = [];
	private readonly List<FloorSurvey> _floors = [];
	private readonly List<WorldFinding> _findings = [];

	private sealed record FloorSurvey(Realm Realm, int Floor, uint Depth, string[] Plans, WorldTag[] Motifs, string[] Corridors,
		string[] Rooms, string[] Headlines, string[] Packs);

	public IReadOnlyList<WorldFinding> Findings => _findings;
	public IEnumerable<WorldFinding> Gaps => _findings.Where(finding => finding.Kind == WorldFindingKind.Gap);

	/// <summary>
	/// The audit of the shipped content: every loot pool and every room type and group under their folders, besides the
	/// given world, room pool, encounters and threat profile.
	/// </summary>
	public static WorldAudit OfShippedContent(WorldAtlas atlas, RoomPool rooms, MobFactory encounters, ThreatProfile threat) =>
		new(atlas, rooms, encounters, threat, DebugCatalog.Resources<LootPool>("res://scenes/items/loot/pools").Select(entry => entry.Resource),
			[.. DebugCatalog.Resources<RoomType>("res://scenes/levels/rooms/room_types").Select(entry => (RoomDefinition)entry.Resource),
				.. DebugCatalog.Resources<RoomGroup>("res://scenes/levels/rooms/room_groups").Select(entry => entry.Resource)]);

	/// <param name="catalog">Every authored room type and group, so ones no floor draws show up.</param>
	public WorldAudit(WorldAtlas atlas, RoomPool rooms, MobFactory encounters, ThreatProfile threat, IEnumerable<LootPool> loot,
		IEnumerable<RoomDefinition> catalog)
	{
		_atlas = atlas;
		_rooms = rooms;
		_encounters = encounters;
		_threat = threat;
		_loot = loot.Where(pool => pool != null).ToArray();
		_catalog = catalog.Where(definition => definition != null).Distinct().ToArray();
		foreach (var realm in _atlas.Realms.Where(realm => realm != null))
			for (int floor = 1; floor <= realm.FloorCount; floor++) SurveyFloor(realm, floor);
		CheckStyles();
		CheckCorridors();
		CheckDeadRooms();
		CheckEncounters();
		CheckLoot();
	}

	/// <summary>The deepest depth the realms cover.</summary>
	private uint LastDepth => _atlas.Realms.LastOrDefault(realm => realm != null) is { } last ? _atlas.LastDepthOf(last) : 0;

	private void SurveyFloor(Realm realm, int floor)
	{
		uint depth = _atlas.DepthOf(realm, floor);
		string at = $"{realm.Id} floor {floor} (depth {depth})";
		var look = realm.Look;
		var motifs = MotifsAt(realm, floor);
		bool gatekeeper = _encounters?.PlanEncounters(_atlas.Place(depth, 1))?.GatekeeperId != null && realm.BossProfile != null;
		bool ordinary = !gatekeeper && !_atlas.ShopsAt(depth).Any();

		var plans = gatekeeper ? [realm.BossProfile]
			: realm.FloorPlans.Where(plan => plan?.Profile != null && plan.Spans(floor)).Select(plan => plan.Profile)
				.Concat(ordinary ? _atlas.UniqueFloorPlans.Where(plan => plan?.Profile != null && depth >= plan.FirstDepth && depth <= plan.LastDepth).Select(plan => plan.Profile) : [])
				.ToList();
		if (plans.Count == 0) Gap(at, "no floor plan is open");
		foreach (var plan in plans)
		foreach (var definition in Reachable(plan)) Use(definition, look, motifs);

		var placed = (_rooms?.Rooms ?? []).Where(room => room != null)
			.SelectMany(room => room.Placements.Where(placement => placement != null).Select(placement => (Room: room, Placement: placement)))
			.Where(candidate => Possible(candidate.Placement, realm, floor, motifs)).ToList();
		var rooms = new List<string>();
		var headlines = new List<string>();
		foreach (var (room, placement) in placed)
		{
			_possible.Add(placement);
			var needed = placement.Requires.Where(tag => tag.Kind == WorldTagKind.Motif).ToArray();
			Use(room, look, motifs);
			var notes = needed.Select(tag => tag.Id).Concat(placement.RunChance < 1 ? [$"{placement.RunChance:P0} of runs"] : []).ToArray();
			string name = notes.Length > 0 ? $"{Local(room.Id)} ({string.Join(", ", notes)})" : Local(room.Id);
			(placement.Headline ? headlines : rooms).Add(name);
		}
		if (placed.Count == 0 && _rooms != null)
		{
			// Nothing is placed here: the floor offers every room of its look.
			foreach (var definition in _rooms.ForLook(look).Rooms.Where(definition => definition != null))
			{
				Use(definition, look, motifs);
				rooms.Add(Local(definition.Id));
			}
		}
		else if (!placed.Any(candidate => !candidate.Placement.Headline && !candidate.Placement.Requires.Any(tag => tag.Kind == WorldTagKind.Motif)))
			Gap(at, "no ordinary room is placed here without a motif");

		if (_rooms != null)
		{
			var entrances = _rooms.Entrances.Where(definition => definition != null && definition.SupportsLook(look)).ToArray();
			if (entrances.Length == 0) Gap(at, $"no entrance room is built in the {look} look");
			foreach (var entrance in entrances) Use(entrance, look, motifs);
			// The descent room builds in the look of the realm below with that realm's first-floor motifs.
			var descent = _atlas.Place(depth, 1)?.DescentLook;
			var exits = _rooms.Exits.Where(definition => definition != null && definition.SupportsLook(descent ?? look)).ToArray();
			if (exits.Length == 0) Gap(at, $"no exit room is built in the {descent ?? look} look");
			foreach (var exit in exits) Use(exit, descent ?? look, descent == null ? motifs : MotifsAt(_atlas.RealmAt(depth + 1), 1));
			if (ordinary && _atlas.Gauntlets != null && realm.HoldsGauntletOn(floor))
			{
				foreach (var gauntlet in _rooms.Gauntlets.Where(definition => definition != null && definition.SupportsLook(look))) Use(gauntlet, look, motifs);
				if (_atlas.Gauntlets.Approach != null) Use(_atlas.Gauntlets.Approach, look, motifs);
			}
		}
		var corridors = new List<string>();
		if (realm.Corridors?.Walls == null || realm.Corridors.Floor == null) Gap(at, "its corridors have no wall style or floor material");
		else
		{
			if (!_corridorMotifs.TryGetValue(realm.Corridors, out var carried)) _corridorMotifs[realm.Corridors] = carried = [];
			carried.UnionWith(motifs);
			corridors.Add(realm.Corridors.Walls.Id);
			foreach (var style in realm.Corridors.MotifWalls.Where(style => style != null && style.Motifs.Any(motifs.Contains)))
				corridors.Add($"{style.Id} ({string.Join(", ", style.Motifs.Where(motifs.Contains).Select(motif => motif.Id))})");
		}

		_floors.Add(new FloorSurvey(realm, floor, depth, plans.Select(plan => FileName(plan.ResourcePath)).Distinct().ToArray(), motifs,
			[.. corridors], [.. rooms], [.. headlines], OwnPacks(realm, floor, motifs).Select(Describe).ToArray()));
	}

	/// <summary>The motifs floor <paramref name="floor"/> of <paramref name="realm"/> carries in some run.</summary>
	private static WorldTag[] MotifsAt(Realm realm, int floor) =>
		realm.Motifs.Where(motif => motif?.Tag != null && motif.Spans(floor)).Select(motif => motif.Tag).Distinct().ToArray();

	/// <summary>
	/// Whether <paramref name="placement"/> can admit floor <paramref name="floor"/> of <paramref name="realm"/> in some run:
	/// every tag it requires is the realm's, its look or a motif the floor may carry, the floor lies in its window, and
	/// its run chance is not zero.
	/// </summary>
	private static bool Possible(PlacementProfile placement, Realm realm, int floor, WorldTag[] motifs) =>
		placement.RunChance > 0 && floor >= placement.FirstFloor && floor <= (placement.LastFloor > 0 ? placement.LastFloor : realm.FloorCount)
		&& placement.Requires.All(tag => tag != null && (tag.Equals(realm.Tag) || tag.Equals(realm.Look) || motifs.Contains(tag)));

	/// <summary>Records that <paramref name="definition"/> (and, for a group, every room it can hold) is built in <paramref name="look"/> on a floor that may carry <paramref name="motifs"/>.</summary>
	private void Use(RoomDefinition definition, WorldTag look, IEnumerable<WorldTag> motifs)
	{
		var all = motifs.ToArray();
		foreach (var each in definition is RoomGroup ? Reachable(definition) : [definition])
		{
			if (!_uses.TryGetValue(each, out var uses)) _uses[each] = uses = [];
			uses.Add((look, null));
			foreach (var motif in all) uses.Add((look, motif));
		}
	}

	/// <summary>
	/// The room definitions <paramref name="root"/> can place, found through its stored properties: a plan's center and
	/// side rooms and goal, and every room a group can hold. The walk stops at room types and at engine resources, which
	/// hold no room definitions.
	/// </summary>
	private RoomDefinition[] Reachable(Resource root)
	{
		if (_reachable.TryGetValue(root, out var cached)) return cached;
		var found = new List<RoomDefinition>();
		var seen = new HashSet<Resource>();
		void Walk(Variant value)
		{
			if (value.VariantType == Variant.Type.Object && value.AsGodotObject() is Resource resource) Visit(resource);
			else if (value.VariantType == Variant.Type.Array)
				foreach (var item in value.AsGodotArray()) Walk(item);
		}
		void Visit(Resource resource)
		{
			if (!seen.Add(resource)) return;
			if (resource is RoomDefinition definition)
			{
				found.Add(definition);
				if (definition is RoomType) return;
			}
			if (resource.GetScript().VariantType == Variant.Type.Nil) return;
			foreach (var property in resource.GetPropertyList())
			{
				if (((PropertyUsageFlags)property["usage"].AsInt64() & PropertyUsageFlags.Storage) == 0) continue;
				string name = property["name"].AsString();
				if (name is "script" or "resource_path" or "resource_name") continue;
				Walk(resource.Get(name));
			}
		}
		Visit(root);
		return _reachable[root] = [.. found];
	}

	/// <summary>Every room type built in a look must have wall and floor styles for it; styles and steps no build can use are dead.</summary>
	private void CheckStyles()
	{
		var liveStyles = new HashSet<Resource>();
		var listed = new Dictionary<Resource, (string Id, List<string> Rooms)>();
		foreach (var (definition, uses) in _uses)
		{
			if (definition is not RoomType type) continue;
			var looks = uses.Select(use => use.Look).Distinct().ToArray();
			foreach (var look in looks)
			{
				if (!type.SupportsLook(look)) Gap(type.Id, $"is drawn in the {look} look, which it is not built in");
				else if (type.WallsIn(look).Length == 0 || type.FloorsIn(look).Length == 0) Gap(type.Id, $"has no wall or floor style for the {look} look");
			}
			foreach (var look in type.Looks.Where(look => look != null && !looks.Contains(look)))
				Dead(type.Id, $"is never built in the {look} look");
			foreach (var (style, tags, motifs, id) in type.Walls.Where(style => style != null).Select(style => ((Resource)style, style.Looks, style.Motifs, style.Id))
				.Concat(type.Floors.Where(style => style != null).Select(style => ((Resource)style, style.Looks, style.Motifs, style.Id))))
			{
				if (!listed.TryGetValue(style, out var entry)) listed[style] = entry = (id, []);
				entry.Rooms.Add(Local(type.Id));
				if (uses.Any(use => WorldTag.Allows(tags, use.Look) && (motifs.Length == 0 || (use.Motif != null && motifs.Contains(use.Motif)))))
					liveStyles.Add(style);
			}
			foreach (var step in type.Steps.Where(step => step != null))
			{
				var matching = uses.Where(use => WorldTag.Allows(step.Looks, use.Look)).ToArray();
				if (matching.Length == 0) Dead($"{type.Id} step {step.Id}", "runs in none of the looks the room is built in");
				else if (step.Motifs.Length > 0 && !matching.Any(use => use.Motif != null && step.Motifs.Contains(use.Motif)))
					Dead($"{type.Id} step {step.Id}", $"needs {string.Join(" or ", step.Motifs.Select(motif => motif?.Id))}, which no floor drawing the room carries");
			}
		}
		foreach (var (style, entry) in listed.Where(pair => !liveStyles.Contains(pair.Key)))
			Dead(entry.Id, $"never builds: none of the rooms that list it ({string.Join(", ", entry.Rooms.Distinct())}) is built in its looks"
				+ (Motifs(style).Length > 0 ? $" on a floor carrying {string.Join(" or ", Motifs(style).Select(motif => motif?.Id))}" : ""));

		static WorldTag[] Motifs(Resource style) => style switch { WallStyle wall => wall.Motifs, FloorStyle floor => floor.Motifs, _ => [] };
	}

	/// <summary>Corridor wall families and steps that need motifs no floor of the realms using their corridors carries are dead.</summary>
	private void CheckCorridors()
	{
		foreach (var (corridors, carried) in _corridorMotifs)
		{
			string name = FileName(corridors.ResourcePath);
			foreach (var style in corridors.MotifWalls.Where(style => style != null && !style.Motifs.Any(carried.Contains)))
				Dead($"{name} walls {style.Id}", $"needs {string.Join(" or ", style.Motifs.Select(motif => motif?.Id))}, which no floor with these corridors carries");
			foreach (var step in corridors.Steps.Where(step => step != null && !WorldTag.Suits(step.Motifs, carried)))
				Dead($"{name} step {step.Id}", $"needs {string.Join(" or ", step.Motifs.Select(motif => motif?.Id))}, which no floor with these corridors carries");
		}
	}

	private void CheckDeadRooms()
	{
		foreach (var definition in _catalog.Where(definition => !_uses.ContainsKey(definition)))
			Dead(definition.Id, "no floor draws it");
		foreach (var room in (_rooms?.Rooms ?? []).Where(room => room != null))
			for (int index = 0; index < room.Placements.Length; index++)
				if (room.Placements[index] is { } placement && !_possible.Contains(placement))
					Dead($"{room.Id} placement {index}", "admits no realm floor: its tags, window or run chance rule every floor out");
	}

	/// <summary>Every depth needs a valid pool of packs; pack placements no realm floor admits are dead.</summary>
	private void CheckEncounters()
	{
		if (_encounters == null) return;
		var catalog = _encounters as EncounterCatalog;
		var placeholders = new List<uint>();
		for (uint depth = 1; depth <= LastDepth; depth++)
		{
			var place = _atlas.Place(depth, 1);
			if (catalog?.HasCastAt(place) == true)
			{
				if (_threat != null)
					foreach (string error in catalog.ValidatePool(place, _threat)) Gap($"depth {depth}", error);
			}
			else placeholders.Add(depth);
		}
		if (placeholders.Count > 0)
			_findings.Add(new(WorldFindingKind.Placeholder, "encounters", $"depths {Ranges(placeholders)} have no pack of their own and use the development fallback"));
		foreach (var pack in catalog?.Packs.Where(pack => pack != null) ?? [])
			for (int index = 0; index < pack.Placements.Length; index++)
				if (pack.Placements[index] is { } placement && !RealmFloors().Any(at => Possible(placement, at.Realm, at.Floor, MotifsAt(at.Realm, at.Floor))))
					Dead($"pack {pack.Id} placement {index}", "admits no realm floor: its tags, window or run chance rule every floor out");
	}

	/// <summary>Every floor of every realm.</summary>
	private IEnumerable<(Realm Realm, int Floor)> RealmFloors() =>
		_atlas.Realms.Where(realm => realm != null).SelectMany(realm => Enumerable.Range(1, realm.FloorCount).Select(floor => (realm, floor)));

	/// <summary>Every loot pool should offer something at every depth; entries no depth can drop are dead.</summary>
	private void CheckLoot()
	{
		foreach (var pool in _loot)
		{
			string name = FileName(pool.ResourcePath);
			var empty = Enumerable.Range(1, (int)LastDepth).Select(depth => (uint)depth).Where(depth => !pool.Candidates(depth).Any()).ToList();
			if (empty.Count > 0) Gap($"loot pool {name}", $"offers nothing at depths {Ranges(empty)}");
			foreach (var entry in (pool.Items ?? []).Where(entry => entry?.Item != null))
				if (!Enumerable.Range(1, (int)LastDepth).Any(depth => pool.IsEligibleAt(entry, (uint)depth)))
					Dead($"loot pool {name}", $"{FileName(entry.Item.ResourcePath)} drops at no depth from 1 to {LastDepth}");
		}
	}

	/// <summary>The packs at home on floor <paramref name="floor"/> of <paramref name="realm"/> in some run, not counting returning ones.</summary>
	private IEnumerable<MonsterPack> OwnPacks(Realm realm, int floor, WorldTag[] motifs) =>
		(_encounters as EncounterCatalog)?.Packs.Where(pack => pack != null && pack.Placements.Any(placement => placement != null
			&& Possible(placement, realm, floor, motifs))) ?? [];

	/// <summary>
	/// The survey as a Markdown page: findings first, then per realm floor its plans, motifs, ordinary and headline rooms
	/// and the realm's own packs. Stable for the same content, so two reports diff cleanly.
	/// </summary>
	public string Report()
	{
		var text = new StringBuilder();
		text.AppendLine("# World report").AppendLine();
		text.AppendLine("Generated from the world atlas: what every realm floor can hold as authored, and what no floor can use.").AppendLine();
		foreach (var kind in new[] { WorldFindingKind.Gap, WorldFindingKind.Dead, WorldFindingKind.Placeholder })
		{
			var findings = _findings.Where(finding => finding.Kind == kind).ToList();
			text.AppendLine($"## {kind} ({findings.Count})").AppendLine();
			foreach (var finding in findings) text.AppendLine($"- **{finding.Subject}** {finding.Message}");
			if (findings.Count == 0) text.AppendLine("None.");
			text.AppendLine();
		}
		foreach (var realm in _atlas.Realms.Where(realm => realm != null))
		{
			text.AppendLine($"## {realm.Id.Capitalize()}: depths {_atlas.FirstDepthOf(realm)}–{_atlas.LastDepthOf(realm)}, tier {_atlas.TierOf(realm)}, {realm.Look} look").AppendLine();
			text.AppendLine("| Floor | Plans | Motifs | Corridor walls | Ordinary rooms | Headline candidates | Packs |").AppendLine("| --- | --- | --- | --- | --- | --- | --- |");
			foreach (var survey in _floors.Where(survey => survey.Realm == realm))
				text.AppendLine($"| {survey.Floor} ({survey.Depth}) | {List(survey.Plans)} | {List(survey.Motifs.Select(motif => motif.Id))} | {List(survey.Corridors)} | {List(survey.Rooms)} | {List(survey.Headlines)} | {List(survey.Packs, "; ")} |");
			text.AppendLine();
		}
		return text.ToString();
	}

	private void Gap(string subject, string message) => _findings.Add(new(WorldFindingKind.Gap, subject, message));
	private void Dead(string subject, string message) => _findings.Add(new(WorldFindingKind.Dead, subject, message));

	private static string List(IEnumerable<string> items, string separator = ", ") => items.Any() ? string.Join(separator, items) : "—";

	/// <summary>A pack by its members: "skeleton_warrior, skeleton_minion ×2".</summary>
	private static string Describe(MonsterPack pack) => string.Join(", ", pack.Members.GroupBy(FileName)
		.Select(group => group.Count() > 1 ? $"{group.Key} ×{group.Count()}" : group.Key));

	/// <summary>An ID without its realm prefix (garrison.hall → hall).</summary>
	private static string Local(string id) => (id ?? "").Split('.').Last();

	/// <summary>A resource path's file name without folders or extension.</summary>
	private static string FileName(string path) => Path.GetFileNameWithoutExtension(path ?? "");

	/// <summary>Depths as runs: "1–5, 21–25".</summary>
	private static string Ranges(IReadOnlyList<uint> depths)
	{
		var runs = new List<string>();
		for (int start = 0, end; start < depths.Count; start = end + 1)
		{
			for (end = start; end + 1 < depths.Count && depths[end + 1] == depths[end] + 1; end++) { }
			runs.Add(start == end ? $"{depths[start]}" : $"{depths[start]}–{depths[end]}");
		}
		return string.Join(", ", runs);
	}
}