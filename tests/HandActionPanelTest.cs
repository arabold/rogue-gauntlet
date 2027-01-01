namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// A hand's HUD panel shows what that hand holds (its empty hand, faded, when it holds nothing), which says what the hand
/// does, and shows whether the key works, following equipment changes.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class HandActionPanelTest
{
	private static void Equip(Player player, string path, EquipmentSlot hand) =>
		TestFactories.Equip(player, TestFactories.Load<Item>(path), hand);

	[TestCase]
	public async Task EachHandShowsItsItemAndEnablesOnlyAvailableActions()
	{
		using var harnessRunner = TestFactories.LoadCombatHarness();
		var player = (await TestFactories.SettleCombatHarness(harnessRunner, 3)).Player;
		using var runner = TestFactories.LoadScene("res://scenes/ui/hand_action_panel.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 1);
		var panel = (HandActionPanel)runner.Scene();
		panel.BindPlayer(player);

		// Main hand, empty: the hero's own hand, faded, still punching on J and slamming on K like a one-handed weapon.
		panel.Hand = EquipmentSlot.WeaponHand;
		player.Inventory.Unequip(EquipmentSlot.WeaponHand);
		AssertObject(panel.Icon.Preview.Scene).IsSame(panel.EmptyMainHand);
		AssertFloat(panel.Icon.Modulate.A).IsLess(1f);
		AssertBool(panel.FirstActionKey.IsDisabled).IsFalse();
		AssertBool(panel.SecondActionKey.IsDisabled).IsFalse();

		// The wielded sword, its attack and technique keys live.
		Equip(player, "res://scenes/items/weapons/longsword.tres", EquipmentSlot.WeaponHand);
		AssertBool(panel.FirstActionKey.IsDisabled).IsFalse();
		AssertObject(panel.Icon.Preview.Scene).IsNotSame(panel.EmptyMainHand);
		AssertObject(panel.Icon.Modulate).IsEqual(Colors.White);
		AssertBool(panel.SecondActionKey.IsDisabled).IsFalse();

		Equip(player, "res://scenes/items/weapons/sword/sword_frost.tres", EquipmentSlot.WeaponHand);
		AssertBool(panel.Overlay.EffectIcon.Visible).IsTrue();
		AssertThat(panel.Overlay.EffectIcon.SelfModulate).IsEqual(GamePalette.ElementWater);

		// A spell weapon carries no badge, nor a number that could be mistaken for remaining casts.
		Equip(player, "res://scenes/items/weapons/wand.tres", EquipmentSlot.WeaponHand);
		AssertBool(panel.Overlay.EffectIcon.Visible).IsFalse();
		AssertBool(panel.Overlay.CornerLabel.Visible).IsFalse();

		// L shows the class's own move, whatever the off hand holds, and goes dark while it recharges.
		panel.Hand = EquipmentSlot.ShieldHand;
		player.ClassAction.Action = TestFactories.Load<ClassAction>("res://scenes/player/classes/actions/war_cry/war_cry_action.tres");
		player.Inventory.Unequip(EquipmentSlot.ShieldHand);
		AssertObject(panel.ClassGlyph.Texture).IsSame(player.ClassAction.Action.Glyph);
		AssertBool(panel.ClassGlyph.IsVisibleInTree()).IsTrue();
		AssertBool(panel.FirstActionKey.IsDisabled).IsFalse();
		Equip(player, "res://scenes/items/armor/shield/shield_wooden.tres", EquipmentSlot.ShieldHand);
		AssertObject(panel.ClassGlyph.Texture).IsSame(player.ClassAction.Action.Glyph);
		AssertBool(player.ActionManager.TryPerformClassAction()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(harnessRunner, () => !player.IsPerformingAction, 2);
		AssertBool(player.ActionManager.ClassActionSlot.IsOnCooldown).IsTrue();
		AssertBool(panel.FirstActionKey.Recharging).IsTrue();
		AssertFloat(panel.ClassGlyph.Modulate.V).IsLess(1f);
	}

	/// <summary>One dodge leaves another, so the button goes dark only once both are spent, and lights up with the first refill.</summary>
	[TestCase]
	public async Task TheDodgeButtonGoesDarkOnceNoDodgeIsLeft()
	{
		using var runner = TestFactories.LoadCombatHarness();
		var harness = await TestFactories.SettleCombatHarness(runner, 3);
		DodgeComponent dodge = harness.Player.DodgeComponent;
		var panel = runner.Scene().FindChildren("*", nameof(PanelContainer), true, false).OfType<DodgePanel>().Single();
		bool Dark() => panel.ActionKey.IsDisabled && panel.Glyph.Modulate.V < 1;

		AssertObject(dodge.TryDodge(Vector3.Right)).IsEqual(DefenseRequestResult.Success);
		await TestFactories.AwaitPhysicsUntil(runner, () => !dodge.IsDodging && dodge.IntervalRemaining <= 0, 1);
		AssertBool(Dark()).IsFalse();
		AssertObject(dodge.TryDodge(Vector3.Left)).IsEqual(DefenseRequestResult.Success);
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		AssertBool(Dark()).IsTrue();
		await TestFactories.AwaitPhysicsUntil(runner, () => !Dark(), 2);
		AssertInt(dodge.ChargesRemaining).IsEqual(1);
	}
}