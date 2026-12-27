using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Headless probe for encounter pacing: generates seeded floors for each depth, re-draws each floor's packs from the
/// encounter catalog with the sites the floor offered (its lairs and pools included), and prints the share of floors
/// each pack appears on, residents marked, with the monsters and experience its packs average. A family's formations should arrive in their intended order: strays first,
/// then groups, residents only where their lairs are built.
/// <code>godot --headless --path . res://scenes/debug/balance/encounter_pacing_probe.tscn -- [--pacing-depths=1-5] [--pacing-seeds=50]</code>
/// </summary>
public partial class EncounterPacingProbe : Node
{
	[Export] public PackedScene LevelScene { get; set; }

	public override async void _Ready()
	{
		var args = OS.GetCmdlineUserArgs().Select(arg => arg.Split('=', 2)).Where(pair => pair.Length == 2)
			.ToDictionary(pair => pair[0].TrimStart('-'), pair => pair[1]);
		string[] range = args.GetValueOrDefault("pacing-depths", "1-5").Split('-');
		uint firstDepth = uint.Parse(range[0]), lastDepth = uint.Parse(range[^1]);
		int seeds = int.Parse(args.GetValueOrDefault("pacing-seeds", "50"));

		var level = LevelScene.Instantiate<Level>();
		AddChild(level);
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		if (level.MapGenerator.MobFactory is not EncounterCatalog catalog)
		{
			GD.PushError("EncounterPacingProbe: the level's mob factory is not an encounter catalog.");
			GetTree().Quit(1);
			return;
		}
		var byParty = PacksByParty(catalog);

		for (uint depth = firstDepth; depth <= lastDepth; depth++)
		{
			var floors = new Dictionary<string, int>();
			var resident = new HashSet<string>();
			int monsters = 0, experience = 0;
			for (int seed = 1; seed <= seeds; seed++)
			{
				level.ConfigureGeneration(new RunState((ulong)seed), depth, null, null);
				level.Generate();
				// Let the floor's spawned monsters enter and the last floor's nodes free, as between floors in play.
				await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
				var generator = level.MapGenerator;
				using var rng = GenerationRandom.Create(generator.Seed, GenerationRandom.Monsters);
				// The re-draw loads the packs' scenes again, a load boundary like the floor's own (godotengine/godot#83762).
				var packs = ResourceCacheGuard.LoadProtected(() => catalog.CreatePacks(generator.CurrentPlace, level.ThreatProfile, rng, generator.Floor.Sites));
				var members = packs.SelectMany(pack => pack.Members).Select(EncounterCatalog.DefinitionOf).ToArray();
				monsters += members.Length;
				experience += members.Sum(level.ThreatProfile.Xp);
				var seen = new HashSet<string>();
				foreach (var pack in packs)
				{
					string id = byParty.GetValueOrDefault(PartyKey(pack.Members.Select(scene => scene.ResourcePath)), "?");
					if (pack.LairRoomId >= 0) resident.Add(id);
					seen.Add(id);
				}
				foreach (var id in seen) floors[id] = floors.GetValueOrDefault(id) + 1;
			}
			GD.Print($"depth {depth} ({level.Place.Realm.Id} {level.Place.Floor}), {seeds} floors, {(float)monsters / seeds:F1} monsters and {(float)experience / seeds:F0} XP each:");
			foreach (var (id, count) in floors.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key))
				GD.Print($"  {(float)count / seeds,5:P0}  {id}{(resident.Contains(id) ? "  (resides)" : "")}");
		}
		GetTree().Quit();
	}

	/// <summary>Each pack's id by its party (members and their escorts); packs sharing a party are listed together.</summary>
	private static Dictionary<string, string> PacksByParty(EncounterCatalog catalog)
	{
		var byParty = new Dictionary<string, string>();
		foreach (var pack in catalog.Packs)
		{
			var party = pack.Members.SelectMany(path => EncounterCatalog.EscortOf(ResourceCacheGuard.LoadProtected(() => ResourceLoader.Load<PackedScene>(path)))
				.Select(escort => escort.ResourcePath).Prepend(path));
			string key = PartyKey(party);
			byParty[key] = byParty.TryGetValue(key, out var other) ? $"{other}|{pack.Id}" : pack.Id;
		}
		return byParty;
	}

	private static string PartyKey(IEnumerable<string> paths) => string.Join(",", paths.Order());
}
