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
	/// until the shove's cooldown has passed.
	/// </summary>
	[TestCase]
	public async Task AnOffHandWeaponOrShieldGuardsAndAnEmptyOffHandShovesAClosePackBack()
	{
		var (runner, harness) = await TestFactories.LoadQuietHarness();
		using var scope = runner;
		var player = harness.Player;
		player.MovementComponent.SetPhysicsProcess(false);
		player.GlobalPosition = Vector3.Zero;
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
	/// the next fresh press after it bashes again.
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
	}
}