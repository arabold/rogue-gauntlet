namespace RogueGauntlet.Tests;

using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Regression test for the ring-slot equip bug: <see cref="Inventory.Equip(InventoryItemSlot)"/>'s
/// empty-slot search used to stop at <see cref="EquipmentSlot.Neck"/> (32), so it never probed
/// <see cref="EquipmentSlot.LeftRing"/> (64) or <see cref="EquipmentSlot.RightRing"/> (128) —
/// a second ring always evicted the first from LeftRing instead of filling RightRing. Needs the
/// Godot runtime because <see cref="Inventory"/>/<see cref="EquipableItem"/> are Resources.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public class InventoryEquipSlotTest
{
	[TestCase]
	public void EquippingTwoRingsFillsBothRingSlots()
	{
		var inventory = new Inventory();
		var ringA = TestFactories.Load<EquipableItem>("res://scenes/items/jewelry/ring/ring_strength_1.tres");
		var ringB = TestFactories.Load<EquipableItem>("res://scenes/items/jewelry/ring/ring_dexterity_1.tres");
		var slotA = new InventoryItemSlot { Item = ringA, Quantity = 1 };
		var slotB = new InventoryItemSlot { Item = ringB, Quantity = 1 };
		inventory.Items.Add(slotA);
		inventory.Items.Add(slotB);

		inventory.Equip(slotA);
		inventory.Equip(slotB);

		AssertObject(inventory.EquippedItems[EquipmentSlot.LeftRing]).IsEqual(slotA);
		AssertObject(inventory.EquippedItems[EquipmentSlot.RightRing]).IsEqual(slotB);
	}

	/// <summary>
	/// Worn body armor adds its armor to the hero's, and a heavy piece slows them; a worn piece's own resistance protects
	/// from its material's element alone, and leaves with the piece.
	/// </summary>
	[TestCase]
	public async Task WornArmorArmorsSlowsAndResistsItsElement()
	{
		var player = TestFactories.AddToSceneTree(TestFactories.Load<PackedScene>("res://scenes/player/player.tscn").Instantiate<Player>());
		await player.ToSignal(player.GetTree(), SceneTree.SignalName.PhysicsFrame);
		float armor = player.Stats.Armor, speed = player.Stats.Speed;
		var plate = (Armor)Carry(player, "res://scenes/items/armor/body/captain_plate.tres");
		var hood = (Armor)Carry(player, "res://scenes/items/armor/helmet/frosthorn_skull.tres");
		// Their own effects alone: EquipmentRequirementTest covers the penalty for gear the hero cannot handle.
		foreach (var piece in new[] { plate, hood })
			piece.RequiredStrength = piece.RequiredDexterity = piece.RequiredIntelligence = 0;

		// A percent armor bonus (warding) raises its own piece's points only, beside its flat bonus (plating), so the hero's
		// armor is the sum of its pieces.
		plate.Affixes = [new RolledAffix { Modifiers = [new StatModifier { Stat = StatType.Armor, Value = 3 }] },
			new RolledAffix { Modifiers = [new StatModifier { Stat = StatType.Armor, Op = ModifierOp.Percent, Value = 0.5f }] }];
		AssertBool(player.InventoryController.TryEquip(Entry(player, plate)).Success).IsTrue();

		AssertObject(player.Inventory.EquippedItems[EquipmentSlot.Chest]?.Item).IsSame(plate);
		AssertFloat(player.Stats.Armor).IsEqualApprox(armor + plate.ScaledArmorPoints * 1.5f + 3, 0.001f);
		AssertFloat(player.HurtBoxComponent.Armor).IsEqual(player.Stats.Armor);
		AssertFloat(player.Stats.Speed).IsEqualApprox(speed * plate.SpeedModifier, 0.001f);

		AssertBool(player.InventoryController.TryEquip(Entry(player, hood)).Success).IsTrue();
		AssertFloat(player.Stats.Armor).IsEqualApprox(armor + plate.ScaledArmorPoints * 1.5f + 3 + hood.ScaledArmorPoints, 0.001f);

		AssertFloat(hood.BaseResistance).IsGreater(0);
		foreach (DamageElement element in ResistanceRules.Elements)
			AssertFloat(player.HurtBoxComponent.Resistance(element)).IsEqualApprox(element == hood.ResistedElement ? hood.BaseResistance : 0, 0.001f);
		AssertBool(player.InventoryController.TryUnequip(player.Inventory.EquippedItems[EquipmentSlot.Head]).Success).IsTrue();
		AssertFloat(player.HurtBoxComponent.Resistance(hood.ResistedElement)).IsEqual(0);
	}

	[TestCase]
	public void WeaponAutoEquipsToMainHandEvenWithEmptyOffhand()
	{
		var inventory = new Inventory();
		var dagger = TestFactories.Load<EquipableItem>("res://scenes/items/weapons/dagger.tres");
		var slot = new InventoryItemSlot { Item = dagger, Quantity = 1 };
		inventory.Items.Add(slot);

		inventory.Equip(slot);

		AssertObject(inventory.EquippedItems[EquipmentSlot.WeaponHand]).IsEqual(slot);
		AssertObject(inventory.EquippedItems[EquipmentSlot.ShieldHand]).IsNull();
	}

	[TestCase]
	public void TwoHandedWeaponDisplacesOffhand()
	{
		var inventory = new Inventory();
		var dagger = TestFactories.Load<EquipableItem>("res://scenes/items/weapons/dagger.tres");
		var twoHanded = TestFactories.Load<EquipableItem>("res://scenes/items/weapons/greatsword/claymore_iron.tres");
		var slotDagger = new InventoryItemSlot { Item = dagger, Quantity = 1 };
		var slotTwoHanded = new InventoryItemSlot { Item = twoHanded, Quantity = 1 };
		inventory.Items.Add(slotDagger);
		inventory.Items.Add(slotTwoHanded);

		inventory.Equip(slotDagger, EquipmentSlot.ShieldHand);
		AssertObject(inventory.EquippedItems[EquipmentSlot.ShieldHand]).IsEqual(slotDagger);

		// Equipping 2H weapon must displace the offhand item
		inventory.Equip(slotTwoHanded, EquipmentSlot.WeaponHand);
		AssertObject(inventory.EquippedItems[EquipmentSlot.WeaponHand]).IsEqual(slotTwoHanded);
		AssertObject(inventory.EquippedItems[EquipmentSlot.ShieldHand]).IsNull();
	}

	[TestCase]
	public async Task InventoryShowsOneEquippedEntryForATwoHandedWeapon()
	{
		using var runner = TestFactories.LoadCombatHarness();
		(RunMenu menu, InventoryTab gear, Player player) = await OpenInventory(runner);
		try
		{
			Item weapon = Carry(player, "res://scenes/items/weapons/crossbow.tres");
			player.InventoryController.TryEquip(Entry(player, weapon));

			ItemSlotPanel WeaponPanel() => gear.List.Panels.Single(p => p.Slot?.Item == weapon);
			AssertBool(WeaponPanel().IsEquipped).IsTrue();
			// The weapon occupies both hands but has one owner.
			AssertObject(player.Inventory.EquippedItems[EquipmentSlot.ShieldHand]).IsNull();

			// Turning away and back keeps it; taking the weapon off empties both hands.
			menu.Open(player, RunMenuPage.Notes);
			menu.Open(player, RunMenuPage.Inventory);
			WeaponPanel().FocusSlot();
			AssertBool(gear.Inspector.Details.GetChildren().OfType<Label>().Any(l => l.Text == "Equipped")).IsTrue();
			gear.Invoke("ui_accept");
			AssertBool(WeaponPanel().IsEquipped).IsFalse();
		}
		finally
		{
			menu.Close();
		}
	}

	[TestCase]
	public void AnyOneHandedWeaponCanExplicitlyEquipToOffhand()
	{
		var inventory = new Inventory();
		var swordA = TestFactories.Load<EquipableItem>("res://scenes/items/weapons/longsword.tres");
		var swordB = TestFactories.Load<EquipableItem>("res://scenes/items/weapons/axe.tres");
		var slotA = new InventoryItemSlot { Item = swordA, Quantity = 1 };
		var slotB = new InventoryItemSlot { Item = swordB, Quantity = 1 };
		inventory.Items.Add(slotA);
		inventory.Items.Add(slotB);

		inventory.Equip(slotA, EquipmentSlot.WeaponHand);
		inventory.Equip(slotB, EquipmentSlot.ShieldHand);

		AssertObject(inventory.EquippedItems[EquipmentSlot.WeaponHand]).IsEqual(slotA);
		AssertObject(inventory.EquippedItems[EquipmentSlot.ShieldHand]).IsEqual(slotB);
		AssertObject(inventory.EquippedWeapon).IsEqual(swordA);
		AssertObject(inventory.EquippedOffhandWeapon).IsEqual(swordB);
	}
	/// <summary>
	/// The inventory asks about a side only where there is a choice: a second weapon beside the one in hand, which of two
	/// held weapons to replace, and the two trading hands.
	/// </summary>
	[TestCase]
	public async Task InventoryTabAsksForAHandOnlyWhenDualWielding()
	{
		using var runner = TestFactories.LoadCombatHarness();
		(RunMenu menu, InventoryTab gear, Player player) = await OpenInventory(runner);
		try
		{
			Inventory inventory = player.Inventory;
			foreach (InventoryItemSlot worn in inventory.Items.Where(inventory.IsEquipped).ToArray())
			{
				inventory.Unequip(worn);
			}
			Item sword = Carry(player, "res://scenes/items/weapons/longsword.tres");
			Item axe = Carry(player, "res://scenes/items/weapons/axe.tres");
			Item dagger = Carry(player, "res://scenes/items/weapons/dagger.tres");
			Item wand = Carry(player, "res://scenes/items/weapons/wand.tres");
			Item twoHanded = Carry(player, "res://scenes/items/weapons/greatsword/claymore_iron.tres");
			Item shield = Carry(player, "res://scenes/items/armor/shield/shield_wooden.tres");
			Item torch = Carry(player, "res://scenes/items/tools/lamp/tool_torch_wooden.tres");

			// What the tab offers for an item once it is selected in the gear list.
			string[] Offers(Item item)
			{
				gear.List.Panels.First(panel => panel.Slot.Item == item).FocusSlot();
				return [.. gear.Prompts.Select(prompt => prompt.Label)];
			}
			void Choose(Item item, string label)
			{
				Offers(item);
				gear.Invoke(gear.Prompts.Single(prompt => prompt.Label == label).Actions[0]);
			}
			void Holds(Item main, Item off)
			{
				AssertObject(inventory.EquippedItems[EquipmentSlot.WeaponHand]?.Item).IsEqual(main);
				AssertObject(inventory.EquippedItems[EquipmentSlot.ShieldHand]?.Item).IsEqual(off);
			}
			bool Says(string text) => gear.Inspector.Details.GetChildren().OfType<Label>().Any(l => l.Text == text);

			// With empty hands everything just goes where it belongs.
			foreach (Item item in new[] { sword, wand, twoHanded, shield, torch })
				AssertArray(Offers(item)).ContainsExactly("Equip", "Drop", "Destroy");
			Choose(shield, "Equip");
			Choose(sword, "Equip");
			Holds(sword, shield);
			AssertArray(Offers(sword)).ContainsExactly("Unequip");
			AssertBool(Says("Equipped")).IsTrue();

			// A second melee weapon replaces the first or joins it, in the shield's place; a wand only replaces it.
			AssertArray(Offers(wand)).ContainsExactly("Equip", "Drop", "Destroy");
			AssertArray(Offers(axe)).ContainsExactly("Equip", "Dual Wield", "Drop", "Destroy");
			Choose(axe, "Dual Wield");
			Holds(sword, axe);

			// Two held weapons trade hands, and a third replaces either.
			AssertArray(Offers(axe)).ContainsExactly("Unequip", "Swap");
			AssertBool(Says("Equipped · Left Hand")).IsTrue();
			AssertArray(Offers(sword)).ContainsExactly("Unequip", "Swap");
			Choose(sword, "Swap");
			Holds(axe, sword);
			AssertObject(player.ActionManager.PrimaryAttackSlot.AssignedAction).IsSame(axe);
			AssertArray(Offers(dagger)).ContainsExactly("Replace (L)", "Replace (R)", "Drop", "Destroy");
			Choose(dagger, "Replace (L)");
			Holds(axe, dagger);
			Choose(sword, "Replace (R)");
			Holds(sword, dagger);

			// Without the main weapon the other one takes over, and nothing that cannot pair is left in the off hand.
			Choose(sword, "Unequip");
			Holds(dagger, null);
			AssertObject(player.ActionManager.PrimaryAttackSlot.AssignedAction).IsSame(dagger);
			Choose(axe, "Dual Wield");
			Choose(wand, "Equip");
			Holds(wand, null);
			AssertArray(Offers(axe)).ContainsExactly("Equip", "Drop", "Destroy");
		}
		finally
		{
			menu.Close();
		}
	}

	/// <summary>
	/// The slot above each hand shows what feeds its special and switches it like gear: a crossbow's loaded bolts above
	/// the main hand, and each wand's crystal above its own hand.
	/// </summary>
	[TestCase]
	public async Task InventoryTabSwitchesEachHandsLoad()
	{
		using var runner = TestFactories.LoadCombatHarness();
		(RunMenu menu, InventoryTab gear, Player player) = await OpenInventory(runner);
		try
		{
			Inventory inventory = player.Inventory;
			string[] Offers() => [.. gear.Prompts.Select(prompt => prompt.Label)];
			void Wield(Item item, EquipmentSlot hand) => AssertBool(inventory.Equip(Entry(player, item), hand).Success).IsTrue();
			foreach (InventoryItemSlot stack in inventory.Items.Where(entry => entry.Item is CrossbowBolt).ToArray())
			{
				inventory.RemoveItem(stack, stack.Quantity);
			}

			// A crossbow fills both hands, so only the main hand shows its bolts: none yet. A crystal has nothing to go into.
			Wield(Carry(player, "res://scenes/items/weapons/crossbow.tres"), EquipmentSlot.WeaponHand);
			Item flashFreeze = Carry(player, "res://scenes/items/crystals/crystal_frost_nova.tres");
			AssertObject(player.InventoryController.TryLoad(Entry(player, flashFreeze)).Failure).IsEqual(ItemFailure.NoFittingWeapon);
			ItemSlotPanel Panel(Item item) => gear.List.Panels.Single(p => p.Slot?.Item == item);
			AssertBool(inventory.TryAdd(TestFactories.Load<Item>("res://scenes/items/bolts/bolt_fire.tres"), 7).Success).IsTrue();
			InventoryItemSlot fire = inventory.Items.Last();
			AssertBool(inventory.TryAdd(TestFactories.Load<Item>("res://scenes/items/bolts/bolt_frost.tres"), 3).Success).IsTrue();
			InventoryItemSlot frost = inventory.Items.Last();

			AssertBool(Panel(fire.Item).IsEquipped).IsTrue();
			Panel(frost.Item).FocusSlot();
			AssertArray(Offers()).ContainsExactly("Load", "Drop", "Destroy");
			gear.Invoke("ui_accept");
			AssertObject(inventory.LoadedBolts).IsSame(frost);
			AssertBool(Panel(frost.Item).IsEquipped).IsTrue();
			AssertBool(Panel(fire.Item).IsEquipped).IsFalse();

			Item wand = TestFactories.Load<Item>("res://scenes/items/weapons/wand.tres");
			var main = (MagicStaff)Carry(player, wand);
			var off = (MagicStaff)Carry(player, wand);
			Inventory.AllowsOffhandWands = true;
			Wield(main, EquipmentSlot.WeaponHand);
			Wield(off, EquipmentSlot.ShieldHand);
			Panel(flashFreeze).FocusSlot();
			AssertArray(Offers()).ContainsExactly("Socket (L)", "Socket (R)", "Drop", "Destroy");
			gear.Invoke("ui_accept");
			AssertString(off.BoundSpell.DisplayName).IsEqual("Flash Freeze");
			AssertString(main.BoundSpell.DisplayName).IsEqual("Fireball");
		}
		finally
		{
			Inventory.AllowsOffhandWands = false;
			menu.Close();
		}
	}

	[TestCase]
	public async Task PickingARingAndBindingAPotionLeaveThePackOpen()
	{
		using var runner = TestFactories.LoadCombatHarness();
		(RunMenu menu, InventoryTab tab, Player player) = await OpenInventory(runner);
		try
		{
			void Inspect(Item item)
			{
				var panel = tab.List.Panels.First(p => p.Slot?.Item == item);
				panel.FocusSlot();
				panel.EmitSignal(ItemSlotPanel.SignalName.ItemSelected, panel);
			}

			menu._Input(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true });
			Item ring = Carry(player, "res://scenes/items/jewelry/ring/ring_health_2.tres");
			Inspect(ring);
			AssertBool(menu.ActionMenu.Visible).IsFalse();
			void Press(string label) => tab.Inspector.Actions.GetChildren().OfType<Button>().Single(b => b.Visible && b.Text == label)
				.EmitSignal(Button.SignalName.Pressed);
			Item Worn(EquipmentSlot finger) => player.Inventory.EquippedItems[finger]?.Item;
			string[] Offers() => [.. tab.Prompts.Select(prompt => prompt.Label)];
			// A ring goes on a free finger by itself; with both taken, the player picks which one it replaces.
			Press("Equip");
			AssertObject(Worn(EquipmentSlot.LeftRing)).IsSame(ring);
			AssertArray(Offers()).ContainsExactly("Unequip");
			Item second = Carry(player, "res://scenes/items/jewelry/ring/ring_health_2.tres");
			Inspect(second);
			Press("Equip");
			AssertObject(Worn(EquipmentSlot.RightRing)).IsSame(second);
			Item third = Carry(player, "res://scenes/items/jewelry/ring/ring_health_2.tres");
			Inspect(third);
			AssertArray(Offers()).ContainsExactly("Replace (L)", "Replace (R)", "Drop", "Destroy");
			Press("Replace (R)");
			AssertObject(Worn(EquipmentSlot.LeftRing)).IsSame(ring);
			AssertObject(Worn(EquipmentSlot.RightRing)).IsSame(third);

			Item potion = Carry(player, "res://scenes/items/potions/potion_healing_small.tres");
			Inspect(potion);
			var assign = new InputEventJoypadButton { ButtonIndex = JoyButton.X, Pressed = true };
			menu._Input(assign);
			menu._UnhandledInput(assign);
			AssertInt(menu.ActionMenu.ItemCount).IsEqual(4);
			menu.ActionMenu.EmitSignal(PopupMenu.SignalName.IndexPressed, 3);
			menu.ActionMenu.Hide();
			menu._Input(new InputEventKey { PhysicalKeycode = Key.Q, Pressed = true });
			AssertInt(player.QuickItemController.GetSlotCount(3)).IsEqual(1);
			tab.Invoke("quick_item_4");
			AssertInt(player.QuickItemController.GetSlotCount(3)).IsEqual(0);
			AssertBool(menu.IsOpen).IsTrue();
		}
		finally
		{
			menu.Close();
			menu.QueueFree();
		}
	}

	/// <summary>
	/// When the selected item leaves its niche, the item that slides in keeps the focus but not the selection: the first
	/// accept only selects it, the next acts on it. With nothing left to slide in, the last filled niche takes over.
	/// </summary>
	[TestCase]
	public async Task AnItemSlidingIntoTheSelectedNicheIsSelectedBeforeAcceptActsOnIt()
	{
		using var runner = TestFactories.LoadCombatHarness();
		(RunMenu menu, InventoryTab tab, Player player) = await OpenInventory(runner);
		try
		{
			// None of them stacks with another, so each has a niche of its own at the end of the pack.
			Item dropped = Carry(player, "res://scenes/items/weapons/axe.tres");
			Item sword = Carry(player, "res://scenes/items/weapons/longsword.tres");
			Item last = Carry(player, "res://scenes/items/jewelry/ring/ring_health_2.tres");
			int index = player.Inventory.Items.IndexOf(Entry(player, dropped));
			ItemSlotPanel niche = tab.List.Panel(index);
			string[] Offers() => [.. tab.Prompts.Select(prompt => prompt.Label)];
			bool Focused(ItemSlotPanel panel) => panel.IsAncestorOf(tab.GetViewport().GuiGetFocusOwner());
			// The engine runs a child's _Input before its parent's.
			void Accept()
			{
				var key = new InputEventKey { Keycode = Key.Enter, PhysicalKeycode = Key.Enter, Pressed = true };
				tab.List._Input(key);
				tab._Input(key);
				menu._Input(key);
			}

			// The harness has no level to drop into, so the items leave the pack as a used-up one would.
			void UseUp(Item item) => player.Inventory.RemoveItem(Entry(player, item), 1);

			niche.FocusSlot();
			UseUp(dropped);
			AssertObject(niche.Slot.Item).IsSame(sword);
			AssertBool(Focused(niche)).IsTrue();
			// Only the hero view's own toggle, nothing that acts on the item.
			AssertArray(Offers()).ContainsExactly("Effects");

			// No prompt takes the first accept, so the focused niche turns it into its click, which selects.
			Accept();
			AssertObject(player.Inventory.EquippedWeapon).IsNotSame(sword);
			niche.EmitSignal(ItemSlotPanel.SignalName.ItemSelected, niche);
			AssertString(Offers()[0]).IsEqual("Equip");
			Accept();
			AssertObject(player.Inventory.EquippedWeapon).IsSame(sword);

			// The last item leaves an empty niche behind: the focus and the selection go back to the last filled one.
			tab.List.Panel(index + 1).FocusSlot();
			AssertObject(tab.List.Panel(index + 1).Slot.Item).IsSame(last);
			UseUp(last);
			AssertBool(Focused(niche)).IsTrue();
			AssertArray(Offers()).ContainsExactly("Unequip");
		}
		finally
		{
			menu.Close();
		}
	}

	/// <summary>Opens the run menu's Inventory tab for the combat harness's hero. The menu pauses the game: close it again.</summary>
	private static async Task<(RunMenu Menu, InventoryTab Gear, Player Player)> OpenInventory(ISceneRunner runner)
	{
		CombatHarness harness = await TestFactories.SettleCombatHarness(runner, 3);
		RunMenu menu = TestFactories.AddRunMenu();
		menu.Open(harness.Player, RunMenuPage.Inventory);
		return (menu, menu.InventoryTab, harness.Player);
	}

	private static Item Carry(Player player, string path) => Carry(player, TestFactories.Load<Item>(path));

	private static Item Carry(Player player, Item definition)
	{
		Item item = ItemFactory.Create(definition);
		AssertBool(player.Inventory.TryAdd(item).Success).IsTrue();
		return item;
	}

	private static InventoryItemSlot Entry(Player player, Item item) => player.Inventory.Items.First(entry => entry.Item == item);
}