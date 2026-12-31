# Item knowledge and loot variety

Status: slices 1–3 built on `claude/item-knowledge`; slices 4–5 not started. Loot today names a Magic or Rare item only after it is worn or identified, every family has three rungs, Rares share Magic's naming and drop from floor 5. This plan keeps the roguelike mystery while making drops read and feel different from the first floor: names show at once, numbers are learned by use, more rungs and earlier Magic and Rare give more to find, and Rares get names of their own. It builds on [item identification](../item-identification-system.md), [stats and itemization](../stats-and-itemization.md) and [depth-leaning rolls](../stats-and-itemization.md#equipment-quality-affixes-and-enchantment).

## Rules

The same rules hold for every Magic and Rare weapon, armor piece and jewel whose type is known. A jewel whose type is still hidden shows only its quality word and disguise, as today.

| Layer | Shown | Revealed by |
| --- | --- | --- |
| Quality | color and word, always | never secret |
| Named properties | the first prefix and first suffix: in the name ("Vicious Broadsword of the Ox") and as tooltip lines without numbers ("+? Damage", "+? Strength") | shown on drop, lying on the floor too |
| Further properties (Rare only) | "Unknown property" | Detect Magic names them ("+? Fire Damage"); Identify or use reveals them whole |
| Numbers | "+?" until known | familiarity (use), the scroll of Identify, the scroll of Enchantment |
| Curse | nothing until known | equipping (and the item is stuck), Identify, Detect Magic, Remove Curse, Enchantment |

- **Learning by use (familiarity).** A worn unfamiliar item learns its numbers as it is used, about one floor of fighting: a weapon by hits it lands, armor and shields by blows the hero takes, jewelry by time worn. Progress is saved on the item, never lost, and counts only while the item is worn. The tooltip says how ("Land hits with it to learn its numbers") and how far along it is. Learning it whole logs a line naming the item.
- **Equipping reveals the curse, nothing more.** Wearing an unknown item is a gamble on the curse; its numbers still need use or Identify.
- **The scroll of Identify reads everything at once**, before the item is ever worn: numbers, every property, the curse.
- **Detect Magic** reveals curses and the names of a Rare's unknown properties, never numbers. It no longer marks gear with an element aura; the curse aura and a wand's or staff's spell aura stay.
- **Unknown numbers still apply.** The run menu's stat sheet shows the known value and "(+?)" where worn unfamiliar gear adds to a stat, so the sheet never gives a number away.
- **Prices** pay the affix premium only for known numbers, as today.

## Slices

### 1. Knowledge layers and learning by use

```text
scenes/items/
  ~ EquipableItem.cs          familiarity, named/unknown affixes, equip reveals curse only
  ~ Weapon.cs                 learns by hits; element icon once the element affix is named
  ~ Armor.cs                  learns by blows
  ~ affixes/LootRoller.cs     familiarity starts at 0 for hidden numbers
  ~ identity/ItemIdentity.cs  names always composed from affixes once the type is known
scenes/player/
  + GearFamiliarityComponent.cs  counts hits, blows and worn time for worn unfamiliar gear
  + FamiliarityProfile.cs        hits, blows and seconds to learn an item
  + familiarity_profile.tres
  ~ player.tscn                  hosts the component
  ~ resources/PlayerStats.cs     KnownView: the sheet without unknown affix numbers
scenes/buffs/
  ~ DetectMagicEffect.cs      names unknown properties instead of marking an aura
scenes/effects/world/
  - SensedMagicAuraRule.cs
  ~ item_aura_presenter.tscn  curse and spell rules only
scenes/ui/
  ~ menu/ItemSummary.cs       "+?" lines, unnamed properties, familiarity line
  ~ menu/AttributeReadout.cs  "(+?)"
  ~ menu/ResistanceReadout.cs "(+?)"
  ~ menu/InventoryTab.cs      reads the known view
scripts/
  ~ SignalBus.cs              ItemAttributesLearned
  ~ logging/GameNarrator.cs   learned line
  ~ saves/SaveGame.cs, saves/ItemSaveCodec.cs   Familiarity; version bump
```

```csharp
public enum FamiliarityKind { Wear, Hits, Blows }

// EquipableItem
[Export] public float Familiarity { get; set; }          // 0..1; 1 reveals the numbers
public virtual FamiliarityKind LearnsBy => FamiliarityKind.Wear;
[Export] public bool MagicSensed { get; set; }           // Detect Magic named every property
public bool IsNamed(RolledAffix affix);                   // first prefix, first suffix, or all once sensed or known
public IEnumerable<StatModifier> KnownModifiers { get; } // base, known affix numbers, known curse
public bool HasHiddenNumbers { get; }
public bool Learn(float progress);                        // adds progress; true when it completes the item
public void RegisterKnownStats(PlayerStats sheet);        // the sheet's known view, hand-local for weapons

// PlayerStats
public PlayerStats KnownView(IReadOnlyCollection<EquipableItem> worn, out HashSet<StatType> hidden);

// GearFamiliarityComponent : Node
[Export] public Player Player { get; set; }
[Export] public FamiliarityProfile Profile { get; set; }

// FamiliarityProfile : Resource
[Export] public int HitsToLearn { get; set; } = 40;
[Export] public int BlowsToLearn { get; set; } = 12;
[Export] public float SecondsToLearn { get; set; } = 240;

// SignalBus
[Signal] public delegate void ItemAttributesLearnedEventHandler(Player player, EquipableItem item);
```

```text
SignalBus.CombatContactResolved (feedback)
└─ GearFamiliarityComponent.OnContact
   ├─ owner is the hero, contact landed ─ each worn LearnsBy Hits ─ item.Learn(1 / HitsToLearn)
   └─ target is the hero's hurt box     ─ each worn LearnsBy Blows ─ item.Learn(1 / BlowsToLearn)
GearFamiliarityComponent._PhysicsProcess(delta) ─ each worn LearnsBy Wear ─ item.Learn(delta / SecondsToLearn)
item.Learn completes ─ RevealAttributes ─ SignalBus.EmitItemAttributesLearned ─ GameNarrator logs it
```

Verify: tests drive a worn Magic sword through hits in the combat harness and check its tooltip turns from "+?" to numbers; Identify reveals an unworn Rare whole; equipping reveals only the curse; Detect Magic names a Rare's unknown properties and no aura; familiarity survives save and load; the stat sheet shows "(+?)" and the known value.

### 2. Earlier Magic and Rare, finer rungs

- **Quality ladder:** Magic from floor 1 (start weight 1.0, +1.48 a depth); Rare from floor 3, its affixes 3 → 5 with depth (was 3 → 4). Enchanting grows to five affixes.
- **Rungs:** about five ordered rungs per family instead of three, each name a range hint: values fill the gaps between today's rungs and never stack wide overlaps ("of the Ox" +1–2, "of the Boar" +2–3, "of the Titan" +3–4, "of the Mammoth" +4–5, "of the Giant" +5–7). Elemental damage and resistance ladders get a middle rung, with the three ranges split evenly over today's span.
- **Top rung:** more rungs climb past the last one faster (`AffixFamily` is unchanged), so each top rung's range is narrowed until the run's last depth rolls what the three-rung ladder rolled there. Tier weights are refit so each family's weight curve stays the same. Flat and percent pairs keep sharing their ladder depths.

| Family | Rungs, first depth |
| --- | --- |
| strength | of the Ox 1, of the Boar 4, of the Titan 8, of the Mammoth 12, of the Giant 16 |
| dexterity | of the Fox 1, of the Cat 4, of the Elves 8, of the Viper 12, of Shadows 16 |
| intelligence | of the Owl 1, of the Scholar 4, of the Sage 8, of the Oracle 12, of the Magi 16 |
| vitality | of the Bear 1, of the Oak 4, of the Troll 8, of the Mountain 12, of the Colossus 16 |
| health | of Vigor 1, of Stamina 4, of Life 8, of Fortitude 12, of the Juggernaut 16 |
| plating | Sturdy 1, Reinforced 4, Fortified 8, Ironclad 12, Mithril 16 |
| warding | Guarded 1, Shielded 4, Warded 8, Unyielding 12, Impenetrable 16 |
| sharpness | Sharp 1, Jagged 3, Vicious 6, Cruel 10, Brutal 14 |
| ferocity | Fierce 1, Feral 3, Savage 6, Ruthless 10, Merciless 14 |
| keenness | Keen 4, Biting 8, Deadly 12, Lethal 16, Vorpal 20 |
| speed | of Haste 6, of Swiftness 10, of Alacrity 14 |
| elemental damage, prefix | Flaming, Searing, Blazing · Crushing, Shattering, Quaking · Shocking, Thundering, Stormcharged · Freezing, Frigid, Glacial (6, 11, 16) |
| elemental damage, suffix | of Fire, of the Salamander, of the Phoenix · of Earth, of Stone, of the Golem · of the Wind, of the Storm, of the Tempest · of Frost, of Ice, of Winter (6, 11, 16) |
| resistance, prefix | Fireproof, Flameward, Dragonscale · Rooted, Stoneskin, Bedrock · Insulated, Grounded, Stormproof · Frostproof, Furred, Glacial (6, 11, 16) |
| resistance, suffix | as elemental damage's suffixes |

Verify: `EquipmentRollTableTest` ladders climb in order and every rung rolls somewhere; `LootTableDepthTest` and `ItemQualityTest` cover the new floors; the roll tables' `Validate` stays clean.

### 3. Rare names

A Rare is named like a Diablo rare: two evocative words from lists per item kind ("Gloom Fang"), and its tooltip shows the base on a second line ("Longsword"), its two named properties as lines and the rest as unknown properties. A wand or staff keeps its spell after the name ("Gloom Twig of Fireball"). The name gives nothing away, so Rare jewelry shows it while its type is hidden, with the disguise on the second line. First words stay clear of element words, so a name never hints at an element the item lacks.

```text
scenes/items/quality/
  + RareNameProfile.cs       first words, and nouns by item kind
  + rare_names.tres
  ~ QualityLadder.cs         RareNames
  ~ quality_ladder.tres
scenes/items/
  ~ EquipableItem.cs         RareName (saved), NameKind
  ~ Weapon.cs, MagicStaff.cs, Armor.cs, IdentifiableEquipableItem.cs   NameKind
  ~ affixes/LootRoller.cs    names a Rare after its roll and when enchanting makes one
```

```csharp
// RareNameProfile : Resource (built)
[Export] public string[] FirstWords { get; set; } = [];
[Export] public Godot.Collections.Dictionary<string, string[]> Nouns { get; set; } = [];
public string Roll(EquipableItem item, RandomNumberGenerator rng);

// EquipableItem
[Export] public string RareName { get; set; } = "";
public virtual string NameKind => "";   // sword, axe, blunt, dagger, spear, crossbow, wand, staff, helmet, body, shield, ring, amulet
```

Verify: a rolled Rare reads its two-word name everywhere a name shows, the tooltip's second line is the base, names survive save and load, every kind has nouns.

### 4. Named artifacts (not started)

Hand-authored artifacts above Rare in our own words, NetHack-style: one definition each with fixed properties and a story line, from the third realm, by a per-run chance (`PlacementProfile.RunChance`), at most once per run. A new quality color (orange, reserved for this). Each known at once by name, its numbers learned like any other item.

### 5. New effects by realm (not started)

New families unlock one realm at a time, drawn from the [fixed effect list](../stats-and-itemization.md#buffs-and-status-conditions): on-hit life drain, chill toward freeze, burn, petrify, paralyze; armor on weapons and thorns on armor; roguelike utility (warning, searching, light, stealth, free action, slaying a monster kind). On-hit effects build a meter or fire every few hits rather than rolling a chance, and a property shows itself the first time it triggers.
