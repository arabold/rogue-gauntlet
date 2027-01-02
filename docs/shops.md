# Shops

A shop greets the hero as each new realm begins, right after the previous realm's gatekeeper: the Quartermaster trades from a stall in a shop room near the arrival stairs on the first floor of every realm after the Garrison (depths 6, 11, 16, 21 and 24). The keeper uses the unhooded Rogue model and Ranger Coat. A head-sized gold **!** floats above the keeper, the mark of an NPC the hero can interact with, and pulses with a stretch and squash; it turns to face the camera however the keeper stands. In range and focused, it gives way to **Trade**. Hold **E** or the gamepad's interact button for half a second to open the trade in the run menu, which pauses the game.

## Placement

A [realm](level-design.md#current-generation) lists the shops on its floors. Each `ShopPlacementProfile` names a realm floor (1 is the realm's first depth), so a keeper moves with its realm's depth band, and the shop is that floor's headline. Below the deepest realm's band, where the last realm carries on, no shops stand.

The placement also names the shop's own room ([merchant_shop.tres](../scenes/levels/rooms/room_types/merchant_shop.tres)) and the stall in it. Layouts place that room as the floor's headline, and the ones that spread rooms far apart (the Mines' plans) put it as close to the arrival as their spacing allows. It is never locked, takes the realm's walls, floor and lamps, and draws its furnishings anew each time: casks, jars, maps, a hammock, armor or a crane among the crates. Monsters and loot stay out of it.

Generation stands keepers after locks and keys and before fountains, chests, traps and loose loot. The keeper stands at an end of the stall's counter, or before it when the stall backs onto the wall nearest the camera. If the layout had no space for the room, the keeper takes a free room tile that the hero reaches without keys, preferring the arrival's room and a spot a few metres ahead of the arrival. It follows the loot rules for stair landings, keys and the gatekeeper's arena, and the loot placed after it keeps its usual spacing from the keeper. A keeper is a solid prop like a chest: it must keep door swings clear and leave no inaccessible pocket, and the navigation grid treats it as an obstacle. The hero, monsters and projectiles cannot pass through it. Dropped loot, teleports and summons do not land inside it, and no pack spawns beside the counter. A layout without a spot for a keeper is retried like one without stairs, so a seed never loses its shop. See [level design](level-design.md#shops).

## Trading

A keeper's trade opens the [run menu](user-interface.md#in-run-screens) on its **Buy** and **Sell** tabs, with the run's own tabs hidden. Selecting an item only inspects it and quotes its price. The priced button or its accept key trades at that quote, and the alternate key sells the whole stack at its displayed total. If the price changed in between, the shop refuses the trade until the hero confirms the new price. Buy one offer at a time; a stack offer, such as bolts, comes whole at its count times the price. A sold offer stays on the shelf, dimmed (a pack the hero has outgrown leaves it), and the Sell tab lists what the hero carries and does not wear, dimming what the keeper would not buy. A dark button says why a trade is blocked. After a sale the next item is selected, but the keys rest for one press, so pressing on never sells something unseen. A compatible stack can accept a purchase in a full pack. Trades go through `PlayerInventoryController` (a purchase is an acquisition, with a quick slot and a log line; a sale is a hand-over), commit atomically and cannot lose items or gold.

## The Quartermaster's shelf

| Stock | Quantity | Drawn from |
| --- | ---: | --- |
| Backpacks | One of each unlocked upgrade | Reinforced from depth 6 (500 gold), Expedition from depth 16 (1,000 gold) |
| Food | 2 | Bread loaves, never tainted |
| Potions | 2 different | Healing and attribute potions, weighted toward healing: small at depth 6, medium at 11 and 16, large from 21 |
| Scroll | 1 | Identify, Protection or Remove Curse |
| Tool | 1 | A lockpick, for optional locked rooms under the usual door rules |
| Bolts | 2 different | Stacks of about six [special bolts](weapon-attack-system.md#special-bolts), priced per bolt |
| Weapons | 2 different | The [loot weapons](../scenes/items/loot/pools/weapons.tres) of the realm's own tier |
| Armor | 1 | The [loot armor](../scenes/items/loot/pools/armor.tres) of the realm's own tier: body armor, helmets and shields |

Every later Quartermaster carries the same unlocked upgrades. A hero can jump straight from 20 to 30 slots. Only larger packs appear on the shelf. Buying an upgrade immediately removes it and any smaller packs from view. A lucky hero can also [find a pack early](item-catalog.md#source-budgets-and-eligibility).

Each stock category rolls independently from authored counts and depth eligibility, so adding equipment varieties cannot crowd out supplies. Equipment rolls under the shop's own creation policy, at most Superior and never cursed, with its stats shown and marked uncursed. Equipment comes from the same pools as loot, so a new weapon or suit is on sale without touching the shop. `NewestTierOnly` keeps the shelf to the newest [tier](stats-and-itemization.md#loot-eligibility) at its depth (tier 2 at depth 6, tier 5 from 21), of the pieces the run has debuted by then, and leaves out older tiers that still drop beside it. Each purchase reduces the remaining quantity for the run. The hero's level and return visits do not affect stock. See the [item catalog](item-catalog.md) and [itemization rules](stats-and-itemization.md).

Potions and scrolls use the same display names, models and knowledge checks as the Pack. A purchased item keeps its normal run appearance and shows its true name only if the run has learned the type through the usual rules. The shop communicates that it stocks beneficial supplies; within that selection, price, order, copy and previews disclose only what the hero already knows or can see, such as bottle size. Merchants are reputable: they sell neither cursed gear nor tainted food, and buy no gear known to be cursed. See [item identification](item-identification-system.md).

## Prices

Every item's `Value` is its price once the hero knows what it is; that is the only price scale, so a new item is priced where it is authored. Until then, the shared `ShopPricingProfile` prices an unidentified item by what the hero sees: its identity category and appearance form (`potion:small`, `scroll`, `crystal` for a spell not yet learned), else a flat fallback. Equipment adds its visible quality's multiplier and a capped premium for revealed affixes. Hidden attributes never change a price.

A keeper buys the categories its profile accepts (the Quartermaster: unequipped weapons, armor, jewelry, spell crystals, potions, scrolls and bolts) at the profile's `ResalePercent` of the current retail value, a fifth, rounded down per unit. Sales leave the shelf as it was. When tuning a merchant, check price changes against the resale spread so that learning a potion or scroll cannot make a purchase profitable on its own.

A shop's effect is bounded by its stock, so the [balance model](balance-model.md#shops) does not simulate gold; it compares the gold a hero gathers before a shop with the shelf's price instead.

## Authoring a shop

- Instance or inherit the [Quartermaster scene](../scenes/shops/quartermaster.tscn) and assign the keeper's character scene, outfit, idle animation and interaction prompt in the Inspector. Keep its solid `Body` on the props layer and the root in the `prop` group. The **!** is the shared [interaction marker](../scenes/components/interaction_marker.tscn), which any `InteractiveComponent` can show as its `IdleMarker`; its `UprightBillboard3D` keeps it facing the camera, and the world marker shader (`world_marker.gdshaderinc`) lights it from a fixed key light like the lock gems, so scene lights never flatten it.
- Assign a `ShopProfile` to the `ShopComponent`. Configure the display name, accepted goods (`Buys`), stock allocations, item creation policy and pricing. Each allocation references a weighted `LootPool`; equipment stock can share the loot pools, with `NewestTierOnly` to leave out older tiers. Reuse the shared `ShopPricingProfile` to keep valuation consistent across merchants, and price new items through their `Value`. Generation rejects a profile that fails `ShopProfile.Validate()`, such as one whose creation policy rolls curses or tainted food.
- Add a `ShopPlacementProfile` to the realm's `Shops`. Set a stable ID, the realm floor index, the keeper scene, the shop room and its stall, and the preferred distance from the arrival for floors without the room. The stall must be a required piece of the room, and the room must support the look of every realm that uses the placement. Keep each ID unique within its realm and each stock ID unique within its profile.

Each keeper rolls its own deterministic shelf, one reward stream per stock category named after the floor, the keeper and the category. A sold offer joins the run's cleared entities, saved with the player's gold and inventory in the same run snapshot, so revisiting or reloading preserves depletion. See [saved world differences](randomness-and-seeds.md#saved-world-differences).

A warded threshold for the shop room, and other merchants, are proposed in the [shop expansion design](specs/shop-design.md).
