namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Drinking a picked-up potion through its quick slot consumes it through the real player controllers, and the slot
/// stays bound as a depleted stack whose HUD notification shows 0 (it used to announce the previous count).
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class QuickSlotConsumptionTest
{
	[TestCase]
	public async Task DrinkingTheLastPotionFromAQuickSlotLeavesItDepleted()
	{
		using ISceneRunner runner = TestFactories.LoadCombatHarness();
		Player player = (await TestFactories.SettleCombatHarness(runner)).Player;
		var potion = ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/potions/potion_healing_small.tres"));
		// Only the last potion matters: drop any starting stack so the pickup is the only one carried.
		foreach (InventoryItemSlot carried in player.Inventory.Items.Where(entry => entry.Item.DefinitionPath == potion.DefinitionPath).ToList())
		{
			player.Inventory.RemoveItem(carried, carried.Quantity);
		}
		AssertBool(player.InventoryController.PickupItem(potion)).IsTrue();
		PlayerQuickItemController quick = player.QuickItemController;
		int slot = Enumerable.Range(0, PlayerQuickItemController.SlotCount)
			.First(i => quick.GetBinding(i).DefinitionPath == potion.DefinitionPath);
		AssertInt(quick.GetSlotCount(slot)).IsEqual(1);

		int consumed = 0;
		int shownQuantity = -1;
		player.Inventory.ItemConsumed += _ => consumed++;
		// What the HUD's action container reads when it is notified.
		void OnSlotChanged(int index, ActionSlot action) { if (index == slot) { shownQuantity = action.Quantity; } }
		SignalBus.Instance.PlayerActionSlotChanged += OnSlotChanged;
		try
		{
			ItemOperationResult result = quick.TryUseSlot(slot);
			AssertBool(result.Success).OverrideFailureMessage($"drink: {result.Failure}").IsTrue();
			await TestFactories.AwaitPhysicsUntil(runner, () => consumed > 0, 5);
		}
		finally
		{
			SignalBus.Instance.PlayerActionSlotChanged -= OnSlotChanged;
		}

		AssertInt(consumed).IsEqual(1);
		AssertInt(quick.GetSlotCount(slot)).IsEqual(0);
		AssertBool(quick.IsSlotDepleted(slot)).IsTrue();
		AssertInt(player.ActionManager.GetActionSlot(slot).Quantity).IsEqual(0);
		AssertInt(shownQuantity).IsEqual(0);
	}

	/// <summary>
	/// A quick item pressed mid-swing is used when the swing ends, although attack stays held; it used to be dropped. Only
	/// the latest press waits, and pressing it again while drinking never drinks a second one.
	/// </summary>
	[TestCase]
	public async Task APressDuringAHeldAttackDrinksTheLatestChoiceOnceTheSwingEnds()
	{
		using ISceneRunner runner = TestFactories.LoadCombatHarness();
		Player player = (await TestFactories.SettleCombatHarness(runner)).Player;
		PlayerQuickItemController quick = player.QuickItemController;
		string[] paths = ["res://scenes/items/potions/potion_healing_small.tres", "res://scenes/items/potions/potion_healing_medium.tres"];
		for (int i = 0; i < paths.Length; i++)
		{
			var definition = TestFactories.Load<Item>(paths[i]);
			for (int n = 0; n < 2; n++) AssertBool(player.InventoryController.PickupItem(ItemFactory.Create(definition))).IsTrue();
			if (!quick.Holds(i, (ConsumableItem)definition)) quick.ToggleAssignment(i, (ConsumableItem)definition);
		}
		int[] LitSlots() => runner.Scene().FindChildren("ActionContainer*", owned: false).OfType<ActionContainer>()
			.Where(container => container.Lit).Select(container => container.Slot).ToArray();
		int replaced = quick.GetSlotCount(0), chosen = quick.GetSlotCount(1);

		player.InputComponent.DeviceEnabled = true;
		Input.ActionPress("primary_action");
		try
		{
			await TestFactories.AwaitPhysicsUntil(runner, () => player.AttackController.IsAttacking, 2);
			AssertBool(player.InputController.TryUseQuickSlot(0)).IsTrue();
			AssertBool(player.InputController.TryUseQuickSlot(1)).IsTrue();
			AssertBool(player.AttackController.IsAttacking).IsTrue();
			// Only the waiting slot glows on the HUD, until its item is used.
			AssertArray(LitSlots()).ContainsExactly(1);

			await TestFactories.AwaitPhysicsUntil(runner, () => player.ActionGate.CurrentKind == ActorActionKind.ItemUse, 1.5f);
			AssertArray(LitSlots()).IsEmpty();
			player.InputController.TryUseQuickSlot(1);
			await TestFactories.AwaitPhysicsUntil(runner, () => quick.GetSlotCount(1) < chosen, 2);
			await TestFactories.AwaitPhysicsSeconds(runner, 1.5f);
		}
		finally
		{
			Input.ActionRelease("primary_action");
		}

		AssertInt(quick.GetSlotCount(1)).IsEqual(chosen - 1);
		AssertInt(quick.GetSlotCount(0)).IsEqual(replaced);
	}

	/// <summary>
	/// A press outlasts a short stagger but not one longer than the queue, and a drink begun from the pack counts as the
	/// slot's own, so pressing the slot meanwhile does not drink a second potion.
	/// </summary>
	[TestCase]
	public async Task AQueuedPressOutlastsAShortStaggerLapsesInALongOneAndNeverDoublesAMenuDrink()
	{
		using ISceneRunner runner = TestFactories.LoadCombatHarness();
		Player player = (await TestFactories.SettleCombatHarness(runner)).Player;
		PlayerQuickItemController quick = player.QuickItemController;
		var definition = TestFactories.Load<Item>("res://scenes/items/potions/potion_healing_small.tres");
		for (int n = 0; n < 4; n++) AssertBool(player.InventoryController.PickupItem(ItemFactory.Create(definition))).IsTrue();
		if (!quick.Holds(0, (ConsumableItem)definition)) quick.ToggleAssignment(0, (ConsumableItem)definition);
		player.InputComponent.DeviceEnabled = true;
		int carried = quick.GetSlotCount(0);

		AssertBool(player.ActionGate.TryStagger(0.8f)).IsTrue();
		player.InputController.TryUseQuickSlot(0);
		await TestFactories.AwaitPhysicsSeconds(runner, 1.6f);
		AssertInt(quick.GetSlotCount(0)).IsEqual(carried - 1);

		AssertBool(player.ActionGate.TryStagger(1.3f)).IsTrue();
		player.InputController.TryUseQuickSlot(0);
		await TestFactories.AwaitPhysicsSeconds(runner, 2.2f);
		AssertInt(quick.GetSlotCount(0)).IsEqual(carried - 1);

		AssertBool(player.InventoryController.TryUse(quick.EntryIn(0)).Success).IsTrue();
		player.InputController.TryUseQuickSlot(0);
		await TestFactories.AwaitPhysicsSeconds(runner, 1.5f);
		AssertInt(quick.GetSlotCount(0)).IsEqual(carried - 2);
	}

	/// <summary>
	/// A tick of poison or burning lets the hero finish eating, while a blow still stops the bite before it is eaten. Food
	/// poisoning used to cancel every bite that met one of its ticks, so a poisoned hero seemingly could not eat.
	/// </summary>
	[TestCase]
	public async Task AStatusTickLetsTheHeroFinishEatingButABlowStopsIt()
	{
		using ISceneRunner runner = TestFactories.LoadCombatHarness();
		Player player = (await TestFactories.SettleCombatHarness(runner)).Player;
		var definition = TestFactories.Load<Item>("res://scenes/items/food/food/food_apple_red.tres");
		string path = null;
		for (int i = 0; i < 2; i++)
		{
			var apple = (FoodItem)ItemFactory.Create(definition);
			apple.RestorePoison(false);
			path = apple.DefinitionPath;
			AssertBool(player.InventoryController.PickupItem(apple)).IsTrue();
		}
		int Apples() => player.Inventory.Items.Count(entry => entry.Item.DefinitionPath == path);
		InventoryItemSlot NextApple() => player.Inventory.Items.First(entry => entry.Item.DefinitionPath == path);
		int carried = Apples();
		int eaten = 0;
		player.Inventory.ItemConsumed += _ => eaten++;

		AssertBool(player.InventoryController.TryUse(NextApple()).Success).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		// The path every lasting effect's tick takes (ActiveBuff.Strike).
		HealthEffect.Strike(player, 1, DamageElement.None, null, DamageSourceFlags.Environment, default);
		await TestFactories.AwaitPhysicsUntil(runner, () => eaten == 1, 2);
		AssertInt(eaten).IsEqual(1);

		AssertBool(player.InventoryController.TryUse(NextApple()).Success).IsTrue();
		await TestFactories.AwaitPhysicsFrames(runner, 2);
		player.ResolveDamage(new DamageContext { Amount = 5, BypassArmor = true, PoiseDamage = 1, Faction = DamageSourceFlags.Enemy,
			DeliveryKind = DamageDeliveryKind.DirectMelee, IncomingDirection = Vector3.Forward });
		await TestFactories.AwaitPhysicsSeconds(runner, 1);
		AssertInt(eaten).IsEqual(1);
		AssertInt(Apples()).IsEqual(carried - 1);
	}
}
