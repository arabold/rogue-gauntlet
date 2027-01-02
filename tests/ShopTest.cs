namespace RogueGauntlet.Tests;

using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// The realm's keepers as generation stands them, trading through the run menu, the saved shelf, and prices that only
/// read what the hero can see.
/// </summary>
[TestSuite, RequireGodotRuntime]
public class ShopTest
{
	[TestCase]
	public void StockRejectsEitherCurseRollEvenBeforeTheBargainTier()
	{
		var policy = new ItemCreationPolicy();
		var shop = new ShopProfile { CreationPolicy = policy, Pricing = new ShopPricingProfile() };
		AssertArray(shop.Validate()).IsEmpty();
		foreach (float chance in new[] { 0.05f, float.NaN, float.PositiveInfinity })
		{
			policy.OrdinaryCurseChance = chance;
			AssertBool(shop.Validate().Any()).IsTrue();
			policy.OrdinaryCurseChance = 0;
			policy.BargainChance = chance;
			AssertBool(shop.Validate().Any()).IsTrue();
			policy.BargainChance = 0;
		}
	}

	/// <summary>
	/// Every realm's shelf sells two weapons and a piece of armor of its own tier, never cursed, and two potions of
	/// different types in the one bottle size that grows with depth, in every run.
	/// </summary>
	[TestCase]
	public void EveryShelfSellsItsOwnTierAndBottleSize()
	{
		var shop = TestFactories.Load<ShopProfile>("res://scenes/shops/quartermaster_profile.tres");
		var atlas = TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath);
		var shelves = new (uint Depth, int Tier, string Bottle)[]
		{
			(6, 2, "small"), (11, 3, "medium"), (16, 4, "medium"), (21, 5, "large"), (24, 5, "large"),
		};
		AssertArray(atlas.Realms.Where(realm => realm.Shops.Length > 0).Select(atlas.FirstDepthOf).ToArray())
			.ContainsExactly(shelves.Select(shelf => shelf.Depth).ToArray());
		foreach (var (depth, tier, bottle) in shelves)
			for (ulong seed = 1; seed <= 20; seed++)
			{
				var place = atlas.Place(depth, seed);
				using var rng = GenerationRandom.Create(seed, "shop-shelf-test");
				Item[] Roll(string id) => [.. shop.Stock.Single(stock => stock.Id == id).Draw(place, rng)
					.Select((entry, index) => ItemFactory.Create(entry.Item, shop.CreationPolicy, place, rng, $"{id}:{index}"))];
				EquipableItem[] weapons = [.. Roll("weapon").Cast<EquipableItem>()], armor = [.. Roll("armor").Cast<EquipableItem>()];
				ConsumableItem[] potions = [.. Roll("potions").Cast<ConsumableItem>()];
				string shelf = $"depth {depth}, seed {seed}";
				AssertInt(weapons.Length).OverrideFailureMessage(shelf).IsEqual(2);
				AssertInt(armor.Length).OverrideFailureMessage(shelf).IsEqual(1);
				AssertBool(weapons.Concat(armor).All(gear => gear.Tier == tier && !gear.IsCursed)).OverrideFailureMessage(shelf).IsTrue();
				AssertInt(potions.Select(potion => potion.TypeId).Distinct().Count()).OverrideFailureMessage(shelf).IsEqual(2);
				AssertBool(potions.All(potion => potion.AppearanceForm == bottle)).OverrideFailureMessage(shelf).IsTrue();
			}
	}

	/// <summary>
	/// Generation stands the Quartermaster as a solid prop the hero can walk up to: monsters cannot path through the
	/// counter and nothing spawns or drops into it. Its shelf holds only sound, fully revealed goods, and what the hero
	/// bought stays sold when the floor regenerates for the same run; another run rolls the same shelf unsold. A deeper
	/// shelf offers larger backpacks: a full pack still takes one, a pack found meanwhile voids the outstanding quote, the
	/// shelf shows only packs larger than the worn one, and the worn pack is saved.
	/// </summary>
	[TestCase]
	public async Task KeeperStandsSolidAndItsShelfOutlivesTheFloor()
	{
		var (runner, level) = await TestFactories.GenerateLevel(42, TestFactories.FirstShopDepth);
		using (runner)
		{
			GeneratedFloor floor = level.Floor;
			ShopComponent shop = floor.Shops.Single();
			Vector3 position = ((Node3D)shop.Owner).GlobalPosition;
			Vector3 front = position + ((Node3D)shop.Owner).GlobalBasis.Z.Normalized() * 1.2f;
			// The keeper trades beside the stall in the shop's own room, where neither monsters nor loot appear.
			string stallId = level.MapGenerator.Atlas.ShopsAt(TestFactories.FirstShopDepth).Single().Stall.Id;
			var stall = RoomBlueprint.PropsById(level, stallId).Single();
			AssertFloat(stall.GlobalPosition.HorizontalDistanceTo(position)).IsLess(3.5f);
			AssertBool(floor.IsInShopRoom(position)).IsTrue();
			AssertBool(floor.IsReachable(front)).IsTrue();
			AssertBool(floor.IsReachable(position)).IsFalse();
			// Even a rat-sized body finds no room where the keeper stands.
			AssertFloat(floor.Clearance.ClearanceAt(position.Xz())).IsLess(.3f);
			AssertBool(floor.IsColumnObstructed(position)).IsTrue();
			AssertFloat(floor.FindFreePositionNear(position).DistanceTo(position)).IsGreater(.4f);
			AssertBool(floor.IsInSpawnClearance(position)).IsTrue();
			foreach (var spawn in level.MapGenerator.EnemySpawnPoints)
				AssertBool(floor.IsInShopRoom(spawn.GlobalPosition)).IsFalse();
			foreach (var pickup in level.FindChildren("*", "", true, false).OfType<LootableItem>())
				AssertBool(floor.IsInShopRoom(pickup.GlobalPosition)).IsFalse();
			foreach (Item offer in shop.Offers)
			{
				AssertBool(offer is not FoodItem { IsPoisoned: true }).IsTrue();
				AssertBool(offer is not EquipableItem { IsCursed: true } and not EquipableItem { AttributesKnown: false }
					and not EquipableItem { CurseStatusKnown: false }).IsTrue();
			}

			Player player = FindPlayer(level);
			player.Stats.AddGold(5000, GoldReason.Found);
			Item gear = shop.Offers.First(offer => offer is EquipableItem);
			// A trade clinks once, as a menu sound: the game is paused around it. A refused one stays silent.
			using var sounds = new CueLog();
			AssertBool(shop.TradeCue is { Category: SoundCueCategory.Ui }).IsTrue();
			AssertString(shop.Buy(player, gear, shop.QuotePurchase(player, gear))).IsEmpty();
			AssertBool(shop.Buy(player, gear, shop.QuotePurchase(player, gear)).Length > 0).IsTrue();
			AssertInt(sounds.Count(shop.TradeCue, shop)).IsEqual(1);
			AssertBool(player.Inventory.Items.Any(entry => entry.Item == gear)).IsTrue();
			string[] shelf = [.. shop.Offers.Select(offer => offer.InstanceId)];

			level.ConfigureGeneration(level.Run, TestFactories.FirstShopDepth, null, null);
			level.Generate();
			ShopComponent revisited = level.Floor.Shops.Single();
			AssertVector(((Node3D)revisited.Owner).GlobalPosition).IsEqual(position);
			AssertArray(revisited.Offers.Where(revisited.IsSold).Select(offer => offer.InstanceId).ToArray()).ContainsExactly(gear.InstanceId);

			level.ConfigureGeneration(new RunState(42), TestFactories.FirstShopDepth, null, null);
			level.Generate();
			ShopComponent otherRun = level.Floor.Shops.Single();
			AssertArray(otherRun.Offers.Select(offer => offer.InstanceId).ToArray()).ContainsExactly(shelf);
			AssertBool(otherRun.Offers.Any(otherRun.IsSold)).IsFalse();

			TestFactories.Regenerate(level, 42, 16);
			TestFactories.RemoveFloorMonsters(level);
			await TestFactories.AwaitPhysicsFrames(runner, 2);
			player = FindPlayer(level);
			shop = level.Floor.Shops.Single();
			var packs = shop.Offers.OfType<Backpack>().OrderBy(pack => pack.Capacity).ToArray();
			AssertInt(packs.Length).IsEqual(2);
			var apple = TestFactories.Load<Item>("res://scenes/items/food/food/food_apple_red.tres");
			while (!player.Inventory.IsFull) AssertBool(player.InventoryController.PickupItem(ItemFactory.Create(apple))).IsTrue();
			player.Stats.AddGold(5000, GoldReason.Found);
			int gold = player.Stats.Gold;
			var quote = shop.QuotePurchase(player, packs[0]);
			AssertString(quote.Reason).IsEmpty();
			// A chest's pack of the same size lands first: the quote for the shelf's is void, and nothing is paid.
			AssertBool(player.InventoryController.PickupItem(ItemFactory.CopyDefinition(packs[0]))).IsTrue();
			AssertInt(player.Inventory.Capacity).IsEqual(packs[0].Capacity);
			AssertBool(shop.Buy(player, packs[0], quote).Length > 0).IsTrue();
			AssertBool(shop.IsSold(packs[0])).IsFalse();
			AssertInt(player.Stats.Gold).IsEqual(gold);
			while (!player.Inventory.IsFull) AssertBool(player.InventoryController.PickupItem(ItemFactory.Create(apple))).IsTrue();
			int carried = player.Inventory.Items.Count;
			quote = shop.QuotePurchase(player, packs[1]);
			var menu = TestFactories.AddRunMenu(level);
			var buy = (BuyTab)menu.BuyTab;
			ItemSlotPanel[] VisiblePacks() => [.. buy.List.Panels.Where(panel => panel.Slot?.Item is Backpack)];
			try
			{
				menu.OpenTrade(shop, player);
				var upgrade = VisiblePacks().Single();
				AssertBool(upgrade.Slot.Item == packs[1]).IsTrue();
				upgrade.FocusSlot();
				buy.Invoke("ui_accept");
				AssertInt(VisiblePacks().Length).IsEqual(0);
				menu.Close();
				menu.OpenTrade(shop, player);
				AssertInt(VisiblePacks().Length).IsEqual(0);
			}
			finally { menu.Close(); }
			AssertBool(shop.IsSold(packs[1])).IsTrue();
			AssertInt(player.Stats.Gold).IsEqual(gold - quote.Gold);
			AssertBool(player.InventoryController.PickupItem(packs[0])).IsFalse();
			var restored = InventorySaveCodec.Restore(PlayerSaveCodec.Capture(player, false).Inventory);
			AssertInt(restored.Capacity).IsEqual(packs[1].Capacity);
			AssertInt(restored.Items.Count).IsEqual(carried);
		}
	}

	/// <summary>
	/// A realm stands its keepers on the floor their placements name, counted from 1 at the realm's first depth: every
	/// realm after the Garrison greets the hero with the Quartermaster on its first floor, right after a gatekeeper.
	/// </summary>
	[TestCase]
	public void OnlyTheNamedRealmFloorHasTheKeeper()
	{
		var garrison = TestFactories.Load<Realm>("res://scenes/levels/realms/garrison.tres");
		AssertArray(garrison.Shops).IsEmpty();
		var atlas = TestFactories.Load<WorldAtlas>(TestFactories.AtlasPath);
		foreach (var realm in atlas.Realms.Skip(1))
		{
			AssertArray(realm.Validate()).IsEmpty();
			uint first = atlas.FirstDepthOf(realm);
			AssertString(atlas.ShopsAt(first).Single().Id).IsEqual("quartermaster");
			AssertArray(atlas.ShopsAt(first + 1).ToArray()).IsEmpty();
			AssertArray(atlas.ShopsAt(first - 1).ToArray()).IsEmpty();
		}
	}

	/// <summary>A layout with no spot for the keeper is re-rolled like one without stairs, never delivered without its shop.</summary>
	[TestCase]
	public async Task ALayoutWithoutAKeeperSpotIsRetried()
	{
		var (runner, generator) = await TestFactories.LoadGenerator(new PackedRoomLayout());
		using (runner)
		{
			TestFactories.UseAuthoredRealms(generator);
			generator.Seed = 42;
			generator.DungeonDepth = TestFactories.FirstShopDepth;
			var realm = (Realm)generator.Atlas.Realms[1].Duplicate();
			var placement = (ShopPlacementProfile)realm.Shops.Single().Duplicate();
			placement.Room = null;
			placement.MinimumDistanceFromArrival = 1000;
			realm.Shops = [placement];
			generator.Atlas.Realms = [generator.Atlas.Realms[0], realm, .. generator.Atlas.Realms.Skip(2)];
			bool failed = false;
			try { generator.GenerateMap(); }
			catch (System.InvalidOperationException) { failed = true; }
			AssertBool(failed).IsTrue();
			AssertInt(generator.GenerationAttempt).IsEqual(8);
		}
	}

	/// <summary>
	/// Holding the keeper's interaction opens the run menu on its trade tabs, paused. A trade goes through at the price
	/// the hero saw, and a price that changed in between is refused until the hero confirms the new one. The HUD's
	/// interaction bar shows while the hold channels and is gone once the trade ends.
	/// </summary>
	[TestCase]
	public async Task TradeThroughTheRunMenuAtTheQuotedPrice()
	{
		var (runner, level) = await TestFactories.GenerateLevel(42, TestFactories.FirstShopDepth);
		using (runner)
		{
			ShopComponent shop = level.Floor.Shops.Single();
			var keeper = (Node3D)shop.Owner;
			Player player = FindPlayer(level);
			RunMenu menu = TestFactories.AddRunMenu(level);
			var hud = TestFactories.Load<PackedScene>("res://scenes/ui/hud.tscn").Instantiate<Hud>();
			level.AddChild(hud);
			AssertBool(shop.Interaction.IdleMarker.Visible).IsTrue();

			var towardArrival = (level.Floor.Arrival.LandingPosition - keeper.GlobalPosition) with { Y = 0 };
			player.GlobalPosition = keeper.GlobalPosition + towardArrival.Normalized() * 1.2f;
			player.ResetPhysicsInterpolation();
			player.MovementComponent.SetLookAtDirection(-towardArrival);
			await TestFactories.AwaitPhysicsUntil(runner, () => player.InteractionController.FocusedInteractive == shop.Interaction);
			AssertBool(shop.Interaction.IdleMarker.Visible).IsFalse();

			try
			{
				// A tap is not a trade: the interaction has to be held.
				PressE(true);
				await TestFactories.AwaitPhysicsFrames(runner, 4);
				PressE(false);
				await TestFactories.AwaitPhysicsSeconds(runner, .6f);
				AssertBool(menu.IsOpen).IsFalse();
				AssertBool(hud.InteractionContainer.Visible).IsFalse();
				PressE(true);
				await TestFactories.AwaitPhysicsUntil(runner, () => hud.InteractionContainer.Visible);
				await TestFactories.AwaitPhysicsUntil(runner, () => menu.IsOpen);
				PressE(false);
				AssertBool(level.GetTree().Paused).IsTrue();
				AssertBool(hud.InteractionContainer.Visible).IsFalse();
				AssertInt((int)menu.Page.Value).IsEqual((int)RunMenuPage.Buy);
				AssertBool(menu.TabStrip.IsTabHidden((int)RunMenuPage.Inventory) && menu.TabStrip.IsTabHidden((int)RunMenuPage.System)).IsTrue();

				var buy = (BuyTab)menu.BuyTab;
				int potionIndex = shop.Offers.ToList().FindIndex(offer => offer is ConsumableItem { HasIdentity: true });
				var potion = shop.Offers[potionIndex];
				player.Stats.PayGold(player.Stats.Gold, GoldReason.Spent);
				Panel(buy, potionIndex).FocusSlot();
				PlaqueButton purchase = buy.Card.Buttons.Single();
				AssertBool(purchase.Disabled).IsTrue();
				AssertString(purchase.Caption.Text).EndsWith("Not enough gold");
				AssertBool(buy.Prompts.Any(prompt => prompt.Actions[0] == "ui_accept")).IsFalse();
				buy.Invoke("ui_accept");
				AssertBool(shop.IsSold(potion)).IsFalse();

				player.Stats.AddGold(5000, GoldReason.Found);
				int gold = player.Stats.Gold;
				int price = shop.QuotePurchase(player, potion).Gold;
				// The shelf only selects. The priced button confirms the quote.
				var panel = Panel(buy, potionIndex);
				panel.EmitSignal(ItemSlotPanel.SignalName.ItemSelected, panel);
				AssertInt(player.Stats.Gold).IsEqual(gold);
				AssertBool(purchase.Disabled).IsFalse();
				AssertString(purchase.Caption.Text).IsEqual($"Buy · {price} gold");
				purchase.EmitSignal(Button.SignalName.Pressed);
				AssertBool(shop.IsSold(potion)).IsTrue();
				AssertInt(player.Stats.Gold).IsEqual(gold - price);
				// A potion the hero already carries takes the bought one into its stack.
				InventoryItemSlot bought = player.Inventory.Items.First(entry => entry.Item.DefinitionPath == potion.DefinitionPath);
				AssertBool(ItemIdentity.IsTypeKnown(potion, level.Run.Identification)).IsFalse();
				AssertBool(Panel(buy, potionIndex).Dimmed).IsTrue();

				// Learning a type between the quote and the confirmation changes the price: the shown one is refused.
				int otherIndex = shop.Offers.ToList().FindIndex(offer => offer != potion && offer is ConsumableItem { HasIdentity: true });
				var other = shop.Offers[otherIndex];
				Panel(buy, otherIndex).FocusSlot();
				level.Run.Identification.Identify(((IIdentifiable)other).TypeId);
				gold = player.Stats.Gold;
				buy.Invoke("ui_accept");
				AssertBool(shop.IsSold(other)).IsFalse();
				AssertInt(player.Stats.Gold).IsEqual(gold);
				buy.Invoke("ui_accept");
				AssertBool(shop.IsSold(other)).IsTrue();

				menu.TabStrip.EmitSignal(TabBar.SignalName.TabClicked, (int)RunMenuPage.Sell);
				var sell = (SellTab)menu.SellTab;
				bought.Quantity = 3;
				sell.List.Panels.Single(panel => panel.Slot == bought).FocusSlot();
				// Worn gear is not for sale, so it is not on the page, as in the Inventory.
				AssertBool(sell.List.Panels.Any(panel => panel.Slot != null && player.Inventory.IsEquipped(panel.Slot))).IsFalse();
				int each = shop.QuoteSale(player, bought, 1).Gold;
				AssertInt(each).IsGreater(0);
				// An empty niche of the pack is nothing to sell: clicking one keeps the item selected.
				string[] offered = [.. sell.Prompts.Select(prompt => prompt.Label)];
				ItemSlotPanel empty = sell.List.Panels.Last();
				AssertObject(empty.Slot).IsNull();
				empty.EmitSignal(ItemSlotPanel.SignalName.ItemSelected, empty);
				AssertArray(sell.Prompts.Select(prompt => prompt.Label).ToArray()).ContainsExactly(offered);
				gold = player.Stats.Gold;
				// The engine runs a child's _Input before its parent's: the list sees the button, then the menu takes it
				// for the prompt before the focused niche can turn it into a click.
				var pad = new InputEventJoypadButton { ButtonIndex = JoyButton.A, Pressed = true };
				sell.List._Input(pad);
				menu._Input(pad);
				AssertBool(sell.Card.FirstButton.Hint.UseGamepad).IsTrue();
				AssertInt(bought.Quantity).IsEqual(2);
				PlaqueButton stack = sell.Card.SecondButton;
				AssertString(stack.Caption.Text).IsEqual($"Sell 2 · {2 * each} gold");
				AssertString(stack.Hint.ActionBinding).IsEqual("menu_alternate");
				var key = new InputEventKey { PhysicalKeycode = Key.F, Pressed = true };
				menu._Input(key);
				AssertBool(stack.Hint.UseGamepad).IsFalse();
				menu._UnhandledInput(key);
				AssertBool(player.Inventory.Items.Contains(bought)).IsFalse();
				AssertInt(player.Stats.Gold).IsEqual(gold + each * 3);
				// What took its place is only looked at: the next press sells nothing.
				int kept = player.Inventory.Items.Count;
				sell.Invoke("ui_accept");
				AssertInt(player.Inventory.Items.Count).IsEqual(kept);
				AssertInt(player.Stats.Gold).IsEqual(gold + each * 3);

				// The keeper buys jewelry and spell crystals too, though none known to be cursed.
				foreach (string path in new[] { "res://scenes/items/jewelry/ring/ring_mind_1.tres", "res://scenes/items/crystals/crystal_tremor.tres" })
				{
					Item spare = ItemFactory.Create(TestFactories.Load<Item>(path));
					AssertBool(player.InventoryController.PickupItem(spare)).IsTrue();
					InventoryItemSlot entry = player.Inventory.Items.Single(slot => slot.Item == spare);
					gold = player.Stats.Gold;
					ShopQuote quote = shop.QuoteSale(player, entry, 1);
					AssertInt(quote.Gold).IsGreater(0);
					AssertString(shop.Sell(player, entry, quote)).IsEmpty();
					AssertInt(player.Stats.Gold).IsEqual(gold + quote.Gold);
					AssertBool(player.Inventory.Items.Contains(entry)).IsFalse();
				}
				var cursed = (SpellCrystal)ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/crystals/crystal_tremor.tres"));
				cursed.Curse = TestFactories.Load<CurseProfile>("res://scenes/items/curse_profiles/bloodthirst.tres");
				cursed.RevealCurseStatus();
				AssertBool(player.InventoryController.PickupItem(cursed)).IsTrue();
				AssertBool(shop.QuoteSale(player, player.Inventory.Items.Single(slot => slot.Item == cursed), 1).IsAvailable).IsFalse();

				menu.Close();
				AssertBool(level.GetTree().Paused).IsFalse();
				// The trade paused the game from inside the interaction's commit; the finished channel must not come back.
				AssertBool(hud.InteractionContainer.Visible).IsFalse();
			}
			finally
			{
				PressE(false);
				menu.Close();
			}
		}
	}

	/// <summary>
	/// An unknown type's price depends only on what the hero sees, the same for every potion of one bottle size; a known
	/// type is worth its item's value. Gear's hidden attributes count only once revealed, and a hidden curse never does.
	/// </summary>
	[TestCase]
	public void PricesUseOnlyRevealedProperties()
	{
		var run = new RunState(42);
		var pricing = TestFactories.Load<ShopPricingProfile>("res://scenes/shops/shop_pricing.tres");
		AssertArray(TestFactories.Load<ShopProfile>("res://scenes/shops/quartermaster_profile.tres").Validate()).IsEmpty();
		var healing = TestFactories.Load<Item>("res://scenes/items/potions/potion_healing_small.tres");
		var poison = TestFactories.Load<Item>("res://scenes/items/potions/potion_poison_small.tres");
		var identify = TestFactories.Load<Item>("res://scenes/items/scrolls/scroll_identify.tres");
		var summon = TestFactories.Load<Item>("res://scenes/items/scrolls/scroll_summon.tres");
		AssertInt(pricing.RetailPrice(healing, run.Identification)).IsEqual(pricing.RetailPrice(poison, run.Identification));
		AssertInt(pricing.RetailPrice(identify, run.Identification)).IsEqual(pricing.RetailPrice(summon, run.Identification));
		foreach (var item in new[] { healing, poison, identify, summon })
		{
			run.Identification.Identify(((IIdentifiable)item).TypeId);
			AssertInt(pricing.RetailPrice(item, run.Identification)).IsEqual(item.Value);
			AssertBool(pricing.SalePrice(item, run.Identification) < item.Value).IsTrue();
		}

		var sword = (EquipableItem)ItemFactory.Create(TestFactories.Load<Item>("res://scenes/items/weapons/longsword.tres"));
		sword.Quality = ItemQuality.Magic;
		sword.AttributesKnown = false;
		sword.CurseStatusKnown = false;
		int unknownGear = pricing.RetailPrice(sword, run.Identification);
		sword.Affixes = [new RolledAffix { Modifiers = [new StatModifier { Stat = StatType.Strength, Value = 3 }] }];
		sword.Curse = TestFactories.Load<CurseProfile>("res://scenes/items/curse_profiles/bloodthirst.tres");
		AssertInt(pricing.RetailPrice(sword, run.Identification)).IsEqual(unknownGear);
		sword.RevealAttributes();
		AssertInt(pricing.RetailPrice(sword, run.Identification)).IsGreater(unknownGear);
	}

	private static Player FindPlayer(Level level) => (Player)level.GetTree().GetFirstNodeInGroup("player");

	private static ItemSlotPanel Panel(TradeTab tab, int index) => tab.List.Panel(index);

	private static void PressE(bool pressed)
	{
		Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.E, Keycode = Key.E, Pressed = pressed });
		Input.FlushBufferedEvents();
	}
}