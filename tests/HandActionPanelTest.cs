namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>A hand's HUD panel shows what that hand holds and whether its action key works, following equipment changes.</summary>
[TestSuite]
[RequireGodotRuntime]
public class HandActionPanelTest
{
	private static void Equip(Player player, string path, EquipmentSlot hand)
	{
		var item = ItemFactory.Create(TestFactories.Load<Item>(path));
		AssertBool(player.Inventory.TryAdd(item).Success).IsTrue();
		player.Inventory.Equip(player.Inventory.Items.First(entry => entry.Item == item), hand);
	}

	[TestCase]
	public async Task EachHandShowsItsItemAndEnablesOnlyAvailableActions()
	{
		using var harnessRunner = TestFactories.LoadCombatHarness();
		var player = (await TestFactories.SettleCombatHarness(harnessRunner, 3)).Player;
		using var runner = TestFactories.LoadScene("res://scenes/ui/hand_action_panel.tscn");
		await TestFactories.AwaitPhysicsFrames(runner, 1);
		var panel = (HandActionPanel)runner.Scene();
		panel.BindPlayer(player);

		// Main hand: the wielded sword, its attack key live.
		panel.Hand = EquipmentSlot.WeaponHand;
		Equip(player, "res://scenes/items/weapons/longsword.tres", EquipmentSlot.WeaponHand);
		AssertBool(panel.FirstActionKey.IsDisabled).IsFalse();
		AssertObject(panel.Icon.Preview.Scene).IsNotNull();

		Equip(player, "res://scenes/items/weapons/sword/sword_frost.tres", EquipmentSlot.WeaponHand);
		AssertBool(panel.Overlay.EffectIcon.Visible).IsTrue();
		AssertThat(panel.Overlay.EffectIcon.SelfModulate).IsEqual(GamePalette.ElementWater);

		// A spell has an effect badge, but no number that could be mistaken for remaining casts.
		Equip(player, "res://scenes/items/weapons/wand.tres", EquipmentSlot.WeaponHand);
		AssertObject(panel.Overlay.EffectIcon.Texture).IsNotNull();
		AssertBool(panel.Overlay.QuantityLabel.Visible).IsFalse();

		// Off hand with a melee dagger: shown, but it has no off-hand action, so the key is off and the preview dimmed.
		panel.Hand = EquipmentSlot.ShieldHand;
		Equip(player, "res://scenes/items/weapons/dagger.tres", EquipmentSlot.ShieldHand);
		AssertBool(panel.FirstActionKey.IsDisabled).IsTrue();
		AssertObject(panel.Icon.Preview.Scene).IsNotNull();
		AssertObject(panel.Icon.Modulate).IsNotEqual(Colors.White);

		// Off hand with a shield: equipping alone makes the guard key live and undims the preview.
		Equip(player, "res://scenes/items/armor/shield/shield_wooden.tres", EquipmentSlot.ShieldHand);
		AssertBool(panel.FirstActionKey.IsDisabled).IsFalse();
		AssertObject(panel.Icon.Preview.Scene).IsNotNull();
		AssertObject(panel.Icon.Modulate).IsEqual(Colors.White);
	}
}