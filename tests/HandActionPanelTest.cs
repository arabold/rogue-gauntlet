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

		// A spell has an effect badge, but no number that could be mistaken for remaining casts.
		Equip(player, "res://scenes/items/weapons/wand.tres", EquipmentSlot.WeaponHand);
		AssertObject(panel.Overlay.EffectIcon.Texture).IsNotNull();
		AssertBool(panel.Overlay.CornerLabel.Visible).IsFalse();

		// Off hand, empty beside the wand: the hero's empty hand, faded, and L shoves.
		panel.Hand = EquipmentSlot.ShieldHand;
		player.Inventory.Unequip(EquipmentSlot.ShieldHand);
		AssertObject(panel.Icon.Preview.Scene).IsSame(panel.EmptyOffHand);
		AssertFloat(panel.Icon.Modulate.A).IsLess(1f);
		AssertBool(panel.FirstActionKey.IsDisabled).IsFalse();

		// Off hand with a melee dagger: it guards, so the key is live.
		Equip(player, "res://scenes/items/weapons/dagger.tres", EquipmentSlot.ShieldHand);
		AssertBool(panel.FirstActionKey.IsDisabled).IsFalse();
		AssertObject(panel.Icon.Preview.Scene).IsNotSame(panel.EmptyOffHand);
		AssertObject(panel.Icon.Modulate).IsEqual(Colors.White);

		// Off hand with a wand the hero cannot pay for: shown, but the key is off and the preview dimmed.
		player.Stats.ManaRegenRate = 0;
		player.ManaComponent.CurrentMana = 0;
		Equip(player, "res://scenes/items/weapons/wand.tres", EquipmentSlot.ShieldHand);
		AssertBool(panel.FirstActionKey.IsDisabled).IsTrue();
		AssertObject(panel.Icon.Preview.Scene).IsNotNull();
		AssertObject(panel.Icon.Modulate).IsNotEqual(Colors.White);

		// Off hand with a shield: equipping alone makes the guard key live and undims the preview.
		Equip(player, "res://scenes/items/armor/shield/shield_wooden.tres", EquipmentSlot.ShieldHand);
		AssertBool(panel.FirstActionKey.IsDisabled).IsFalse();
		AssertObject(panel.Icon.Preview.Scene).IsNotNull();
		AssertObject(panel.Icon.Modulate).IsEqual(Colors.White);

		// A two-handed staff: the off hand shows the staff it helps hold, faded, and shoves.
		Equip(player, "res://scenes/items/weapons/staff.tres", EquipmentSlot.WeaponHand);
		AssertObject(panel.Icon.Preview.Scene).IsNotSame(panel.EmptyOffHand);
		AssertFloat(panel.Icon.Modulate.A).IsLess(1f);
		AssertBool(panel.FirstActionKey.IsDisabled).IsFalse();
	}
}