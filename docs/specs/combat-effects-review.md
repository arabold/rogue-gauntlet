# Combat effects: one short list

Status: slices 1–6 done, crystal art included; a playtest of the mark's follow-up remains (see the [roadmap](../development-roadmap.md)). This plan replaces one-off fixes with one fixed list of effects that every hit, spell, trap, potion, food and scroll draws from, one damage bonus, and one way the [balance model](../balance-model.md) prices them. The [color scheme](color-scheme-plan.md) gives every element and status one color family; this plan does the same for their rules. (The color scheme plan is still on its own branch, so its links resolve once both land.)

## Rules

**Shapes decide who is hit; effects decide what a hit does.** Shapes vary freely; effects come from one [short list](#effects), so a player learns them once and reads every spell, bolt, monster, trap and potion through them.

- **One list.** Anything that acts on an actor does it through the list's effects, each with an amount and a chance. Something new must be one of them, or replace one.
- **Looks are not rules.** Frozen and webbed look different and obey one rule (Stunned); the look tells where the effect came from.
- **One damage bonus:** Vulnerable, +50% from every hit, never more.
- **Each spell does what it is.** Fire burns, cold chills or freezes, blows and shocks stagger, wind pushes. The element suggests the effect; the spell decides it ([spell review](#spell-review)). Push and stagger are one family for the player: a push buys distance from a horde, a stagger holds it where hits land harder.
- **Dose by shape.** An aimed spell's effect rides its direct hits, and its splash only damages. An aimed spell carrying standing ground (*Fireball*, *Ice Lance*, *Brimstone*) applies its single primary effect on direct hits and to walkers entering its zone, without adding a `Vulnerable` mark. An area spell's effect reaches every monster it touches, and it marks (`Vulnerable`) on active hits. A ward's reflection deals unresisted Arcane damage. *(Amended by [elemental spell rework](elemental-spell-rework-plan.md).)*
- **Damage first.** At least half of a cast's worth on the expected pack is damage, burns included; the effect and the mark share the rest. When the mana cap binds, the effect's dose gives way, not the damage. A ward's soak and Ice Wall's barrier hold monsters off without hitting them, so they stay out of this rule.
- **Every level is felt:** wider reach, bigger hits and a stronger dose at every level, by the [level rules](../balance-model.md#gear) in place since slice 1.
- **One price.** An effect is worth the attacks it stops, counted in monster-seconds measured in the harness or the simulator, or the damage it adds, times its chance.
- **The weapon gives the power, a crystal the spell** ([wands, staves and crystals](#wands-staves-and-crystals)).
- **Mana is the only spell resource.** Every class has it, the Knight less than the Mage; every spell costs what it is worth, support spells included, and nothing runs on cooldowns. Darts refill 2 mana since slice 1.
- **Five damage types, two defenses,** and **monsters resist what they are** ([damage types and resistances](#damage-types-and-resistances)).

## Effects

Everything an actor can suffer or gain, and what it does today:

| Effect | Lasts | Rule | Amount | Looks and sources today |
| --- | --- | --- | --- | --- |
| **Health** | Instant | A loss is damage of an element and lands as a hit: armor (physical only), resistance, ward, Vulnerable. A gain heals | Points | Every contact's own damage; food; the monster heal cast |
| **Push** | Instant | Throws the target back and spoils its swing; a negative push pulls | Metres | Gust, Storm Ward, Ice Wall, the heavy attack, pushing monster blows (minotaur, kobold shaman, nymph, succubus), the pendulum |
| **Stagger** | Instant | Wears poise; a break stops the target briefly, and it is Vulnerable while it lasts | Poise | Every contact's own poise; the stagger spells, Stone Ward, the shock bolt |
| **Cure** | Instant | Ends every harmful lasting effect | | Healing potions, the heal cast |
| **Health over time** | Seconds | Health each second. A loss ticks as a hit that sets nothing off: wards absorb it and Vulnerable raises it, armor does not | Points a second, or a share of the hit that set it | Burning (fire); poisoned (snake, rat and spider venom, acid, the cube's digestion, the slime pool, poison potions, spoiled food); regenerating (healing potions) |
| **Slowed** | Seconds | Moves at half speed | | Chilled (cold), goo (slime patches), the slowness potion |
| **Stunned** | Seconds | Cannot act, and is Vulnerable | | Frozen, webbed, petrified, paralyzed, goo-bound |
| **Vulnerable** | Seconds | Takes +50% from every hit | | The mark every area spell leaves. Without the status: while stunned or staggered, a hit from behind, a hit on an unaware target |
| **Stat change** | Seconds | Raises or lowers one stat | Signed value | Stat potions; the Clarity, Vitality, Protection, Haste, Rage and Weakness scrolls; iron and stone skin; equipment |
| **Ward** | Until broken | Absorbs any damage up to its amount, and answers each absorbed hit with its own entries | Points | The five wards (the ward spell itself, not a list entry) |
| **Blinded**, **Confused** | Seconds | As today (the hero only) | | Potions |
| **Invisible** | Seconds | As today | | Invisibility |

- **Chance.** Every entry has a chance to apply, 100% unless authored lower (rat venom's 35%), rolled on the gameplay stream so a seed still replays. It replaces `OnHitStatusProfile.Chance`; `FoodItem.PoisonChance` stays, since whether a portion is spoiled is item state, saved with it.
- **One activation per look.** A look (`StatusCondition`: visual, color family, log lines) names the one effect it shows, and a target holds one activation of it. A repeat refreshes it to the longer seconds and the stronger amount, never stacking. Two looks of one effect overlap without adding up: a webbed, frozen monster is stunned once.
- **Vulnerable is the only damage bonus.** It replaces the rear hit's 1.5×, the sneak attack's 2×, the mark's "lands as a rear hit", the punish window's 1.5× and the held hero's 1.25×, for monsters and the hero alike. Burning does not make a target vulnerable: fire already deals its burn, and with burns this easy to keep up the bonus would stop being a window. Poise keeps its own rules: a rear hit wears double poise and a sneak attack breaks it.
- **Lasting effects belong to their target.** They apply without a source, each with its own seconds, and outlive the spell that set them. Releasing a spell ends only what it holds in the world: its ward, wall and fields. A lasting effect without seconds lasts while its source holds it: equipment, a pool the actor stands in, a debug toggle.
- **One path.** A contact carries its entries (`DamageContext`), and the hurtbox applies them once, after damage, for every delivery: weapons, bolts, spells, reflected hits, monster blows and traps. A defended contact delivers none, a splash carries none, and a tick sets nothing off. Push and stagger fill the contact's `ForcedPush` and `PoiseDamage` when it is built, since the hit reaction reads them. Potions, food, scrolls, casts and pools apply their entries straight to the target.
- **One push.** Every push is a signed distance through `MovementComponent.PushForced`; a break's push stays `Knockback`. Hyper-armor holds against pushes, and a body that resists knockback (`ResistsKnockback`) takes a push's metres as poise instead (`ResistedPushPoise`).
- **One element.** Every contact names its element as a `DamageElement` (None is physical). Resistances and the darts' color compare this one value.

### Built on

The effects are strategies, as [ARCHITECTURE.md](../../ARCHITECTURE.md) prescribes:

- **`Effect`**, an abstract `Resource`, with `Chance` and `Apply(target, in EffectContext)` (the hit, element, source, faction and random stream). The instant ones are `HealthEffect`, `PushEffect`, `StaggerEffect` and `CureEffect`. A `LastingEffect` adds `Seconds` and its look, and starts an activation on the target's `BuffController`, which keeps the clock, the refresh and the save as `ActiveBuff` does today. Its kinds are `HealthOverTime`, `StatChange` and one `StateEffect` (Slowed, Stunned, Vulnerable, Blinded, Confused, Invisible), which the status components read instead of their condition lists. The ward stays the ward spell's own (`MagicGuardDefinition`), answering through its contact's entries.
- **Every deliverer holds `Effect[] Effects`,** authored inline where it is used, so rat and spider venom can differ: attacks (replacing `OnHitStatuses`), spell contacts (replacing `ContactEffect` and `Status`; each entry's own `AmountByLevel` sets its amount or seconds by level), consumables (replacing `BuffedItem.Buff`, `FoodItem.PoisonEffect` and `ConsumableItem`'s time scale), traps and pools, and monster support casts (`HealSpellEffect` and `BuffSpellEffect` go). Only the looks are shared files.
- **What merges:** `PoisonBuff`, `BurnBuff` and `HealingBuff` into `HealthOverTime`; `StatModifierBuff` into `StatChange`; `TimeScaleBuff` into Slowed (the slowness potion halves the hero's speed instead of the game's); the skin statuses, which add no protection, and the debug previews into looks held alone (`LookOnlyEffect`); `HeldStatusProfile`'s holds into Stunned; `SlowStatusComponent`'s speed factors into Slowed; `Exposed` and `HitVulnerabilityProfile`'s multipliers into Vulnerable.
- **What stays outside:** identify, enchant, remove curse, teleport and summon act on items or the world, not on an actor, so they stay `ScrollEffect` actions.

## Spell review

Every spell, asked what it would do. "Before" is its effect besides damage and the mark before this plan.

### Fire

| Spell | What it is | Before | What it does |
| --- | --- | --- | --- |
| Fireball | A ball of fire that bursts on what it hits | Splash only | **Burns** the struck monster |
| Brimstone | Burning rocks drop on two monsters a wave | Splash only | **Burns** on direct hits and across a shared burning crater *(amended by elemental spell rework)* |
| Arcane Ward | A violet arcane shell | Replaced the 5 elemental wards | Absorbs all damage and reflects unresisted Arcane damage |

### Earth

| Spell | What it is | Before | What it does |
| --- | --- | --- | --- |
| Rockfall | Stones crash on a monster, two waves | Splash only | **Staggers:** crushing blows knock it down |
| Stone Spears | Stone spears erupt under monsters after a beat, wide | Nothing | **Staggers:** the delayed, wider, harder hit |
| Tremor | A quick shock through the ground | 2.5 m push a wave | **Staggers:** the fast, close hit that stops attacks at once. Its push went, so Gust stays the one spell that throws a crowd away |
| Stone Ward | A stone shell | Absorbs most, reflects a little | Absorbs most; its reflected hit **staggers** the attacker |
| Thorn Ward | A shell of thorns | Absorbs, reflects most | Absorbs; **reflects damage**, with no effect |

### Air

| Spell | What it is | Before | What it does |
| --- | --- | --- | --- |
| Lightning Orb | A fast orb of lightning bursting on impact | Splash only | **Staggers:** the shock locks the struck monster up |
| Chain Lightning | Lightning arcing from monster to monster, relaying through the hero | Nothing | **Staggers:** a little poise a hop |
| Gust | A blast of wind outward | 3–5 m push | **Pushes** |
| Thunderstorm | Lightning striking across a wide field | Nothing | **Staggers:** every strike shocks |
| Storm Ward | A crackling shell of wind and lightning | Absorbs, reflects damage | Absorbs; its reflected hit **pushes** the attacker back |

### Water

| Spell | What it is | Before | What it does |
| --- | --- | --- | --- |
| Ice Lance | A shard of ice striking a monster | Splash only | **Chills** (Slowed) the struck monster |
| Flash Freeze | A burst of frost | 1–1.8 s freeze, 0.5 m push | **Freezes** (Stunned) everything it reaches. Frost does not shove, so the push went |
| Hailstorm | A storm of hail that keeps falling on an area for a few seconds | Slow I–III while inside | **Chills:** each shard that hits refreshes it, so the chill outlasts the storm by a dose |
| Ice Wall | A ring of ice that holds monsters out | Barrier, 1.4 m repel | **Barrier:** its shove is the wall itself. Touching it **chills** |
| Frost Ward | A shell of ice | Absorbs, reflects damage | Absorbs; its reflected hit **chills** the attacker |

### Darts, bolts, monsters and items

- **Darts** from a wand or staff carry no effect. They are the plain hit that refills mana and cashes in Vulnerable; an effect on every dart would let one element decide the whole build.
- **Bolts:** the fire bolt burns, the frost bolt chills and the shock bolt staggers. The other four bolts are shapes.
- **Monster spells** are the hero's spells with the monster's numbers, so they do the same to the hero, who has a poise meter too: Fireballs burn (skeleton mage, vampire), Rockfall and Chain Lightning stagger (troll, kobold shaman), Ice Lance chills and Flash Freeze freezes (sorceress, vampire), and the Warden's Tremor staggers.
- **Monster blows** pick from the same list: the ghost chills, the demon burns, venoms and the cube's digestion poison, the giant spider's web, the Medusa's gaze, the Vigil Eye's paralysis and the cube's grip stun, and the pushing blows push. Their numbers keep today's threat until [slice 6](#slices) re-derives the monsters.
- **Potions, food, scrolls, traps and pools** carry entries from the same list, with the amounts they have today.

## Play styles

Any class can take any style, and the hands decide it, as they do for steel: a two-handed weapon hits harder and a shield defends ([hands and keys](../weapon-attack-system.md#equipment-and-hand-capabilities)).

| Hands | Style | Spells and effects | Strongest against |
| --- | --- | --- | --- |
| Staff | **Caster:** power, its hit about a tier above a wand's | One strong spell: area spells mark and darts cash the marks in, or an aimed spell picks off | Packs, and the shooters and casters 6 m out, which an 8 m reach catches |
| Wand and shield | **Controller:** defense that needs no mana or timing | Flash Freeze, Ice Wall, Gust and the wards hold the fight while darts work | Gatekeepers and hard hitters, whose attacks are worth stopping |
| Two wands, or a crossbow | **Kiter:** one hand holds or slows, the other hits | A freeze or stagger makes the pack Vulnerable for the second hand; a chill or push keeps the distance | Swarmers, which outrun the hero: only a chill keeps them off. Slow brutes, which take longest to walk back from a push |
| Weapon and an off-hand wand | **Flanker:** the wand sets up, steel cashes in | The mark, a freeze or a stagger makes every swing land 50% harder | Guards and shields (Skeleton Warrior, Orc Captain, the Warden), and slow-turning brutes |
| Two-handed weapon, or a weapon and an off-hand ward | **Brawler** | Thorn Ward reflects and Stone Ward absorbs; the heavy attack | Packs and swarms closing around the hero |

Other numbers tilt the choice too: elemental damage passes the armor of brutes and gatekeepers, and stagger and push spoil the long wind-ups of shooters and casters.

## Wands, staves and crystals

A spell lives in a **crystal**, and a wand or staff holds one, so power and spell are found separately: the hero no longer waits for a wand that is both strong and carries the spell it needs. This is Final Fantasy VII's Materia and Path of Exile's skill gems, at one socket.

- **The weapon sets the power, the crystal the spell.** A wand or staff has a tier, quality, affixes and a hit like any other weapon; its tier is the spell's level and its hit drives the spell, as today (`MagicStaff.SpellLevel`, `SpellPower`). Crystals have no tier: a Flash Freeze crystal is the same in any wand or staff, and stronger spells drop only deeper. The socket is `MagicStaff.Crystal`, so the darts' color (`MissileSet.For`), the item name ("Wand of Fireball") and the spell's binding on equip stay as they are. (The code calls wands and staves foci; players never see the word.)
- **The staff's power is its hit alone.** A staff fires a wand's volley at 1.1 a wand's hit (`WEAPONS["staff"]`), fitted so a staff Mage fares as a wand Mage: it gives up the off hand.
- **Crystals are kept, not spent,** so mana stays the only spell resource. A crystal from the pack goes into a wand or staff as its [load](../weapon-attack-system.md#loads) (`Inventory.Load`), and the crystal it replaces returns to the pack, so a wand or staff is never empty. The swap releases the old spell and binds the new one, as re-equipping does.
- **Loot:** crystals are loot-table entries banded by depth (`LootTableItem.Placement`), and a wand or staff rolls its crystal from the same list, which replaces `SpellPool`. The Mage starts with a wand and a Fireball crystal.
- **Four looks, one per element,** in the element's family from the [color scheme](color-scheme-plan.md): a jagged, glowing fire shard; a clear, pale-blue ice prism; a slender teal air spindle; a chunky, matte earth geode with no glow.
- **A badge tells the shape,** loosely: aimed, area (the spells that mark) and ward. Effects get no icons: the element says burn, chill or stagger. `EffectIcon` moves from `CrossbowBolt` up to `Item`, so a crystal and the wand or staff holding it show their badge where a bolt shows its effect (the slot's corner, the hand panel and the item details), drawn uncolored and tinted by the element as the color scheme's glyphs are. The models are Asset Studio recipes.

## Damage types and resistances

This is a roguelike without builds or skill trees: the hero fights with what it finds, and resistances make that matter.

| Damage | Comes from | Defense |
| --- | --- | --- |
| Physical | Weapons, plain crossbow bolts, most monster blows, dart traps | Armor: one value, the sum of body armor, helmet and shield ([contact resolution](../combat-system.md#contact-resolution)) |
| Fire, earth, air, water | Spells, darts (their crystal's element), elemental bolts, burns, fire traps, elemental monster attacks | That element's resistance, in percent |

**A contact's element scales its damage and its effects' doses alike, by (1 − resistance)**, never below nothing. At −50% an actor takes 1.5× the damage and the seconds ("Weak"); at +50% half of both ("Resisted"); at 100% nothing ("Immune"): the fire demon does not catch fire. A lasting effect's seconds take the rule, and its ticks take nothing more, so a burn half as long deals half its damage. Poison has no element, so no resistance shortens it. Poise and knockback resistance stay the body's own defense against control.

- **Monsters resist what they are,** from −100% to 100%: the fire demon is immune to fire, fiery imps fire +50%, and both water −50%, the cold ghost and wraith the reverse, stone golems earth +50% on top of their armor; the [monster review](monster-review.md) sets every monster's. Nothing mixes a realm's resistances. The last realms hold many fire-resistant demons, and the player adapts: another crystal, a second element in the off hand, crossbows or steel. The roster is set against the [realm monster roster](realm-monster-roster-plan.md).
- **The hero's resistances come from gear,** capped at 75%: four affix families, one per element, on body armor, helmets, shields and jewelry, climbing the [depth-leaning ladders](../stats-and-itemization.md#equipment-quality-affixes-and-enchantment). They matter where monsters deal elemental damage: a monster's blow takes an element when the blow is that element, such as a ghost's cold touch or the demon's burning blade ([monster review](monster-review.md#rules)).
- **A shield protects without timing:** its armor carries its worth ([balance model](../balance-model.md#gear)). Holding guard still blocks frontal hits down to chip damage, and the parry as the shield rises still stops a hit and staggers the attacker, as a bonus for skill.

Built on what exists: the hurtbox already skips armor for an element. Four `StatType`s join armor's path (`MonsterDefinition` stats through `ActorStatsComponent`, and `PlayerStats`), so the affixes are plain `AffixModifierRange` rows and a Stat change can grant them. "Weak" and "Resisted" are `DamageEmphasis` flags shown through `DamageNumber.TryDescribe`.

## Slices

The model and the economy came first, then the spell effects moved onto one path. Next, everything moves onto the one list, the list is priced in one pass, the crystals land beside it, and the monster data comes last. Each slice ends with the `derive` categories it touches, `audit`, targeted tests and a short play; each that changes saved state or generation bumps `SaveGame.CurrentVersion`.

1. **Model and economy. Done** ([balance model](../balance-model.md#gear)).
2. **One path for spell effects; stagger and push. Done**, with the measured holds in the model ([balance model](../balance-model.md#gear)): a skeleton warrior's 1.2 s break takes 0.56 monster-seconds of attacks (`POISE` `hold` 0.47 a second), a push's carry is fitted at 16 m/s² (`MAGIC` `deceleration`), and freezes match their price.
3. **One effect list. Done** (save version 144): every deliverer lists its entries, looks name their verb, Vulnerable replaced the five multipliers and `Exposed`, and the old buff classes, `HealSpellEffect`, `BuffSpellEffect`, `TimeScaleComponent` and the shared buff files went; the numbers are today's. Beyond the plan:
   - A sneak attack counts for every hit, area hits and ticks included, and an area spell's mark raises its own later waves and ticks; both go to slice 4's price ([roadmap](../development-roadmap.md#combat-design-to-revisit)).
   - A source lets go of a hold by its look and kind, so a hold a save restored (a fresh entry) still ends; the status components' debug toggles hold a state (`BuffController.HoldState`).
   - Every look of Stunned follows one rule: a held actor neither acts nor turns, and a push still moves it. Petrification and paralysis lost their hard lock (no pushes, cutting even an uninterruptible window short), and the giant spider's web and pounce read the Stunned state, not the webbed look.
   - Test fixtures (`PrepareCombatMonster`) have no awareness, so a fixture's first hit is no sneak attack.
4. **Price the list.** Done (2026-12-05) but for the playtest of `VULNERABLE["follow"]`; the shield Mage waits on gear requirements.
   - **Code. Done:** each entry has its own level ladder (`AmountByLevel`) and the `ContactPayload` that `DamageContext` and `Projectile` carry holds the entries and the level; area spells author the mark as a Vulnerable entry with the exposed look, and it still raises the spell's own later waves and ticks (priced by `spells.raised`); the minotaur's, kobold shaman's, nymph's and succubus's pushes and the shock bolt's stagger are `PushEffect` and `StaggerEffect` entries. Unlike the plan, the heavy attack's push is a `PushEffect` entry too, built in code from `SecondaryPush`, so only a trap's computed shove stays on the contact.
   - Model: the readers move to the entries (until then `simulate.py spells` and `parity` stop with an error), and each effect is priced once, times its chance. Health and Health over time count as damage; Stunned as a hold (`MAGIC` `freeze`) plus its Vulnerable; Slowed fitted in the simulator, where a chill slows a monster's approach and the hero's kiting gains on it (the harness's standing hero cannot measure it); Vulnerable as the extra damage of the hits that follow (`spells.punish_worth`); push, stagger and wards as today. The staff's hit is fitted (`WEAPONS`), and a staff Mage, a wand-and-shield Mage, a two-wand Mage and a Knight with an off-hand wand each land within the parity band.
   - **Model so far:** the readers read the entries, each effect priced once at its chance, which also prices the burns and chills the old readers missed: Fireball's derived hit drops from 1.6 to 1.25 focus hits at level 1 as its burn takes its share. The simulator plays the chill itself, and `MAGIC` `chill` is fitted at 0.6 (from 0.3, which left the chilling spells 16% strong; [balance model](../balance-model.md#gear)).
   - **Builds, measured** with every spell and the staff derived (`simulate.py offhand`, 200 floors, over the class mean): the wand Mage 0.93–1.08 and a staff Mage 0.98–1.05, inside the band; two-wand Mages mostly inside it (Ice Wall 1.09–1.19, Hailstorm 0.85–0.90 past depth 20); a Knight with an off-hand wand 1.01–1.21 with an attack spell and 0.82–1.07 with a ward, which suits a hero who takes hits; a wand-and-shield Mage 0.77–0.88, outside the band, as a shield's armor costs a Mage nothing. Decided: the shield Mage waits on Strength requirements for shields and armor, a design of its own ([roadmap](../development-roadmap.md#combat-design-to-revisit)). Two simulator fixes brought the Mage in: a cast's effects reach only the monsters a contact carrying them lands on (never an aimed spell's splash), and its crowd control holds back only those. Wards price their soak per spell level (`MAGIC` `soak` 3.4–5.2), as a soak is worth more the fewer hits the Mage takes a pack. The staff fires a wand's three darts at 1.1 a wand's hit.
   - Measures: the `crowd_control` run (2026-12-05, six seeds) confirms stun and stagger under Vulnerable: a freeze holds 1.11 second of attacks a second at 1 s and 0.98 at 3 s (`MAGIC` `freeze` 1.0), a stagger 0.46 (`POISE` `hold` 0.47), and pushes on orc warriors match the model. Open: the playtest that measures how often the hero's hits follow a Vulnerable monster (`VULNERABLE["follow"]`, 0.5).
   - Data: one derive for every spell, the bolts (`BOLTS`), and the `statuses` derive for potion and food ticks. **Derived** (2026-12-05): spells (Ice Wall's 69–96 mana accepted for now), the wards again with the soak ladder, the staffs, and the monsters for the stronger expected hero; statuses and bolts were already on target.
5. **Crystals.** Done (2026-12-05, save version 146). A crystal swaps only into a wielded wand or staff, never a cursed one, and returns the old crystal to the pack. Crystals are a loot group of their own beside the wands, in three realm bands (`pools/crystals.tres`); their share came half from gold and half from weapons, so the modeled supplies stand.
   - Code: the crystal item, one per spell; socketing as a load; `EffectIcon` on `Item`; crystals in the loot tables and the wand's roll from the same list; the Mage's starting crystal; `SpellDefinition.Cooldown` and `SpellCastAction`'s per-wand cooldown key go (the shared action cooldowns stay); `simulate.py offhand` compares every spell with a shield, so the `support` flag goes.
   - Art: the four element models (one shared cut for now, colored per element by `spell_crystal.gdshader`) and three badges.
6. **Resistances and monsters.** Code and data done (save version 147): `ResistanceRules`, the four stats on hurtboxes, `PlayerStats` and `MonsterDefinition`, the review's resistances, the ghost's touch (water), the demon's cleave (fire) and the Vigil Eye's ray (air), and the four affix families (two tiers each, from the Prison and the Mines, 10–20% and 20–30%, weight 2 a tier) as prefixes on the shield, ring and amulet tables. Beyond the plan: a burn or poison is dosed by its own element and anything else by the contact's; push and stagger take no dose; the Gelatinous Cube resists water and is weak to air like the slimes, and the Horned Demon resists fire and is weak to water like the imps.
   - Code: four resistance `StatType`s and affix families, the damage and dose rules, the Weak and Resisted flags, and `AttackDefinition.Element` on melee blows (today only projectiles carry one).
   - Data: the [monster review](monster-review.md)'s blow elements and resistances.
   - Last: `supply`, one monster and encounters derive with the monsters' entries priced on the list, which needs approval first, and one floor `fit`. **Derived** (2026-12-05, save version 148): the model lets elemental blows pass armor, which raised three threat levels (Ghost −3.0 → 0.6, Vigil Eye 14.3 → 17.5, Horned Demon 34.2 → 36.0). Resistances stay out of the model, as they average out for a Mage with random crystals ([balance model](../balance-model.md#combat-rules-the-model-assumes)), so supplies and floors did not move and no `fit` was needed.

## Later

- **Effect affixes:** one family per effect on wands, staves and jewelry (longer stuns, more stagger, farther pushes, hotter burns, a longer mark), once the effects have been played.
- **Pushes into walls:** a wall only cuts a push short. If play shows that feels wasted, the distance a wall stops could wear poise, as a resisted push does.

## Open decisions

1. **Weapon hits refill mana,** a little, so a sword with an off-hand wand, which fires no darts, earns casts by fighting. Not recommended yet: on its pool and regeneration alone it already fares within about 10% of a shield; play first. It would reverse the [combat roles plan](combat-roles-plan.md)'s "no mana on hit for spells", and only `Projectile` honours `ManaOnHit` today.
