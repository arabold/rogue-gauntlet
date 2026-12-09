# Combat roles: heavy attack, special bolts and the magic economy

**Status:** slices 1 (heavy attack), 2 (special bolts) and 3 (magic economy) implemented; slice 4 (one monster or a pack) implemented in four parts; a hands-on playtest of the Mage remains.

Melee, crossbows and magic should be equal choices with different strengths. Today K barely beats J with a melee weapon, the crossbow has no second move, and spells run dry: sustained on regeneration, the Fireball adds about 0.16 weapon hits a second next to a sword's 2.4. Each role gets one sustained attack on J and one burst on K, and the [balance model](../balance-model.md) prices all three on the same scale.

| Role | J: sustained | K: burst | Single target vs a sword | Packs |
| --- | --- | --- | --- | --- |
| Melee | Combo swings | Heavy attack: 360°, push, 4 s cooldown | 100% | The heavy hits every engaged monster |
| Crossbow | Plain bolts, unlimited, from range, aim held between shots | The loaded special-bolt stack, one per shot | 111%, plus kiting, one monster a bolt | Triple, exploding and elemental bolts |
| Magic | Missiles that restore mana | Spells that spend it | About 80% of a sword, missiles plus spells | Beats a sword |

## Slice 1: heavy attack (implemented)

[Weapon attacks](../weapon-attack-system.md#heavy-attack) describes the rules. One-handed weapons leap-slam with a shockwave ring, and two-handed weapons spin. It deals 2.5× the weapon's hit to everything around the hero, breaks guards and pushes targets 2.5 m back. It lasts two of the weapon kind's swings and recharges for 4 s. The model's `HEAVY` prices it, and `derive` writes each melee weapon's `SecondaryPerformDuration`.

Measured with `simulate.py parity`:
- The melee classes' realm cost fell by about a fifth; at depth 5 the class mean dropped from 311% to 252%.
- The melee classes stayed close to each other: the Barbarian is at 0.88 of the reference, where it was at 0.91.
- The Mage now sits 18–35% above the class mean, so it fails parity until slice 3.
- Survival rose at every skill. Monsters are not re-derived until slice 3 lands.

## Slice 2: special bolts (implemented)

[Special bolts](../weapon-attack-system.md#special-bolts) describes the rules. K with a crossbow fires the hero's loaded stack, one bolt per shot: seeker, triple, blast, fire, frost or shock. Changes from the plan above:
- A `CrossbowBolt` reshapes the crossbow's own plain shot through typed fields instead of carrying a whole `AttackDefinition`, so its timing always follows the crossbow.
- Shock is the Air element with four times the poise damage, a stagger.
- The loaded stack is saved by item instance, not by index. The inventory's own change event refreshes the HUD, so there is no separate signal.
- Playtesting found the crossbow lowering and raising between shots too slow, so it now [holds its aim](../weapon-attack-system.md#held-aim): from 70% of a shot, the next one, plain or special, cuts it short and skips the raise.
- A special shot has no cooldown and takes a plain shot's time: the bolts running out is its limit. A shared cooldown let a second K cut into the first and fire anyway, and the red bar it drew read as lag.
- Chests carry a bolt group, and skeleton crossbowmen drop stacks half the time. The Quartermaster sells two stacks, priced per bolt; shops gained stack offers for this.

Measured:
- **Shot rate:** one shot at a time, the crossbow fires every 0.95 s in the arena (a sword swings every 0.5 s, a dagger every 0.36 s). Held aim cuts that to 0.56 s, and the first bolt leaves 0.51 s after the press instead of 0.59 s.
- **Plain bolts:** a bolt hits one monster where a swing may catch two, so the crossbow's `hit` is 1.25 at 0.56 s: plain bolts deal 111% of a sword's damage per second. `derive` rewrote the six crossbows, their shot (0.8 s) included.
- **Supply:** the hero finds about four bolts a floor (4.3 at depth 1, 3.8 at depth 24).
- **Parity:** the Rogue sits at 0.86–0.97 of the class mean, within the melee classes' spread.
- **Bolt value:** the average bolt is worth 1.7 sword hits on one monster and 2.3 on a pack. That is about 17–29 mana of today's Fireball, more than the 10–15 aimed for. Slice 3's spell budget sets the comparison anew.
- **Crossbow alone:** a hero with only a crossbow, tried in a scratch copy of the model, loses 0.99–1.25× the class mean, the most deep in the dungeon (it lost 1.3–1.5× before held aim). The unmeasured `kite` is not in that; fit it from a ranged playtest before raising the crossbow further.

Left out: the fire bolt's burn deals a fixed 3 points a second and does not grow with depth.

## Slice 3: magic economy (implemented)

This slice applies the generator and spender model from Diablo III and IV: missiles build mana and spells spend it, so a caster in a fight keeps casting.

- **Mana on hit:**
  - Field: `AttackDefinition.ManaOnHit` is set to 1 on the eight wand and staff missile attacks.
  - Applying it: `Projectile` restores it through `ManaComponent.Restore` when its direct contact deals damage. The attacker is reached through `IManaOwner`, which the `Player` implements.
  - What restores nothing: splash, a miss, a dodge, a block or a ward.
  - Fountains: `RestoreManaBlessing` also uses `Restore`.
- **Regeneration:** 2% of the pool a second, up from 1%.
- **Spell prices:** `spells.py` prices each spell's cast in focus hits:
  - Contacts: on an expected pack of 3 (MAGIC `pack`) standing within `spread` 4 m of each other.
  - Crowd control: the monster-seconds it holds back (freeze, push walked back, wall held), at the measured `stall_worth` ([balance model](../balance-model.md#gear)).
  - Wards: their soak and reflection.
  - Mana cost: the cast's worth divided by the `budget` of 0.12 focus hits per mana.
- **Pool cap:**
  - The rule: a cast costs at most `cap`, half the Mage's pool at the depth its level drops. Levels add targets and waves, so a level-5 cast was worth up to five times a level-1 cast while the pool grows 1.5×.
  - The fit: where a level's worth exceeds the cap, `derive` cuts its damage (`DamageScaleByLevel`, a ward's `CapacityScaleByLevel`, a burn's `BurnScaleByLevel`) and keeps its crowd control.
  - The ratchet: `derive` only ever cuts, so retuning needs the authored values back first.
  - The numbers: most spells cost 49–74 mana from level 2, and Fireball costs 29, 55, 61, 68 and 74.
- **Hand trims** for spells whose fit kept too little per hit:
  - Brimstone: two meteors in one wave.
  - Rockfall: one rock in two waves.
  - Ice Wall: lasts 3 s (was 6).
  - Flash Freeze: one pulse at every level, freezing 1–1.8 s (was 1.5–3).
- **Cast time:** the model's cast is 0.36 s.
- **New `derive` group:** `spells` writes `ManaCostByLevel` and the fitted damage. `weapons` writes `ManaOnHit`, and `classes` writes `ManaRegenRate`.

Measured with `simulate.py parity`:
- **Realm parity:** the Mage is at 0.94–1.11 of the class mean, just outside ±10% at depth 15.
- **Single target:** missiles plus Fireball deal 75–88% of a sword's damage per second.
- **Gatekeeper floors:** the Mage is the weakest class there, at 1.06–1.19 of the class mean. Slice 4 addresses this.

**Regression, reverted by part 4a:** monsters cast these same spell resources, so their counts, waves, freezes and mana costs changed with the hero's: the Skeleton Mage afforded one Fireball per pool instead of four, the Troll's Rockfall lost strikes, and the Sorceress's and Vampire's Flash Freeze freezes were shorter.

## Slice 4: one monster or a pack (implemented)

Playtests showed area spells crushing hordes but wasting mana and time on a lone monster, while a hand weapon does both: every swing hits every monster in its arc. Crossbows have the mirror problem: a plain bolt hits one monster, and only special bolts hit several. Measured with slice 3's prices, a cast on one monster is worth 15–45% of the same cast on a pack of 3:

| Spells | One monster vs a pack |
| --- | --- |
| Fireball, Ice Lance, Lightning Orb (level 3+) | 15–19% |
| Brimstone, Fire Serpent | 20–22% |
| Ring of Fire, Flash Freeze, storms, Tremor, Chain Lightning | 33% |
| Rockfall | 45% |

**Goal:** every hero attack keeps a single-target floor and still pays off on packs. It follows three patterns from other games:
- **Full damage to the monster struck and a share to the rest:** Team Fortress 2's rockets, League of Legends' secondary targets.
- **Chain Lightning bouncing off the caster:** Diablo IV.
- **Area spells setting up direct hits:** World of Warcraft's Shatter, Diablo IV's Vulnerable.

Two rules hold throughout:
- **Nothing converges:** no shot turns to pile onto one monster, apart from the homing missiles and seeker bolts that already exist.
- **Big monsters are big:** every area test measures to the body's edge.

### Part 4a: monster spells of their own (implemented)

Monsters no longer share the hero's spell resources or use mana, so the hero-only rules below never reach a monster. The rules now live in [weapon attacks](../weapon-attack-system.md#shared-spell-definitions).
- **Resources:** 15 monster spells in the monster folders, named `<monster>_<spell>_spell.tres` like Medusa's.
  - The 8 attack spells (two Fireballs, two Flash Freezes, Ice Lance, Chain Lightning, Rockfall, Tremor) each have a `_spell.tscn` on the hero's base and visual and a `_combat.tres` holding the committed values (`HEAD` before slice 3) at level 1. Their damage scale is 1: a monster's hit is its action's damage.
  - The 7 effect spells (Regenerate, Healing Light, Rage, Haste) carry their effect, buff and cast inline. The shared Healing Light and Haste, which only monsters used, are gone.
  - Every monster spell has its own cast timing, one level and no mana cost. The validator rejects a hero spell on a monster.
- **No mana:** `MonsterSpellAction.PaysMana` and `Level`, `MonsterDefinition.MaxMana` and `ManaRegenPerSecond`, `EnemyBase.ManaComponent` and the `ManaComponent` node in 7 scenes are removed.
- **Cooldowns:** the Skeleton Mage's Fireball goes from 2.8 s to 6.7 s, the rate its pool allowed, so it loses its opening burst. Every other cast was already limited by its cooldown.
- **Saves:** no change. Monster state is not saved, and wands keep their hero spell paths.
- **Tests:** `MonsterAuthoringTest` rejects a hero spell on a monster; the casting monsters' suites pass unchanged.

### Part 4b: reach, direct hits, splash, spread shots and the relay (implemented)

The rules now live in [weapon attacks](../weapon-attack-system.md#shared-spell-definitions) and [special bolts](../weapon-attack-system.md#special-bolts).
- **Reach to the body's edge:** `AreaSpellTargets.Reaches` measures every spell contact flat to the target's body edge (`EnemyBase.BodyRadius`, the hero's 0.5 m capsule): captures, strikes, rings, Hailstorm shards, Fire Serpent touches, Ice Wall and Chain Lightning hops. They used to measure to the centre, some in 3D. An ant's or snake's tail is still missed beyond its body circle.
- **Direct hits and splash:**
  - `TargetedSpellDefinition.SplashDamageScale` is the share every other monster in a strike's `HitRadius` takes. Its default is 1, so monster spells keep their full splash; the hero's Fireball, Ice Lance, Lightning Orb, Brimstone and Rockfall author 0.5.
  - A strike on a point strikes directly the monster whose body edge lies within `StrikeRadius` (0.4 m) of it, the nearest if several. A Fireball's direct hit is what its projectile touches.
  - A direct hit lands as a projectile, so rear hits and Exposed count, but keeps its strike's defenses: a strike is escaped, not dodged through. The hero has no hit zones, so monster spells land as before.
  - `Projectile.SplashDamageScale` replaces the distance falloff: the blast bolt authors 0.5, the slime and cube globs keep their full lob landing.
- **Spread shots:** `ScatterSpacing` (8°) replaces the random `SpreadAngle`. Shots beyond the visible monsters fly a fixed fan centred on the aimed one and land on their line at its distance; a Fireball bursts there unless it touches something first, so a far monster takes the side shots' splash. Monster spells cast one shot, so they are unchanged.
- **Chain relay:** `RelaysThroughCaster` on the hero's Chain Lightning; the relay reaches 16 m, uses up a hop and makes every monster eligible again. `HopInterval` (0.06 s) staggers every chain's hops and arcs, the kobold shaman's included; it only ever reaches the hero once.
- **Piercing bolts:** `bolt_piercing` (1.4×, pierces 2, green fletching, its own icon) drops from floor 3 at the weight of the other specials and sells at the Quartermaster. `AttackDefinition.ProjectilePierceCount` carries it to `Projectile.PierceCount`; a lob never pierces. Its `BOLTS` entry has a provisional `pack` of 0.5 until part 4d prices it.
- **Tooltips:** aimed and area spells name their splash share ("50% to those beside it"), the hero's Chain Lightning "Bounces back through you", the piercing bolt "Pierces 2 monsters" and the blast bolt its share.
- **Tests:** a lone monster takes the whole fan at 3 m and one hit plus two splashes at 10 m; Chain Lightning takes it 3 times in 5 hops; the struck monster takes the hit and its neighbour the share; a splash reaches a big monster where a small one beside it is spared; a fan without a target flies 0°, +8°, −8°; a piercing bolt strikes three monsters in a line and spares the fourth. Tremor's ring test moved its monsters out of the ring's start, and the troll's rock now strikes the hero directly.

### Part 4c: Exposed and poise (implemented)

Area spells set up direct hits, and the push a boss shrugs off wears down its poise. The rules now live in [facing and sneak attacks](../combat-system.md#facing-and-sneak-attacks) and [poise](../combat-system.md#poise-and-hit-reactions). Other games pair the same two pieces:
- **A mark that raises damage taken:** Diablo IV's Vulnerable, Path of Exile's Shock, Elden Ring's Frostbite. World of Warcraft's Shatter makes frozen targets take critical hits.
- **A boss meter that turns resisted crowd control into a punish window:** Diablo IV's stagger bar, Path of Exile 2's heavy stun, Elden Ring's stance break and Sekiro's posture. World of Warcraft's Winter's Chill lets bosses that cannot be frozen count as frozen for the next spells.

The game already had both halves, rear hits and poise with a visible bar on gatekeepers, so the mark reuses them instead of adding a third multiplier.

**Exposed: direct hits land as rear hits.**
- **The mark:** `exposed.tres`, named by `HitVulnerabilityProfile.Exposed`, so only actors with hit zones can be exposed and the hero never is. A contact carries `DamageContext.ExposeSeconds`; the hurtbox applies the mark with itself as the source after an undefended contact deals damage, so it outlives the spell, refreshes and never stacks. A guard that blocks the nova keeps the monster unmarked.
- **Who applies it:** every hero area spell through one `ExposeSeconds` (4 s) on `AreaDamageDefinition` (Ring of Fire, Flash Freeze, Tremor, Stone Spears, Gust, Thunderstorm) and `LingeringAreaDefinition` (Hailstorm, Fire Serpent and Ice Wall, refreshed by each shard, touch and repel). Monster definitions leave it 0. One duration rather than one per level: levels already grow damage and reach.
- **What it does:** a direct hit (`DirectMelee` or `Projectile` delivery) on an exposed monster is classified as a rear hit, so today's shared profile gives ×1.5 damage and ×2 poise damage. A real rear hit is still one, a sneak attack still wins, the staggered ×1.5 applies on top, and a raised guard still blocks ([revisited](../development-roadmap.md#combat-design-to-revisit) with the roster).
- **No new tag:** since part 4b every direct hit, a strike's and a hop's included, is delivered as `Projectile` and every splash, ring, shard and touch as `AreaImpact`, so delivery alone tells them apart and the spell that marks never benefits from its own mark.
- **Feedback:** boosted hits show the rear damage number and the doubled hit-stop; the trace records `exposed`; the spell tooltips say "Exposes for 4 s: direct hits land as from behind". The mark shows on the monster's floating health bar, which turns the orange of the rear-hit numbers (`FloatingHealthBar.HurtBox`, the theme's `ExposedHealthFill` variations), like Diablo IV's Vulnerable bar. The bar always shows by then, since the contact that marks also deals damage. A world look was tried and dropped: a halo distracted, a floor ring would read as an attack warning, freeze and chill own the surface, and KayKit has no dizzy clip (which would misread as stunned).
- **The Rogue:** Exposed gives every class the Rogue's rear bonus from the front for 4 s, and adds nothing to a Rogue already behind the monster.

**A resisted push wears down poise.**
- **The rule:** a monster that resists knockback takes a forced push as `PoiseDefinition.ResistedPushPoise` per metre of poise damage, added to the contact's own: 8 by default for every definition (provisional), so a 3 m push deals 24 of a gatekeeper's 80. Pushable monsters are pushed as before.
- **Frozen monsters:** a freeze suppresses hit reactions, so a frozen monster takes no poise damage and freeze keeps its worth against bosses.
- **The loop it makes:** the Mage casts a nova at a pack or a gatekeeper, then shreds the marked monsters with missiles; against a gatekeeper the nova also chips the bar and the doubled poise of exposed missiles breaks it into a 1.5 s stagger at ×1.5. A hybrid with an off-hand wand marks for its sword too.
- **Tests:** a nova exposes the monster it hits and spares those behind cover; an exposed monster takes a frontal direct hit as one rear hit, a real rear hit is not doubled, area contacts stay ordinary and the mark expires, with the bar orange until then; Ice Wall's repel exposes; a resisted push drains poise, a pushable actor is pushed and keeps it, and a frozen actor's poise holds.

### Part 4d: model, derive and verification (implemented)

The prices now live in the [balance model](../balance-model.md#gear).
- **Model (`params`, `spells.py`, `simulate.py`):**
  - Archetypes carry a body `radius`, the authored monsters' mean rather than the proposed sizes: swarmer 0.35, fodder, standard and caster 0.5, shooter 0.55, brute 0.6, boss 0.95. `audit` notes the two monsters more than 0.25 m off theirs, the Gelatinous Cube (1.3 m) and the Stone Golem (0.9 m).
  - A cast's contacts are direct hits and splashes (`spells.Strikes`), measured to the body's edge. The fan's side shots are placed at `ENGAGEMENT["ranged"]` (6 m), which the crossbow shares, in place of a MAGIC `engage`. Chain Lightning's relay spends a hop at each return.
  - **Exposed** (`EXPOSED`) is worth the rear multiplier on the missiles fired at a marked monster for half its seconds (`follow`, unmeasured): about 1.2 focus hits a cast, which counts against the cap like crowd control.
  - **Gatekeeper poise:** the simulator gives gatekeepers their meter. Direct hits wear it (doubled while exposed, 2.5× for the heavy attack), a resisted push wears `POISE["push"]` per metre, and a break stops attacks for 1.4 s at 1.5× damage. It lowers the gatekeeper floors' cost by 2–5 points per class.
  - **Bolts:** a piercing bolt passes on to each other monster at `line` odds (0.25, unmeasured), up to two. A triple's side bolts strike a lone monster only when they pass within reach of its body at 6 m, which they do not. The average bolt is 1.34 crossbow hits on one monster and 1.77 on a pack of three.
  - `simulate.py spells` (new) runs the Mage through every realm with each damaging spell in turn.
- **Prices:** still on a pack of 3. `audit` adds the lone columns, on a standard monster and on a gatekeeper, and notes every level below `MAGIC["lone"]`: 50% for aimed spells, 40% for area spells with their mark.
- **Derive:** the authored damage scales are restored from `HEAD` and the spells derived again. `budget` moved from 0.12 to 0.115, which puts the Mage at 0.93–1.07 of the class mean, and every spell within about 10% of it (Brimstone the weakest at 1.02–1.10, Chain Lightning the strongest at 0.89–1.00). `derive` now prices mana on the damage it writes, so one run settles.
- **Melee in packs:** `cleave` on every melee kind but the spear, from ten floor playtests rather than arena traces: 1.45 for the one-handed axe over 164 landed swings, other kinds by their arc and reach (dagger 1.35, two-handed sword 1.5). Every class's realm cost is now within 10% of the mean.
- **Tests:** the kobold shaman's chain strikes a lone hero once, and a piercing bolt stops at a wall with pierces to spare. Each fails with its guard removed.
- **Docs:** [balance model](../balance-model.md) (spell pricing, Exposed, gatekeeper poise, cleave, the average bolt), and each monster's spells in the [monster catalog](../monster-catalog/README.md).
- **Scripted playtest:** a level-1 Mage with a wand, casting whenever it can afford to and firing missiles otherwise, fought three Skeleton Warriors and the Forsaken Warden in the combat harness with each of the 15 damaging spells of all four elements. Missiles landed exposed hits after every area spell but Ring of Fire and Tremor on the pack, whose warriors guarded the ring, and after no aimed spell. The Warden blocked about 40% of the missiles and never broke: its meter fell at most to 36 of 80, after Flash Freeze. The simulator's gatekeeper staggers are not borne out yet, as it leaves out poise regeneration (25 a second after 3 s without poise damage) and prices the gatekeeper's guard at 25%.

**Left open** (in the [roadmap](../development-roadmap.md#combat-design-to-revisit)):
- **Brimstone alone:** two strikes a wave, of which one monster takes one; it keeps 29% of its pack worth at every level.
- **Fireball alone:** its side shots miss a monster 6 m away, as the projectile reaches only 0.2 m; 39–43% from level 2.
- **Area spells' damage:** the mark and crowd control fill much of the cap, so area spells keep little raw damage, and Ice Wall's first level only a token hit.
- **Unmeasured inputs:** `ENGAGEMENT["ranged"]`, `EXPOSED["follow"]`, `BOLTS["line"]` and the push-to-poise rate.
- **Gatekeeper staggers:** fit the simulator's poise to harness traces (regeneration, the guard's share) before trusting the 2–5 points they take off a gatekeeper floor.
- **A hands-on playtest** of the Mage against a pack and a gatekeeper.

Gaps found along the way, outside this slice, are kept in the [roadmap](../development-roadmap.md#combat-design-to-revisit).

## Affected files

```text
slice 3
~ scenes/attacks/AttackDefinition.cs, Projectile.cs, AttackController.cs, scenes/components/ManaComponent.cs
~ scenes/player/Player.cs, scenes/props/fountains/RestoreManaBlessing.cs   + common/interfaces/IManaOwner.cs
~ scenes/magic/missile/*_attack.tres, scenes/magic/spells/*.tres, scenes/magic/**/*_combat.tres, ice_wall.tscn
~ scenes/player/resources/player_stats.tres
~ scripts/balance/params.py, model.py, simulate.py, content.py, resources.py   + scripts/balance/spells.py
~ tests/SpellWandTest.cs, LingeringAreaSpellTest.cs
part 4a
~ scenes/enemies/actions/MonsterSpellAction.cs, MonsterAction.cs, MonsterDefinition.cs, EnemyBase.cs, MonsterSceneValidator.cs
~ scenes/enemies/*/*_combat.tres and *_definition.tres of the 8 casters, enemy_base.tscn, templates/*.tscn and 3 more scenes
+ scenes/enemies/*/<monster>_<spell>_spell{.tres,.tscn}, <monster>_<spell>_combat.tres
- scenes/magic/instant_heal.tres, haste.tres, shared/instant_heal_effect.tres, shared/haste_effect.tres, scenes/buffs/haste.tres
~ tests/MonsterAuthoringTest.cs, docs/weapon-attack-system.md, monster-authoring-design.md, stats-and-itemization.md
part 4b
~ scenes/magic/shared/AreaSpellTargets.cs, TargetedSpell.cs, TargetedSpellDefinition.cs, LingeringAreaField.cs, LingeringAreaDefinition.cs
~ scenes/magic/{fire,water,air,earth}/<hero targeted spell>_combat.tres
~ scenes/attacks/Projectile.cs, AttackDefinition.cs, AttackController.cs, scenes/items/bolts/CrossbowBolt.cs, projectiles/blast_bolt.tscn
+ scenes/items/bolts/bolt_piercing{.tres,.tscn}, projectiles/piercing_bolt.tscn, materials/fletching_piercing.tres, icons/piercing.svg
~ scenes/items/loot/pools/bolts.tres, scenes/shops/quartermaster_profile.tres, scripts/balance/params.py
~ tests/TargetedSpellTest.cs, CrossbowBoltTest.cs, AreaDamageSpellTest.cs, TrollTest.cs
~ docs/weapon-attack-system.md, item-catalog.md, balance-model.md
part 4c
~ common/combat/DamageContext.cs, scenes/components/HurtBoxComponent.cs, scenes/combat/PoiseDefinition.cs, HitVulnerabilityProfile.cs
~ scenes/combat/definitions/humanoid_vulnerability.tres, scenes/magic/SpellPower.cs
~ scenes/magic/shared/AreaDamageDefinition.cs, AreaCastLifecycle.cs, LingeringAreaDefinition.cs, LingeringAreaField.cs
~ the nine hero area spells' *_combat.tres / *_definition.tres
+ scenes/buffs/conditions/exposed.tres
~ scenes/components/FloatingHealthBar.cs, asset-studio/godot/build_ui_theme.gd, scenes/ui/theme.tres
~ scenes/enemies/enemy_base.tscn, templates/*.tscn, skeleton_crossbow.tscn, undead/ghoul.tscn, zombie_walker.tscn
~ tests/CombatPositioningTest.cs, PoiseTest.cs, AreaDamageSpellTest.cs, LingeringAreaSpellTest.cs, FrostNovaCombatTest.cs, TestFactories.cs
~ docs/combat-system.md, weapon-attack-system.md, user-interface.md
part 4d
~ scripts/balance/params.py, spells.py, model.py, simulate.py, content.py
~ scenes/magic/spells/*.tres, scenes/magic/**/*_combat.tres
~ tests/CrossbowBoltTest.cs, KoboldTest.cs
~ docs/balance-model.md, monster-catalog/README.md, development-roadmap.md
```

## Decisions

- **One mark,** not one per element. It combines with the existing rear hit and poise instead of adding a multiplier (part 4c). Per-element marks (Chilled, Scorched, Shaken, Charged) can come later.
- **Edge reach for the hero too,** matching the warning circles.
- **Relay reach:** the spell's reach (16 m).
- **No mana on hit for spells.** Only missiles restore mana, so a spell never funds itself.
- **Piercing bolts** join the special bolts (part 4b).
- **Guards stay closed** under Exposed for now.

## Open decisions

- **The push-to-poise rate.** About 8 poise per metre is a starting point, to be fitted against harness traces on gatekeepers.
