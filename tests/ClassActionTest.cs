namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The class's own move on L, the same whatever the hands hold: the Barbarian's war cry, the Mage's protective burst, the
/// Rogue's smoke bomb and the Knight's shield charge.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class ClassActionTest
{
	private const string WarCry = "res://scenes/player/classes/actions/war_cry/war_cry_action.tres";
	private const string Burst = "res://scenes/player/classes/actions/burst/protective_burst_action.tres";
	private const string Smoke = "res://scenes/player/classes/actions/smoke/smoke_bomb_action.tres";
	private const string Charge = "res://scenes/player/classes/actions/charge/shield_charge_action.tres";
	private const string Sword = "res://scenes/items/weapons/longsword.tres";
	private const string Axe = "res://scenes/items/weapons/axe.tres";
	private const string Shield = "res://scenes/items/armor/shield/shield_wooden.tres";
	private const string Wand = "res://scenes/items/weapons/wand.tres";
	private const string RageScroll = "res://scenes/items/scrolls/scroll_rage.tres";

	/// <summary>A quiet harness whose hero has the move, with its own <paramref name="recharge"/> when given, so a test need not wait out the real one.</summary>
	private static async Task<(ISceneRunner Runner, Player Player)> Load(string action, float? recharge = null)
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		var move = TestFactories.Load<ClassAction>(action);
		if (recharge is { } seconds)
		{
			move = (ClassAction)move.Duplicate();
			move.Recharge = seconds;
		}
		harness.Player.ClassAction.Action = move;
		TestFactories.PlaceAt(harness.Player, Vector3.Zero);
		harness.Player.MovementComponent.SnapLookAtDirection(Vector3.Forward);
		return (runner, harness.Player);
	}

	/// <summary>Sturdy monsters at <paramref name="starts"/> that stand still.</summary>
	private static async Task<EnemyBase[]> Spawn(ISceneRunner runner, params Vector3[] starts)
	{
		EnemyBase[] pack = [.. starts.Select((start, i) => TestFactories.SpawnCombatMonster(runner.Scene(), start, $"Close{i}"))];
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		foreach (var monster in pack)
		{
			monster.HealthComponent.SetHealth(500, 500);
			monster.HurtBoxComponent.Awareness = null;
		}
		return pack;
	}

	/// <summary>
	/// L goes again only once its recharge has passed: neither cutting the move short nor changing what either hand holds
	/// refunds it. It costs no mana.
	/// </summary>
	[TestCase]
	public async Task TheRechargeOutlastsCuttingTheMoveShortAndChangingHands()
	{
		var (runner, player) = await Load(Burst, recharge: 1);
		using var scope = runner;
		var actions = player.ActionManager;
		player.ManaComponent.CurrentMana = 0;
		player.Stats.ManaRegenRate = 0;
		TestFactories.Equip(player, TestFactories.Load<Item>(Wand), EquipmentSlot.WeaponHand);
		AssertBool(actions.TryPerformClassAction()).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		player.ActionGate.CancelCurrent(ActionInterruptReason.NewAction);
		AssertBool(actions.TryPerformClassAction()).OverrideFailureMessage("Cutting the move short refunded it").IsFalse();
		TestFactories.Equip(player, TestFactories.Load<Item>(Axe), EquipmentSlot.WeaponHand);
		TestFactories.Equip(player, TestFactories.Load<Item>(Shield), EquipmentSlot.ShieldHand);
		AssertBool(actions.TryPerformClassAction()).OverrideFailureMessage("Changing hands refunded the move").IsFalse();
		AssertBool(actions.ClassActionSlot.IsOnCooldown).OverrideFailureMessage("The HUD shows no recharge").IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => !actions.ClassActionSlot.IsOnCooldown, 3);
		AssertBool(actions.TryPerformClassAction()).IsTrue();
	}

	/// <summary>Changing gear never cuts a class move short, not even one started the moment a swing ended.</summary>
	[TestCase(WarCry)]
	[TestCase(Burst)]
	[TestCase(Smoke)]
	[TestCase(Charge)]
	public async Task ChangingGearLeavesTheMoveRunning(string action)
	{
		var (runner, player) = await Load(action);
		using var scope = runner;
		TestFactories.Equip(player, TestFactories.Load<Item>(Sword), EquipmentSlot.WeaponHand);
		AssertBool(player.ActionManager.TryPerformPrimary()).IsTrue();
		// In the physics tick the swing ends, before the next drawn frame: at a low frame rate a held press lands there.
		bool? started = null;
		player.ActionGate.ActionReleased += _ => Callable.From(() => started ??= player.ActionManager.TryPerformClassAction()).CallDeferred();
		await TestFactories.AwaitPhysicsUntil(runner, () => started != null, 3);
		AssertBool(started == true).IsTrue();
		TestFactories.Equip(player, TestFactories.Load<Item>(Axe), EquipmentSlot.WeaponHand);
		TestFactories.Equip(player, TestFactories.Load<Item>(Shield), EquipmentSlot.ShieldHand);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(player.AttackController.IsAttacking).OverrideFailureMessage("Changing gear cut the move short").IsTrue();
		AssertBool(player.ActionManager.ClassActionSlot.IsPerformingAction).IsTrue();
	}

	/// <summary>The weapon's K waits for a class move to finish, while a dodge ends its recovery and leaves nothing of it running.</summary>
	[TestCase(WarCry)]
	[TestCase(Burst)]
	[TestCase(Smoke)]
	[TestCase(Charge)]
	public async Task OnlyADodgeCutsTheMovesRecovery(string action)
	{
		var (runner, player) = await Load(action);
		using var scope = runner;
		TestFactories.Equip(player, TestFactories.Load<Item>(Sword), EquipmentSlot.WeaponHand);
		var actions = player.ActionManager;
		AssertBool(actions.TryPerformClassAction()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => player.AttackController.Phase == ActorActionPhase.Recovery, 2);
		AssertBool(actions.TryPerformSecondary()).OverrideFailureMessage("K cut the move short").IsFalse();
		AssertBool(actions.ClassActionSlot.IsPerformingAction).IsTrue();
		AssertThat(player.DodgeComponent.TryDodge(Vector3.Right)).IsEqual(DefenseRequestResult.Success);
		AssertBool(player.AttackController.IsAttacking).OverrideFailureMessage("The interrupted move kept running").IsFalse();
		await runner.SimulateFrames(2);
		AssertBool(actions.ClassActionSlot.IsPerformingAction).IsFalse();
	}

	/// <summary>A press on L during a swing's recovery starts the move at once, but never cuts the strike itself short. An unspent shield fades with its seconds.</summary>
	[TestCase]
	public async Task TheMoveCutsAnAttacksRecoveryButNotItsStrike()
	{
		var (runner, player) = await Load(Burst);
		using var scope = runner;
		TestFactories.Equip(player, TestFactories.Load<Item>(Axe), EquipmentSlot.WeaponHand);
		AssertBool(player.ActionManager.TryPerformPrimary()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => player.AttackController.Phase == ActorActionPhase.Active, 3);
		AssertBool(player.ActionManager.TryPerformClassAction()).OverrideFailureMessage("The move cut the strike short").IsFalse();
		await TestFactories.AwaitPhysicsUntil(runner, () => player.AttackController.Phase == ActorActionPhase.Recovery, 3);
		AssertBool(player.ActionManager.TryPerformClassAction()).IsTrue();
		bool Shielded() => player.BuffController.ActiveBuffs.Any(buff => buff.Effect is WardEffect);
		await TestFactories.AwaitPhysicsUntil(runner, Shielded, 1);
		await TestFactories.AwaitPhysicsUntil(runner, () => !Shielded(), 4);
		float health = player.HealthComponent.CurrentHealth;
		player.HurtBoxComponent.ResolveDamage(new DamageContext { Amount = 5, IncomingDirection = Vector3.Back,
			Faction = DamageSourceFlags.Enemy, BypassArmor = true });
		AssertFloat(player.HealthComponent.CurrentHealth).OverrideFailureMessage("The shield outlasted its seconds").IsEqualApprox(health - 5, .01f);
	}

	/// <summary>The cry's rage hits harder, runs faster and wears tougher armor for its seconds, no number of blows staggers the hero, and a scroll's rage outlasts it without adding to it.</summary>
	[TestCase]
	public async Task RageHitsHarderRunsFasterAndIgnoresInterruptions()
	{
		var (runner, player) = await Load(WarCry);
		using var scope = runner;
		TestFactories.Equip(player, TestFactories.Load<Item>(Sword), EquipmentSlot.WeaponHand);
		TestFactories.Equip(player, TestFactories.Load<Item>(Shield), EquipmentSlot.ShieldHand);
		float damage = player.Stats.MaxDamage, speed = player.Stats.Speed, armor = player.Stats.Armor;
		AssertBool(player.ActionManager.TryPerformClassAction()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => player.Stats.Speed > speed, 1);
		AssertFloat(player.Stats.MaxDamage / damage).IsGreater(1.1f);
		AssertFloat(player.Stats.Speed / speed).IsGreater(1.1f);
		AssertFloat(player.Stats.Armor / armor).IsGreater(1.3f);
		await TestFactories.AwaitPhysicsUntil(runner, () => !player.IsPerformingAction, 2);

		player.HealthComponent.SetHealth(500, 500);
		AssertBool(player.ActionManager.TryPerformPrimary()).IsTrue();
		for (int blow = 0; blow < 4; blow++)
			player.HurtBoxComponent.ResolveDamage(new DamageContext { Amount = 50, PoiseDamage = 20, IncomingDirection = Vector3.Back,
				Faction = DamageSourceFlags.Enemy, BypassArmor = true });
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(player.ActionGate.IsStaggered).OverrideFailureMessage("Blows staggered the raging hero").IsFalse();
		AssertBool(player.AttackController.IsAttacking).OverrideFailureMessage("A hit interrupted the raging hero").IsTrue();
		AssertFloat(player.HealthComponent.CurrentHealth).IsLess(500);
		await TestFactories.AwaitPhysicsUntil(runner, () => !player.IsPerformingAction, 2);
		AssertThat(player.ActionGate.TryAcquire(ActorActionKind.ItemUse, ActorActionPhase.Active, null, out var drink)).IsEqual(ActorActionRequestResult.Success);
		player.HurtBoxComponent.ResolveDamage(new DamageContext { Amount = 10, IncomingDirection = Vector3.Back,
			Faction = DamageSourceFlags.Enemy, BypassArmor = true });
		AssertBool(player.ActionGate.IsLeaseCurrent(drink)).OverrideFailureMessage("A hit interrupted the raging hero's drink").IsTrue();
		player.ActionGate.Release(drink);

		float raging = player.Stats.MaxDamage, rush = player.Stats.Speed;
		var scroll = TestFactories.Load<ConsumableItem>(RageScroll);
		Effect.ApplyAll(((ApplySpellEffect)scroll.Spell?.Effect)?.Effects ?? scroll.Effects, player, new EffectContext(1, Random: new RandomNumberGenerator()));
		AssertFloat(player.Stats.MaxDamage).OverrideFailureMessage("The scroll's rage stacked").IsEqualApprox(raging, .01f);
		AssertFloat(player.Stats.Speed).OverrideFailureMessage("The scroll's rush stacked").IsEqualApprox(rush, .01f);
		await TestFactories.AwaitPhysicsSeconds(runner, 6);
		AssertFloat(player.Stats.Speed).OverrideFailureMessage("The scroll's rage ended with the move's").IsEqualApprox(rush, .01f);
		player.HurtBoxComponent.ResolveDamage(new DamageContext { Amount = 10, PoiseDamage = 200, IncomingDirection = Vector3.Back,
			Faction = DamageSourceFlags.Enemy, BypassArmor = true });
		AssertBool(player.ActionGate.IsStaggered).OverrideFailureMessage("A blow staggered the hero under the scroll").IsFalse();
		await TestFactories.AwaitPhysicsUntil(runner, () => Mathf.IsEqualApprox(player.Stats.Speed, speed), 11);
		AssertFloat(player.Stats.Speed).IsEqualApprox(speed, .01f);
	}

	/// <summary>
	/// The cry makes a monster near the hero stop and neither attack nor defend, without opening it to harder hits, and it
	/// fights again afterwards. Brutes, gatekeepers, ghosts, ghouls and demons never cower. From its level the cry reaches farther.
	/// </summary>
	[TestCase]
	public async Task TheWarCryMakesMonstersCowerButNotTheFearless()
	{
		var (runner, player) = await Load(WarCry, recharge: .5f);
		using var scope = runner;
		var pack = await Spawn(runner, new(0, 0, -1.6f), new(0, 0, 5.3f));
		EnemyBase[] fearless = [TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2, 0, 0), "Brute", "res://scenes/enemies/rat/giant_rat.tscn"),
			TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(-2, 0, 0), "Gatekeeper", "res://scenes/enemies/minotaur/minotaur.tscn"),
			TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(2, 0, 2), "Ghost", "res://scenes/enemies/undead/ghost.tscn"),
			TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(-2, 0, 2), "Ghoul", "res://scenes/enemies/undead/ghoul.tscn"),
			TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(0, 0, 2.5f), "Imp", "res://scenes/enemies/demon/imp.tscn")];
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		player.HurtBoxComponent.Invulnerable = true;
		var brain = pack[0].EnemyBehaviorComponent;
		brain.SetAction(EnemyAction.None);
		brain.SetTarget(player);
		player.Stats.SetLevel(7);
		brain.AIEnabled = true;
		await TestFactories.AwaitPhysicsUntil(runner, () => pack[0].AttackController.IsAttacking, 8);
		AssertBool(player.ActionManager.TryPerformClassAction()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => brain.IsCowering, 2);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(TestFactories.IsMarked(pack[0]) || pack[0].HurtBoxComponent.IsVulnerable).OverrideFailureMessage("Cowering opened the monster to harder hits").IsFalse();
		AssertBool(pack[1].BuffController.HasState(ActorState.Cowering)).OverrideFailureMessage("The cry reached farther a level early").IsFalse();
		foreach (var monster in fearless)
			AssertBool(monster.BuffController.HasState(ActorState.Cowering)).OverrideFailureMessage($"{monster.Name} cowered").IsFalse();

		Vector3 before = pack[0].GlobalPosition;
		bool fought = false;
		float cowered = 0;
		await TestFactories.AwaitPhysicsUntil(runner, () =>
		{
			fought |= brain.IsCowering && (pack[0].AttackController.IsAttacking || pack[0].ActionGate.IsBusy);
			if (brain.IsCowering) cowered += 1 / 60f;
			return !brain.IsCowering;
		}, 5);
		AssertBool(fought).OverrideFailureMessage("A monster acted while cowering").IsFalse();
		AssertFloat(cowered).IsGreater(1.5f);
		AssertFloat(pack[0].GlobalPosition.HorizontalDistanceTo(before)).OverrideFailureMessage("The cowering monster moved").IsLess(.1f);
		await TestFactories.AwaitPhysicsUntil(runner, () => pack[0].AttackController.IsAttacking, 8);
		AssertBool(pack[0].AttackController.IsAttacking).OverrideFailureMessage("The monster never fought again").IsTrue();

		player.Stats.SetLevel(8);
		await TestFactories.AwaitPhysicsUntil(runner, () => !player.ActionManager.ClassActionSlot.IsOnCooldown && !player.IsPerformingAction, 3);
		AssertBool(player.ActionManager.TryPerformClassAction()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => pack[1].BuffController.HasState(ActorState.Cowering), 1);
		AssertBool(pack[1].BuffController.HasState(ActorState.Cowering)).OverrideFailureMessage("The greater cry reached no farther").IsTrue();
	}

	/// <summary>
	/// From its last level every kill keeps the hero raging a second longer, up to four seconds a cry, and a saved rage goes
	/// on with what its kills may still add. The hero stays steadfast for as long.
	/// </summary>
	[TestCase]
	public async Task KillsProlongTheRageOfAnExperiencedBarbarian()
	{
		var (runner, player) = await Load(WarCry, recharge: .5f);
		using var scope = runner;

		double Left(System.Func<LastingEffect, bool> which) =>
			player.BuffController.ActiveBuffs.Where(buff => which(buff.Effect)).Select(buff => buff.RemainingDuration).DefaultIfEmpty(0).Max();
		(double Rage, double Steadfast) Clocks() => (Left(effect => effect is StatChange), Left(effect => effect is StateEffect { State: ActorState.Steadfast }));
		// What the kills added to both clocks, all in one frame.
		async Task<(double Rage, double Steadfast)> Kill(int count)
		{
			var victims = await Spawn(runner, [.. Enumerable.Range(0, count).Select(i => new Vector3(i * 1.5f - 3, 0, -8))]);
			var before = Clocks();
			foreach (var victim in victims)
				victim.HurtBoxComponent.ResolveDamage(new DamageContext { Amount = 9999, OwnerNode = player, SourceNode = player, IncomingDirection = Vector3.Forward,
					Faction = DamageSourceFlags.Player, BypassArmor = true });
			AssertBool(victims.All(victim => victim.IsDead)).IsTrue();
			var after = Clocks();
			return (after.Rage - before.Rage, after.Steadfast - before.Steadfast);
		}
		async Task Cry(int level)
		{
			player.Stats.SetLevel(level);
			player.BuffController.ClearBuffs();
			await TestFactories.AwaitPhysicsUntil(runner, () => !player.ActionManager.ClassActionSlot.IsOnCooldown && !player.IsPerformingAction, 3);
			AssertBool(player.ActionManager.TryPerformClassAction()).IsTrue();
			await TestFactories.AwaitPhysicsUntil(runner, () => Clocks().Rage > 0, 1);
		}

		await Cry(15);
		AssertThat(await Kill(1)).OverrideFailureMessage("A kill prolonged the rage a level early").IsEqual((0d, 0d));
		await Cry(16);
		var first = await Kill(1);
		AssertFloat(first.Rage).IsEqualApprox(1, .001);
		AssertFloat(first.Steadfast).IsEqualApprox(1, .001);

		var saved = System.Text.Json.JsonSerializer.Deserialize<PlayerSaveData>(System.Text.Json.JsonSerializer.Serialize(PlayerSaveCodec.Capture(player, false)));
		double left = Clocks().Rage;
		PlayerSaveCodec.Apply(player, saved);
		AssertFloat(Clocks().Rage).IsEqualApprox(left, .001);
		var rest = await Kill(5);
		AssertFloat(rest.Rage).OverrideFailureMessage("A saved rage forgot how much its kills may add").IsEqualApprox(3, .001);
		AssertFloat(rest.Steadfast).IsEqualApprox(3, .001);
	}

	/// <summary>
	/// The burst throws back whatever stands around the Mage, in front or behind, without hurting it, and the shield it
	/// leaves takes damage for the Mage until it is spent or its seconds are up.
	/// </summary>
	[TestCase]
	public async Task TheProtectiveBurstThrowsEverythingBackAndShieldsTheMage()
	{
		var (runner, player) = await Load(Burst);
		using var scope = runner;
		Vector3[] starts = [new(0, 0, -1.4f), new(0, 0, 1.4f), new(6, 0, 0)];
		var pack = await Spawn(runner, starts);
		AssertBool(player.ActionManager.TryPerformClassAction()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => pack[0].MovementComponent.IsPushed, 1);
		await TestFactories.AwaitPhysicsUntil(runner, () => pack.All(monster => !monster.MovementComponent.IsPushed), 2);
		AssertFloat(pack[0].GlobalPosition.Z).IsLess(-4f);
		AssertFloat(pack[1].GlobalPosition.Z).IsGreater(4f);
		AssertFloat(pack[2].GlobalPosition.HorizontalDistanceTo(starts[2])).IsLess(.1f);
		AssertFloat(pack[0].HealthComponent.CurrentHealth).IsEqual(500);

		player.HealthComponent.SetHealth(100, player.HealthComponent.MaxHealth);
		var hit = new DamageContext { Amount = 1, IncomingDirection = Vector3.Back, Faction = DamageSourceFlags.Enemy, BypassArmor = true };
		AssertInt((int)player.HurtBoxComponent.ResolveDamage(in hit).Outcome).IsEqual((int)DamageOutcome.Absorbed);
		AssertFloat(player.HealthComponent.CurrentHealth).IsEqual(100);
		var heavy = hit with { Amount = player.HealthComponent.MaxHealth * .1f + 9 };
		player.HurtBoxComponent.ResolveDamage(in heavy);
		AssertFloat(player.HealthComponent.CurrentHealth).IsEqualApprox(90, .01f);
		// The spent shield stops nothing more, not even a spell without damage in the same moment.
		var frost = new StateEffect { State = ActorState.Slowed, Seconds = 1 };
		player.HurtBoxComponent.ResolveDamage(hit with { Amount = 0, Payload = new ContactPayload([frost]) });
		AssertBool(player.BuffController.HasState(ActorState.Slowed)).OverrideFailureMessage("A spent shield still stopped a spell").IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(player.BuffController.ActiveBuffs.Any(buff => buff.Effect is WardEffect)).OverrideFailureMessage("A spent shield still shows").IsFalse();
	}

	/// <summary>
	/// A monster in the smoke wanders and cannot attack, and every hit on it lands half again as hard; one outside carries
	/// on, and both fight again once the smoke has gone. A gatekeeper keeps fighting, but stands open too.
	/// </summary>
	[TestCase]
	public async Task SmokeDisorientsWhatStandsInItAndOnlyOpensAGatekeeper()
	{
		var (runner, player) = await Load(Smoke);
		using var scope = runner;
		var pack = await Spawn(runner, new(0, 0, -1.4f), new(0, 0, -7));
		var gatekeeper = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(1.6f, 0, .6f), "Gatekeeper", "res://scenes/enemies/minotaur/minotaur.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		foreach (var monster in pack) monster.EnemyBehaviorComponent.SetAction(EnemyAction.None);
		gatekeeper.EnemyBehaviorComponent.SetAction(EnemyAction.None);
		player.HurtBoxComponent.Invulnerable = true;
		AssertBool(player.ActionManager.TryPerformClassAction()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => pack[0].BuffController.HasState(ActorState.Confused), 1);
		await TestFactories.AwaitPhysicsFrames(runner, 1);
		pack[0].EnemyBehaviorComponent.SetTarget(player);
		pack[0].EnemyBehaviorComponent.AIEnabled = true;
		AssertBool(pack[0].EnemyBehaviorComponent.IsDisoriented).IsTrue();
		AssertBool(TestFactories.IsMarked(pack[0])).IsTrue();
		AssertBool(TestFactories.IsMarked(gatekeeper)).IsTrue();
		AssertBool(gatekeeper.BuffController.HasState(ActorState.Confused)).IsFalse();
		AssertBool(TestFactories.IsMarked(pack[1])).IsFalse();

		Vector3 before = pack[0].GlobalPosition;
		bool attacked = false, moved = false;
		await TestFactories.AwaitPhysicsUntil(runner, () =>
		{
			attacked |= pack[0].BuffController.HasState(ActorState.Confused) && pack[0].AttackController.IsAttacking;
			moved |= pack[0].GlobalPosition.HorizontalDistanceTo(before) > .2f;
			return !pack[0].EnemyBehaviorComponent.IsDisoriented;
		}, 5);
		AssertBool(attacked).OverrideFailureMessage("A monster attacked while disoriented").IsFalse();
		AssertBool(moved).OverrideFailureMessage("The disoriented monster stood still").IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => pack[0].AttackController.IsAttacking, 8);
		AssertBool(pack[0].AttackController.IsAttacking).OverrideFailureMessage("The monster never fought again").IsTrue();
	}

	/// <summary>
	/// From its level the burst wounds what it throws back, and at the next it reaches, throws and wounds more. The shield
	/// it leaves stays the same.
	/// </summary>
	[TestCase]
	public async Task TheProtectiveBurstExplodesAndThenGrowsWithTheHerosLevel()
	{
		var (runner, player) = await Load(Burst, recharge: .5f);
		using var scope = runner;
		TestFactories.Equip(player, TestFactories.Load<Item>(Wand), EquipmentSlot.WeaponHand);
		var pack = await Spawn(runner, new(0, 0, -1.4f), new(0, 0, 4));

		async Task<(float Lost, float Thrown, float FarLost)> BurstAt(int level)
		{
			player.Stats.SetLevel(level);
			await TestFactories.AwaitPhysicsUntil(runner, () => !player.ActionManager.ClassActionSlot.IsOnCooldown && !player.IsPerformingAction, 3);
			TestFactories.PlaceAt(pack[0], new Vector3(0, 0, -1.4f));
			TestFactories.PlaceAt(pack[1], new Vector3(0, 0, 4));
			foreach (var monster in pack) monster.HealthComponent.SetHealth(500, 500);
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			AssertBool(player.ActionManager.TryPerformClassAction()).IsTrue();
			await TestFactories.AwaitPhysicsUntil(runner, () => pack[0].MovementComponent.IsPushed, 1);
			await TestFactories.AwaitPhysicsUntil(runner, () => pack.All(monster => !monster.MovementComponent.IsPushed), 2);
			AssertBool(player.BuffController.ActiveBuffs.Any(buff => buff.Effect is WardEffect)).IsTrue();
			return (500 - pack[0].HealthComponent.CurrentHealth, -1.4f - pack[0].GlobalPosition.Z, 500 - pack[1].HealthComponent.CurrentHealth);
		}

		var before = await BurstAt(7);
		AssertFloat(before.Lost).OverrideFailureMessage("The burst wounded a level early").IsEqual(0);
		var second = await BurstAt(8);
		AssertFloat(second.Lost).OverrideFailureMessage("The burst never exploded").IsGreater(0);
		AssertFloat(second.Thrown).IsEqualApprox(before.Thrown, .3f);
		AssertFloat(second.FarLost).IsEqual(0);
		var third = await BurstAt(16);
		AssertFloat(third.FarLost).OverrideFailureMessage("The grown burst reached no farther").IsGreater(0);
		AssertFloat(third.Thrown).IsGreater(second.Thrown + .5f);
	}

	/// <summary>
	/// From its level the smoke poisons what stands in it, a gatekeeper too, and the poison lingers after it clears; at the
	/// next the cloud reaches farther. The hero in the middle of it takes nothing.
	/// </summary>
	[TestCase]
	public async Task TheSmokeTurnsToPoisonAndThenSpreadsWithTheHerosLevel()
	{
		var (runner, player) = await Load(Smoke, recharge: .5f);
		using var scope = runner;
		TestFactories.Equip(player, TestFactories.Load<Item>(Sword), EquipmentSlot.WeaponHand);
		var near = (await Spawn(runner, new Vector3(0, 0, -1.4f)))[0];
		var far = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(0, 0, 3.2f), "Far");
		var gatekeeper = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(1.6f, 0, .6f), "Gatekeeper", "res://scenes/enemies/minotaur/minotaur.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		EnemyBase[] all = [near, far, gatekeeper];
		// The stand-ins are skeletons, which poison never touches.
		foreach (var monster in all) monster.HurtBoxComponent.SetResistance(DamageElement.Poison, 0);

		async Task<float[]> SmokeAt(int level)
		{
			player.Stats.SetLevel(level);
			await TestFactories.AwaitPhysicsUntil(runner, () => !player.ActionManager.ClassActionSlot.IsOnCooldown && !player.IsPerformingAction, 3);
			TestFactories.PlaceAt(near, new Vector3(0, 0, -1.4f));
			TestFactories.PlaceAt(far, new Vector3(0, 0, 3.2f));
			foreach (var monster in all) monster.HealthComponent.SetHealth(2000, 2000);
			player.HealthComponent.SetHealth(100, 100);
			AssertBool(player.ActionManager.TryPerformClassAction()).IsTrue();
			await TestFactories.AwaitPhysicsSeconds(runner, 7.5f);
			AssertFloat(player.HealthComponent.CurrentHealth).IsGreaterEqual(100);
			AssertBool(player.BuffController.ActiveBuffs.Any(buff => buff.Effect is HealthOverTime)).IsFalse();
			return [.. all.Select(monster => 2000 - monster.HealthComponent.CurrentHealth)];
		}

		AssertFloat((await SmokeAt(7)).Sum()).OverrideFailureMessage("The smoke poisoned a level early").IsEqual(0);
		float[] second = await SmokeAt(8);
		AssertFloat(second[0]).IsGreater(0);
		AssertFloat(second[1]).IsEqual(0);
		AssertFloat(second[2]).OverrideFailureMessage("The gatekeeper was not poisoned").IsGreater(0);
		AssertFloat((await SmokeAt(16))[1]).OverrideFailureMessage("The grown cloud reached no farther").IsGreater(0);
	}

	/// <summary>Reaching a stage tells the player once, however many levels one kill brings; no other level says anything.</summary>
	[TestCase]
	public async Task ReachingAStageAnnouncesTheMovesUpgradeOnce()
	{
		var (runner, player) = await Load(Smoke);
		using var scope = runner;
		var lines = new System.Collections.Generic.List<string>();
		void OnUpgraded(string line) => lines.Add(line);
		SignalBus.Instance.ClassMoveUpgraded += OnUpgraded;
		try
		{
			player.Stats.SetLevel(6);
			player.Stats.LevelUp();
			AssertInt(lines.Count).IsEqual(0);
			player.Stats.LevelUp();
			AssertInt(lines.Count).IsEqual(1);
			player.Stats.AddXp(player.Stats.Leveling.XpToReach(17) - player.Stats.Xp);
			AssertInt(player.Stats.XpLevel).IsEqual(17);
			AssertInt(lines.Distinct().Count()).IsEqual(2);
			AssertInt(lines.Count).IsEqual(2);
		}
		finally { SignalBus.Instance.ClassMoveUpgraded -= OnUpgraded; }
	}

	/// <summary>
	/// The charge runs about five metres in full armor, striking all before it once and throwing each to its own side, open
	/// to the next blow; neither a hit nor a weapon swap on the way stops it, and what stands behind the Knight is spared.
	/// </summary>
	[TestCase]
	public async Task TheChargeThrowsEverythingBeforeItToTheSide()
	{
		var (runner, player) = await Load(Charge);
		using var scope = runner;
		TestFactories.Equip(player, TestFactories.Load<Item>(Sword), EquipmentSlot.WeaponHand);
		var pack = await Spawn(runner, new(-.6f, 0, -2.5f), new(.6f, 0, -4), new(0, 0, 2.5f));
		AssertBool(player.ActionManager.TryPerformClassAction()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => player.AttackController.IsTravelling, 1);
		TestFactories.Equip(player, TestFactories.Load<Item>(Axe), EquipmentSlot.WeaponHand);
		player.HurtBoxComponent.ResolveDamage(new DamageContext { Amount = 20, IncomingDirection = Vector3.Back, Faction = DamageSourceFlags.Enemy });
		await TestFactories.AwaitPhysicsUntil(runner, () => !player.IsPerformingAction, 2);
		AssertFloat(player.GlobalPosition.Z).IsBetween(-5.6f, -4.2f);
		AssertFloat(Mathf.Abs(player.GlobalPosition.X)).IsLess(.5f);
		AssertBool(TestFactories.IsMarked(pack[0]) && TestFactories.IsMarked(pack[1])).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => pack.All(monster => !monster.MovementComponent.IsPushed), 2);
		AssertFloat(pack[0].GlobalPosition.X).IsLess(-2f);
		AssertFloat(pack[1].GlobalPosition.X).IsGreater(2f);
		AssertFloat(pack[0].HealthComponent.CurrentHealth).IsLess(500);
		AssertFloat(pack[2].HealthComponent.CurrentHealth).IsEqual(500);
	}

	/// <summary>A monster whose swing has committed is thrown out of it and does not stop the charge, while an uninterruptible one holds its ground.</summary>
	[TestCase]
	public async Task TheChargeRunsThroughACommittedSwingButNotAnUninterruptibleOne()
	{
		var (runner, player) = await Load(Charge, recharge: .5f);
		using var scope = runner;
		TestFactories.Equip(player, TestFactories.Load<Item>(Sword), EquipmentSlot.WeaponHand);
		var monster = (await Spawn(runner, new Vector3(0, 0, -2)))[0];
		monster.HurtBoxComponent.Poise = null; // only the throw may end the swing, not a poise break

		async Task<(bool SwingEnded, float Run)> Rush(bool unstoppable)
		{
			await TestFactories.AwaitPhysicsUntil(runner, () => !player.ActionManager.ClassActionSlot.IsOnCooldown && !player.IsPerformingAction
				&& !monster.MovementComponent.IsPushed && !monster.ActionGate.IsBusy, 5);
			TestFactories.PlaceAt(player, Vector3.Zero);
			player.MovementComponent.SnapLookAtDirection(Vector3.Forward);
			TestFactories.PlaceAt(monster, new Vector3(0, 0, -2));
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			monster.ActionGate.TryAcquire(ActorActionKind.PrimaryAttack, ActorActionPhase.WindUp, null, out var swing);
			monster.ActionGate.ReportHyperArmor(swing, armored: true, unstoppable);
			AssertBool(player.ActionManager.TryPerformClassAction()).IsTrue();
			await TestFactories.AwaitPhysicsUntil(runner, () => player.AttackController.IsTravelling, 1);
			await TestFactories.AwaitPhysicsUntil(runner, () => !player.IsPerformingAction, 3);
			return (!monster.ActionGate.IsLeaseCurrent(swing), -player.GlobalPosition.Z);
		}

		var (ended, run) = await Rush(unstoppable: false);
		AssertBool(ended).OverrideFailureMessage("The charge did not end the committed swing").IsTrue();
		AssertFloat(run).IsGreater(4.2f);
		(ended, run) = await Rush(unstoppable: true);
		AssertBool(ended).OverrideFailureMessage("The charge ended an uninterruptible attack").IsFalse();
		AssertFloat(run).IsLess(3);
	}

	/// <summary>
	/// The charge runs farther from its first upgrade, and from the next it also stuns what it throws, which still flies
	/// aside, and shakes a gatekeeper's poise harder; a gatekeeper is never stunned.
	/// </summary>
	[TestCase]
	public async Task TheChargeRunsFartherAndThenStunsWithTheHerosLevel()
	{
		var (runner, player) = await Load(Charge, recharge: .5f);
		using var scope = runner;
		TestFactories.Equip(player, TestFactories.Load<Item>(Sword), EquipmentSlot.WeaponHand);
		var monster = (await Spawn(runner, new Vector3(.6f, 0, -2.5f)))[0];
		var gatekeeper = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(8, 0, 4), "Gatekeeper", "res://scenes/enemies/minotaur/minotaur.tscn");
		gatekeeper.HurtBoxComponent.Awareness = null;
		await TestFactories.AwaitPhysicsFrames(runner, 2);

		async Task Rush(int level, EnemyBase target, Vector3 spot)
		{
			player.Stats.SetLevel(level);
			await TestFactories.AwaitPhysicsUntil(runner, () => !player.ActionManager.ClassActionSlot.IsOnCooldown && !player.IsPerformingAction, 3);
			TestFactories.PlaceAt(player, Vector3.Zero);
			player.MovementComponent.SnapLookAtDirection(Vector3.Forward);
			TestFactories.PlaceAt(target, spot);
			target.HealthComponent.SetHealth(5000, 5000);
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			AssertBool(player.ActionManager.TryPerformClassAction()).IsTrue();
			await TestFactories.AwaitPhysicsUntil(runner, () => target.HealthComponent.CurrentHealth < 5000, 2);
		}

		async Task<(float Run, bool Stunned, float Thrown)> ChargeAt(int level)
		{
			await Rush(level, monster, new Vector3(.6f, 0, -2.5f));
			bool stunned = monster.BuffController.HasState(ActorState.Stunned);
			await TestFactories.AwaitPhysicsUntil(runner, () => !player.IsPerformingAction, 2);
			float run = -player.GlobalPosition.Z;
			await TestFactories.AwaitPhysicsUntil(runner, () => !monster.MovementComponent.IsPushed, 2);
			float thrown = monster.GlobalPosition.X - .6f;
			await TestFactories.AwaitPhysicsUntil(runner, () => !monster.BuffController.HasState(ActorState.Stunned), 2);
			return (run, stunned, thrown);
		}

		var first = await ChargeAt(7);
		var second = await ChargeAt(8);
		AssertFloat(second.Run).OverrideFailureMessage("The charge ran no farther").IsBetween(first.Run + 1.2f, first.Run + 1.8f);
		AssertBool(first.Stunned || (await ChargeAt(15)).Stunned).OverrideFailureMessage("The charge stunned a level early").IsFalse();
		var third = await ChargeAt(16);
		AssertBool(third.Stunned).IsTrue();
		AssertFloat(third.Thrown).IsEqualApprox(first.Thrown, .3f);

		TestFactories.PlaceAt(monster, new Vector3(-8, 0, 4));
		async Task<float> PoiseLostAt(int level)
		{
			gatekeeper.HurtBoxComponent.Poise.Restore();
			float before = gatekeeper.HurtBoxComponent.Poise.Current;
			await Rush(level, gatekeeper, new Vector3(0, 0, -4));
			AssertBool(gatekeeper.BuffController.HasState(ActorState.Stunned)).IsFalse();
			return before - gatekeeper.HurtBoxComponent.Poise.Current;
		}
		float lost = await PoiseLostAt(8);
		float more = await PoiseLostAt(16);
		AssertFloat(more).OverrideFailureMessage($"Poise lost: {lost} before, {more} now").IsGreater(lost + 10);
	}

	[TestCase]
	public async Task BloodthirstChargesOnceThroughACrowd()
	{
		var (runner, player) = await Load(Charge);
		using var scope = runner;
		TestFactories.Equip(player, TestFactories.Load<Item>(Sword), EquipmentSlot.WeaponHand);
		player.Inventory.EquippedWeapon.Curse = TestFactories.Load<CurseProfile>("res://scenes/items/curse_profiles/bloodthirst.tres");
		var pack = await Spawn(runner, new(-.6f, 0, -2.5f), new(.6f, 0, -4));
		var health = player.HealthComponent;
		float before = health.CurrentHealth;
		AssertBool(player.ActionManager.TryPerformClassAction()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => !player.IsPerformingAction, 2);
		AssertBool(pack.All(enemy => enemy.HealthComponent.CurrentHealth < 500)).IsTrue();
		AssertFloat(health.CurrentHealth).IsEqualApprox(before - health.MaxHealth * .005f, .001f);
	}

	/// <summary>A wall ends the charge, and so does a gatekeeper, which is hit but not thrown.</summary>
	[TestCase]
	public async Task TheChargeEndsAtAWallAndAtAGatekeeper()
	{
		var (runner, player) = await Load(Charge, recharge: .5f);
		using var scope = runner;
		var wall = TestFactories.Box(new Vector3(0, 1, -3), new Vector3(4, 3, .4f), 1);
		runner.Scene().AddChild(wall);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(player.ActionManager.TryPerformClassAction()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => player.AttackController.IsTravelling, 1);
		float seconds = 0;
		while (player.AttackController.IsTravelling) { await TestFactories.AwaitPhysicsFrames(runner, 1); seconds += 1 / 60f; }
		AssertFloat(player.GlobalPosition.Z).IsGreater(-2.8f);
		AssertFloat(seconds).IsLess(.42f);
		wall.Free();

		await TestFactories.AwaitPhysicsUntil(runner, () => !player.ActionManager.ClassActionSlot.IsOnCooldown, 3);
		TestFactories.PlaceAt(player, Vector3.Zero);
		player.MovementComponent.SnapLookAtDirection(Vector3.Forward);
		var gatekeeper = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(0, 0, -4), "Gatekeeper", "res://scenes/enemies/minotaur/minotaur.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 5);
		Vector3 stand = gatekeeper.GlobalPosition;
		float health = gatekeeper.HealthComponent.CurrentHealth;
		AssertBool(player.ActionManager.TryPerformClassAction()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => player.IsPerformingAction == false, 2);
		AssertFloat(gatekeeper.HealthComponent.CurrentHealth).IsLess(health);
		AssertFloat(gatekeeper.GlobalPosition.HorizontalDistanceTo(stand)).IsLess(.2f);
		AssertFloat(player.GlobalPosition.HorizontalDistanceTo(stand)).IsBetween(.8f, 2.2f);
	}
}