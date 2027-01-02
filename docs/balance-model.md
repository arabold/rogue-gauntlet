# Balance model

**Status: implemented; calibration and the [remaining work](#remaining-work) are open.** This defines where the game's
balance is going and how every number is derived. The game's monsters, classes, gear, supplies, statuses, traps and
loot bands come from it. The simulator in [`scripts/balance/`](../scripts/balance/) implements these formulas, and
its [`params.py`](../scripts/balance/params.py) holds every number. This document explains them; when a number here
and the file disagree, the file wins.

## Goals

- **Hard, like Rogue, NetHack and Shattered Pixel Dungeon.** Most new players die in the first realm, beating the first
  gatekeeper takes several runs, and even experts lose most late runs.
- **One currency.** Every danger and every defense is measured in the hero's health, so armor, weapons, spells,
  monsters, traps and supplies trade against each other.
- **Ordinary floors drain; gatekeepers are peaks.** Every monster role threatens on its own and asks for its own
  response, so floors wear the hero down and gatekeepers are not the only danger.
- **Classes differ in style, not strength.** At equal skill every class survives as deep as the others, while each
  has fights it handles better or worse.
- **Content derives from the model, and the model predicts play.** Each tier, slot and monster archetype gets target
  values, so new items, spells and monsters can be checked before anyone plays them; measured playtests (hits to kill,
  damage taken per monster and per floor) check the model in turn.

## Authored, derived, measured

Every balance value has one owner. **Feel is authored, amounts are derived, worth is measured.**

- **Authored** by hand in the game's resources: what a player sees and answers. Balance work never changes these.
- **Derived** by the model and written by `derive`: how much, never how or when. Don't edit these by hand; change the
  input they follow from (`Archetype`, `BalanceDepth`, a tier, `params.py`).
- **Measured** in the combat arena by `measure`: what the authored and derived values add up to. Nobody sets these;
  `derive --only threat` copies them into the game.

For monsters and their packs:

| Owner | Values |
| --- | --- |
| Authored | Attack timing: wind-ups, durations, cooldowns, recovery, the point an attack commits (`Commit`) |
| Authored | Movement: speed, turning, spacing, approach and flight patterns |
| Authored | The moves: which attacks, spells, summons and status effects a monster has, their reach, area and elements, when it uses them, its health phases, guards and resistances |
| Authored | How strong its other attacks are against its first (`derive` keeps the ratio) |
| Authored | How monsters work together: pack members, escorts, healing, attack slots, and where and how often packs appear |
| Authored | Its role and the depth it is made for (`Archetype`, `BalanceDepth`): the two inputs of its derived values |
| Derived | Health, armor, attack damage, what its burns and poison take, and how much it takes to stagger it (its poise meter) |
| Derived | Floor budgets, XP growth and the caps in the threat profile |
| Measured | Threat level of each monster (sets its XP) and each pack (sets its cost), damage per second, damage per phase |

The rules that follow from it:

1. **Feel wins.** When a monster feels right but is worth too much or too little, its timing and moves stay. Its price
   moves by itself, so floors hold fewer or more of it. If that is not enough, change its `BalanceDepth` or `Archetype`,
   or the pack's members.
2. **`derive` never makes up for authored timing.** A monster that attacks faster than its archetype is not given weaker
   hits; it is worth more, and the measurement says so.
3. **Flat counting.** Measurements count every blow as landed on a hero without armor, so all monsters and packs compare
   on one scale. How much of it a player avoids is a separate number and never goes into a price.
4. **New values pick an owner first.** Ask whether a player would notice it changing by watching the monster: then it is
   authored. If it only changes how long the fight lasts or how much a hit hurts, it is derived. Add it to the table, and
   to the check in `scripts/balance/test_measured.py` if `derive` writes it.

Heroes, gear, spells and supplies follow the same idea, but `derive` still sets one kind of feel there: how fast each
weapon kind swings (`PerformDuration`, `SecondaryPerformDuration`) and pushes (`Knockback`), from `params.WEAPONS`. Whether
those become authored too is open.

## Difficulty targets

Skill is the one input the game cannot know, so the model plays four players (`SKILL`). *Avoid* is the share of
monster attacks they avoid by dodging or spacing. *Efficiency* is the share of their own attacks that land.
They differ in when they drink potions, how many found potions they can identify and how often they think of their
class move. `TARGETS` sets the odds of
arriving at a depth for each, and `survival` simulates them:

| Skill | Avoid melee / ranged / homing | Efficiency | Arrival odds target |
| --- | --- | --- | --- |
| Novice | 51% / 35% / 27% | 42% | depth 2: 75%, 3: 35%, 4: 3% |
| Regular | 67% / 55% / 43% | 53% | depth 4: 40%, 7: 10% |
| Skilled | 79% / 69% / 55% | 60% | depth 4: 85%, 13: 35%, victory 3% |
| Expert | 88% / 80% / 67% | 64% | depth 13: 85%, victory 35% |

Victory requires clearing the final floor. A death on depth 25 counts as reaching 25 only. The intermediate
difficulty targets still follow the old three-floor realms (see [remaining work](#remaining-work)). The skill values are preliminary (see [calibration](#calibration)): *skilled* is
one developer's profile, avoidance measured in the combat arena against slow monsters and efficiency over four floor
playtests, and the other tiers keep their earlier spacing. The columns hold at the wind-ups they were measured
against and the melee column against monsters slow enough for full [footwork](#combat-rules-the-model-assumes);
quicker tells and faster monsters are avoided less. Since footwork caps everyone's melee
avoidance against fast monsters, skill spreads the outcomes less than the targets ask, and fast heroes (light armor)
gain the most from skill, heavy ones the least.

## Combat rules the model assumes

- A hit rolls uniformly in its damage range; a critical hit doubles it.
- **Armor** blocks a uniform roll in `[0, armor]` from every physical hit, but a hit always deals at least 5 (a smaller
  hit deals itself; `ArmorRules`, `HurtBoxComponent.MinimumDamage`, `params.ARMOR`), as in Shattered Pixel Dungeon and
  Dungeon Crawl. A hit `h` against armor `A` deals `h − A/2` on average when `h ≥ 5 + A`, and `5 + (h − 5)²/(2A)`
  between 5 and `5 + A`. The minimum keeps weak hits from vanishing, so soft swarms still hurt and heavy armor is not
  immunity. A flat roll is the easiest rule to read ("blocks up to 25 per hit"); a share that shrinks as the hit grows
  (Path of Exile) or one set by the attacker's level (Diablo III) averaged about the same against the first realm.
  Hit-chance armor (Diablo II's defense, NetHack's armor class) is out: confirmed contact has no hidden miss roll.
- **Magic ignores armor.** Elemental damage (missiles, spells, burning) skips the armor roll, as wand zaps do in
  Shattered Pixel Dungeon, for heroes and monsters alike. Otherwise a wand's three small darts lose most of their
  damage to an armored gatekeeper, and no Mage tuning reaches parity there. Monster casters' missiles, elemental blows
  (a ghost's touch, the demon's cleave, the Vigil Eye's ray) and gatekeepers' area attacks therefore ignore the hero's
  armor too, so the caster's damage is set low and an elemental blow raises its monster's threat.
- **Ordinary resistances average out; gatekeepers' count.** The expected hero's resistances stay unmodeled (gear is
  worn for its armor; a base's own resistance, `RESISTANCE`, and the rolled affixes are side bonuses). A monster's
  resistances apply to spells, wand missiles, burns, elemental bolts and each weapon bonus separately.
  Only the physical portion of a weapon hit meets armor. An ordinary monster's are small and even out (one that resists an element is as weak to
  another, the rest a quarter weak to one), so floors treat it as neutral. A gatekeeper resists several elements, up to
  outright, as its realm's lesson, so the simulator's gatekeeper resists as the one its realm's encounter catalog
  spawns (`model.gatekeeper_resistances`). The hero's spells and missiles there take the crystal (among the four active elements) it resists least of
  the two of different elements a hero carries (`CRYSTALS`), and the crossbow's fire, frost and shock bolts their own
  element; each gatekeeper has a weakness and arcane is never resisted, so a hero who swaps lands 10-20% more on it
  than on a neutral monster.
- **Attributes scale; levels and gear grow.** Each attribute changes a shared curve by a
  percentage, so a class's advantage keeps its size at every depth. Flat per-point bonuses fade as levels add health
  and gear adds damage, so a class balanced at depth 1 drifts out of balance by depth 25.
- **Footwork needs a slower monster.** Stepping out of reach is most of melee avoidance, so skill avoids a melee
  monster in full only when it moves at most 40% of the hero's speed, less the closer it comes to the hero's speed,
  and not at all once it is as fast (`model.footwork`, `ENGAGEMENT["footwork"]`). Fitted to playtests in which rats at
  0.56 of the hero's speed were avoided six times as often as at 0.87, with the same bite. The hero cannot step away
  from rats, which outrun it, and heavy armor's slowdown costs footwork against everything.
- **Quick tells are avoided less.** A person avoids only the attacks they act on in time, so avoidance scales with the
  share of the tier's reactions that come before an attack's contact (`model.reaction`, `REACTION`): reactions spread
  normally around the tier's `react` (0.50 s novice to 0.32 s expert, 0.25 s spread), and the `SKILL` shares hold at
  the wind-ups the arena measured them against (0.52 s melee, 0.63 s ranged, 0.66 s homing). Fitted to one skilled
  player's playtests, in which the same skeletons' blows were avoided 69% at a 0.52 s wind-up and 41% at 0.35 s; the
  other tiers' spacing is unmeasured. A regular hero thus avoids about 57% as many 0.35 s blows as 0.52 s ones, a
  novice 52%, an expert 69%. A monster's hit stays sized to the hero's health, so `derive` prices a quick tell in
  threat: more XP and a bigger share of the floor budget. Area attacks keep their measured share. The rats footwork was fitted to were avoided
  mostly by spacing, so the model may undercount how well a hero escapes slow monsters with quick tells.
- **Class and armor bonuses remove a share of the hits that skill lets through.** If they added to the avoid chance
  instead, the same +5% dodge would be worth far more to an expert than to a novice.

## The hero

The hero arrives on each depth at about that level: the [XP ladder](#experience) is fitted to make this true. Every
class follows the same curves:

- **Health** `= (50 + 7 × (level − 1)) × (1 + 4% × (Vitality − 10))`.
- **Strength:** +3% physical damage per point above 10. **Dexterity:** 1% crit chance per point (2% for the Rogue).
  **Intelligence:** +3% missile and spell damage per point above 10; mana `= 35 + 4 × Intelligence`, regenerating
  2% of the maximum per second. Every class has mana; only a wand or staff spends it. The base is large enough that
  every class affords one first-tier cast from a full pool (the Barbarian's 55 against spells capped near half the
  Mage's 95), so a wand in the off hand works for any class while the Mage casts about twice as often.
- Each level adds one attribute point, split by class (`growth` in `params.py`).
- **Attribute potions** raise one attribute for good, +1, +2 or +3 by size, every size at every depth at odds of
  4:2:1 (`SUPPLY["attribute_potions"]`). The hero finds about one a floor early and 0.6 late (measured with
  `supply`, about 19 a run) and drinks each, so the expected hero gains about 7 points of every attribute by the
  last floor (`model.potion_attribute_points`), on top of its levels. With
  [loot pity](stats-and-itemization.md#loot-pity) the game spreads the same total more evenly, about 0.8 a floor
  throughout; the model keeps its older slope.
- **Supplies:** healing potions heal fixed points, so a size is worth less as the hero grows and the next size takes
  over: each size heals a set share of the expected hero's health where it arrives (`SUPPLY["potion_sizes"]`), and
  small ones stop once large ones are near. The hero finds about half a healing potion per floor early, rising to one
  late, as measured with `supply`. Healing potions are only about three in ten of the potions found, so their bottle
  stays a guess until one is drunk or identified. Food heals a little by its portion (small: fruit and drinks; medium:
  bread and cheese; large: meat), about 1.3 a floor in the Garrison and two deeper down, as measured with `supply`;
  health fountains give a few full heals per run. The game owes each run some of its healing potions on a schedule
  ([loot pity](stats-and-itemization.md#loot-pity)); the model draws them all at random around the same average, so it
  sees longer droughts than the game has. Health never regenerates on its own. The model starts every class
  without potions (`starting_potions`); in the game only the Mage packs one.
- **Harmful supplies:** poison takes fixed points as healing gives them, in five ticks over 20 s: a poison potion
  takes half of what the healing potion of its size gives, spoiled food twice what its portion heals, so a bad bite
  costs more than a good one gives. Food heals without curing; the healing that cures afflictions is listed under
  [status conditions](stats-and-itemization.md#buffs-and-status-conditions). A hero can wait out any timer in a
  cleared room, and floors bring a fight every 20 to 40 s, so harmful effects last until the next one: poison still
  ticks there; amnesia and confusion (30, 45 or 60 s by potion size) outlast a pack finding the hero; slowness, the
  most dangerous in a fight, runs 20, 30 or 45 s; and the scroll of weakness 90 s. Rogue confuses for
  about twenty turns, but its confusion also turns blows, ours only steering. The survival simulation does
  not charge the timed effects yet. Harmful potions are about a quarter of the potions
  found, as in Rogue, NetHack and Shattered Pixel Dungeon (26–28%); the source tables give the weight they would take
  to scrolls, about one and a half a floor, of which one in ten identifies. Mind Vision, Stone Skin and Detect Magic
  take their share of the potion weight from the scrolls as well, so healing and attribute potions drop as often as
  before; the survival simulation uses none of them, nor cursed crystals (a dropped crystal curses at gear's chance and
  passes the curse to the wand it goes into). Harmful potions as
  [weapon coatings](weapon-attack-system.md#weapon-coatings) are not priced either.

### Gear

The expected hero wears armor that is on curve for its depth, plus a quality and affix bonus that grows from 0% at
depth 1 to 25% at depth 24. To make that likely, a floor drops about one and a quarter armor pieces beside one and a
half weapons, and shields weigh 0.4 in the armor pool, as they fit only one-handed fighters, so body armor and helmets
make up most of it. Rings and amulets drop about one floor in two, rarer than gear but far commoner than Rogue's or
Shattered Pixel Dungeon's rings. The hero's weapon is what the floors actually drop (`model.expected_weapon`): every class
starts with worn (Poor) weapons at 70% of a tier 1 weapon's damage and wields the expected best of that and the
weapons of the kinds its class picks up (`uses`) found on the floors before, half of the current floor's included,
leaving out those the class cannot handle on that depth ([requirements](#gear-requirements)).
The rates are measured for a run without a class, so the model leaves out the game's [class lean](stats-and-itemization.md#class-lean):
a hero finds a good weapon of its own a little sooner than the model expects.
Each found weapon turns up a Poisson number of times at its measured rate (`WEAPON_SUPPLY`, from `supply --save`), so
the best one beats a damage `x` with chance `1 − exp(−count above x)`. The model ranks weapons by total damage
against a neutral target, then keeps the expected physical hit and the contribution of each element separate.
The supply probe measures innate damage (`WEAPON_ELEMENTS`) together with rolled bonuses. Most floor weapons come from chests and reward
rooms, so the expected hero soon holds most of the on-curve weapon. The Barbarian starts
two-handed and takes up a one-handed weapon only while that does more in its fight than its best two-hander (`fight_value`: damage a second
through a standard monster's armor, with the crowd a swing strikes).

- **Weapons:** the reference one-handed sword's mean hit is `18.5 × 1.05^(depth − 1)`, so a T1 sword rolls 10–25: about
  3× from tier 1 to tier 5, like Shattered Pixel Dungeon's base weapons, with quality and affixes on top as Diablo
  II's magic modifiers are. A starting hero has about 250 health: whole armor points need
  that room, since at a fifth of the scale most helmets and coats rounded to the same 1 or 2. Ranges are wide, as in both
  games, and set by kind: daggers ±35%, one-handed weapons and crossbows ±40%, two-handed melee ±60%, magic foci ±25%.
  Other kinds are multiples of the sword in hit and seconds per attack (`WEAPONS`): one-handed kinds share the sword's
  damage per second and differ in hit size (bigger, slower hits cut through armor); two-handed melee deals a fifth more
  a second, the price of the shield it gives up, so a Barbarian fares the same with a two-hander as with a one-hander and
  a shield (`simulate.py offhand --cls barbarian`). In a pack every swing strikes
  its target and each other engaged monster on its own `cleave` chance, so a crowd of three can all be struck: 0.6
  for a one-handed axe or sword, estimated from playtests until one measures it with the traced crowd (see
  [Calibration](#calibration)), other kinds by their arc and reach (0.45 for daggers to 0.65 for two-handed swords).
  At most three melee monsters are engaged at once: crowds of four attacking within two seconds were rare in
  playtests, as the hero's attack slots let only two wind up together. Spears thrust at one and trade the off-hand for a larger hit, and wands and staves fire homing darts: a wand small volleys every 0.5 s, a staff volleys half again as big from a 20% bigger hit every 0.75 s. Each dart homes on its own monster, the target first and then the next ones the hero would pick, so a pack takes one each and a lone monster takes all three. Both fire the same missile damage a second per point of hit, so a wand's darts refill mana half again as fast and a staff's bigger hit makes its spells hit harder; the staff's hit is fitted so a staff Mage fares as a wand Mage (`simulate.py offhand`). Ranged kinds hit less because the hero kites: a
  hero whose main weapon is ranged backs off between shots from a melee monster slower than itself and avoids another
  `kite` share of the melee hits its skill lets through, scaled by `1 − monster speed / hero speed` (unmeasured). Rats
  outrun the hero and cannot be kited. The wand is set so the Mage survives as often as the other classes. The
  crossbow holds its aim between shots (`refire`): held or tapped, it shoots every 0.56 s, as measured in the arena,
  and `derive` writes its shot as that over the 70% of it the hero waits. A bolt hits one monster where a swing
  catches about one and a half, so plain bolts deal 111% of a sword's damage per second; its special bolts add the
  burst. Wood is a terrible weapon: wooden melee weapons (practice swords, clubs, mallets: the wooden roll table) deal
  and stagger 25% of their kind and tier; crossbows, wands and staves are wooden by nature and keep full strength.
- **Speed grades** (`GRADES`): a weapon base's `speed` scales its kind's attacks a second (0.85 to 1.15, by its name:
  a stiletto is quick, an executioner's axe slow) and divides its hit, poise and knockback alike, so every grade deals
  its tier's damage a second: quick bases' small hits lose more to armor, slow bases' big ones cut through and stagger
  sooner. A base keeps its grade at every tier it drops at; tier variants (`stiletto_t4.tres`) share it whether they
  reuse its model or have their own. `power` sets a base's damage a second, or an armor base's armor, over its tier's curve: 0.85 to 1.1 by name,
  and half for the cloth coat the Mage starts in
  (a short or crooked base below, a royal or gilded one above), only where its family has another base at the tier,
  and a base above asks more [requirement](#gear-requirements) points, one below fewer. Magic robes, the caster-looking
  light pieces from tier 3, carry 15% more armor and ask a Mage's Intelligence and Dexterity. The weapon supply counts
  a graded weapon's hit at its kind's rate (`simulate.py supply`), so the expected hero finds the strong bases too;
  armor stays on the curve in the model.
- **Hit reactions** (`POISE`): monster attacks commit halfway through their wind-up, after which only a poise break
  stops them. A hit removes poise by its weapon kind's hit share, blunt weapons more; monsters hold a few such hits by
  archetype (gatekeepers the most, rats none), and each break grows the next meter for a while. Only two-handed blunt
  weapons push on a stagger. The simulator gives gatekeepers their meter: direct hits wear it, a push it resists wears it by `push` (8) per metre
  (`ResistedPushPoise`, unmeasured), and a break stops its attacks for `stagger` seconds. A staggered monster, and
  one a freeze holds, is [Vulnerable](#vulnerable) meanwhile: the punish window. It leaves out the meter's regeneration, and a scripted harness fight has not broken the
  Warden yet ([combat roles plan](specs/combat-roles-plan.md)). Other monsters break only by a spell's stagger
  (below); a weapon's staggers of them and their lost attacks are not counted, and playtests measure them as uptime.
- **Heavy attack** (`HEAVY`): K with any melee weapon lands 2.5× the weapon's base hit (2.14× the combo-average hit
  the model works in) on every engaged monster through its guard, and pushes each 2.5 m back, so it walks back before
  it attacks again: the simulator holds each for a push's measured time (see crowd control under spells below), and
  gatekeepers resist it, losing `push` poise a metre instead. It deals 2.5× a swing's poise. It takes two of its
  kind's swings, which `derive` writes as each weapon's `SecondaryPerformDuration`, and recharges for 4 s spent on
  ordinary swings. It costs every kind the same single-target damage and pays only against packs; the simulator fires
  it whenever it is ready. Ranged weapons have none; the crossbow's special bolts and a focus's spell take the key ([combat roles plan](specs/combat-roles-plan.md)).
- **Class moves** (`MOVES`): L is free, on a recharge and the same whatever the hands hold ([class
  moves](weapon-attack-system.md#class-moves)). A player uses it only in some fights (`SKILL` `move`: 30% for a novice,
  measured as 18 of one player's 60 fights played without a strategy; the other tiers are unmeasured). In those the simulator uses it
  whenever it is ready and has a use: the war cry at a
  pack or a gatekeeper, as the two sides close in where it can, the others once a melee monster is engaged, on the one
  the hero faces and each other at `reach` odds (unmeasured). The charge lands as often as the hero bot's do (`lands`),
  well above the hero's swings; the others surround the hero and cannot miss. It prices the rage's damage but not its speed, armor, freedom from interruptions or the seconds monsters cower, and the seconds a
  monster stays in the smoke as measured in the arena. The reference has no move, so monsters are derived against a
  hero without one, and every class now fares better than the monsters were sized for.
- **Special bolts** (`BOLTS`): K with a crossbow fires one bolt of the loaded stack ([special
  bolts](weapon-attack-system.md#special-bolts)). Each kind is priced in crossbow hits: its scale on the target, the
  hits it adds on the rest of a pack and the armor it ignores (the elements). The simulator also plays the frost bolt's
  3 s chill and the shock bolt's break of anything but a gatekeeper; the fire bolt's burn and the frost bolt's chill
  are not priced yet. On a pack a triple's side bolts each strike another monster, a blast splashes half its
  hit on those within 2.2 m of its target's body edge, and a piercing bolt passes on to each other monster at `line`
  odds (0.25, unmeasured), up to two; on one monster at `ENGAGEMENT["ranged"]` (6 m) the triple's side bolts miss. The
  loot pools' weights give the average bolt: 1.34 crossbow hits on one monster and 1.77 on a pack of three, 1.7 and
  2.2 sword hits, about what 15 and 19 mana buy of a spell (`MAGIC["budget"]`). A special shot takes a plain shot's
  0.56 s and has no cooldown, so the simulator fires them back to back. The hero finds about four bolts a floor (4.3
  at depth 1, 3.8 at depth 24, measured with `supply`), part of them owed by
  [loot pity](stats-and-itemization.md#loot-pity), which the model leaves out: it draws them at random around that average. Shops sell more, which the model leaves out, and the Rogue
  starts with eight. The simulator fires a bolt when one is loaded, the crossbow is in hand (for the Rogue, its opener
  before melee closes in) and the target is a gatekeeper or has company; it meets a gatekeeper with one floor's bolts.
- **Armor slots** follow the weapon curve, so armor stays in the weapons' range: a Normal medium body piece holds 0.75 of
  the reference sword's mean hit at its tier's depth, a helmet 0.25, a shield 0.55: as in Diablo II, body armor holds
  about three helmets. A shield protects without timing, so its armor carries all its worth, fitted to the Knight
  against the unmeasured 15% block it replaced.
  Light pieces carry 0.65 of the armor, heavy ones 1.7×, so the classes start in bodies of 5 (Mage), 9 (Rogue), 15
  (Barbarian) and 25 (Knight). Body armor sets the hero's movement: light moves 5% faster with the full dodge; medium shortens the
  dodge by a third; heavy halves it and moves 15% slower (`SpeedModifier`, `DodgeDistanceModifier`). The model counts
  the speed through footwork and the dodge as a share of landed hits (unmeasured).
- **[Curses](stats-and-itemization.md#ordinary-curses-and-dark-bargains)** use a shared drawback for both variants. The survival model omits curses. Use normal playtest runs to assess HP costs, cure access and the choice to keep a bargain.
- **Jewelry** comes in tiers 1–5 that drop in the same depth bands. At its tier's on-curve depth a ring adds a quarter of
  the reference sword's mean hit as armor (Protection), 10% of the hero's health (Health), 20% of the reference
  weapon's range to both ends of the hero's damage (Savagery), or attribute points. Amulets give 1.5 times as much; a
  Ring of Frailty takes 20% of health. Swiftness, Lethargy and Dread change speed or damage by a percentage and have no
  tiers. Jewelry counts toward the found bonus, like quality and affixes.
- **Tiers T1–T5** enter with their realms (depths 1, 6, 11, 16 and 21), drop through the realm and three floors more,
  and are on curve one depth after introduction. The model reads the bands from the world atlas
  ([`world.py`](../scripts/balance/world.py)), as the game does. `simulate.py gear` prints each tier's authoring targets.
- **Spells** (`MAGIC`, [`spells.py`](../scripts/balance/spells.py)) scale off the focus's hit like missiles. Each
  costs mana by what a cast is worth on an expected pack of three standard monsters, at `budget` (0.115) focus hits a
  point. A cast is worth:
  - **Its contacts:** a full hit on each monster it strikes directly, and its splash share (`SplashDamageScale`, 0.5
    for aimed spells) on each other monster within its `HitRadius` of the body's edge. Bodies take their archetype's
    `radius` and packs stand `spread` (4 m) apart. Shots beyond the pack fly the spell's fan around the aimed monster
    at `ENGAGEMENT["ranged"]`, striking it directly only when they pass within reach of its body; secondary fan bolts scale by `SecondaryShotDamageScale` (0.5 on Fireball). A relaying Chain
    Lightning spends a hop each time it returns through the caster. The effects below reach only the monsters a
    contact carrying the effect list lands on: an aimed spell's direct hits and an area spell's every contact, never an
    aimed spell's splash (`Projectile`'s impact, a strike's `Direct`). Crystal rarity (`crystal_supply.json` → `crystal_bonus(depth)`) scales `h.spell_hit` and `ScalesWithPower` primary effects multiplicatively in simulation.
  - **Standing ground** (`StandingGroundProfile`) zones cover nearby pack members in
    proportion to `near(ZoneRadius + r)` for physical crossing dwell `(ZoneRadius + r) / speed * (0.5 + zone_presence * duration)`,
    applying status-only doses without double-counting the direct hit (*Fireball*, *Flash Freeze*). Tremor deals damage once. Its crater slow has no separate damage or control credit.
  - **Its crowd control:** the monster-seconds of attacks a freeze, chill or push stops, each worth `stall_worth(n)` =
    2h/(n + 1) focus hits on a pack of n (h = the missiles' hits a second). Measured in the combat harness by the hits
    a pack of three lands on an untouchable hero, with and without the effect (the `crowd_control` scenario, read by
    `calibrate`): a second of freeze stops `freeze` (1.0) second of attacks, and a push stops the time it carries the
    monster plus the walk back. The push slides at 6 m/s², but its hit's interrupt frees the monster to start back
    while it still slides, so the carry counts as slowing at `deceleration` (16 m/s², fitted to 0.5, 3 and 5 m pushes).
    Walls cut the travel: the free run behind a monster on generated
    floors averages `room` (5.15 m), so a push of p carries room·(1 − e^(−p/room)). A gatekeeper resists the push,
    which wears its poise instead, and is never frozen (the rule below), so a freeze is worth nothing on it. A chill halves a monster's speed (`slowed`), which the harness's standing hero
    cannot measure; the simulator plays it instead (a monster still coming arrives later, and an engaged one is easier
    to step away from and to kite), and each chilled second is priced as `chill` (0.30) second of attacks.
  - **Its stagger:** the dose of poise on every contact that carries it (*Chain Lightning*, T2+ *Tremor*):
    a cast lands that poise over the archetype's meter (`POISE` `hits` × `hit`), at most one, as its share of a break
    on each monster; swarmers have no poise and never break. A break is worth its hold (`break_hold`: `POISE` `hold`,
    0.47 second of attacks for each second of `stagger`, measured on skeleton warriors in `crowd_control`) at
    `stall_worth`. The seconds a spell's break or freeze holds a monster are Vulnerable too, priced like the mark
    (`punish_worth`). The simulator wears a gatekeeper's meter by the contacts that carry the stagger and breaks any
    other monster with poise at the share of its meter those contacts wore.
  - **Its mark:** an area spell's Vulnerable entry (4 s), priced by `punish_worth` beyond the seconds its holds
    already make Vulnerable, as Vulnerable never counts twice.
  - **What Vulnerable raises of the cast itself:** the mark or freeze lands with a monster's first contact, so each
    later contact on it and the burn the first one lit land half again (`spells.raised`).
  - **Resistances in the simulator:** each element resists or amplifies against monsters that carry it, and `audit` evaluates gatekeeper fights with the actual spell matching the least-resisted element.

  Spells use **Tempo** (26%→50% across Tiers 1–5) and **Control** (`damage_band = (0.15, 0.22)`, up to 50% total cost) mana bands against the expected Mage's pool (`MAGIC["bands"]`, `MAGIC["damage_band"]`), with `MAGIC["burn"] = 0.70` and `MAGIC["chill"] = 0.30` (subtracting overlapping freeze seconds so `freeze` and `chill` do not double-count). `derive` builds every spell's levels from one base (`SPELL_LEVELS`) and the level rules (`SPELL_RULES`), so every level is felt: area reach follows `AreaRadiusByLevel` (constant `10 m` on *Flash Freeze* and *Tremor* via fixed reach exceptions); each effect grows from its `start_level` (`2` for T2-unlocked *Flash Freeze* freeze and *Tremor* stagger) and gives way in priority order while bounded by `SPELL_RULES["max_dose"]` caps (`push=5.5`, `freeze=5.0`, `chill=8.0`, `stagger=60.0`); on Control spells, effects grow up to those caps (skipping zero-marginal-worth saturation jumps) to keep damage within the 15–22% ceiling (or damage exceeds the ceiling only once active effects saturate). An extra wave or target comes only where the band ceiling affords it at that size (at most one `count` series per spell). `audit` splits each cast's worth into damage, effect and mark, and verifies gatekeeper fights using the actual element's spell (*Fireball*, *Chain Lightning*, *Flash Freeze*, or *Tremor*).
  - **The off hand** is an item choice of the hero build, not a class flag: `model.hero("knight/shield")` holds a shield and `knight/` nothing. Attack crystals cost what they are worth, like every spell, and an off-hand wand's spell scales off a wand's hit for the hero's tier.
    `simulate.py offhand --cls knight` compares a class's realm cost with a wand, a shield and nothing.
    The game has off-hand wands switched off for now (`Inventory.AllowsOffhandWands`), as they outdid every other off hand.
- <a id="vulnerable"></a>**Vulnerable** (`VULNERABLE`): a mark, a freeze, a stagger, a rear hit or an unaware target
  makes every hit land `damage` (1.5×) harder, ticks included, never twice ([combat system](combat-system.md#facing-and-sneak-attacks)).
  Hero area spells author the mark as a Vulnerable entry of 4 s. The simulator makes what its casts' effects reach,
  freeze or break Vulnerable and raises every hit on it, burns included; the price assumes the missiles fire at a
  Vulnerable monster for half its seconds (`follow`, unmeasured).

### Gear requirements

Requirements (`REQUIREMENTS`, the [gear requirements plan](specs/gear-requirements-plan.md#deriving-a-requirement))
give each family of gear, per attribute, the class it is meant for at tier 1 and at tier 5, blended a quarter of the
way per tier: daggers are the Mage's and the Rogue's sidearm, crossbows move from the Knight to the Rogue, wands from
the Knight to the Mage, shields from the Mage to the Knight, heavy armor asks the Knight's Strength and Dexterity from
the Barbarian's to the Knight's. An item asks what those classes are expected to have on arriving where its power is on
the curve (its tier's first depth, a floor later per 5% of `GRADES` `power`), rounded down: levels at one a floor
(uncapped, so the last tier keeps climbing), the attribute potions of the floors before, and, for the class's own
attribute (`own`), half a ring of the tier before. So each class can use its own weapons and armor at every tier,
and the bases below the curve let it do so on arriving without that ring: `audit` notes a class and tier where none
of its own kit's bases would.

The Unique sets are the exception: what each piece asks is authored (`UNIQUES`), their amounts are derived at
`UNIQUE_POWER` (1.2), and they count neither as a class's own kit nor in the supply, since a run holds one set.

The expected hero wears nothing it cannot handle, as in the game: it leaves such a weapon lying, and keeps the last tier
of armor, shield or off-hand wand it can carry until it grows into the next (`model.wearable_depth`), so a Knight's
off-hand wand stays at tier 1. Its attributes leave affixes out, which leans conservative. `uses` still names the kinds a class's
fight plays, rather than every weapon scored by its damage a second, since the model has one fight per kind.

## Monsters

Monsters never scale at runtime. An authored monster keeps its stats wherever it spawns; deeper floors spawn monsters
authored for deeper depths. A realm authors its ordinary monsters once, for its middle floor, and its gatekeeper for its
last. `params.REALMS` lists each realm's floors (five each down to the Mines, then three and two), so the Cathedral's
monsters are authored for depth 22 and the Sanctum's for 24.5. The model fights and prices every floor's monsters at
their realm's middle depth, so a realm's first floor holds fewer, relatively stronger monsters and its last more, weaker
ones, for the same budget. Authoring targets come from the **standard monster** at depth `D`, built against the
reference hero:

- **Health** `= hits_to_kill(D) ×` the expected reference hero's mean hit after the monster's armor, but for every
  archetype except the gatekeeper at least 1.25 average blows of the heaviest class weapon or opener (`min_hits`), so no
  class kills ordinary monsters with one routine blow. Swarmers are the exception (`min_hits` 0): they come in hordes and
  fall to one or two blows of any class, and the heaviest often fells one outright. The archetype multiples follow role
  targets: on the first floors, with the worn starter, one or two hits for a rat, a few for a minion, five or six for a
  warrior and nearly thirty for the gatekeeper.
- **Mean hit** `= hero health / hits_to_die(D) + half the reference hero's armor`, so the reference hero, whose armor
  blocks half its value per hit, dies after `hits_to_die` landed hits.
- **The difficulty dial:** `hits_to_kill` and `hits_to_die` rise across the run, fitted to the arrival targets with
  the floor budget and the gatekeeper's damage: the reference hero dies in 9 standard hits on
  the first floor and 20 on the last. As in Shattered Pixel Dungeon, a starting hero is weak and every blow counts: a
  rat's bite takes up to a sixth of a starting Mage's health, a skeleton warrior's up to a quarter. Levels, armor and
  skill then earn some room.

Archetypes are multiples of the standard monster at the same depth (`ARCHETYPES`):

| Archetype | Role | Response it asks for |
| --- | --- | --- |
| Fodder | Weaker blows heavy armor mostly stops; comes in numbers | Cleave, or fall back to a doorway |
| Swarmer | Frail, faster than the hero and hard-biting; venom passes armor | Keep moving and face the pack |
| Standard | The yardstick | Read its swing |
| Brute | Sturdy, armored, hard-hitting; guards | Dodge its counter and attack its flank |
| Shooter | Ranged, long tell | Close in or break line of sight |
| Caster | Homing darts that ignore armor; heals allies | Kill it first |
| Gatekeeper (`Boss`) | Many hits, guards, harder below its phase thresholds, area attacks that ignore armor | Positioning and defense |

Behavior gives each role its response and numbers only scale it: rats flank to the rear, bite and dart out; minions
close in numbers and surround; warriors guard and counter; shooters keep their distance; casters heal and keep back
(see [monster authoring](monster-authoring-design.md)). A swarmer's archetype includes its venom, priced with it. Burns and poison take a fixed amount a second, whatever the blow that set them did: `derive` writes each monster's from its attack's mean hit (`LASTING_DAMAGE`), and a spell's per level from the expected Mage's (`burn_share`). Pools and trails, which have no hit, keep authored points.

Wind-ups are the time from an attack's start to its contact. The game's timings and speeds
are [authored](#authored-derived-measured); the archetypes' own only time the simulator's fights. Quick monster tells are
a fraction of a Diablo II hero's swing; shooters, casters and the gatekeeper have longer ones.

Speeds follow the archetypes too, against a hero who moves at 6.0 m/s
(`ENGAGEMENT["hero_speed"]`, written to the stat sheet's `BaseSpeed`): swarmers outrun the hero, fodder and standard
monsters come close to it, and brutes, shooters, casters and gatekeepers are slower. The hero can back off from most
monsters, but not freely. Single monsters depart from their archetype's pace (a slow blob, a snake slower than a rat).

## Cost, threat level and XP

Cost turns any monster into one number in the hero's currency. The **duel cost** of monster `m` is the share of the
hero's maximum health it takes before it dies:

`cost = monster attacks that land before it dies × damage per attack after armor and avoidance / hero max health`

Blows land one at a time, as in the game: the hero's first a swing's contact after the two meet, then one per swing
that lands; the monster's first its archetype's wind-up after, then one per attack cycle. The chance the monster is
still alive after each of the hero's blows follows the weapon's roll and crits, so a monster felled by the first blow
costs nothing, and a slow, heavy weapon is worth what its blows achieve, not its damage per second. The survival
simulation plays fights with the same timing. An ordinary melee monster starts only a share of those attacks, the first
included (`ENGAGEMENT["uptime"]`, fitted to playtests): the hero's footwork and hits keep the rest from starting.
Shooters, casters and gatekeepers attack on every cycle. Ranged heroes get free shots while melee monsters close the
gap; melee heroes take extra shots while walking up to shooters. Healers add what they heal, burned through again,
while an ally keeps attacking.

- **Cost units** `u(m, D)` = the duel cost against the reference hero at depth `D` ÷ the standard monster's. Floors
  spend their encounter budget in these units.
- **Threat level** = the depth where `u = 1`: the depth at which `m` is exactly a standard fight. As the hero grows, a
  fixed monster gets cheaper by a steady factor per depth, so threat levels outside the run's depths extrapolate at
  that rate. This formula plans the model's archetypes; the game's monsters and packs carry
  [measured](#measured-threat) threat levels.
- **XP** `= 10 × 1.15^(threat level − 1)`, doubled for gatekeepers. XP grows more slowly than danger, so
  out-of-depth weaklings pay little but tough monsters are not exponential jackpots.

`derive --only threat` writes each monster's measured threat level into its definition, and the game pays XP from it through the level's
`ThreatProfile` (`scenes/levels/encounters/threat_profile.tres`, whose constants `derive` also writes). The `Boss`
archetype marks the gatekeeper bonus. `simulate.py monster` evaluates proposed stats before they are authored.

## Floors and gatekeepers

A floor spends a budget of standard fights (`FLOOR["budget"]`, rising with depth) on **packs**, not single monsters, so
roles appear together. Rats lead: rat packs from depth 1 and hordes from depth 2, with fodder pairs, lone standards,
patrols (standard and fodder), sentries (a shooter) and, from depth 4, the Garrison's escorted warbands (a standard
and a caster who raises more fodder, with the caster's two fodder); guard posts (brute and shooter) and vanguards (brute,
standard and shooter) join from depth 4, later realms bring warbands without an escort, and deeper realms
add lone fodder, standard pairs and trios, lone swarmers, swarmer pairs and fodder trios. Each pack has a depth range in
`params.PACKS`. Gatekeeper floors spend a share of the budget (`boss_budget_share`), then the gatekeeper. The simulator
fills a floor as the game does. It first draws by weight among the eligible packs the free monster slots hold, whatever
they cost up to the whole budget, until the drawn packs cover the budget or the floor holds `max_monsters` (20), then
places them most expensive first, each one the budget left still affords, so a pack's odds follow its weight, not its
cost. What is left it spends by weight among the packs it affords, so a floor ends less than its cheapest fitting pack
below its budget. Each draw takes only packs whose monsters each cost at least `slot_share` (half) of the budget left
per free slot, and the rest only when none does, so cheap monsters cannot take the slots the budget means for stronger
ones. All three are written to the threat profile. The game also
skips packs that would take a monster past its `MaximumPerFloor` (the Nymph: one a floor); the model's packs are
archetypes and do not see that, so a floor may leave up to a lone Nymph's cost unspent that the model spends.

Some leaders bring an **escort** (`MonsterDefinition.Escort`): monsters that spawn around them wherever a floor places
them. A model pack lists its escort (`escort` in `params.PACKS`), which counts in its cost, its XP and the floor's
monster slots like its members (`model.party`). The Skeleton Mage brings two fodder, so the escorted warband costs more
than a depth-3 floor spends and debuts on depth 4. A realm's gatekeeper may bring one too (`params.GATEKEEPER_ESCORTS`:
every gatekeeper's company), outside the floor's pack budget like the gatekeeper, so the gatekeeper floor's share
pays for it and the gatekeeper's fight includes it.

A pack costs `(N + 1) / 2` times its members fought alone (`model.group_factor`): the hero kills them one by one while
the rest keep attacking. The simulator's group fights match that within 10% for swarms, fodder and mixed melee; packs
with a healer or a shooter come out a little lower. The floor budget is sized for these group costs.

The game spends the same budget through the realm's encounter table, whose entries are packs. A pack costs
`cost growth ^ (threat level − depth)` there, from its own measured threat level (`MonsterPack.ThreatLevel`): one
standard fight on the depth of that level, cheaper by the cost growth for each depth deeper. A pack spawns together in one room.

The budget is sized to **attrition** (`params.ATTRITION`, `simulate.py fit`): a regular hero without potions, averaged
over the classes, loses a set share of max health on an ordinary floor and more on a gatekeeper floor (its packs, traps
and gatekeeper). Packs cost in proportion to the budget they spend; traps, gauntlets and gatekeepers do not, so `fit`
solves for the budget line and the gatekeeper floor's share from the class-mean costs at every depth, then reports the
arrival odds. Healing is not sized to refill the
attrition: potions stay scarce, so the hero runs down over a realm and the fountains and gatekeepers set the rhythm.

**Horde density** (2026-12-08, awaiting a playtest): swarmers (rats, bats, spiderlings, imps, snakes, ants) come as
hordes, as in Gauntlet and Diablo, while every other monster keeps its health and its share of the budget. Each dial is
one line:

- `ARCHETYPES["swarmer"]` `hp` (0.22, was 0.36) and `min_hits` (0): a swarmer falls to 1.3–1.5 average blows of the
  Knight, 1.1–1.4 of the Mage, 1.8–2.0 of the Rogue's dagger and 0.8–1.1 of the Barbarian's axe. Cheaper swarmers leave
  more of the budget for more packs: the model's Garrison floors hold 9.7–11.8 monsters (before, 7.6–10.5).
- `FLOOR` `max_monsters` (20) and `slot_share` (0.5), above. In the game, where earlier realms' packs return and cost
  next to nothing deep down, the ordinary floors from depth 13 on that drew 24–34 monsters draw 16–20; the model plays
  no returning packs. The Garrison's ordinary floors went from 10–13 monsters to 12–16.
- `FLOOR["max_alive"]` (32, the threat profile's `MaximumAliveMonsters`): a great nest releases nothing while its floor holds
  that many living monsters.
- A great nest's brood, group size, `SpawnInterval` and `MaximumAlive` ([level design](level-design.md#encounters)).
  Nest rooms stand outside the balance on purpose: they are authored as optional, high risk for a high reward, so the
  model does not play them, no budget pays for their brood, and none is tuned to a hero's expected strength. A small nest
  is a pack like any other: it costs the measured fight of the monsters inside, who all come out at once.

At regular skill, an ordinary floor costs 34–39% of a hero’s health. Area spells gain up to a tenth at depth 5 (Meteor 1.02 → 0.92, Fire Nova
1.06 → 0.97), single-target ones barely move.

**Traps** (`params.TRAPS`) count toward attrition. A floor places a few hidden traps (`MapGenerator.MinTraps..MaxTraps`,
audited); playtests measured how often a trap springs on the hero, before the spike plate's trigger shrank to its holes,
so re-measure. A spring is a physical hit of a share of the expected hero's health, rolled against armor like a blow,
which `derive` writes as the trap's `Damage` and `DamagePerDepth`. From depth 2 a share of the slots holds plate traps
instead (`params.LAUNCHERS`: `MapGenerator.TriggeredTrapChance`, audited, times the share of rolls a lane fits); most of
their springs hit, for a dart's share of the expected hero's health, and a fireball deals less because armor never
absorbs it. `derive` writes each launcher's `Damage` and `DamagePerDepth`. The trap count stays authored rather than
spent from the budget: the budget fit leaves room for them.

**Trap gauntlets** (`params.HAZARDS`) count toward attrition too. A run deals two or three
(`GauntletProfile.MinPerRun..MaxPerRun` and `FirstDepth`, audited), one in each band of the ordinary floors from depth 2,
each guarding its floor's descent, and never the same room twice; `simulate` deals them the same way. The model spreads
them over shop and labyrinth floors too, which never hold one, so a gauntlet floor comes a little rarer there and
a little likelier elsewhere. The gauntlet rooms hold darts, fireballs and blades one each (audited from
[the gauntlet rooms](../scenes/levels/rooms/room_types/gauntlets/)). Every row has a safe window and the hero may
wait between rows, so a crossing costs an estimated one hit: a dart or a blade's cut is a physical hit of a share of the
expected hero's health, a fireball the launchers' fraction of a dart, which `derive` writes as each hazard's `Damage`
and `DamagePerDepth`. `fit` shows gauntlet attrition in its own column; re-measure the hits per crossing with
`playtest`, which reports gauntlet hits apart from floor traps.

### Shops

Shops are bounded by their stock instead of simulated. From the Prison on, the first floor of each realm stands a
merchant who sells one finite shelf: the Quartermaster's holds two potions of different types (healing favored, in bottles that grow with depth),
two loaves, a scroll, a lockpick, two stacks of special bolts, backpack upgrades and three pieces of gear of the realm's own tier. At most that adds one healing potion per realm,
less than a fountain's full heal. The model therefore leaves gold out of the run. `supply` reports the gold a floor
holds, so prices can be checked against it by hand: a thorough hero who clears the Garrison gathers about what the
first shelf's weapons cost, plus what selling spare loot (a fifth of its retail value) brings, which adds about half
as much again in every realm. Re-measure after
changing gold drops, and model shops only if merchants ever restock or sell more than a shelf.

## Experience

XP to the next level is `a × g^(level − 1)`, with `a` and `g` fitted to the expected XP of cleared floors (90% of
monsters killed): clearing depth 1 reaches level 2 and clearing depth 24 reaches level 25 (`XP["level_by_depth"]`).
Gatekeeper floors pay noticeably more than an ordinary floor, the intended bump after each realm. `derive` writes the
ladder into the game's `XpToNextLevel`.

## Class parity

A class passes when each of these holds at regular skill:

- **Realm cost:** the health lost over a realm, its ordinary floors plus the gatekeeper floor, is within ±10% of the
  class mean.
- **Matchups:** floors alone or gatekeepers alone stay within ±25%. Classes are allowed favorable and unfavorable
  fights.
- **Survival and victory.** At regular skill each class must fall within ±5 percentage points of the playable
  class mean after clearing each gatekeeper, including the final one. Each rate uses all runs started by that
  class. The reference hero is excluded. A death on the gatekeeper floor fails that milestone. The simulator
  checks unrounded probabilities and marks outliers with an asterisk. Survival includes healing and carries
  remaining supplies and health between floors, so similar average damage can still produce different win rates.

| Class | Start STR/DEX/VIT/INT | Growth per level | Kit | Strong against | Weak against |
| --- | --- | --- | --- | --- | --- |
| Knight | 9 / 9 / 10 / 6 | STR .3, DEX .25, VIT .3, INT .15 | sword, shield, heavy armor | packs, swarms | gatekeepers |
| Barbarian | 12 / 7 / 10 / 5 | STR .45, DEX .1, VIT .25, INT .15 | two-handed axe, medium armor | gatekeepers | — |
| Rogue | 9 / 15 / 11 / 8 | STR .2, DEX .5, VIT .25, INT .15 | dagger, crossbow opener and special bolts, light armor, 2% crit per DEX | gatekeepers | packs |
| Mage | 6 / 10 / 10 / 15 | STR .1, DEX .1, VIT .3, INT .5 | wand (kites), Fireball, light armor | packs | gatekeepers |

`parity` checks all three bands. `survival` also reports regular-skill survival parity alongside the separate
difficulty targets for each skill. A filtered run that omits a playable class skips the parity check.

Survival splits by speed, since footwork multiplies skill. The light Rogue gains most from skill and the heavy Knight least. Homing missiles recover only a small share of missed attacks
(`HOMING_ASSIST`): with measured hit rates this low, a larger share made the Mage far safer than the other classes.

## Using the simulator

```bash
uv run scripts/balance/simulate.py                  # hero and standard monster per depth
uv run scripts/balance/simulate.py survival         # arrival and victory odds, difficulty targets and survival parity
uv run scripts/balance/simulate.py parity           # attrition, matchups and survival parity (--floors and --runs)
uv run scripts/balance/simulate.py fit              # floor budget sized to ATTRITION, then arrival odds
uv run scripts/balance/simulate.py gear | monsters | classes | xp
uv run scripts/balance/simulate.py spells           # the Mage's realm cost with each spell as its class spell
uv run scripts/balance/simulate.py offhand --cls knight  # a class's realm cost by what its off hand holds
uv run scripts/balance/simulate.py weapon --tier 2 --damage 30-60 --cycle 0.5
uv run scripts/balance/simulate.py armor --tier 3 --slot body --armor 40 --weight heavy
uv run scripts/balance/simulate.py monster --depth 3 --hp 700 --armor 15 --damage 50-90 --guard 0.25 --boss
```

- **Checking new content.** `weapon` compares a weapon with its tier's reference sword. `armor` compares a piece
  with its slot target. `monster` reports threat level, XP and cost units.
- **Checking new mechanics.** A new kind of weapon, spell, status or class rule needs a matching entry in `params.py`,
  or a small formula in `model.py`. Then run `parity` and `survival`. A change that moves one class more than the
  others, or moves the odds off target, is a balance change rather than content.
- **Retuning.** Change the dial, supplies or targets in `params.py`, then rerun `survival` until no target is
  flagged. `survival` and `parity` run each class and skill as its own job on every core, with its own random stream:
  a job's numbers depend only on `--seed`, not on which `--classes` run. The default 300 runs can stray about 5 points,
  enough to flag a target near the edge of its tolerance; use `--runs 3000` before trusting a close call.
- **Supplies in the game.** `supply` runs a headless probe (`scenes/debug/balance/loot_supply_probe.tscn`) that
  generates seeded floors and samples every loot source on them, then compares healing potions, healing, food,
  special bolts and gear per floor with `SUPPLY` and `BOLTS`, and lists the gold a floor holds. `--save` also writes each depth's weapons, as rolled,
  to `weapon_supply.json` for the expected hero's weapon; run `supply --depths 1-24 --save` after changing loot,
  encounters or weapons, then `derive`, as the reference hero's weapon sizes the monsters. A stale file misleads quietly:
  it counts the weapons at the damage they had when measured.

### Measured threat

The formulas price a monster by its first attack, so they miss summons, further attacks and how a pack fights together.
`measure` plays every monster, encounter pack and gatekeeper (with its escort) in the combat arena instead, against a hero
without armor who never dodges or guards, and saves the results in
[`threat_measurements.json`](../scripts/balance/threat_measurements.json):

- **Pressure**: damage per second while nobody dies, by delivery and element, once for
  each health phase of a gatekeeper. It is measured with the hero standing still, and again walking up to the nearest
  monster: that keeps casters busy backing off, but draws out moves such as the winged Vampire Overlord's bite.
- **Fights**: the damage a hero standing still takes until the party is dead, against a stand-in who strikes as the model's reference hero of
  regular skill does at the party's authored depth, at half, normal and double damage. Kill order, healing, revives and
  phases count. The stand-in hits the nearest of the party and never its summons, and its hits stagger nothing.

```bash
uv run scripts/balance/simulate.py measure                     # what changed since it was last measured
uv run scripts/balance/simulate.py measure --match skeleton    # only matching parties (repeatable)
uv run scripts/balance/simulate.py threat                      # the results and what each party is worth
uv run scripts/balance/simulate.py derive --only threat        # write the threat levels into the game
```

A party is measured again when a resource behind it changes, and `audit` says when some are due. Changes to C# and to
the reference hero do not show: run `measure --all` after either. The numbers compare monsters and packs with each other. This
hero takes every slow, obvious blow, so they say nothing about how hard a monster is to fight; avoidance has
to come from [playtests](#calibration) and, once it matches them, the [hero bot](#hero-bot).

The fights set the game's prices. A **standard fight** is the median fight of the standard-role monsters, each met alone
at the depth it is authored for; a party costs its fight's damage against that, averaged over the three speeds, and its
threat level is the depth where it would cost exactly one. `derive --only threat` writes the levels into the monsters
(which pay XP by them) and the packs (which cost floors by them). Prices count every blow as landed, on purpose, and a
healer met alone is worth next to nothing: its worth shows in its packs' prices, not in its XP.

A pack with buried members (`MonsterPack.BuriedScene`) is measured as the party it is, since they rise together. It costs
its members above ground in full, and what the buried ones add to the fight times `params.BURIED_SHARE` (0.3): the
measured hero takes every blow, while a real one may pass the graves by or walk away from slow zombies. That share is an
assumption; correct it from playtests.

After changing a monster or a pack, run `measure`, then `derive --only threat`. Threat levels move floors, so bump
`SaveGame.CurrentVersion` with them.

### Hero bot

`HeroBot` plays the real hero through its input against the same parties: it walks up, swings its weapon, steps back and
dodges the attacks worth avoiding that it notices, after a human reaction time. It drinks nothing and never changes weapons. How it
plays (reaction, attention, respect, concern, caution, misjudged reach) is in [`hero_bot.json`](../scripts/balance/hero_bot.json), beside
what it avoided in every party.

```bash
uv run scripts/balance/simulate.py bot                       # every party: attacks avoided, damage against the flat rate
uv run scripts/balance/simulate.py bot --check <logs>        # its avoidance next to recorded melee players'
uv run scripts/balance/simulate.py bot --classes             # every class's kits, with and without the class move
uv run scripts/balance/simulate.py bot --classes orc_ --seeds 6 --mana 0.4
uv run scripts/balance/simulate.py fights                    # every class against every encounter, each fight saved
uv run scripts/balance/simulate.py fights --report           # the saved fights only
```

`fights` plays each class's starting kit against every pack and gatekeeper on the depths they appear on, in the open and
in a small room, and keeps every fight in [`hero_fights.json`](../scripts/balance/hero_fights.json). It fights again only
what changed in the resources; add `--all` after changing how anyone fights in C#. Whole runs will be added up from
these instead of the simulator's fights ([measured runs plan](specs/measured-runs-plan.md)).

With `--classes` it plays whole kits (`bot.KITS`): the class's armor and a weapon of one kind, both as expected at the
encounter's depth. It strings its attacks together, shoots from a distance and backs off, and uses K and, in every
second set of fights, L. Each encounter pack comes from one side of the open arena; each fight starts at full health with
K and L ready and allows two special bolts. The report gives the health lost per fight and what the class move saved.
Both sets make the bot's mistakes, so a move's worth to one kit is surer than one kit against another: the arena has no
walls to be cornered against, which favors the ranged kits. Without `--classes` the bot uses neither K nor L.

A `ThreatProbe` trial with a `Room` walls the fight into a square room of that many metres a side (8 is a cell, 12 a small
room); `bot` always plays in the open, `fights` half in a 12 m room. Compare both before calling an encounter too strong or too weak:
ranged kits lose clearly more in small rooms, melee kits about the same. The room has no cover, and the bot would not use
any, so an attack a player breaks by stepping behind a column, such as the Vampire Overlord's Life Drain, looks worse
here than it is. Play an encounter at the depth it first appears on, not at its authored depth.

What it dodges follows three rules, the same for every monster (`HeroBot`): shots and spells always, melee blows that
cost at least `Concern` (8%) of its full health after armor, and the attacks of a monster whose armor blocks much of its
own blows, which it uses to get behind it. It trades blows with anything weaker. Of those attacks it acts on `Attention`
(75%) of the shots, spells and gatekeepers' blows, but only on `Respect` (45%) of an ordinary monster's: people dodge
gatekeepers and shots, and trade with a zombie even when its bite costs 15% of their health.

**Read it as a rough guide; nothing derives from its numbers.** It misses recorded melee players' avoidance by 9.4% on
average against 9.9% for one flat guess for every monster, on the recordings its settings were fitted to (up to the
dagger Rogue of 2026-12-30), so only a new melee playtest can test it. The first one,
a Knight the same day, it failed: a miss of 14% against 7% for a flat guess, though on just 25 attacks of two monsters
(rats and minions), each within its margin. That player pressed dodge in none of 34 attacks. It still avoids more zombie attacks than players
do, and fewer of the acid blob's, kobold's, mage's, crossbowman's and tentacle's, so discount those. **Its ranged kits
fare far too well against rats:** in the open arena its Mage loses about 3 health per Plague Rat of a pack, where the
player lost 41 on real floors (2026-12-30) and more than half of the rats' attacks landed in both ranged playtests.
Compare `of flat` between monsters to find ones worth more or less than
their price, and distrust rows with few attacks. Prices stay flat.

### Game content

`audit` compares the game's `.tres` files with the model's targets; `derive` writes the targets into them. Both take
`--only` with any of `monsters,threat,encounters,weapons,spells,armor,jewelry,curses,classes,supplies,statuses,traps,loot` and `--match <path text>`
(repeatable). `derive` overwrites every value it owns; review the result with `git diff`.

```bash
uv run scripts/balance/simulate.py audit                       # everything off target by more than 10%
uv run scripts/balance/simulate.py derive --match skeleton     # write the targets of matching resources
```

- **Monsters** carry an `Archetype` and a `BalanceDepth` in their definition: the role and the depth its stats are
  sized for. `derive` writes health, armor, damage and poise ([the rest is authored](#authored-derived-measured)). The first damaging action of the
  combat profile takes the archetype's hit, and further ones keep their damage ratio to it. The poise definition the monster's scene points at gets its archetype's meter,
  break growth and memory. A definition without an archetype is reported and left alone. The `Boss` archetype is the gatekeeper.
  `audit` notes a monster whose body (`EnemyBase.BodyRadius`) is more than `RADIUS_TOLERANCE` (0.25 m) off its
  archetype's `radius`, which spells are priced on: today the Gelatinous Cube and the Stone Golem.
- **Threat** is the read-only `ThreatLevel` of each monster and pack, from the [measured fights](#measured-threat). One
  that changed since it was measured gets a note and keeps its value.
- **Encounters** are the pack placements in the encounter catalog (`MonsterPack.Placements`, one per realm a pack
  belongs to), while the model's floor costs and XP ladder come from `params.PACKS`. The catalog owns pacing: each
  placement's `Weight`, window, `FadeFloors` and `AfterwardsWeight`, and each pack's `Residence`, are authored there,
  and `derive` writes none of them. The audit reports how far they drift from the model instead: floor by floor, the
  archetype mix the realm's own placements draw (weight times members, each member's archetype from its definition,
  escorts included) beside the mix of the model's eligible packs, with a note for the floors where an archetype's
  share differs by more than `AUDIT_TOLERANCE`. Tune the placements, or `params.PACKS` when the model should plan the
  floor as staged. Returning packs are left out, as the model leaves them out. It also reports a member or gatekeeper
  whose `BalanceDepth` is not the realm's middle or last floor, a gatekeeper whose escort is not the one
  `params.GATEKEEPER_ESCORTS` plans, and realms whose floor counts differ from `params.REALMS`.
- **Weapons** get their kind from their attack style (`MagicStaff` decides wand or staff by hands) and their target
  from `Tier`. A combo's average damage and duration scales count toward the hit and the seconds per attack, so
  `derive` writes the base damage range and `PerformDuration` that reproduce the kind's hit and rhythm through the
  base's speed grade, and the kind's `PoiseDamage` and `Knockback` per hit alike. Wand and staff missiles get the
  kind's dart share and poise, and no knockback. Weapons, armor and shields get their
  [requirements](#gear-requirements); one asking nothing of an attribute leaves it out of the file.
- **Spells** get every level series their base names (`SPELL_LEVELS`), built by the [level rules](#gear) from the
  authored base rather than read back, so derive is idempotent, and then their `ManaCostByLevel` from their worth.
  The missiles' `ManaOnHit` takes `MAGIC["mana_on_hit"]`. `simulate.py spells` runs the Mage through every realm with
  each spell in turn, wards included.
- **Armor** gets its slot from `ValidSlots`, its weight from `Weight` and its target from `Tier` (Normal quality); a
  body piece also gets its weight's `SpeedModifier`.
- **Jewelry** gets its stat from its type (`ring.protection`) and its values from `Tier`. Each type with points has
  one definition per tier (`ring_protection_1.tres` to `_5`); percentage types get tier 0.
- **Curses** derive the ordinary and bargain chances, starting tier, profile amounts and dedicated Remove Curse pity chances from `CURSES`. Profiles own text, gear compatibility, family weights, stack and trigger counts, timings and blast radius. The model also sets the health fraction of returning enemies.
- **Supplies:** healing potions (`TypeId` `potion.healing`) get the points of their size (`AppearanceForm`) and food
  those of its `Portion`, spread over their buff's ticks. Every potion pool entry gets its size's band (its `Placement`, from a realm's floor to a realm's floor), and healing potions its weight. Attribute potions get their size's points and weight, and drop at every depth.
- **Statuses:** poison potions (`potion.poison`) get their size's poison points and spoiled food (each food's
  `PoisonEffect`, one per portion: `food_poison_small.tres` to `_large`) its portion's, as `DamagePointsPerTick`,
  `Duration` and `TicksPerSecond`. Amnesia, confusion, slowness and Mind Vision potions get their size's `Duration`.
- **Traps:** the spike plate (`SpikeBurst`), each wall launcher (`scenes/props/traps/launchers/`) and each gauntlet
  hazard (a `WallSpout` or `PendulumBlade` scene in `scenes/props/traps/`) get their damage line as `Damage` and
  `DamagePerDepth`; an elemental shot takes the fireball's. The audit notes trap counts, plate trap odds, the gauntlets
  a run deals and the gauntlet rooms by hazard that differ from `TRAPS`, `LAUNCHERS` and `HAZARDS`.
- **Loot** lists each tier's band (a realm's floors and `GearOverlapFloors` more, `WorldAtlas.GearBand`) and the depth
  the model puts it on curve. The model reads the bands from the atlas, and pools that drop by tier
  (`LootPool.DropsByTier`) drop each equipment entry in its item tier's band, so there is nothing to write.
- **Classes** match the model's classes by `Id`. `derive` writes base attributes, and the hero sheet and stat
  profiles that reproduce the model's level-1 health, mana and crit chance, its attribute growth and the percentage
  each attribute point adds. It also writes the expected hero's level and potion attribute points per depth into
  `scenes/ui/debug/expected_hero_profile.tres`, which the Hero debug tool's **Upgrade to match floor** applies.
  `audit` notes a class whose starting gear asks more than it has.

All items of one kind and tier get the same numbers, so variety within a tier has to come from affixes, guards,
weight or attack patterns.

**The monsters are eased on purpose.** They were derived against an earlier, sparser loot supply and deliberately not
re-derived after floors grew denser, so their health and armor sit a little below the targets; `audit` lists the gap. Their damage was re-derived on
2026-12-23 with the dial above, and rose about threefold for the soft hitters (rats, bats, minions, casters) and 1.3 to 1.8
times for the rest. The threat
profile's `CostGrowth` and the XP ladder stay with the eased monsters, since their targets assume re-derived ones, while
the floor budget follows `fit`. Only the swarmers were re-derived since, for the horde dial (2026-12-08).

## Calibration

The model can be no better than its skill tiers. Measure them before tuning numbers further:

- Record combat-arena sessions with a trace: run the arena windowed and fight its monsters (spawn them from the debug
  menu), several players of known experience, a few minutes each.

  ```bash
  /Applications/Godot_mono.app/Contents/MacOS/Godot --path . res://scenes/debug/combat/combat_harness.tscn -- --combat-log=/tmp/me.jsonl
  uv run scripts/balance/simulate.py calibrate /tmp/me.jsonl
  ```

  `calibrate` reports the share of monster attacks the player avoided per kind (melee, ranged, homing, area) and the
  share of the player's own attacks that landed, each with the closest `SKILL` tier at the wind-ups the player faced,
  and the monster attacks avoided per tenth of a second of wind-up against each tier, to fit `REACTION` (on floors,
  footwork and crowds mix in). An attack's kind is how its
  contacts arrive, logged when it starts (a projectile that homes in is homing, a cast takes its spell's delivery, and
  a spell without damage has none), and a projectile's or spell's hit counts for the attack that released it. It also
  reports the share of the hero's hits and damage that came from behind or as crits, which the model does not count
  yet, and each archetype's uptime: attacks per second while fighting against the model's rhythm, from a monster's
  first decision or attack to its death. Uptime below 100% means the hero kept attacks from starting; fit
  `ENGAGEMENT["uptime"]` to it. For melee swings in a crowd it reports the chance each other monster was struck too,
  per attack style against `WEAPONS` `cleave`: the game traces the monsters within a swing's reach as its contact
  opens (`attack.crowd`), and older traces fall back to the monsters that attacked in the two seconds before, which
  reads high. Move the tiers toward the measured values, then retune the targets with `survival`.
- Measure crowd control with the staged scenarios in `scenes/debug/combat/scenarios/` (`crowd_control.json`,
  `mark_follow.json`): each makes the hero untouchable and counts what the effect changes, and
  `calibrate` recognizes their traces and reports hits prevented per freeze second and push metre, how often a ward is
  struck per cast, and the share of the mark's seconds the darts spend on a marked monster. `mark_follow` puts that
  share's ceiling at 0.84 with a scripted aim; `VULNERABLE["follow"]` stays 0.5 until a playtest measures it.
- Check time to kill and damage taken against the standard monster and the gatekeeper in the arena. They should
  match the simulator's duel numbers within about 20%. To play a deep floor or the arena at its `Depth` as the model's
  hero, use **Debug → Hero → Upgrade to match floor**: the expected level and attribute potions, and Normal worn gear
  of the floor's tier (found gear's bonus is left out). If not, fix the model's timing (attack cycles, engagement
  gap) first.
- Record whole playtests of the first floors. **Debug → Statistics → Record playtest** in the game, or launching with
  `-- --playtest-log[=PATH]`, writes one JSONL file under `user://playtests/` that follows the run across floors: the
  combat trace plus each floor's monsters and loot, pickups, items used, equipped and identified, healing, XP,
  level-ups and deaths, with a snapshot of the hero on every floor. Its first record names the commit and save version
  played. Judge balance only from recordings of the version in question: health, damage, gear and floors change between
  versions, so older ones show at most how players behave. `playtest` prints each log's version.

  ```bash
  uv run scripts/balance/simulate.py playtest ~/Library/Application\ Support/Godot/app_userdata/Rogue\ Gauntlet/playtests/*.jsonl
  ```

  `playtest` reports per floor the time spent, kills, XP, level, damage taken and healing (in max health), the
  healing potions found by size against the model's supply, and gear found. Per monster type it reports the hero's
  contacts to kill one (blocked ones count; mean and range), one-hit kills, seconds from the first contact to the
  kill and the damage the type dealt, then floor trap, gauntlet and own supplies' (spoiled food) damage and hits, and the first weapon picked up. A
  monster is named by its death, else by its node name. It then lists every hidden item type found (potions, scrolls,
  jewelry) by its real name, how many were found and used, and how each was identified, the cursed items the hero put
  on, and each timed effect on the hero (how often it started, how long it lasted, whether it expired or was cured, and
  the health poison took), followed by the same skill profile as `calibrate`. A playtest measures the whole loop the
  model predicts, so compare its floors with `survival` at the matching skill tier, and its fight report with the role
  targets and floor attrition.

## Remaining work

The model stays in Python, so it has one implementation. The game holds the derived numbers and only the short
formulas that use them: XP from threat level, floor budgets from depth, and the XP ladder. Missing content blocks no
step: targets exist per archetype and gear tier, not per item, so a new monster is authored by choosing its archetype
and depth, and a new item by choosing its kind and tier; `derive` fills in the numbers.

1. **Calibrate the first realm.** Measure the novice and regular skill tiers from recorded playtests of the Garrison,
   where most difficulty targets fall, and check a playtest's fight report against the role targets and floor attrition.
2. **Re-key intermediate arrival targets** (`TARGETS`, and `XP["level_by_depth"]` if needed) to the current realms.
   The first gatekeeper is on depth 5.
3. **The Garrison's depths.** Its ordinary monsters are authored for depth 2 and the Warden for depth 3, from the
   three-floor realm, against the model's depths 3 and 5; `audit` notes them. They move when the monsters are next
   re-derived, which ends the deliberate easing above.
4. **First-drop pacing.** Pick the loot change that keeps the first weapon found a 10–20% upgrade over the worn starter:
   floor 1–2 weapons rolling mostly Poor or Normal, or tier 1 dropping from depth 2. A stronger starter is ruled out;
   gatekeepers already drop their own tier.
5. **Role targets per class.** Decide whether the role targets must hold for every class or only on average; parity
   keeps realm costs within 10% today.
6. **Realm by realm.** Each realm gets its monsters and gear tier through `derive`, stages its packs in the catalog
   with the encounter mix `audit` reports in view, and is playtested before the next one starts.
7. **Unmodeled systems.** The rest of [Not modeled yet](#not-modeled-yet) enter `params.py` before they are built.
   Shops are the exception: their finite stock bounds them (see [Shops](#shops)).
8. **Combat roles.** The heavy attack cut the melee classes' realm cost by about a fifth, and survival rose at every
   skill. Special bolts and the held-aim crossbow moved the Rogue from the class mean to 0.86–0.97 of it. With spells
   priced on contacts, crowd control and the mark ([combat roles plan](specs/combat-roles-plan.md)), every class's realm
   cost is within 10% of the mean, the Mage's at 0.91–1.06 with darts at 2 mana; the monsters can be re-derived. Fit
   the unmeasured inputs (`ENGAGEMENT["ranged"]`, `VULNERABLE["follow"]`, `line`, `ResistedPushPoise`, `wall_presence`)
   from harness traces and playtests.
9. **Measure cleave.** Fit `WEAPONS` `cleave` from the next melee playtests' traced crowds; its 0.6 is estimated from
   older traces. Per-neighbour cleave raised melee survival by 3–8 points and lowered the class-mean realm cost by
   about 3%, leaving the Mage, which does not cleave, a little further behind the melee classes in survival.
10. **Validate the [hero bot](#hero-bot).** Run `bot --check` on every melee playtest recorded from 2026-12-30T18-34 on, together,
    before any retuning: one run holds too few attacks to decide. Once it beats a flat guess on it, it can give the share of a pack's damage a player takes, in place of the
    simulator's fights.

## Not modeled yet

Gold (shops are bounded by stock instead; see [Shops](#shops)), stealth and skipped fights, partial floor clears, the
cost of harmful potions, spoiled food, amnesia and confusion, monster holds on the hero (webs, frost) and the
punish window they open (1.25×), and the gatekeepers' individual attacks: each
gatekeeper is the archetype above. Nor are the special monster capabilities: nests, lobs that ignore cover, ground
pools, ambushes, thefts, revives, flight's evasion and per-monster floor caps; each such monster starts on its nearest
archetype until harness traces and playtests calibrate it. Add them to the model before relying on it for those
systems.
