namespace RogueGauntlet.Tests;

using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Same-version player capture and restore through the codec the session uses for saves and stairs.</summary>
[TestSuite, RequireGodotRuntime]
public class PlayerSaveCodecTest
{
	private const string Potion = "res://scenes/items/potions/potion_dexterity_small.tres";
	private const string Apple = "res://scenes/items/food/food/food_apple_red.tres";

	[TestCase]
	public async Task BuffAndStatusSourcesSurviveSaveWithoutReplayingTicksOrCures()
	{
		using var runner = TestFactories.LoadCombatHarness();
		Player player = (await TestFactories.SettleCombatHarness(runner)).Player;
		var frozen = player.FrozenStatus.Condition;
		player.Frozen = true;
		var freeze = new StateEffect { State = ActorState.Stunned, Look = frozen, Seconds = 0 };
		player.BuffController.Hold(freeze, player.Invisibility, true);
		var focus = new Node { Name = "SavedFocus" }; player.AddChild(focus); focus.Owner = player;
		player.BuffController.Hold(freeze, focus, true);
		var burning = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/burning.tres");
		player.BuffController.ApplyBuff(new HealthOverTime { PointsByLevel = [-2, -5], Element = DamageElement.Fire, Ticks = 2, Seconds = 5,
			Look = burning }, new EffectContext(Level: 2));
		var poisoned = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/poisoned.tres");
		player.BuffController.ApplyBuff(new HealthOverTime { Points = -16, Ticks = .25f, Seconds = 20, Look = poisoned });
		player.BuffController.ApplyBuff(new HealthOverTime { Points = -12, Seconds = 4, Look = poisoned });
		player.BuffController.ApplyBuff(new StatChange { Name = "Strength", EndMessage = "Your strength fades.", Seconds = 12,
			Modifiers = [new StatModifier { Stat = StatType.Strength, Value = 3 }] });
		player.BuffController.ApplyBuff(new HealthOverTime { Name = "Healing", Seconds = 10, Ticks = 2, Points = 1 });
		var periodic = player.BuffController.ActiveBuffs.Last();
		periodic._PhysicsProcess(.3);
		float strength = player.Stats.Strength;
		var saved = JsonSerializer.Deserialize<PlayerSaveData>(JsonSerializer.Serialize(PlayerSaveCodec.Capture(player, false)));
		var restored = TestFactories.Load<PackedScene>("res://scenes/player/player.tscn").Instantiate<Player>();
		var restoredFocus = new Node { Name = "SavedFocus" }; restored.AddChild(restoredFocus); restoredFocus.Owner = restored;
		TestFactories.AddToSceneTree(restored);
		PlayerSaveCodec.Apply(restored, saved);
		AssertBool(restored.Frozen).IsTrue();
		AssertFloat(restored.Stats.Strength).IsEqual(strength);
		// The log still says the effect's own words when it ends after the load.
		AssertString(restored.BuffController.ActiveBuffs.Single(active => active.Effect is StatChange).Effect.EndLine).IsEqual("Your strength fades.");
		AssertFloat((float)restored.BuffController.ActiveBuffs.Last().TickProgress).IsEqualApprox(.3, .001);
		restored.Frozen = false;
		AssertBool(restored.Frozen).IsTrue();
		restored.BuffController.RemoveStatuses(restored.Invisibility);
		AssertBool(restored.Frozen).IsTrue();
		restored.BuffController.RemoveStatuses(restoredFocus);
		AssertBool(restored.Frozen).IsFalse();
		// A spell's burn keeps its level's amount, so it burns as hard after the load.
		AssertFloat(restored.BuffController.ActiveBuffs.Single(active => active.Effect.Look == burning).Doses.Single().Strength).IsEqualApprox(10, .001);
		// Venom over a spoiled meal comes back as one poison: the venom for its own seconds, then the meal for the rest.
		var doses = restored.BuffController.ActiveBuffs.Single(active => active.Effect.Look == poisoned).Doses.ToArray();
		AssertArray(doses.Select(dose => (int)System.Math.Round(dose.Remaining)).ToArray()).ContainsExactly(4, 20);
		AssertFloat(doses[0].Strength).IsEqualApprox(12, .001);
		AssertArray(doses.Select(dose => dose.TicksLeft).ToArray()).ContainsExactly(4, 5);
		AssertInt(restored.BuffController.ActiveBuffs.Count).IsEqual(4);
	}

	/// <summary>A half-spent ward comes back half spent, and the class's move still shows and waits out its recharge.</summary>
	[TestCase]
	public async Task ASpentWardAndTheClassMovesRechargeSurviveALoad()
	{
		using var runner = TestFactories.LoadCombatHarness();
		Player player = (await TestFactories.SettleCombatHarness(runner)).Player;
		float pool = player.HealthComponent.MaxHealth * .5f;
		player.BuffController.ApplyBuff(new WardEffect { HealthShare = .5f, Seconds = 30, Name = "Ward" });
		var hit = new DamageContext { Amount = pool - 10, IncomingDirection = Vector3.Back, Faction = DamageSourceFlags.Enemy, BypassArmor = true };
		player.HurtBoxComponent.ResolveDamage(in hit);
		// Raised after the ward, so it is restored after it too.
		player.BuffController.ApplyBuff(new StatChange { Name = "Vigor", Seconds = 30,
			Modifiers = [new StatModifier { Stat = StatType.MaxHealth, Value = player.HealthComponent.MaxHealth }] });
		player.ClassAction.RestoreRecharge(8);
		var saved = JsonSerializer.Deserialize<PlayerSaveData>(JsonSerializer.Serialize(PlayerSaveCodec.Capture(player, false)));

		Player restored = TestFactories.AddToSceneTree(
			TestFactories.Load<PackedScene>("res://scenes/player/player.tscn").Instantiate<Player>());
		PlayerSaveCodec.Apply(restored, saved);
		var slot = restored.ActionManager.ClassActionSlot;
		AssertBool(slot.IsOnCooldown).IsTrue();
		AssertFloat((float)slot.RemainingTime).IsEqualApprox(8, .1f);
		float health = restored.HealthComponent.CurrentHealth;
		restored.HurtBoxComponent.ResolveDamage(hit with { Amount = 30 });
		AssertFloat(restored.HealthComponent.CurrentHealth).IsEqualApprox(health - 20, .1f);
	}

	[TestCase]
	public async Task HoldsFromOutsideThePlayerAreLeftOutAndInvalidSnapshotsAreRejected()
	{
		using var runner = TestFactories.LoadCombatHarness();
		Player player = (await TestFactories.SettleCombatHarness(runner)).Player;
		var saved = PlayerSaveCodec.Capture(player, false);
		var source = new object();
		player.BuffController.Hold(new StateEffect { State = ActorState.Stunned, Look = player.FrozenStatus.Condition, Seconds = 0 },
			source, true);
		AssertBool(player.Frozen).IsTrue();
		AssertInt(PlayerSaveCodec.Capture(player, false).Buffs.Count).IsEqual(saved.Buffs.Count);
		player.BuffController.RemoveStatuses(source);
		saved.Buffs.Add(new ActiveBuffSaveData { Effect = new StateEffect.SaveData(ActorState.Stunned), HasSource = true,
			SourcePath = "../Invalid", Remaining = 5 });
		player.Stats.Gold = 91;
		bool rejected = false;
		try { PlayerSaveCodec.Apply(player, saved); } catch (InvalidOperationException) { rejected = true; }
		AssertBool(rejected).IsTrue();
		AssertInt(player.Stats.Gold).IsEqual(91);
	}

	[TestCase]
	public async Task CapturedPlayerRestoresExactlyAndARejectedRecordChangesNothing()
	{
		using var runner = TestFactories.LoadCombatHarness();
		Player player = (await TestFactories.SettleCombatHarness(runner)).Player;
		player.Stats.Gold = 37;
		player.Stats.Xp = 5;
		player.Stats.BaseStrength = 13;
		player.ManaComponent.CurrentMana = 12.5f;
		// Quick slots: a potion variety on cooldown, a carried apple bound by instance, and empty slots.
		var apple = ItemFactory.Create(TestFactories.Load<Item>(Apple));
		AssertBool(player.Inventory.TryAdd(apple).Success).IsTrue();
		PlayerQuickItemController quick = player.QuickItemController;
		for (int i = 0; i < PlayerQuickItemController.SlotCount; i++) quick.ClearSlot(i);
		AssertBool(quick.TryAssignVariety(0, Potion)).IsTrue();
		AssertBool(quick.TryAssignInstance(1, apple.InstanceId, apple.DefinitionPath)).IsTrue();
		quick.StartVarietyCooldown(Potion, 3.5f);
		var saved = PlayerSaveCodec.Capture(player, includeTransform: true);
		var data = JsonSerializer.Deserialize<PlayerSaveData>(JsonSerializer.Serialize(saved));
		Vector3 position = player.GlobalPosition;

		player.Stats.Gold = 0;
		player.Stats.BaseStrength = 1;
		// A deeper pool now than in the save: restoring the smaller maximum must not clamp away the saved mana.
		player.Stats.BaseIntelligence = 40;
		player.ManaComponent.CurrentMana = 200;
		player.GlobalPosition += new Vector3(4, 0, 0);
		quick.ClearSlot(0);
		quick.ClearSlot(1);
		AssertBool(quick.TryAssignVariety(2, Potion)).IsTrue();
		quick.RestoreVarietyCooldowns(new());
		PlayerSaveCodec.Apply(player, data);
		AssertInt(player.Stats.Gold).IsEqual(37);
		AssertInt(player.Stats.Xp).IsEqual(5);
		AssertFloat(player.Stats.BaseStrength).IsEqual(13);
		AssertFloat(player.ManaComponent.CurrentMana).IsEqual(12.5f);
		AssertFloat(player.ManaComponent.MaxMana).IsEqual(player.Stats.MaxMana);
		AssertVector(player.GlobalPosition).IsEqual(position);
		AssertInt((int)quick.GetBinding(0).Kind).IsEqual((int)QuickItemBindingKind.Variety);
		AssertString(quick.GetBinding(0).DefinitionPath).IsEqual(Potion);
		AssertInt((int)quick.GetBinding(1).Kind).IsEqual((int)QuickItemBindingKind.Instance);
		AssertString(quick.GetBinding(1).InstanceId).IsEqual(apple.InstanceId);
		AssertBool(quick.GetBinding(2).IsAssigned).IsFalse();
		AssertBool(quick.IsVarietyOnCooldown(Potion)).IsTrue();
		AssertString(JsonSerializer.Serialize(PlayerSaveCodec.Capture(player, includeTransform: true)))
			.IsEqual(JsonSerializer.Serialize(saved));

		// Level travel leaves placement to the next floor's arrival.
		AssertBool(PlayerSaveCodec.Capture(player, includeTransform: false).ApplyTransform).IsFalse();

		data.Inventory.PackPath = "";
		player.Stats.Gold = 5;
		bool rejected = false;
		try { PlayerSaveCodec.Apply(player, data); } catch (InvalidOperationException) { rejected = true; }
		AssertBool(rejected).IsTrue();
		AssertInt(player.Stats.Gold).IsEqual(5);
		await TestFactories.AwaitPhysicsFrames(runner, 1);
	}

	[TestCase]
	public void RuntimeCopyKeepsEverySavedValue()
	{
		var stats = new PlayerStats { Health = 12, Mana = 7, Xp = 3, XpLevel = 2, Gold = 9, BaseDexterity = 14, BaseArmor = 2,
			BaseMaxMana = 30, ManaRegenRate = 0.1f, GoldModifier = 1.5f };
		var copy = stats.CreateRuntimeCopy();
		AssertBool(copy != stats).IsTrue();
		AssertString(JsonSerializer.Serialize(copy.CreateSaveData())).IsEqual(JsonSerializer.Serialize(stats.CreateSaveData()));
	}

	private sealed class EquipmentLogSink : ILogSink
	{
		public int EquipmentMessages { get; private set; }
		public void Log(in LogEntry entry)
		{
			if (entry.Severity == LogSeverity.Equipment) EquipmentMessages++;
		}
	}

	[TestCase]
	public void InitialAutoEquipAndSaveRestoreStayQuietWhileManualEquipSpeaks()
	{
		GameLog.ResetToDefaults();
		GameLog.IsConsoleSinkEnabled = false;
		var sink = new EquipmentLogSink();
		GameLog.AddSink(sink);
		var narrator = TestFactories.AddToSceneTree(new GameNarrator());
		try
		{
			PackedScene playerScene = TestFactories.Load<PackedScene>("res://scenes/player/player.tscn");
			Player player = TestFactories.AddToSceneTree(playerScene.Instantiate<Player>());
			AssertBool(player.Inventory.EquippedItems.Values.Any(slot => slot != null)).IsTrue();
			var saved = JsonSerializer.Deserialize<PlayerSaveData>(JsonSerializer.Serialize(PlayerSaveCodec.Capture(player, false)));

			Player restored = TestFactories.AddToSceneTree(playerScene.Instantiate<Player>());
			PlayerSaveCodec.Apply(restored, saved);
			AssertInt(sink.EquipmentMessages).IsEqual(0);

			var ring = ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/jewelry/ring/ring_strength_1.tres"));
			AssertBool(restored.Inventory.TryAdd(ring).Success).IsTrue();
			InventoryItemSlot ringSlot = restored.Inventory.Items.Last();
			AssertBool(restored.InventoryController.TryEquip(ringSlot, EquipmentSlot.LeftRing).Success).IsTrue();
			AssertBool(restored.InventoryController.TryUnequip(ringSlot).Success).IsTrue();
			AssertInt(sink.EquipmentMessages).IsEqual(2);
		}
		finally
		{
			if (GodotObject.IsInstanceValid(narrator)) narrator.QueueFree();
			GameLog.ResetToDefaults();
		}
	}

	[TestCase]
	public async Task UpgradedHeroHealthAndMaxHealthSurviveFloorTransitionRestore()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner);
		Player player = harness.Player;
		harness.Arena.Depth = 20;
		AssertBool(harness.Hero.UpgradeToMatchFloor()).IsTrue();
		player.BuffController.ApplyBuff(new StatChange
		{
			Name = "Vigor",
			Seconds = 30,
			Modifiers = [new StatModifier { Stat = StatType.MaxHealth, Value = 25 }],
		});
		float expectedMax = player.Stats.MaxHealth;
		AssertFloat(expectedMax).IsGreater(100);
		float expectedHealth = expectedMax - 5f;
		player.HealthComponent.SetHealth(expectedHealth, expectedMax);
		var saved = JsonSerializer.Deserialize<PlayerSaveData>(JsonSerializer.Serialize(PlayerSaveCodec.Capture(player, includeTransform: false)));

		Player restored = TestFactories.AddToSceneTree(
			TestFactories.Load<PackedScene>("res://scenes/player/player.tscn").Instantiate<Player>());
		PlayerSaveCodec.Apply(restored, saved);

		AssertInt(restored.Stats.XpLevel).IsEqual(player.Stats.XpLevel);
		AssertFloat(restored.Stats.MaxHealth).IsEqualApprox(expectedMax, 0.01f);
		AssertFloat(restored.Stats.Health).IsEqualApprox(expectedHealth, 0.01f);
		AssertFloat(restored.HealthComponent.MaxHealth).IsEqualApprox(expectedMax, 0.01f);
		AssertFloat(restored.HealthComponent.CurrentHealth).IsEqualApprox(expectedHealth, 0.01f);
	}
}
