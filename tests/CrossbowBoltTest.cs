namespace RogueGauntlet.Tests;

using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Special crossbow bolts: a crossbow's heavy shot fires the hero's loaded stack, one bolt a shot, with that kind's
/// payload; a spent stack hands over to the next, and without bolts the shot is unavailable. Repeated shots, plain or
/// special, keep the crossbow raised, and special shots follow each other as fast as plain ones.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class CrossbowBoltTest
{
	private const string Bolts = "res://scenes/items/bolts/";
	private const string Crossbow = "res://scenes/items/weapons/crossbow.tres";

	[TestCase]
	public async Task HeavyShotFiresTheLoadedBoltsAndTheNextStackTakesOver()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var _ = runner;
		Player player = harness.Player;
		Inventory inventory = player.Inventory;
		AssertBool(harness.ExecuteCommand("equip", Crossbow)).IsTrue();
		RemoveBolts(inventory);
		var hand = runner.Scene().FindChildren("*", nameof(HandActionPanel), true, false).OfType<HandActionPanel>()
			.First(panel => panel.Hand == EquipmentSlot.WeaponHand);
		AssertBool(hand.SecondActionKey.IsDisabled).OverrideFailureMessage("no bolts: no heavy shot").IsTrue();
		AssertBool(harness.ExecuteCommand("secondary")).IsFalse();

		// Picking up bolts with none loaded loads them; another kind waits in the pack until chosen.
		AssertBool(inventory.TryAdd(TestFactories.Load<Item>(Bolts + "bolt_frost.tres"), 1).Success).IsTrue();
		var frost = inventory.Items.Last();
		AssertBool(inventory.TryAdd(TestFactories.Load<Item>(Bolts + "bolt_triple.tres"), 1).Success).IsTrue();
		var triple = inventory.Items.Last();
		AssertObject(inventory.LoadedBolts).IsSame(frost);
		AssertBool(inventory.Load(triple).Success).IsTrue();
		AssertObject(inventory.LoadedBolts).IsSame(triple);
		AssertBool(hand.SecondActionKey.IsDisabled).IsFalse();
		AssertString(hand.Overlay.CornerLabel.Text).IsEqual("×1");
		AssertObject(hand.Overlay.EffectIcon.Texture).IsSame(((CrossbowBolt)triple.Item).EffectIcon);

		AssertBool(harness.ExecuteCommand("defense", value: 1)).IsTrue();
		var monster = TestFactories.SpawnHarnessMonster(harness, TestFactories.WarriorScene, 6);
		monster.HealthComponent.MaxHealth = monster.HealthComponent.CurrentHealth = 1000;
		AssertBool(harness.ExecuteCommand("secondary")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => !inventory.Items.Contains(triple)); // spent as the shot starts
		AssertObject(inventory.LoadedBolts).IsSame(frost);
		AssertObject(hand.Overlay.EffectIcon.Texture).OverrideFailureMessage("the slot shows the next stack's effect")
			.IsSame(((CrossbowBolt)frost.Item).EffectIcon);
		await TestFactories.AwaitPhysicsUntil(runner, () => monster.HealthComponent.CurrentHealth < 1000);

		// The frost bolt chills what it hits, and the last bolt leaves the heavy shot unavailable.
		var chilled = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/chilled.tres");
		var slot = player.ActionManager.SecondaryTechniqueSlot;
		await TestFactories.AwaitPhysicsUntil(runner, () => !slot.IsPerformingAction);
		AssertBool(harness.ExecuteCommand("secondary")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => monster.BuffController.HasCondition(chilled));
		AssertObject(inventory.LoadedBolts).IsNull();
		AssertBool(hand.SecondActionKey.IsDisabled).IsTrue();
		AssertString(hand.Overlay.CornerLabel.Text).IsEmpty();
		AssertObject(hand.Overlay.EffectIcon.Texture).IsNull();
	}

	[TestCase]
	public async Task FrostImmunityStopsTheBoltAndChillButLeavesTheCrossbowsFireDamage()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var _ = runner;
		var inventory = harness.Player.Inventory;
		var weapon = (Weapon)ItemFactory.Create(TestFactories.Load<Weapon>(Crossbow));
		weapon.InnateElement = DamageElement.Fire;
		weapon.BaseElementalDamage = .2f;
		AssertBool(TestFactories.Tool<ItemSpawnTool>(runner.Scene()).Give(weapon, equip: true)).IsTrue();
		RemoveBolts(inventory);
		AssertBool(inventory.TryAdd(TestFactories.Load<Item>(Bolts + "bolt_frost.tres"), 1).Success).IsTrue();
		AssertBool(harness.ExecuteCommand("defense", value: 1)).IsTrue();
		var monster = TestFactories.SpawnHarnessMonster(harness, TestFactories.WarriorScene, 6);
		monster.HurtBoxComponent.SetResistance(DamageElement.Water, ResistanceRules.Immune);
		var chilled = TestFactories.Load<StatusCondition>("res://scenes/buffs/conditions/chilled.tres");
		float before = monster.HealthComponent.CurrentHealth;
		int contacts = 0;
		monster.HurtBoxComponent.DamageResolved += (_, _, _) => contacts++;
		AssertBool(harness.ExecuteCommand("secondary")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => contacts > 0);
		AssertInt(contacts).IsEqual(1);
		AssertFloat(monster.HealthComponent.CurrentHealth).IsLess(before);
		AssertBool(monster.BuffController.HasCondition(chilled)).IsFalse();
	}

	[TestCase]
	public async Task RepeatedShotsKeepTheCrossbowRaised()
	{
		var runner = TestFactories.LoadCombatHarness();
		using var _ = runner;
		var harness = await TestFactories.SettleCombatHarness(runner, 4);
		TestFactories.MovePracticeTargetAway(harness);
		Player player = harness.Player;
		AssertBool(harness.ExecuteCommand("equip", Crossbow)).IsTrue();
		Inventory inventory = player.Inventory;
		RemoveBolts(inventory);
		AssertBool(inventory.TryAdd(TestFactories.Load<Item>(Bolts + "bolt_fire.tres"), 3).Success).IsTrue();
		var attack = player.AttackController;
		var input = player.InputController;
		var styles = new System.Collections.Generic.List<string>();
		var starts = new System.Collections.Generic.List<ulong>();
		ulong sequence = attack.CurrentExecutionId.Sequence;
		bool lowered = false;
		ulong deadline = Engine.GetPhysicsFrames() + 600;
		async Task Step()
		{
			if (Engine.GetPhysicsFrames() >= deadline) throw new System.TimeoutException("The shots did not come.");
			await TestFactories.AwaitPhysicsFrames(runner.Scene(), 1);
			if (attack.CurrentExecutionId.Sequence != sequence)
			{
				sequence = attack.CurrentExecutionId.Sequence;
				styles.Add(attack.CurrentStyle.ToString());
				starts.Add(Engine.GetPhysicsFrames());
			}
			// Raised means the attack pose never hands back to idle between shots.
			if (starts.Count > 0 && !attack.AnimationComponent.IsPlaying) lowered = true;
		}

		// One shot at a time: the crossbow raises, shoots and lowers.
		ulong pressed = Engine.GetPhysicsFrames();
		input.PushIntent(PlayerIntent.Primary);
		while (styles.Count == 0 || player.IsPerformingAction) await Step();
		double single = Engine.GetPhysicsFrames() - pressed;

		// Pressing again once a shot holds its aim cuts it into the next shot, plain or special, still raised: a special
		// shot has no cooldown, so two follow each other like plain ones.
		await TestFactories.AwaitPhysicsFrames(runner.Scene(), 30);
		styles.Clear(); starts.Clear(); lowered = false;
		input.PushIntent(PlayerIntent.Primary);
		while (styles.Count == 0) await Step();
		foreach (PlayerIntent next in new[] { PlayerIntent.Secondary, PlayerIntent.Secondary, PlayerIntent.Primary })
		{
			while (!attack.CanRefire) await Step();
			int shots = styles.Count;
			input.PushIntent(next);
			while (styles.Count == shots) await Step();
		}
		AssertArray(styles.ToArray()).ContainsExactly("crossbow.shoot", "crossbow.shoot.special", "crossbow.shoot.special", "crossbow.shoot");
		AssertBool(lowered).OverrideFailureMessage("the crossbow lowered between shots").IsFalse();
		for (int i = 1; i < starts.Count; i++)
			AssertFloat(starts[i] - starts[i - 1]).OverrideFailureMessage($"shot {i} came no sooner than one shot at a time").IsLess(single * .75);
		AssertInt(inventory.LoadedBolts.Quantity).IsEqual(1);
	}

	/// <summary>Holding the button keeps the crossbow firing, but a press on the heavy shot or the class's move still goes first.</summary>
	[TestCase(PlayerIntent.Secondary)]
	[TestCase(PlayerIntent.ClassAction)]
	public async Task APressGoesBeforeTheNextShotOfAHeldButton(PlayerIntent press)
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var _ = runner;
		LoadPiercingBolt(harness);
		Player player = harness.Player;
		var slot = press == PlayerIntent.Secondary ? player.ActionManager.SecondaryTechniqueSlot : player.ActionManager.ClassActionSlot;
		player.InputComponent.DeviceEnabled = true;
		player.InputController.SetPhysicsProcess(true);
		try
		{
			Input.ActionPress("primary_action");
			await TestFactories.AwaitPhysicsUntil(runner, () => player.AttackController.CanRefire, 3);
			player.InputController.PushIntent(press);
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			AssertBool(slot.IsPerformingAction).OverrideFailureMessage("The held button's next shot swallowed the press").IsTrue();
		}
		finally { Input.ActionRelease("primary_action"); }
	}

	/// <summary>
	/// A piercing bolt strikes each monster in a line, passing through as many as it pierces, and stops in the next.
	/// </summary>
	[TestCase]
	public async Task APiercingBoltStrikesALineAndStopsInTheMonsterPastItsCount()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var _ = runner;
		int pierce = LoadPiercingBolt(harness).PierceCount;
		var line = await SpawnLine(runner, harness, Enumerable.Range(0, pierce + 2).Select(i => 4f + 2 * i));
		await ShootAndAwaitLanding(runner, harness, line[0]);
		foreach (var monster in line.SkipLast(1))
			AssertFloat(monster.HealthComponent.CurrentHealth).OverrideFailureMessage($"{monster.Name} was passed unharmed").IsLess(1000);
		AssertFloat(line[^1].HealthComponent.CurrentHealth).OverrideFailureMessage("the bolt flew past its count").IsEqual(1000);
	}

	[TestCase]
	public async Task PiercingShotKeepsOnePaymentEvenAfterCleansingInFlight()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		LoadPiercingBolt(harness);
		var hero = harness.Player;
		var hp = hero.HealthComponent;
		var hand = hero.Inventory.EquippedItems[EquipmentSlot.WeaponHand];
		var weapon = hero.Inventory.EquippedWeapon;
		weapon.Curse = TestFactories.Load<CurseProfile>("res://scenes/items/curse_profiles/bloodthirst.tres");
		var line = await SpawnLine(runner, harness, [5f, 7f]);
		float before = hp.CurrentHealth;
		AssertBool(harness.ExecuteCommand("secondary")).IsTrue();
		var tree = runner.Scene().GetTree();
		bool Flying() => tree.GetNodesInGroup("projectile").OfType<Projectile>().Any(p => p.IsPhysicsProcessing());
		await TestFactories.AwaitPhysicsUntil(runner, Flying);
		AssertFloat(hp.CurrentHealth).IsEqual(before);
		hero.Inventory.ChangeItem<EquipableItem>(hand, item => item.LiftCurse());
		await TestFactories.AwaitPhysicsUntil(runner, () => !Flying());
		AssertBool(line.All(enemy => enemy.HealthComponent.CurrentHealth < 1000)).IsTrue();
		AssertFloat(hp.CurrentHealth).IsEqualApprox(before - hp.MaxHealth * .005f, .001f);
	}

	/// <summary>A wall stops a piercing bolt with pierces to spare: the monster behind it is untouched.</summary>
	[TestCase]
	public async Task APiercingBoltStopsAtAWall()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var _ = runner;
		AssertInt(LoadPiercingBolt(harness).PierceCount).IsGreater(0);
		var line = await SpawnLine(runner, harness, [4f, 7f]);
		const uint walls = 1 << 1;
		runner.Scene().AddChild(TestFactories.Box(harness.Player.Position + new Vector3(0, 1, -5.5f), new Vector3(4, 2, .3f), walls));
		await ShootAndAwaitLanding(runner, harness, line[0]);
		AssertFloat(line[1].HealthComponent.CurrentHealth).OverrideFailureMessage("the bolt passed the wall").IsEqual(1000);
	}

	/// <summary>Equips the crossbow and loads a single piercing bolt as the hero's only stack.</summary>
	private static CrossbowBolt LoadPiercingBolt(CombatHarness harness)
	{
		AssertBool(harness.ExecuteCommand("equip", Crossbow)).IsTrue();
		Inventory inventory = harness.Player.Inventory;
		RemoveBolts(inventory);
		var bolt = TestFactories.Load<CrossbowBolt>(Bolts + "bolt_piercing.tres");
		AssertBool(inventory.TryAdd(bolt, 1).Success).IsTrue();
		return bolt;
	}

	/// <summary>Still, unarmored monsters with 1000 health straight ahead of the hero, at the given distances.</summary>
	private static async Task<EnemyBase[]> SpawnLine(ISceneRunner runner, CombatHarness harness, System.Collections.Generic.IEnumerable<float> distances)
	{
		var line = distances.Select((distance, i) =>
			TestFactories.SpawnCombatMonster(runner.Scene(), harness.Player.Position + Vector3.Forward * distance, $"Line{i}")).ToArray();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		foreach (var monster in line)
		{
			TestFactories.PrepareCombatMonster(monster);
			monster.HealthComponent.SetHealth(1000, 1000);
		}
		return line;
	}

	/// <summary>Fires the heavy shot and waits until <paramref name="first"/> is hit and no bolt is still flying.</summary>
	private static async Task ShootAndAwaitLanding(ISceneRunner runner, CombatHarness harness, EnemyBase first)
	{
		AssertBool(harness.ExecuteCommand("secondary")).IsTrue();
		var tree = runner.Scene().GetTree();
		await TestFactories.AwaitPhysicsUntil(runner, () => first.HealthComponent.CurrentHealth < 1000
			&& !tree.GetNodesInGroup("projectile").OfType<Projectile>().Any(projectile => projectile.IsPhysicsProcessing()));
	}

	[TestCase]
	public void TheLoadedStackSurvivesASave()
	{
		var inventory = new Inventory { Pack = TestFactories.Load<Backpack>("res://scenes/items/backpacks/backpack_adventurer.tres") };
		inventory.TryAdd(TestFactories.Load<Item>(Bolts + "bolt_fire.tres"), 5);
		inventory.TryAdd(TestFactories.Load<Item>(Bolts + "bolt_shock.tres"), 3);
		AssertBool(inventory.Load(inventory.Items[1]).Success).IsTrue();
		var data = JsonSerializer.Deserialize<InventorySaveData>(JsonSerializer.Serialize(InventorySaveCodec.Capture(inventory)));
		var restored = InventorySaveCodec.Restore(data);
		AssertString(restored.LoadedBolts.Item.InstanceId).IsEqual(inventory.Items[1].Item.InstanceId);
		AssertInt(restored.LoadedBolts.Quantity).IsEqual(3);
	}

	private static void RemoveBolts(Inventory inventory)
	{
		foreach (var stack in inventory.Items.Where(entry => entry.Item is CrossbowBolt).ToArray()) inventory.RemoveItem(stack, stack.Quantity);
	}
}