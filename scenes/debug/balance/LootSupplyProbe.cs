using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Headless probe behind the balance model's supply check (<c>simulate.py supply</c>). It generates seeded floors for each
/// depth, finds every loot source on them (loose pickups, chests, monsters, the gatekeeper) and samples each source's
/// loot many times through the game's own <see cref="LootTableComponent.GenerateOutcome(LootDropProfile, FloorPlace, RandomNumberGenerator, string, int)"/>,
/// then writes the average items per floor as JSON and quits. A small nest counts as the brood inside it; what a den breeds
/// drops nothing, and its hoard is an extra for the brave, so neither counts. Each weapon also counts under
/// its definition and the mean damage it deals as rolled (quality, affixes and curse included), which the model's
/// expected weapon draws from.
/// <code>godot --headless --path . res://scenes/debug/balance/loot_supply_probe.tscn -- --supply-out=FILE [--supply-depths=1-3] [--supply-seeds=12] [--supply-samples=40] [--supply-class=barbarian]</code>
/// </summary>
public partial class LootSupplyProbe : Node
{
	[Export] public PackedScene LevelScene { get; set; }

	public override async void _Ready()
	{
		var args = OS.GetCmdlineUserArgs().Select(arg => arg.Split('=', 2)).Where(pair => pair.Length == 2)
			.ToDictionary(pair => pair[0].TrimStart('-'), pair => pair[1]);
		string output = args.GetValueOrDefault("supply-out", "user://loot_supply.json");
		string[] range = args.GetValueOrDefault("supply-depths", "1-3").Split('-');
		uint firstDepth = uint.Parse(range[0]), lastDepth = uint.Parse(range[^1]);
		int seeds = int.Parse(args.GetValueOrDefault("supply-seeds", "12"));
		int samples = int.Parse(args.GetValueOrDefault("supply-samples", "40"));

		var hero = args.GetValueOrDefault("supply-class") is { } id
			? GD.Load<CharacterClass>($"res://scenes/player/classes/class_{id}.tres").Kit : null;

		var level = LevelScene.Instantiate<Level>();
		AddChild(level);
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

		var report = new Godot.Collections.Dictionary();
		for (uint depth = firstDepth; depth <= lastDepth; depth++)
		{
			var perFloor = new Dictionary<string, double>();
			for (int seed = 1; seed <= seeds; seed++)
			{
				level.ConfigureGeneration(new RunState((ulong)seed, hero: hero), depth, null, null);
				level.Generate();
				Count(level, samples, perFloor);
			}
			var row = new Godot.Collections.Dictionary();
			foreach (var (key, total) in perFloor.OrderBy(pair => pair.Key)) row[key] = total / seeds;
			report[depth.ToString()] = row;
		}

		using var file = FileAccess.Open(output, FileAccess.ModeFlags.Write);
		file.StoreString(Json.Stringify(report, "\t"));
		GD.Print($"Loot supply written to {output}");
		GetTree().Quit();
	}

	/// <summary>Adds one generated floor's expected items to <paramref name="totals"/>.</summary>
	private static void Count(Level level, int samples, Dictionary<string, double> totals)
	{
		foreach (var pickup in level.FindChildren("*", "", true, false).OfType<LootableItem>())
			Add(totals, pickup.Item, pickup.Quantity);
		foreach (var chest in level.FindChildren("*", "", true, false).OfType<Chest>())
			Sample(totals, chest.LootTable?.Profile, level.Place, samples, chest.GetPath());
		foreach (var spawn in level.MapGenerator.EnemySpawnPoints)
		{
			if (spawn.Scenes.Count == 0 || spawn.IsNest) continue;
			AddMonster(spawn.Scenes[0], spawn.PersistentId);
		}
		foreach (var nest in level.FindChildren("*", "", true, false).OfType<HatchingNest>())
		{
			if (nest.MinionScene == null) continue;
			int brood = nest.BroodSize();
			for (int i = 0; i < brood; i++) AddMonster(nest.MinionScene, $"{nest.SourceId}:{i}");
		}

		void AddMonster(PackedScene scene, string id)
		{
			Sample(totals, EncounterCatalog.DefinitionOf(scene)?.Loot, level.Place, samples, id);
			totals["monsters"] = totals.GetValueOrDefault("monsters") + 1;
		}
	}

	private static void Sample(Dictionary<string, double> totals, LootDropProfile profile, FloorPlace place, int samples, string sourceId)
	{
		if (profile == null) return;
		for (int i = 0; i < samples; i++)
		{
			using var rng = GenerationRandom.Create((ulong)i, GenerationRandom.Loot, sourceId);
			foreach (var record in LootTableComponent.GenerateOutcome(profile, place, rng, $"{sourceId}:{i}"))
				Add(totals, record.Item, record.Quantity / (double)samples);
		}
	}

	private static void Add(Dictionary<string, double> totals, Item item, double quantity)
	{
		if (item == null) return;
		// A run holds one Unique set, so its pieces are no part of what a depth ordinarily supplies.
		if (item is EquipableItem { Quality: ItemQuality.Unique }) return;
		string family = $"family:{GearFamilies.Of(item)}";
		totals[family] = totals.GetValueOrDefault(family) + (item is CrossbowBolt ? 0 : quantity);
		if (item is Weapon weapon)
		{
			var bonus = weapon.ElementalDamage;
			string rolled = System.FormattableString.Invariant($"weapon|{weapon.DefinitionPath}|{MeanDamage(weapon):0.##}|{bonus.Element}|{bonus.Fraction:0.##}");
			totals[rolled] = totals.GetValueOrDefault(rolled) + quantity;
		}
		if (item is SpellCrystal crystal)
		{
			string rolled = System.FormattableString.Invariant($"crystal|{crystal.Spell?.Element ?? DamageElement.None}|{crystal.Quality}");
			totals[rolled] = totals.GetValueOrDefault(rolled) + quantity;
		}
		string key = item switch
		{
			Gold => "gold",
			Weapon or Armor when item is EquipableItem equipment => $"gear:T{equipment.Tier}",
			EquipableItem => "jewelry",
			FoodItem => "food",
			IdentifiableItem identifiable when !string.IsNullOrEmpty(identifiable.TypeId) =>
				string.IsNullOrEmpty(identifiable.AppearanceForm) ? identifiable.TypeId : $"{identifiable.TypeId}:{identifiable.AppearanceForm}",
			_ => item.GetType().Name,
		};
		totals[key] = totals.GetValueOrDefault(key) + quantity;
	}

	/// <summary>The mean of a weapon's own damage range, folded by the same ledger the wielder's attack uses.</summary>
	private static float MeanDamage(Weapon weapon)
	{
		var ledger = new StatModifierLedger();
		ledger.Register(weapon, weapon.StatModifiers, handLocal: true);
		return (ledger.Resolve(StatType.MinDamage, 0, weapon) + ledger.Resolve(StatType.MaxDamage, 0, weapon)) / 2;
	}
}