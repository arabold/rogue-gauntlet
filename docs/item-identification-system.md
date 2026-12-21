# Item Identification System

Current-system documentation for hidden item identities. Shared RNG ownership and seed behavior are documented in [randomness and seeds](randomness-and-seeds.md); quality, affixes and curses in [stats and itemization](stats-and-itemization.md).

## Overview

Rogue Gauntlet draws on the original *Rogue* for consumables and jewelry: potions, scrolls, rings and amulets have a hidden identity. Each run randomly assigns every item **type** (e.g. "Healing", "Confusion") a disguising **appearance**: a model and a name ("small crimson potion"). The player sees only the appearance until they discover the effect, by using or wearing the item or by reading a scroll of identify. Once a type is identified, every item of that type shows its true name for the rest of the run. Spells are hidden types too, but keep their element in sight: a crystal, and a wand or staff holding one, read "Crystal of Unknown Fire Magic" and "Wand of Unknown Fire Magic" until the run learns the spell (see [spells](#spells)).

Identification is **per run**. The type→appearance assignment is derived deterministically from the run seed, so it re-randomizes on each new game and regenerates identically on load. The save records which types the player has discovered and the full type→appearance assignment, so a restored run reproduces the exact disguises (see [saving](#saving)).

The effect side is ordinary item data: a potion is a `ConsumableItem` carrying effect entries (`Effects`), a scroll may carry a `ScrollEffect` strategy instead, and jewelry is equipment with intrinsic modifiers. Identification adds a **disguise layer** on top: a stable type id, a pool of appearances, and a per-run service that maps types to appearances and tracks what has been discovered.

## Core types

- `ItemAppearance` (Resource): one disguise, made of a `Descriptor` ("crimson", "golden ruby") and the `Models` it is shown with, keyed by appearance form. Scrolls and jewelry have one model (form `""`); potions have one per size (`small`, `medium`, `large`). The model is the disguise. Scroll appearances also pair a `GlyphId`, `GlyphMesh` and luminous `GlyphColor`, which the [scroll-reading ring](world-effects.md#scroll-reading-preview) shows; the glyph follows the appearance, not the scroll's type.
- `AppearancePool` (Resource): an ordered list of `ItemAppearance`s for one category (potion, scroll, ring, amulet) in [`scenes/items/identity/`](../scenes/items/identity/). It must hold at least as many appearances as the category has types; each holds 12 today.
- `IdentityCatalog` (`identity_catalog.tres`): every active hidden type per category.
- `IIdentifiable` (`common/interfaces/IIdentifiable.cs`): the identity contract, `TypeId` (stable key such as `"potion.healing"`, independent of file path), `IdentityCategory`, `TrueName` and `UnidentifiedNameTemplate` (e.g. `"small {descriptor} potion"`), plus `AppearanceForm`, which of the appearance's models the item shows. `IdentifiableItem : BuffedItem` implements it for potions and scrolls, `IdentifiableEquipableItem : EquipableItem` for jewelry and `SpellCrystal` for spells; C# single inheritance keeps them sibling branches, so `IdentificationService` and `ItemIdentity` consume the interface. `IdentityCategory.Types` is typed as the base `Item` because Godot cannot export a typed array of an interface; callers filter with `.OfType<IIdentifiable>()`.
- `IdentificationService`: per-run state owned by the run's `RunState`. It shuffles each pool against the run seed to assign appearances, resolves an item's appearance and display name, and records discovered types.

## Discovery

Discovery is driven by the player's own item operations. `RunState.IdentifyItemType(item)` records a type and emits `SignalBus.ItemIdentityRevealed` with the disguised and true names, which the [message feed](user-interface.md#message-feed-and-notes) announces ("Small murky potion is Small Potion of Healing"), and `SignalBus.ItemIdentified`, which relabels every open item slot. `PlayerInventoryController` calls it when an item is consumed (before `ItemConsumed` is emitted), when one is equipped (auto-equipped starting gear included), when a crystal is socketed and when a targeted scroll is read far enough to pick a target; the scroll of identify calls it for its target. A player outside a level (a harness) records it in the session's run, which its names read. A class's starting kit is known from the start (`PreIdentifiedTypeIds`): the Mage knows its healing potions and its wand's Fireball.

Identity is **type-level**, not instance-level, so stacking and inventory saving are unaffected: two unidentified potions of the same type stack normally, and identifying one reveals the whole stack.

## Display resolution

UI and world pickups ask for presentation instead of reading the item's true `Name` or `Scene` directly. The guiding rule: **an item looks like its type's run appearance for the whole run, identified or not; only its label changes.** Healing might be a crimson bottle this run and a cobalt one the next. Identifying a "small inky black potion" renames it "Small Potion of Poison" but leaves the bottle as it looked.

- **Labels:** `ItemIdentity.ResolveDisplayName(item)` returns the disguised name until the type is identified, then the true name; `ItemIdentity.ComposeDisplayName` adds the quality word, "Cursed" and capitalization once ("Small crimson potion", "Shiny golden ruby ring"). It surfaces in the run menu, the shop and the log.
- **Models:** `ItemIdentity.ResolveScene(item)` returns the run appearance's model for the item's `AppearanceForm`. World pickups (`LootableItem`), item icons, the quick slots and `BoneAttachmentManager` all show it. Identity definitions leave their own `Scene` empty, so no model is tied to a type; pickup, drop and equip check the resolved model instead. `ItemCatalogTest` enforces this.
- **Running a scene directly:** `GameSession.Run` creates a run on first use when none was started or loaded, and its identification initializes from that seed on first use, so a directly run `main.tscn` shows disguises exactly like a run started from the menu. `ItemIdentity` reads the session's run for UI-wide display; gameplay reads the same run through its `Level`.

### Model and size: two independent channels

- **Model = per-run disguise.** Every category draws its appearances from Asset Studio models: potions in 12 colors, each in three sizes; scrolls as 12 color-and-rune models with NetHack-style labels; rings and amulets as 12 material-and-gem models each. A potion's color is the only cue for its type, so no two may read alike; an Asset Studio test enforces a minimum distance between liquid tints. The model is deliberately *unrelated* to the effect; it is the only thing the player learns to associate with an effect, and only after identifying it. Jewelry descriptors read `{material} {gem}` ("golden ruby", "wooden jade"), and material is part of the disguise, never a sign of strength: a "wooden coral amulet" can turn out to be an "Amulet of Strength". Jewelry true names carry no material.
- **Quality = per-item strength (jewelry).** Like NetHack's per-ring enchantment, each ring or amulet rolls a visible [quality](stats-and-itemization.md#equipment-quality-affixes-and-enchantment): Poor and Superior scale its bonus, harmful types included, and Magic and Rare add affixes from the jewelry roll tables. The quality is never part of the disguise: its word leads the unidentified name and its color shows everywhere, so "shiny golden ruby ring" and "magic golden ruby ring" are the same unknown type in two qualities. A type's tiers (1–5, deeper ones giving more) share its appearance and name.
- **Size = potency (potions only).** A potion type has small, medium and large definitions that share one `TypeId`, so they share the run's color and differ only in bottle size and magnitude. Potency is authored entirely in the buff.

There is no separate "unknown" model and no model swap on identification.

## Saving

`SaveGame` stores an `IdentificationSaveData`: the discovered type ids and the full `TypeId → descriptor` assignment. A restored save therefore reproduces the exact disguise every item had, even if the catalog changes; the seed-derived shuffle remains the baseline only for types the save does not name. Items persist by definition path as usual.

## Potion effects

Potions follow Rogue and NetHack. Effects map onto the [effect list](stats-and-itemization.md#buffs-and-status-conditions): each potion draws its entries from it, and a new potion needs a new entry kind only when no listed effect does what it is. Every type comes in small, medium and large, and size sets the strength.

| Potion | Effect | Entries |
| --- | --- | --- |
| Healing | heals over a few seconds; cures every affliction | `CureEffect` + `HealthOverTime` |
| Strength, Dexterity, Vitality, Intelligence | raises the attribute for good: +1, +2 or +3 by size | `AttributeEffect` |
| Poison | damage over several seconds, less than healing of its size restores | `HealthOverTime` + `poisoned` |
| Slowness | halves the hero's speed | `StateEffect` Slowed + `slowed` (`SlowStatusComponent`) |
| Blindness | vision closes to a circle around the hero | `StateEffect` Blinded + `blinded` (blindness screen effect) |
| Confusion | movement staggers off course; faint poison overlay | `StateEffect` Confused + `confused` (`ConfusionComponent`) |
| Mind Vision | every monster on the floor shows through walls and fog and on the floor map, for 45, 90 or 180 s by size | `StateEffect` MindVision + `mind_vision` |
| Detect Magic | shows which gear and crystals are cursed, names the spells of crystals, wands and staves and the unknown properties of Rare gear, the hero's own only (small), also within 30 m (medium) or on the whole floor (large) | `DetectMagicEffect` |
| Stone Skin | resists fire, earth, air and water by 20%, 30% or 40% by size for 60 s | `StatChange` of the four resistances + `stone_skin` |

Good and bad outcomes sharing the same disguise pool is what creates the risk and reward of drinking an unknown potion. Not yet in the catalog: Raise Level (leveling exists, the potion does not), Hallucination (fake monsters), and See Invisible and Levitation, each of which needs its system first.

**Detect Magic** reveals the curse status of every weapon, armor, jewel and crystal it reaches, as Cursed (with its penalty and aura) or Uncursed, and the spell of every crystal, wand and staff among them, learned for the run as socketing or wielding would teach it. Magic and Rare gear it reaches is marked `MagicSensed`: every property shows its name, so a Rare's "Unknown property" lines become "+? Fire Damage". Nothing else: affix numbers and the types of potions, scrolls and jewelry stay hidden, so the scroll of identify remains the way to read one item whole, while the potion reads many items at once. Mostly it finds curses. What it reveals stays known; it is never timed, and it lights no aura of its own.

## Per-item knowledge

Type knowledge is per run; attribute and curse knowledge belong to each equipment or crystal instance, and both are saved with the item:
- An affix's **name** is public: a Magic item drops as "Vicious Broadsword of the Ox", on the floor too, and a Rare, which goes by a name of its own ("Gloom Fang"), lists two of its affixes by name, the first prefix and the first suffix. Its other affixes read "Unknown property" until Detect Magic names them (`EquipableItem.IsNamed`).
- An affix's **numbers** are not. `EquipableItem.AttributesKnown` is false for Magic and Rare items when they drop, and their named properties read "+? Strength". It is true for every other quality, for definitions and for fixed creation. The item's own damage, armor and handling are always public.
- `CurseStatusKnown` is false for every rolled item, crystals included (`ICursable`, shared by `EquipableItem` and `SpellCrystal`). See [curses](stats-and-itemization.md#equipment-quality-affixes-and-enchantment).

| Learned by | Type (run-wide) | This item's attributes | Curse status |
| --- | --- | --- | --- |
| Consuming a potion or scroll | ✓ | – | – |
| Equipping | ✓ (a wand's spell too) | – | ✓ |
| Using it (about a floor of fighting) | – | ✓ | – |
| Socketing a crystal | ✓ (its spell) | – | ✓ (a curse passes to the weapon) |
| Trying to remove a worn cursed item | – | – | ✓ (cursed) |
| Scroll of Identify | ✓ | ✓ | ✓ |
| Scroll of Enchantment | – | ✓ | ✓ (lifted) |
| Scroll of Remove Curse | – | – | ✓ (lifted) |
| Potion of Detect Magic | ✓ (spells only) | – (names unknown properties) | ✓ |
| Buying from a shop | – | ✓ | ✓ (uncursed) |

Each `EquipableItem` owns what is known about it: `RevealAttributes()`, `RevealCurseStatus()` (equipping), `RevealAll()` (the scroll of identify, shop stock) and `LiftCurse()` (Enchant and Remove Curse). Each emits the item's own `Changed`, which `ItemSlotPanel` follows to relabel just that slot.

**Learning by use.** Worn gear with hidden numbers learns them (`EquipableItem.Familiarity`, saved, 0 to 1; `Learn`): a weapon from the hits it lands, armor and shields from the blows that reach their wearer, jewelry from time worn (`LearnsBy`). `GearFamiliarityComponent` on the player counts them, and `familiarity_profile.tres` sets how many make a lesson (40 hits, 12 blows, 4 minutes: about one floor of fighting). The tooltip says how ("Land hits with it to learn its numbers · 25%"), and the log says when ("You know your Vicious Broadsword well now", `SignalBus.ItemAttributesLearned`). The hidden numbers count from the moment the item is worn; the run menu's stat sheet only leaves them out of the values it shows and marks each readout they touch "(+?)" (`PlayerStats.KnownView`).

`ItemIdentity` gates every UI surface that could leak hidden knowledge:
- `IsTypeKnown(item)` hides a jewelry, potion or scroll type behind its disguise.
- `AreStatsKnown(item)` additionally needs the item's own numbers. Without them `ItemDetailsView` shows the base lines and each named affix with "?" for its value; a Rare's unnamed affixes read "Unknown property". Names never wait on numbers: a known type always shows its full name, prefix and suffix included.
- `IsSpellKnown(item)` hides a crystal's, wand's or staff's spell: its tooltip lines, badge and name read only the element until the spell is known.
- `IsFullyIdentified(item)` also needs the spell and the curse status. It is what makes an item a valid target for the scroll of identify.

`CurseStatusKnown` gates the "Cursed"/"Uncursed" line under the item's name, the penalty lines, the "Cursed" name prefix, and the curse aura on world, equipped and inventory models (see [world effects](world-effects.md#item-auras)). The quality is deliberately visible either way, so name color, the quality line and `ItemSlotPanel`'s tint use `GamePalette.Quality` without those checks. Shop prices follow the same gates (see [shops](shops.md#prices)).

## Spells

A spell is a hidden type that belongs to its crystal (`SpellCrystal : IIdentifiable`, `TypeId` `spell.<file>` from its `SpellDefinition`, such as `spell.fireball`). A wand or staff holding the crystal shares its knowledge (`ItemIdentity.HiddenType`), so learning Fireball names every Fireball crystal and Fireball wand at once. Crystals keep their element's model and wands their element's bolts and aura, so the element is never secret; the name reads it ("Crystal of Unknown Water Magic", "Wand of Unknown Fire Magic"), and the tooltip says "Unknown water spell" without the spell's lines or badge. Wielding the wand or socketing the crystal reveals the spell at once, as wearing reveals jewelry; the scroll of identify and the potion of Detect Magic do too. An unknown crystal sells at a flat price, like a potion (see [shops](shops.md#prices)).

A dropped crystal rolls a curse at equipment's chance (`LootRoller.RollCurse`), hidden until known. Socketing a cursed crystal passes the curse into the weapon (`MagicStaff.Socket`), known at once: the weapon keeps its crystal and stays in hand until Remove Curse lifts it. Remove Curse, Identify and Detect Magic take crystals as targets.

## Scrolls and targeting

Scroll effects like identify, enchant, teleport or summon aren't on the effect list, so they can't reuse `BuffedItem.Effects`. `ScrollEffect : Resource` (`scenes/items/scrolls/ScrollEffect.cs`) is an authored strategy exported on `Scroll : ConsumableItem`: `Apply(player)` for untargeted effects (teleport, summon), or `RequiresTarget = true` plus `IsValidTarget`/`ApplyToTarget` for effects that need a chosen inventory slot (identify, enchant, remove curse). Its `Message` is the line the hero's log says once it has worked, as the reader sees it (`{item}` names the chosen item); an identify that reveals a type leaves that to the reveal line. Pure buff and debuff scrolls (haste, protection, rage, weakness, vitality, clarity) need no `ScrollEffect`; they just list their `Effects`, exactly like a potion.

**Targeting flow:** **Read** on a targeted scroll in the run menu's Inventory tab does not consume it immediately. `InventoryTab` handles it: if nothing is a valid target, it shows a banner and the scroll is *not* consumed; otherwise it identifies the scroll's own type (reading it far enough to pick a target reveals what it is, even on cancel) and enters targeting mode. Ineligible slots dim (`ItemSlotPanel.SetTargetingState`), cancel backs out, and confirming an eligible slot calls `PlayerInventoryController.TryUse`, which revalidates both entries, applies the effect once, and then consumes the scroll. A cancelled or no-target read never wastes the scroll.

## Jewelry

`IdentifiableEquipableItem : EquipableItem, IIdentifiable` (`scenes/items/IdentifiableEquipableItem.cs`) is the ring and amulet base. It duplicates `IdentifiableItem`'s identity exports (the accepted cost of the sibling-branch split) and adds `IntrinsicModifiers`, a plain `StatModifier[]` rather than an effect entry, so two worn instances of the same ring type register their contributions under distinct item-instance sources and reverse independently on unequip. The authored values are the tier's baseline; the item's rolled `MagnitudeScale` scales them and its quality's affixes add to them. There are nine ring types (two worn at once) and seven amulet types (one neck slot), listed in the [catalog](item-catalog.md#jewelry-16-types-68-definitions); amulets give more per piece than rings for that reason. World models come from the run appearance.

Wearing jewelry identifies its type and curse status for free, as consuming identifies a potion; its affix numbers, like any gear's, come from wearing it a while.
