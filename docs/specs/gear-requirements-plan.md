# Gear requirements and weapon speed

Status: slice 1 (speed) and slice 2 (requirements) done 2026-12-14; slice 3 (grades off the curve) built, waiting on a playtest; slice 4 not started. This plan makes weapon choice more than a damage comparison: an item asks for attributes, the hero wears only what it can carry, and weapons differ in speed. It answers the roadmap's [gear requirements](../development-roadmap.md) entry and builds on [stats and itemization](../stats-and-itemization.md), [weapon attacks](../weapon-attack-system.md), [character classes](../character-classes.md) and the [balance model](../balance-model.md#gear).

## Today

- `Weapon.RequiredStrength` and `Armor.RequiredStrength` sit on about 100 items, hand-authored, never enforced and never shown; the [item catalog](../item-catalog.md) calls them advisory. They do not follow tiers: wands ask for up to 21 Strength, a tier 4 staff for less than a tier 2 one, daggers for none.
- Any class equips anything. Only the balance model separates them: `CLASSES[...]["uses"]` names the weapon kinds each class picks up.
- Attack speed already differs by kind. `derive` writes `PerformDuration` from `WEAPONS[...]["cycle"]`: daggers 0.33 s, swords 0.45, axes 0.52, maces and hammers 0.59, two-handed swords 0.59, two-handed axes 0.65, warhammers 0.76, crossbows 0.56 held, wands and staves 0.6. Every kind is fitted to one damage per second, every item of a kind and tier is identical, the item lines show no speed, and nothing in the game changes attack speed: Haste and "of Haste" move the hero, Dexterity only adds critical chance.
- Classes grow attributes at fixed rates, and the expected hero drinks about 19 attribute potions a run, about 7 points of every attribute by the last floor (`model.potion_attribute_points`). The affix ladders ("of the Ox" +1–2 from depth 1, "of the Titan" +3–4 from 8, "of the Giant" +5–7 from 16) and rings of an attribute add more. Expected attributes from levels and potions on arriving at each tier's first depth, with today's class numbers (`model.attributes`; [archetypes](#archetypes) proposes a retune):

| Tier (depth) | STR: Barbarian, Knight, Rogue, Mage | DEX: Rogue, others | INT: Mage, others |
| --- | --- | --- | --- |
| T1 (1) | 12, 9, 9, 6 | 15, 8–10 | 15, 5–8 |
| T2 (6) | 16, 12, 12, 8 | 19, 10–12 | 19, 7–10 |
| T3 (11) | 20, 15, 14, 10 | 23, 13–14 | 23, 10–12 |
| T4 (16) | 24, 18, 17, 12 | 27, 15–16 | 27, 12–14 |
| T5 (21) | 27, 21, 19, 14 | 31, 17–18 | 31, 14–16 |

## Rules

- **Locks, not penalties** (decided 2026-12-28, save version 215). The first version let any hero wear anything at a 20% penalty, up to rooting a hero in full unmet plate; the penalties were hard to read and weakened the choice. Now the hero cannot wear what it lacks the attributes for, gear it stops carrying comes off, and cursed gear stays on without effect. The rules are in [equipment requirements](../stats-and-itemization.md#equipment-requirements).
- **Requirements come from the archetypes.** Each family names who should wear it comfortably, from the [archetype table](#archetypes): at tier 1 and at tier 5, blended in between. An item asks what that blend has on reaching the depth where its tier first drops, levels, potions and jewelry included, then more or less by its power (see [deriving a requirement](#deriving-a-requirement)). Quality and affixes leave it alone: a Superior or Magic item is stronger than its base and asks the same.
- **A fluent transition, not class gear.** Requirements say who handles an item early, who late and who hardly ever; any hero can raise an attribute with potions, affixes and rings and reach further.
- **Early game forgives.** Most families start at a low archetype and climb, so tier 1 items fit most heroes: a tier 1 shield even the Mage, a tier 1 wand all but the Barbarian, which keeps it for later. A tier 1 staff or two-handed weapon is still its archetype's.
- **Every archetype keeps its own gear.** At every tier, each family has bases its home class wields without jewelry of that attribute; `audit` flags a family and tier that has none.
- **Some items are out of reach.** A base above its tier's curve asks more than its archetype's expected hero has: the best staves and wands want Intelligence potions beyond the expected ones or a better ring, and a Mage wearing Strength or Dexterity jewelry instead may miss them until it swaps.
- **Several attributes.** A family or a base may ask for two attributes from any tier: heavy armor Strength and Dexterity, which keeps it from the Barbarian and the Rogue; magic robes Intelligence and Dexterity from tier 3.
- **Mana is a requirement too, already.** A spell's level follows its focus's tier, and every class but the Mage holds about one cast of its tier's spell (see [archetypes](#archetypes)).
- **Attributes round down.** A hero's attributes count and show as whole points rounded down, 30.9 Intelligence as 30, and requirements are whole points. What attributes do (damage, mana, critical chance) keeps the fraction.
- **Requirements are never secret.** They show on unidentified items, as a hero can judge a weapon's heft before knowing its enchantments.
- **Jewelry asks for nothing.** Rings and amulets are how a hero reaches gear above its class.

## Archetypes

How each class handles gear, in the words the requirements follow (a direction, not a rule):

- **Rogue:** quick one-handed weapons (daggers, swords, rapiers) and ranged weapons; two-handed weapons are hard, especially early; magic to a degree.
- **Knight:** Strength first, less Dexterity and magic; any weapon to a degree, but slow, heavy two-handers are out of reach for many; a spell here and there.
- **Barbarian:** very strong, little else; the heaviest weapons without trouble; most magic is beyond it; heavy armor is hard, as it lacks the Dexterity to wear it well.
- **Mage:** weak but skilled; the most powerful spells; only light one-handed weapons; shields and heavy armor hinder it.

Today's class attributes miss three of these: the Barbarian has the Knight's Dexterity (8 at depth 1, 1 point less at depth 21), the Rogue less Intelligence than the Knight from depth 16 on, and so heavy armor asking for Dexterity cannot tell the Knight from the Barbarian. The plan retunes the classes to fix those (decided 2026-12-14); Dexterity's 1% critical chance a point and Intelligence's 3% magic damage and 4 mana a point make it a small balance change, which `parity` checks.

| Class | Strength | Dexterity | Vitality | Intelligence |
| --- | --- | --- | --- | --- |
| Knight | 9 +0.3 | 8 +0.2 → **9 +0.25** | 10 +0.3 | 6 +0.2 → **6 +0.15** |
| Barbarian | 12 +0.45 | 8 +0.15 → **7 +0.1** | 10 +0.25 | 5 +0.15 |
| Rogue | 9 +0.2 | 15 +0.5 | 11 +0.25 | 8 +0.05 → **8 +0.15** |
| Mage | 6 +0.1 | 10 +0.1 | 10 +0.3 | 15 +0.5 |

Expected attributes with the retune, on arriving at each tier's first depth: levels and the attribute potions drunk so far, about 7 points of each by depth 21, rounded down as the game shows them. Mana is 35 + 4 a point of Intelligence. Casts are how many of that tier's typical spell (49, 58, 66, 74, 82 mana) a full pool holds for the Knight, Barbarian and Rogue.

| Tier (depth) | Knight STR, DEX, INT | Barbarian | Rogue | Mage | Mana: Knight, Barbarian, Rogue, Mage | Casts; Mage |
| --- | --- | --- | --- | --- | --- | --- |
| T1 (1) | 9, 9, 6 | 12, 7, 5 | 9, 15, 8 | 6, 10, 15 | 59, 55, 67, 95 | 1.1–1.4; 2 |
| T2 (6) | 12, 12, 8 | 16, 9, 7 | 12, 19, 10 | 8, 12, 19 | 70, 66, 78, 113 | 1.1–1.3; 2 |
| T3 (11) | 15, 15, 11 | 20, 11, 10 | 14, 23, 13 | 10, 14, 23 | 80, 76, 88, 130 | 1.2–1.3; 2 |
| T4 (16) | 18, 18, 13 | 24, 13, 12 | 17, 27, 15 | 12, 16, 27 | 89, 85, 97, 146 | 1.1–1.3; 2 |
| T5 (21) | 21, 20, 15 | 27, 15, 14 | 19, 31, 17 | 14, 18, 31 | 97, 93, 105, 161 | 1.1–1.3; 2 |

Jewelry adds to a class's own attribute (Strength for the Knight and Barbarian, Dexterity for the Rogue, Intelligence for the Mage): one ring of the tier before is +2, +3, +4 and +5 from tier 2 on. A baseline counts half of it, as a ring the hero may or may not have found, the way potions are counted by expectation. Affixes and amulets add more, and each ring a hero wears for one attribute is one it does not wear for another.

## Deriving a requirement

`simulate.py derive` writes each item's requirement as one number per attribute:

1. **Archetypes.** The family names one archetype at tier 1 and one at tier 5 per attribute; a base may name others.
2. **Baseline.** Each archetype's expected attribute at the first depth of the item's tier (the table above), plus half a ring when the attribute is its own (`REQUIREMENTS["jewelry"]`), blended from the tier 1 archetype to the tier 5 one: a quarter of the way per tier.
3. **Power.** A base asks what its archetypes have at the depth where its power is on the curve. Weapon power on the curve grows about 5% a floor (28% a tier) and armor about 6%, so a base asks a floor later for about every 5% it is stronger than its tier (damage per second for weapons, armor within its weight for armor and shields), a floor earlier for every 5% weaker: a specialist's own attribute grows about 0.65–0.95 a floor, so that is roughly a point per 5%. Never below 0. Past the last floor the archetypes keep growing as before, so a base far above tier 5 asks more than any hero but one built for it reaches.
4. **Rounded down,** like every attribute.

A tier 5 staff asks 34 Intelligence: 25 from a Mage's levels, about 7 from potions and half a tier 4 ring, rounded down. One 20% above the curve is on the curve about 4 floors later and asks 37; one 50% above asks 40, a Mage with an Intelligence amulet or a lucky run of potions; one 15% below asks 31. A Mage without an Intelligence ring has 31: it wields the staves 15% or more below the curve, and needs potions or a ring for the rest.

Why a floor rather than a fixed point per 5%: the fixed point is right for the Mage and the Rogue but asks the Knight, whose Strength grows slowest, for points it needs six floors to grow, and a fixed point per 10% would let an exceptional item be worn before an equally strong item of the next tier. The floor makes every base, of any tier and class, ask what its archetype has where that power is normal.

Potions are luck: by depth 21 the points one attribute got from potions vary by about ±3 between runs (19 potions, each a random attribute), as much as the half ring. A baseline is the expected hero, so in about half the runs a home class arrives a point or two short and grows into its baselines within the tier, about 4 points a tier; the bases below the curve cover it meanwhile.

## Families

What each family asks for, who it is meant for at tier 1 and tier 5, the baselines at tiers 1, 3 and 5, and who falls short of a baseline item without jewelry of that attribute (from the table above, with the retune):

| Family | Asks for | Tier 1 → tier 5 | T1 / T3 / T5 | Falls short |
| --- | --- | --- | --- | --- |
| Daggers, rapiers | Dexterity | Mage → Mage | 10 / 14 / 18 | Barbarian by 3; Knight by 1 at tier 1 |
| One-handed swords | Strength | Rogue → Rogue | 9 / 14 / 19 | Mage by 3–5 |
| One-handed axes, maces, hammers | Strength | Knight → Knight | 9 / 17 / 24 | Rogue by 1–5 and Mage by 3–10 from tier 2 |
| Two-handed swords, axes, hammers, polearms | Strength | Barbarian → Barbarian | 12 / 21 / 30 | Knight by 3–9, Rogue by 3–11, Mage by 6–16 |
| Crossbows | Dexterity | Knight → Rogue | 9 / 20 / 34 | Barbarian from tier 1; Knight and Mage from tier 2, by 5–6 at tier 3 |
| Wands | Intelligence | Knight → Mage | 6 / 18 / 34 | Barbarian by 1 at tier 1; Knight and Rogue from tier 2; all but the Mage by 5–8 at tier 3 |
| Staves | Intelligence | Mage → Mage | 15 / 25 / 34 | Everyone but the Mage, by 7–20 |
| Shields | Strength | Mage → Knight | 6 / 14 / 24 | Nobody at tier 1; Mage from tier 2, Rogue from tier 4 |
| Heavy body armor and helmets | Strength and Dexterity | Knight → Knight; Barbarian → Knight | 9, 7 / 17, 13 / 24, 20 | Mage from tier 1; from tier 2 the Rogue in Strength by 1–5 and the Barbarian in Dexterity by 1–5 |
| Medium body armor and helmets | Strength | Mage → Rogue | 6 / 12 / 19 | Mage by 1–5 from tier 2 |
| Light body armor and helmets | — | — | — | Magic robes from tier 3: Intelligence and Dexterity, Mage → Mage |

A home class without its ring falls 1–3 short of its own family's baselines from tier 2 (the Knight on axes, the Mage on staves), so every family keeps bases 5–15% below the curve at every tier, which that class wields with no ring. A Barbarian keeps a tier 1 wand until one Intelligence potion makes it usable; staves stay beyond it until the last realms. A Knight wields tier 1 wands from the start and, with an Intelligence ring, tier 3 wands in the last realms. Its spells stay at the wand's level, so cheaper, and its pool holds more of them.

## Speed

- **Kinds set the base.** `WEAPONS`' `cycle` stays the kind's speed.
- **Wands fast, staves slow.** A wand fires every 0.5 s and a staff every 0.75 s, at the same missile damage a second per point of hit: a wand's darts carry 0.2 of its hit, a staff's 0.3. Spells scale off the focus's hit, so the wand keeps its spells and its missiles' damage while its darts refill mana half again as fast as a staff's, and the staff's hit (1.2 of a wand's, was 1.1) is its premium for two hands: the sustained caster and the burst caster. Changing the hit instead would have repriced every spell.
- **Grades per base.** A base item carries a grade: `speed`, its attacks per second over its kind's, and `power`, its damage per second over its tier's curve. Most bases keep `power` near 1 and trade speed for hit size (a stiletto quicker and lighter than a dagger). Some run above or below the curve, a fast, strong one asking more and a slow, weak one less. Nothing flags them; quality and affixes move them further.
- **Grades belong to the base, numbers to the tier.** Weapons reuse their models across tiers as armor does (`steel_plate_t2.tres` beside `steel_plate.tres`): the same model and name at another tier, with that tier's numbers and requirements. A Stiletto is quick at every tier.
- **Fast and slow both pay.** At equal damage per second, fast weapons commit for less time (the dodge comes sooner) and suit swarmers; slow ones cut through armor and break poise sooner, and suit brutes. The model already prices armor and poise; the shorter commitment is unmodeled.

## Design

### Data

Authored on `EquipableItem`, replacing `Weapon.RequiredStrength` and `Armor.RequiredStrength`; `simulate.py derive` writes all three, and 0 asks for nothing:

```csharp
[Export] public int RequiredStrength { get; set; }
[Export] public int RequiredDexterity { get; set; }
[Export] public int RequiredIntelligence { get; set; }
```

The balance model's parameters (proposed names):

```python
# The rings of its own attribute an archetype is expected to wear (half of one of the tier before), and per family and attribute the archetypes at tier 1 and tier 5, blended in between.
REQUIREMENTS = dict(jewelry=0.5,
                    families=dict(wand=dict(INT=("knight", "mage")),
                                  heavy=dict(STR=("knight", "knight"), DEX=("barbarian", "knight")), ...))
# Per base (file stem without its tier suffix): `speed` and `power` over its kind and tier, missing = 1, and any
# archetypes or attribute of its own (magic robes).
# The class retune of the archetypes section lands in CLASSES.
# derive: PerformDuration = cycle / speed, hit = kind hit * power / speed.
GRADES = {...}
```

### Interface

Item details show the requirements and the speed class, and slots mark gear the hero cannot wear and gear better than the worn piece ([user interface](../user-interface.md)).

## Balance model

- `model.expected_weapon` leaves out each found weapon the class cannot handle, through the supply's tier and base. It keeps `CLASSES[...]["uses"]` as the kinds a class's fight plays rather than scoring every weapon by damage a second, as the model has one fight per kind. Expected attributes are the baselines' own: levels, potions and half a ring of the class's own attribute; affix attributes are left out, which leans conservative.
- Expected armor stays the class's weight; an armor piece, shield or off-hand wand a build cannot handle stays at the last tier it can (`wearable_depth`).
- `audit` flags requirements off the derivation.
- Rerun `parity` and `survival`; refit the staff for the wand/staff split.

## Slices

1. **Speed** (done). The wand/staff split, `GRADES` with `power` 1 (quick 1.1–1.15, slow 0.85–0.9, wooden weapons ungraded) and ten tier variants that reuse their bases' models and names: they fill the kinds' empty tiers (a Heavy Sledge and a Steel Spear at tier 1, Steel Spear at 3, Storm Trident at 4) and carry graded bases to other tiers (Stiletto 4, Heavy Hunting Dirk 5, Steel Saber 4, Executioner's Gilded Hatchet 3, Steel Cudgel 4, Curved Greatblade 2). The weapon supply counts a graded hit at its kind's rate and was re-measured (the last measurement predated a fortnight of loot changes, so monsters were re-derived on it, most losing about a tenth of their health), and the staff is refit to it. Save version 173.
2. **Requirements** (done). The class retune, the three requirements on `EquipableItem` written by derive, the model's expected weapon and the log lines; save version 174 with penalties, 215 with locks.
3. **Grades off the curve** (built, 2026-12-14). `power` from 0.85 to 1.1 by name on bases whose family has another at the tier (a short or crooked base below, a royal or gilded one above), with its points; nine caster-looking light pieces as magic robes from tier 3 (15% more armor, a Mage's Intelligence and Dexterity); tier variants of bases below the curve where a class's own kit had none (a Bone Wand and a Large Crossbow at tier 5, the Bloodiron Full Plate and Cathedral Helm at tiers 2–4), reusing their models, as any tier may; medium helmets past tier 1 as recolors of the Bear Hood (a Bear Hood at tier 2, a Black Bear Hood below the curve at tiers 2–5, a Polar Bear Hood above it at 3–5), as the Barbarian had none of its own; and `audit` noting a class and tier where none of its own kit's bases suit it without a ring. Tier 5 needs 0.85, as half a tier 4 ring is about three points. The weapon supply was re-measured and monsters re-derived; save version 175. The above-curve one-handed bases lifted the expected one-hander past the Barbarian's two-hander at depth 23, where the model switched it to a one-handed axe without a shield (1.14–1.18 of the class mean). The model now picks the hands by what the weapon does in the fight (`fight_value`), and two-handed melee hits 15% harder, so a two-hander deals a fifth more a second than a one-hander: the price of the shield it gives up, which made a Barbarian with a one-hander and a shield 13% cheaper than with a two-hander. Both now cost the Barbarian about the same (`offhand --cls barbarian`: 0.94–1.07 and 0.94–1.00 of the class mean; 1.2 left the Barbarian at the band's edge), and every class sits inside the band on two seeds (Knight 1.03–1.09, Barbarian 0.93–1.07, Rogue 0.93–0.98, Mage 0.92–1.03). The reference hero, the yardstick monsters are sized from, runs 1.08–1.21 of the class mean (1.05–1.16 after slice 2). Then a playtest.
4. **Item lines,** after the inventory rework merges: speed classes, requirements and Gear marks.

When each slice lands, its rules move into [stats and itemization](../stats-and-itemization.md), [weapon attacks](../weapon-attack-system.md), [character classes](../character-classes.md), the [item catalog](../item-catalog.md) and the [balance model](../balance-model.md), and the GDD's combat paragraph drops "Exact penalties and equipment requirements need playtesting."

## Open decisions

- **Archetype picks.** The tier 1 and tier 5 archetypes in the families table are a first pass at the descriptions above, to adjust once the numbers can be played.
