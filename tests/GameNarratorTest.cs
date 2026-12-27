namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

[TestSuite]
[RequireGodotRuntime]
public partial class GameNarratorTest
{
	private class NarratorTestSink : ILogSink
	{
		public readonly List<LogEntry> Entries = new();

		public void Log(in LogEntry entry)
		{
			Entries.Add(entry);
		}
	}

	[TestCase]
	public void ItemConsumedWithPriorRevealEmitsDisguisedActionAndReveal()
	{
		GameLog.ResetToDefaults();
		GameLog.IsConsoleSinkEnabled = false;
		var sink = new NarratorTestSink();
		GameLog.AddSink(sink);

		var narrator = TestFactories.AddToSceneTree(new GameNarrator());
		var potion = new TestFactories.TestConsumableItem("potion.healing", "Small Potion of Healing", "drink_potion");

		// Simulate reveal then consumption
		SignalBus.EmitItemIdentityRevealed("potion.healing", "Small Murky Potion", "Small Potion of Healing", nameof(IdentificationSource.Use));
		SignalBus.EmitItemConsumed(null, potion);

		AssertInt(sink.Entries.Count).IsEqual(2);
		AssertString(sink.Entries[0].Message).IsEqual("Drank [b]Small Murky Potion[/b]");
		AssertInt((int)sink.Entries[0].Severity).IsEqual((int)LogSeverity.Info);
		AssertString(sink.Entries[1].Message).IsEqual("[b]Small Murky Potion[/b] is [b]Small Potion of Healing[/b]");
		AssertInt((int)sink.Entries[1].Severity).IsEqual((int)LogSeverity.Discovery);

		narrator.QueueFree();
		GameLog.ResetToDefaults();
	}

	[TestCase]
	public void ItemConsumedWithoutRevealUsesResolvedName()
	{
		GameLog.ResetToDefaults();
		GameLog.IsConsoleSinkEnabled = false;
		var sink = new NarratorTestSink();
		GameLog.AddSink(sink);

		var narrator = TestFactories.AddToSceneTree(new GameNarrator());
		var scroll = new TestFactories.TestScroll("Scroll of Teleportation");

		SignalBus.EmitItemConsumed(null, scroll);

		AssertInt(sink.Entries.Count).IsEqual(1);
		AssertString(sink.Entries[0].Message).IsEqual("Read [b]Scroll of Teleportation[/b]");

		narrator.QueueFree();
		GameLog.ResetToDefaults();
	}

	[TestCase]
	public void StandaloneRevealFlushesOnProcess()
	{
		GameLog.ResetToDefaults();
		GameLog.IsConsoleSinkEnabled = false;
		var sink = new NarratorTestSink();
		GameLog.AddSink(sink);

		var narrator = TestFactories.AddToSceneTree(new GameNarrator());

		SignalBus.EmitItemIdentityRevealed("scroll.identify", "Scroll labeled ZELGO MER", "Scroll of Identify", nameof(IdentificationSource.Use));
		narrator.FlushPendingReveals();

		AssertInt(sink.Entries.Count).IsEqual(1);
		AssertString(sink.Entries[0].Message).IsEqual("[b]Scroll labeled ZELGO MER[/b] is [b]Scroll of Identify[/b]");
		AssertInt((int)sink.Entries[0].Severity).IsEqual((int)LogSeverity.Discovery);

		narrator.QueueFree();
		GameLog.ResetToDefaults();
	}

	[TestCase]
	public void EquipmentActionsUseFittingVerbs()
	{
		GameLog.ResetToDefaults();
		GameLog.IsConsoleSinkEnabled = false;
		var sink = new NarratorTestSink();
		GameLog.AddSink(sink);

		var narrator = TestFactories.AddToSceneTree(new GameNarrator());
		var sword = new TestFactories.TestEquipableItem("Iron Broadsword", ValidSlots.WeaponHand);
		var ring = new TestFactories.TestEquipableItem("Gold Ring", ValidSlots.LeftRing);
		var armor = new TestFactories.TestEquipableItem("Plate Armor", ValidSlots.Chest);

		SignalBus.EmitItemEquipped(null, sword, ItemIdentity.ResolveDisplayName(sword));
		SignalBus.EmitItemEquipped(null, ring, ItemIdentity.ResolveDisplayName(ring));
		SignalBus.EmitItemEquipped(null, armor, ItemIdentity.ResolveDisplayName(armor));
		SignalBus.EmitItemUnequipped(null, sword);

		AssertInt(sink.Entries.Count).IsEqual(4);
		AssertString(sink.Entries[0].Message).IsEqual("Wielded [b]Iron Broadsword[/b]");
		AssertInt((int)sink.Entries[0].Severity).IsEqual((int)LogSeverity.Equipment);
		AssertString(sink.Entries[1].Message).IsEqual("Put on [b]Gold Ring[/b]");
		AssertInt((int)sink.Entries[1].Severity).IsEqual((int)LogSeverity.Equipment);
		AssertString(sink.Entries[2].Message).IsEqual("Equipped [b]Plate Armor[/b]");
		AssertInt((int)sink.Entries[2].Severity).IsEqual((int)LogSeverity.Equipment);
		AssertString(sink.Entries[3].Message).IsEqual("Unequipped [b]Iron Broadsword[/b]");
		AssertInt((int)sink.Entries[3].Severity).IsEqual((int)LogSeverity.Equipment);

		narrator.QueueFree();
		GameLog.ResetToDefaults();
	}

	[TestCase]
	public void DropPickupKillAndDeathEmitAppropriateMessages()
	{
		GameLog.ResetToDefaults();
		GameLog.IsConsoleSinkEnabled = false;
		var sink = new NarratorTestSink();
		GameLog.AddSink(sink);

		var narrator = TestFactories.AddToSceneTree(new GameNarrator());
		var gold = new TestFactories.TestGold("Gold");
		var arrows = new TestFactories.TestItem("Arrow");

		SignalBus.EmitItemPickedUp(null, gold, 50);
		SignalBus.EmitItemPickedUp(null, arrows, 10);
		SignalBus.EmitItemDropped(null, arrows, 5);
		SignalBus.EmitMonsterDefeated("Orc Warrior");
		SignalBus.EmitXpRewarded(25);
		SignalBus.EmitMonsterDefeated("The Minotaur");
		SignalBus.EmitPlayerDeath(null);

		AssertInt(sink.Entries.Count).IsEqual(6);
		AssertString(sink.Entries[0].Message).IsEqual("Picked up [b]50 Gold[/b]");
		AssertInt((int)sink.Entries[0].Severity).IsEqual((int)LogSeverity.Gold);
		AssertString(sink.Entries[1].Message).IsEqual("Picked up [b]10 Arrow[/b]");
		AssertInt((int)sink.Entries[1].Severity).IsEqual((int)LogSeverity.ItemPickup);
		AssertString(sink.Entries[2].Message).IsEqual("Dropped [b]5 Arrow[/b]");
		AssertInt((int)sink.Entries[2].Severity).IsEqual((int)LogSeverity.ItemPickup);
		// A kill names the monster, a named one with its own article; the experience it paid shows on the XP bar only.
		AssertString(sink.Entries[3].Message).IsEqual("Defeated the [b]Orc Warrior[/b]");
		AssertInt((int)sink.Entries[3].Severity).IsEqual((int)LogSeverity.Experience);
		AssertString(sink.Entries[4].Message).IsEqual("Defeated [b]The Minotaur[/b]");
		AssertString(sink.Entries[5].Message).IsEqual("[b]You died[/b]");
		AssertInt((int)sink.Entries[5].Severity).IsEqual((int)LogSeverity.Error);

		narrator.QueueFree();
		GameLog.ResetToDefaults();
	}

	[TestCase]
	public void LevelLoadedCursedEquipTaintedFoodAndPoisonProgressionEmitDescriptiveMessages()
	{
		GameLog.ResetToDefaults();
		GameLog.IsConsoleSinkEnabled = false;
		var sink = new NarratorTestSink();
		GameLog.AddSink(sink);

		var narrator = TestFactories.AddToSceneTree(new GameNarrator());
		var level = new Level { MapGenerator = new MapGenerator { DungeonDepth = 3 } };
		var player = TestFactories.AddToSceneTree(TestFactories.Load<PackedScene>("res://scenes/player/player.tscn").Instantiate<Player>());
		try
		{
			SignalBus.EmitLevelLoaded(level);
			AssertString(sink.Entries[^1].Message).IsEqual("You reached [b]floor level 3[/b]");

			var sword = (EquipableItem)ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/weapons/broadsword.tres"));
			sword.Curse = TestFactories.Load<CurseProfile>("res://scenes/items/curse_profiles/bloodthirst.tres");
			sword.CurseStatusKnown = false;
			SignalBus.EmitItemEquipped(player, sword, ItemIdentity.ResolveDisplayName(sword));
			AssertString(sink.Entries[^1].Message).IsEqual("Curse · Bloodthirst — Each strike that draws blood costs you health.");
			var ring = (EquipableItem)ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/jewelry/ring/ring_strength_1.tres"));
			ring.Curse = TestFactories.Load<CurseProfile>("res://scenes/items/curse_profiles/blight.tres");
			ring.IsBargain = true;
			SignalBus.EmitItemEquipped(player, ring, ItemIdentity.ResolveDisplayName(ring));
			AssertString(sink.Entries[^1].Message).IsEqual("Dark bargain · Blight — You feel frail. You can no longer heal fully.");
			AssertInt((int)sink.Entries[^1].Severity).IsEqual((int)LogSeverity.Warning);

			int beforeFood = sink.Entries.Count;
			var apple = (FoodItem)ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/food/food/food_apple_red.tres"));
			apple.RestorePoison(true);
			AssertBool(player.Inventory.TryAdd(apple).Success).IsTrue();
			apple.PerformAction(player);
			SignalBus.EmitItemConsumed(player, apple);
			// Ensure tainted food warning + poison start are logged even via direct signal/BuffController calls
			AssertBool(sink.Entries.Skip(beforeFood).Any(e => e.Message == "Ate [b]Crisp Red Apple[/b]")).IsTrue();
			AssertBool(sink.Entries.Skip(beforeFood).Any(e => e.Message == "Ugh — that [b]Crisp Red Apple[/b] was tainted!")).IsTrue();
			AssertBool(sink.Entries.Skip(beforeFood).Any(e => e.Message == "You feel very sick and nauseous.")).IsTrue();

			// A drink is drunk, not eaten.
			SignalBus.EmitItemConsumed(player, ItemFactory.Create(TestFactories.Load<FoodItem>("res://scenes/items/food/drink/drink_water_canteen.tres")) as FoodItem);
			AssertBool(sink.Entries.Any(e => e.Message == "Drank [b]Water Canteen[/b]")).IsTrue();

			var venom = new HealthOverTime { Points = -1, Seconds = 4,
				Look = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/poisoned.tres") };
			player.BuffController.ApplyBuff(venom);
			AssertString(sink.Entries[^1].Message).IsEqual("You feel worse.");

			player.BuffController.ApplyBuff(venom);
			AssertString(sink.Entries[^1].Message).IsEqual("You feel much worse.");

			TestFactories.Load<ConsumableItem>("res://scenes/items/potions/potion_healing_small.tres").PerformAction(player);
			AssertBool(sink.Entries.Any(e => e.Message == "You are no longer ill.")).IsTrue();

			// A burn takes health over time like poison but speaks as the burning it shows, and landing again does not
			// say the hero feels worse.
			var burn = new HealthOverTime { HitShare = .25f, Element = DamageElement.Fire, Ticks = 2, Seconds = 1.5f,
				Look = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/burning.tres") };
			player.BuffController.ApplyBuff(burn, new EffectContext(Hit: 8));
			AssertString(sink.Entries[^1].Message).IsEqual(burn.Look.StartMessage);
			int beforeBurnRefresh = sink.Entries.Count;
			player.BuffController.ApplyBuff(burn, new EffectContext(Hit: 8));
			AssertInt(sink.Entries.Count).IsEqual(beforeBurnRefresh);

			var trap = TestFactories.AddToSceneTree(TestFactories.Load<PackedScene>("res://scenes/props/traps/pressure_plate_spikes.tscn").Instantiate<PressurePlate>());
			trap.Discover();
			AssertString(sink.Entries[^1].Message).IsEqual("You spotted a trap!");
			AssertInt((int)sink.Entries[^1].Severity).IsEqual((int)LogSeverity.Warning);

			var door = TestFactories.AddToSceneTree(TestFactories.Load<PackedScene>("res://scenes/props/door.tscn").Instantiate<Door>());
			var walls = TestFactories.AddToSceneTree(new GridMap { MeshLibrary = new MeshLibrary() });
			walls.MeshLibrary.CreateItem(0);
			walls.SetCellItem(Vector3I.Zero, 0);
			door.Secret.Initialize(walls, Vector3I.Zero, Vector3.Forward, null, 42);
			door.Secret.Discover();
			AssertString(sink.Entries[^1].Message).IsEqual("You spotted a secret doorway!");
			AssertInt((int)sink.Entries[^1].Severity).IsEqual((int)LogSeverity.Discovery);
		}
		finally
		{
			level.Free();
			narrator.QueueFree();
			GameLog.ResetToDefaults();
		}
	}

	/// <summary>
	/// Every shipped condition speaks the lines authored on it: its start, as a warning when harmful, its worsening lines
	/// when it lands again while it lasts, and its end as news.
	/// </summary>
	[TestCase]
	public void ConditionsAnnounceTheirAuthoredLines()
	{
		GameLog.ResetToDefaults();
		GameLog.IsConsoleSinkEnabled = false;
		var sink = new NarratorTestSink();
		GameLog.AddSink(sink);

		var narrator = TestFactories.AddToSceneTree(new GameNarrator());
		var player = TestFactories.AddToSceneTree(TestFactories.Load<PackedScene>("res://scenes/player/player.tscn").Instantiate<Player>());
		try
		{
			const string directory = "res://scenes/buffs/conditions/";
			var source = new object();
			foreach (string file in DirAccess.GetFilesAt(directory).Where(file => file.EndsWith(".tres")))
			{
				var condition = TestFactories.Load<StatusCondition>(directory + file);
				AssertString(condition.StartMessage).OverrideFailureMessage($"{file} has no start message").IsNotEmpty();

				int beforeStart = sink.Entries.Count;
				AssertBool(player.BuffController.HoldLook(condition, source, true)).IsTrue();
				AssertInt(sink.Entries.Count - beforeStart).OverrideFailureMessage($"{file} start").IsEqual(1);
				AssertString(sink.Entries[^1].Message).IsEqual(condition.StartMessage);
				AssertInt((int)sink.Entries[^1].Severity).IsEqual((int)(condition.Harmful ? LogSeverity.Warning : LogSeverity.Info));

				// Landing again from other sources while it lasts speaks its worsening lines, the last repeating, or nothing.
				string[] worse = condition.WorsenMessages;
				var againSources = new[] { new object(), new object(), new object() };
				for (int index = 0; index < againSources.Length; index++)
				{
					int beforeAgain = sink.Entries.Count;
					player.BuffController.HoldLook(condition, againSources[index], true);
					AssertInt(sink.Entries.Count - beforeAgain).OverrideFailureMessage($"{file} again").IsEqual(worse.Length > 0 ? 1 : 0);
					if (worse.Length > 0)
					{
						AssertString(sink.Entries[^1].Message).IsEqual(worse[Mathf.Min(index, worse.Length - 1)]);
					}
				}

				int beforeEnd = sink.Entries.Count;
				player.BuffController.RemoveStatuses(source);
				foreach (var again in againSources)
				{
					player.BuffController.RemoveStatuses(again);
				}
				var ended = sink.Entries.Skip(beforeEnd).ToList();
				AssertInt(ended.Count).OverrideFailureMessage($"{file} end").IsEqual(string.IsNullOrEmpty(condition.EndMessage) ? 0 : 1);
				if (ended.Count == 1)
				{
					AssertString(ended[0].Message).IsEqual(condition.EndMessage);
					AssertInt((int)ended[0].Severity).IsEqual((int)LogSeverity.Info);
				}
			}
		}
		finally
		{
			narrator.QueueFree();
			GameLog.ResetToDefaults();
		}
	}
}