namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>Backing out of a scroll that asks for its target: every way out asks first, and giving it up spends it.</summary>
[TestSuite]
[RequireGodotRuntime]
public class ScrollAbandonTest
{
	[TestCase]
	public async Task LeavingAScrollBeingReadAsksFirstAndSpendsIt()
	{
		using ISceneRunner runner = TestFactories.LoadCombatHarness();
		Player hero = (await TestFactories.SettleCombatHarness(runner)).Player;
		var definition = TestFactories.Load<Scroll>("res://scenes/items/scrolls/scroll_identify.tres");
		var ring = (EquipableItem)ItemFactory.Create(TestFactories.Load<EquipableItem>("res://scenes/items/jewelry/ring/ring_strength_1.tres"));
		ring.CurseStatusKnown = false;
		AssertBool(hero.InventoryController.PickupItem(ring)).IsTrue();
		AssertBool(hero.InventoryController.PickupItem(ItemFactory.Create(definition), 2)).IsTrue();
		int Scrolls() => hero.Inventory.Items.Where(slot => slot.Item is Scroll).Sum(slot => slot.Quantity);
		int carried = Scrolls();

		RunMenu menu = TestFactories.AddRunMenu();
		menu.Open(hero, RunMenuPage.Inventory);
		InventoryTab tab = menu.InventoryTab;
		void Tap(Key key)
		{
			foreach (bool pressed in new[] { true, false })
				menu.GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = pressed });
		}
		try
		{
			tab.List.Panels.First(panel => panel.Slot?.Item is Scroll).FocusSlot();
			tab.Invoke("ui_accept");
			AssertBool(tab.HoldsMenu).IsTrue();

			// One tap of the back key opens the question and leaves it open; the next one returns to the scroll.
			Tap(Key.Escape);
			AssertBool(menu.Confirmation.Visible).IsTrue();
			Tap(Key.Escape);
			AssertBool(menu.Confirmation.Visible).IsFalse();
			AssertBool(tab.HoldsMenu).IsTrue();
			AssertInt(Scrolls()).IsEqual(carried);

			// Turning to another tab asks as well, and stays here.
			Tap(Key.E);
			AssertBool(menu.Confirmation.Visible).IsTrue();
			AssertObject(menu.Page).IsEqual(RunMenuPage.Inventory);
			AssertInt(menu.TabStrip.CurrentTab).IsEqual((int)RunMenuPage.Inventory);

			menu.Confirmation.ConfirmButton.EmitSignal(BaseButton.SignalName.Pressed);
			AssertInt(Scrolls()).IsEqual(carried - 1);
			AssertBool(ring.CurseStatusKnown).IsFalse();
			AssertBool(tab.HoldsMenu).IsFalse();
			AssertObject(menu.Page).IsEqual(RunMenuPage.Inventory);

			Tap(Key.E);
			AssertObject(menu.Page).IsEqual(RunMenuPage.Notes);
		}
		finally
		{
			menu.Close();
			menu.QueueFree();
		}
	}
}