namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// What the off-hand action (L) does: the off hand decides, unless the main hand takes both. A shield or an off-hand weapon
/// guards, as a two-handed melee weapon does; an empty off hand shoves, and a shield bashes from inside its guard.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class OffhandActionTest
{
	private const string Sword = "res://scenes/items/weapons/longsword.tres";
	private const string Shield = "res://scenes/items/armor/shield/shield_wooden.tres";
	private const string Wand = "res://scenes/items/weapons/wand.tres";
	private const string Staff = "res://scenes/items/weapons/staff.tres";
	private const string Crossbow = "res://scenes/items/weapons/crossbow.tres";
	private const string DoubleAxe = "res://scenes/items/weapons/double_axe.tres";

	/// <summary>
	/// Two swords guard, as a wand behind a shield and a two-handed axe do; with the off hand empty, a staff, a wand, a
	/// crossbow, a sword and bare hands alike shove a close pair of monsters at least 2.5 m back, and cannot shove again
	/// until the shove's recharge has passed, which changing weapons does not refund.
	/// </summary>
	[TestCase]
	public async Task AnOffHandWeaponOrShieldGuardsAndAnEmptyOffHandShovesAClosePackBack()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var player = harness.Player;
		player.MovementComponent.SetPhysicsProcess(false);
		player.GlobalPosition = Vector3.Zero;
		// A short recharge keeps the round of weapons quick; it still outlasts the pushed pack's slide.
		player.AttackController.ShoveCooldown = 1.5f;
		Item sword = TestFactories.Load<Item>(Sword), wand = TestFactories.Load<Item>(Wand);

		void Wield(Item main, Item offhand = null)
		{
			foreach (var held in new[] { EquipmentSlot.WeaponHand, EquipmentSlot.ShieldHand }
				.Select(hand => player.Inventory.EquippedItems[hand]).Where(slot => slot != null).Distinct().ToArray())
				player.Inventory.Unequip(held);
			if (main != null) TestFactories.Equip(player, main, EquipmentSlot.WeaponHand);
			if (offhand != null) TestFactories.Equip(player, offhand, EquipmentSlot.ShieldHand);
		}
		bool Guards()
		{
			bool raised = player.GuardComponent.TryBeginGuard(Vector3.Forward) == DefenseRequestResult.Success;
			player.GuardComponent.EndGuard(immediate: true);
			return raised;
		}

		Wield(sword, sword);
		AssertBool(Guards()).IsTrue();
		Wield(wand, TestFactories.Load<Item>(Shield));
		AssertBool(Guards()).IsTrue();
		Wield(TestFactories.Load<Item>(DoubleAxe));
		AssertBool(Guards()).IsTrue();

		Vector3[] starts = [new(-1, 0, -1.3f), new(1, 0, -1.3f)];
		EnemyBase[] pack = [.. starts.Select((start, i) => TestFactories.SpawnCombatMonster(runner.Scene(), start, $"Close{i}"))];
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		foreach (var monster in pack)
		{
			monster.HealthComponent.SetHealth(500, 500);
			monster.HurtBoxComponent.Awareness = null;
		}

		foreach (Item main in new[] { TestFactories.Load<Item>(Staff), wand, TestFactories.Load<Item>(Crossbow), sword, null })
		{
			Wield(main);
			AssertBool(Guards()).IsFalse();
			await TestFactories.AwaitPhysicsUntil(runner, () => !player.ActionManager.OffhandActionSlot.IsOnCooldown, 3);
			for (int i = 0; i < pack.Length; i++) TestFactories.PlaceAt(pack[i], starts[i]);
			await TestFactories.AwaitPhysicsFrames(runner, 2);

			AssertBool(player.ActionManager.TryPerformOffhand()).IsTrue();
			float Shoved(int i) => pack[i].GlobalPosition.HorizontalDistanceTo(starts[i]);
			await TestFactories.AwaitPhysicsUntil(runner, () => Enumerable.Range(0, pack.Length).All(i => Shoved(i) >= 2.5f), 2);
			AssertBool(Enumerable.Range(0, pack.Length).All(i => Shoved(i) >= 2.5f))
				.OverrideFailureMessage($"{main?.Name ?? "Bare hands"} shoved {string.Join(", ", Enumerable.Range(0, pack.Length).Select(Shoved))} m").IsTrue();

			await TestFactories.AwaitPhysicsUntil(runner, () => !player.AttackController.IsAttacking
				&& pack.All(monster => !monster.MovementComponent.IsPushed), 2);
			AssertBool(player.ActionManager.TryPerformOffhand()).IsFalse();
		}
	}
	/// <summary>
	/// A shield bashes as its guard rises: the press raises the guard and pushes a close pack at least 2.5 m back while the
	/// guard stays up. A press during the recharge only guards, holding the guard through the recharge never bashes, and
	/// the next fresh press after it bashes again. A press made just before the recharge ends, while the guard is still
	/// lowering, raises the guard once it can but does not bash, though the recharge has run out by then.
	/// </summary>
	[TestCase]
	public async Task AShieldBashesFromItsRaisedGuardOnAFreshPressOnly()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var player = harness.Player;
		player.MovementComponent.SetPhysicsProcess(false);
		player.GlobalPosition = Vector3.Zero;
		player.InputController.SetPhysicsProcess(true);
		TestFactories.Equip(player, TestFactories.Load<Item>(Sword), EquipmentSlot.WeaponHand);
		TestFactories.Equip(player, TestFactories.Load<Item>(Shield), EquipmentSlot.ShieldHand);

		Vector3[] starts = [new(-1, 0, -1.3f), new(1, 0, -1.3f)];
		EnemyBase[] pack = [.. starts.Select((start, i) => TestFactories.SpawnCombatMonster(runner.Scene(), start, $"Close{i}"))];
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		foreach (var monster in pack)
		{
			monster.HealthComponent.SetHealth(500, 500);
			monster.HurtBoxComponent.Awareness = null;
		}
		var guard = player.GuardComponent;
		var input = player.InputController;
		bool pushed = false, guardedWhileBashing = false;
		bool Watch()
		{
			pushed |= pack.Any(monster => monster.MovementComponent.IsPushed);
			guardedWhileBashing |= guard.IsGuarding && player.AttackController.IsAttacking;
			return pushed;
		}
		async Task Hold(float seconds)
		{
			for (int frame = 0; frame < seconds * Engine.PhysicsTicksPerSecond; frame++)
			{
				Watch();
				await TestFactories.AwaitPhysicsFrames(runner, 1);
			}
		}
		async Task Press()
		{
			for (int i = 0; i < pack.Length; i++) TestFactories.PlaceAt(pack[i], starts[i]);
			pushed = false;
			input.SetGuardIntent(true);
			input.PushIntent(PlayerIntent.Offhand);
			await TestFactories.AwaitPhysicsUntil(runner, () => guard.IsGuarding, 1);
		}
		async Task Release()
		{
			input.SetGuardIntent(false);
			await TestFactories.AwaitPhysicsUntil(runner, () => !guard.IsGuarding && !guard.IsGuardRecovering && !player.AttackController.IsAttacking, 2);
		}
		float Shoved(int i) => pack[i].GlobalPosition.HorizontalDistanceTo(starts[i]);

		await Press();
		await TestFactories.AwaitPhysicsUntil(runner, () => Watch() && Enumerable.Range(0, pack.Length).All(i => Shoved(i) >= 2.5f), 2);
		AssertBool(Enumerable.Range(0, pack.Length).All(i => Shoved(i) >= 2.5f))
			.OverrideFailureMessage($"The bash shoved {string.Join(", ", Enumerable.Range(0, pack.Length).Select(Shoved))} m").IsTrue();
		AssertBool(guardedWhileBashing).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => !player.AttackController.IsAttacking, 2);
		AssertBool(guard.IsGuarding).IsTrue();

		await Release();
		await TestFactories.AwaitPhysicsUntil(runner, () => pack.All(monster => !monster.MovementComponent.IsPushed), 2);
		await Press();
		await TestFactories.AwaitPhysicsUntil(runner, () => !Watch() && !player.ActionManager.OffhandActionSlot.IsOnCooldown || pushed, 5);
		await Hold(0.5f);
		AssertBool(pushed).OverrideFailureMessage("A press during the recharge, or holding through it, bashed").IsFalse();
		AssertBool(guard.IsGuarding).IsTrue();

		await Release();
		await Press();
		await Hold(1);
		AssertBool(pushed).OverrideFailureMessage("The first fresh press after the recharge did not bash").IsTrue();

		await TestFactories.AwaitPhysicsUntil(runner, () => player.AttackController.ShoveRechargeRemaining < 0.1, 6);
		input.SetGuardIntent(false);
		await TestFactories.AwaitPhysicsUntil(runner, () => guard.IsGuardRecovering, 1);
		AssertBool(player.AttackController.ShoveRechargeRemaining > 0 && guard.IsGuardRecovering).IsTrue();
		await Press();
		await Hold(0.5f);
		AssertBool(pushed).OverrideFailureMessage("A press during the recharge bashed once the guard rose after it").IsFalse();
		AssertBool(player.AttackController.ShoveRechargeRemaining <= 0 && guard.IsGuarding).IsTrue();
	}
	/// <summary>
	/// A bash ends with the guard it rides on: a dodge or a stagger that breaks the guard stops it at once and plays its own
	/// motion in its place, and lowering the guard (focus loss, the pause) stops it before it lands. A hit the guard
	/// catches meanwhile plays the guard's reaction while the bash still lands. The harness's L press bashes as the key does.
	/// </summary>
	[TestCase]
	public async Task ABashEndsWithItsGuard()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var player = harness.Player;
		player.GlobalPosition = Vector3.Zero;
		player.InputController.SetPhysicsProcess(true);
		TestFactories.Equip(player, TestFactories.Load<Item>(Sword), EquipmentSlot.WeaponHand);
		TestFactories.Equip(player, TestFactories.Load<Item>(Shield), EquipmentSlot.ShieldHand);
		// The recharge is not what this covers; a short one keeps the three bashes quick.
		player.AttackController.ShoveCooldown = 0.5f;
		var monster = TestFactories.SpawnCombatMonster(runner.Scene(), new Vector3(0, 0, -1.3f), "Close");
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		monster.HealthComponent.SetHealth(500, 500);
		monster.HurtBoxComponent.Awareness = null;
		var (input, gate, attacks) = (player.InputController, player.ActionGate, player.AttackController);
		var slot = player.ActionManager.OffhandActionSlot;
		async Task Bash()
		{
			input.SetGuardIntent(false);
			await TestFactories.AwaitPhysicsUntil(runner, () => !slot.IsOnCooldown && gate.CurrentKind == ActorActionKind.None, 8);
			TestFactories.PlaceAt(player, Vector3.Zero);
			TestFactories.PlaceAt(monster, new Vector3(0, 0, -1.3f));
			player.MovementComponent.FaceDirection(Vector3.Forward);
			input.SetGuardIntent(true);
			input.PushIntent(PlayerIntent.Offhand);
			await TestFactories.AwaitPhysicsUntil(runner, () => attacks.IsAttacking, 1);
		}

		TestFactories.PlaceAt(player, Vector3.Zero);
		player.MovementComponent.FaceDirection(Vector3.Forward);
		await TestFactories.AwaitPhysicsFrames(runner, 1);
		AssertBool(harness.ExecuteCommand("press_offhand")).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => attacks.IsAttacking, 1);
		AssertBool(attacks.IsAttacking).OverrideFailureMessage("The harness's L press did not bash").IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		var caught = player.HurtBoxComponent.ResolveDamage(new DamageContext
		{
			Amount = 10, IncomingDirection = Vector3.Back,
			Faction = DamageSourceFlags.Enemy, DefenseTraits = AttackDefenseTraits.Guardable,
		});
		await TestFactories.AwaitPhysicsFrames(runner, 1);
		var reactions = player.GuardComponent.EffectiveDefinition.AnimationProfile;
		StringName shown = player.GetNode<AnimationPlayer>("Pivot/Character/AnimationPlayer").AssignedAnimation;
		AssertBool(shown == (caught.Outcome == DamageOutcome.Parried ? reactions.ParryClip : reactions.BlockHitClip))
			.OverrideFailureMessage($"A {caught.Outcome} hit during the bash played {shown}").IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => monster.MovementComponent.IsPushed, 1);
		AssertBool(monster.MovementComponent.IsPushed).OverrideFailureMessage("The bash did not land under the reaction").IsTrue();
		harness.ExecuteCommand("release_guard");

		await Bash();
		AssertBool(player.DodgeComponent.TryDodge(Vector3.Right) == DefenseRequestResult.Success).IsTrue();
		AssertBool(attacks.IsAttacking).OverrideFailureMessage("A dodge left the bash running").IsFalse();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(gate.CurrentKind == ActorActionKind.Dodge && attacks.AnimationComponent.IsPlaying)
			.OverrideFailureMessage("The dodge did not take over the bash's pose").IsTrue();

		await Bash();
		AssertBool(gate.TryStagger(0.5f)).IsTrue();
		AssertBool(attacks.IsAttacking).OverrideFailureMessage("A stagger left the bash running").IsFalse();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(gate.IsStaggered && attacks.AnimationComponent.IsPlaying)
			.OverrideFailureMessage("The stagger did not take over the bash's pose").IsTrue();

		await Bash();
		input.RequireFreshDefenseInput();
		await TestFactories.AwaitPhysicsFrames(runner, 1);
		AssertBool(attacks.IsAttacking).OverrideFailureMessage("Lowering the guard left the bash running").IsFalse();
		bool pushed = false;
		for (int frame = 0; frame < 30; frame++)
		{
			pushed |= monster.MovementComponent.IsPushed;
			await TestFactories.AwaitPhysicsFrames(runner, 1);
		}
		AssertBool(pushed).OverrideFailureMessage("A bash landed after its guard was lowered").IsFalse();
	}

	/// <summary>
	/// The shove's recharge is the hero's: cutting a kick short refunds nothing, and neither does changing the off hand
	/// (a wand, then a shield) or the main hand, nor a save restored on a new hero (loading a run, taking the stairs). The
	/// first shove after it has run out goes.
	/// </summary>
	[TestCase]
	public async Task TheShovesRechargeOutlastsCuttingItShortChangingHandsAndASave()
	{
		PlayerActionSaveData saved;
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using (runner)
		{
			var player = harness.Player;
			var actions = player.ActionManager;
			TestFactories.Equip(player, TestFactories.Load<Item>(Sword), EquipmentSlot.WeaponHand);
			AssertBool(actions.TryPerformOffhand()).IsTrue();
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			player.ActionGate.CancelCurrent(ActionInterruptReason.NewAction);
			AssertBool(actions.TryPerformOffhand()).OverrideFailureMessage("Cutting the kick short refunded it").IsFalse();

			TestFactories.Equip(player, TestFactories.Load<Item>(Wand), EquipmentSlot.ShieldHand);
			TestFactories.Equip(player, TestFactories.Load<Item>(Shield), EquipmentSlot.ShieldHand);
			AssertBool(actions.TryPerformOffhand()).OverrideFailureMessage("Swapping the off hand refunded the shove").IsFalse();
			TestFactories.Equip(player, TestFactories.Load<Item>("res://scenes/items/weapons/axe.tres"), EquipmentSlot.WeaponHand);
			AssertBool(actions.TryPerformOffhand()).OverrideFailureMessage("Swapping the main hand refunded the shove").IsFalse();
			AssertBool(actions.OffhandActionSlot.IsOnCooldown).OverrideFailureMessage("The HUD shows no recharge").IsTrue();
			saved = System.Text.Json.JsonSerializer.Deserialize<PlayerActionSaveData>(
				System.Text.Json.JsonSerializer.Serialize(PlayerSaveCodec.CaptureActions(player)));
		}

		(runner, harness) = await TestFactories.LoadQuietHarness();
		using (runner)
		{
			var player = harness.Player;
			var actions = player.ActionManager;
			TestFactories.Equip(player, TestFactories.Load<Item>(Sword), EquipmentSlot.WeaponHand);
			PlayerSaveCodec.ApplyActions(player, saved);
			AssertBool(actions.TryPerformOffhand()).OverrideFailureMessage("A restored save refunded the shove").IsFalse();
			AssertBool(actions.OffhandActionSlot.IsOnCooldown).OverrideFailureMessage("The restored HUD shows no recharge").IsTrue();

			await TestFactories.AwaitPhysicsUntil(runner, () => !actions.OffhandActionSlot.IsOnCooldown && !player.ActionGate.IsBusy, 6);
			AssertBool(actions.TryPerformOffhand()).IsTrue();
		}
	}
}