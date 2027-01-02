# Weapon and attack system

Players and monsters share one attack executor for melee contact, projectiles and spell casts. [Combat actions and defense](combat-system.md) owns action conflicts and damage outcomes; [monster authoring](monster-authoring-design.md) owns AI requests; [stats and itemization](stats-and-itemization.md) owns weapon stats, tiers and mana. Authored Resources and scenes remain the source of tuning values.

## Equipment and hand capabilities

- **One-handed weapons:** swords, daggers, axes, maces and wands go in either the main hand (`EquipmentSlot.WeaponHand`) or the off hand (`EquipmentSlot.ShieldHand`).
- **Two-handed weapons:** greatswords, two-handed axes, polearms, warhammers, crossbows and staves take the main hand and occupy both.
- **Off-hand only:** shields and [portable lights](stats-and-itemization.md#portable-light-equipment) (torches, lanterns, lamps, candles, the candelabrum).
- **Equipping:** a weapon goes to the main hand, and the off hand is always an explicit choice (**Off Hand** in the [run menu](user-interface.md)). An off-hand weapon does not stay without a partner: when the main weapon comes off, it moves to the main hand (unless a curse holds it where it is), and a main weapon it cannot pair with takes it off.

| Main hand | Off hand | J: primary | K: secondary |
| --- | --- | --- | --- |
| Empty | Any | Punch | Heavy attack (leap slam) |
| One-handed melee | Empty, shield or portable light | Quick attack | Heavy attack (leap slam) |
| One-handed melee | One-handed melee | Paired quick attack | Paired leap slam |
| Wand | Empty, shield or portable light | Free missiles | Bound spell |
| Two-handed staff | Occupied | Free missiles | Bound spell |
| Two-handed crossbow | Occupied | Plain bolt | Special bolt |
| Two-handed melee | Occupied | Primary | Heavy attack (spin) |

K belongs to the weapon, L to the class: L is the class's own [move](#class-moves) whatever the hands hold. A shield protects through its armor, a light lights the way and an off-hand weapon adds its damage to J and K; none has an action of its own.

The [HUD](user-interface.md#in-run-screens) shows J/K (A/X) together under the main weapon and the class move on L (Y) beside them. Touch gives each action its own target. A radial fill behind the model indicates remaining cooldown and a dimmed binding identifies the recharging action. Spell actions show neither a badge nor a mana number; the wand's crystal shows the spell's color. A loaded crossbow shows the bolt effect and remaining quantity.

Primary attacks can repeat as soon as their animation finishes. Each kind has its rhythm and each base a speed grade around it (the [balance model](balance-model.md#gear) derives both into `PerformDuration`): a stiletto stabs every 0.31 s, a Stone Maul swings every 0.99 s, and a faster base hits proportionally lighter. Two-handed melee combos grant `BreaksGuard` on their 3rd-step finisher (`AttackComboStep.BreaksGuard`), shattering a guard that stays raised or contesting a riposte with heavier finisher poise (`1.8×`), and polearms carry visually matched reach (`player_spear_thrust.tres` `3.9 m` for spears/tridents; `polearm_chop.tres` `3.6 m` for halberds/scythes). Wand primaries take 0.5 seconds, staff primaries 0.75. A weapon whose [requirements](stats-and-itemization.md#equipment-requirements) the hero misses swings 1.25 times as long, contact window included, and hits 20% softer, and an unmet wand's or staff's spells cost 20% more mana.

## Elemental hits

A [weapon’s element](stats-and-itemization.md#equipment-quality-affixes-and-enchantment) adds a percentage of its rolled hit before armor. For example, a 20 damage hit with 15% fire against 50% fire resistance deals 1.5 fire damage on top of whatever physical damage gets through armor. In a paired strike each hand contributes its own bonus on its share of the hit. Special bolts keep their own damage type and effects alongside the crossbow bonus. A weapon bonus alone never applies a condition.

## Heavy attack

K with a melee weapon is its heavy attack: a blow on everything around the hero, slower than a swing and on a cooldown, for clearing a crowd. One-handed weapons leap and slam the ground (`slam.tres`, a 2.5 m [radial](#reliable-melee-contact) contact with a shockwave ring, `melee_swoosh_slam.tscn`); two-handed weapons spin (`spin.tres`, 3 m). It deals the weapon's hit times `SecondaryDamageMultiplier` (2.5) to each target, breaks raised guards, holds hyper-armor through most of its motion, deals `SecondaryPoiseScale` times the primary's poise damage and pushes everything it hits `SecondaryPush` (2.5 m) back, flinching or not; a gatekeeper resists the push and loses its poise instead. It lasts as long as two of its weapon kind's swings (`SecondaryPerformDuration`, which the [balance model](balance-model.md#gear) derives), so every kind trades the same single-target damage for it and gains only against packs, and it recharges for `SecondaryCooldownDuration` (4 s) after it ends. Monsters that dodge see it coming and may step out of reach. Bare hands have one too (a `MartialTechniqueAction` without a weapon): the same leap and slam (`unarmed.special`, the hero controller's `SpecialMeleeContact`) with the bare-hand hit, lasting two punches, so K is never empty.

The leap slam's clip comes from KayKit's medium-rig combat pack, imported as an animation library: `AttackAnimationProfile.Libraries` names it and `InstallLibraries` moves its bone tracks onto each hero's own skeleton when the hero's combat animation resolves, so hero models need no re-export.

## Class moves

L is the class's own move (`CharacterClass.Action`, a `ClassAction` under `scenes/player/classes/actions/`), run by the hero's `ClassActionComponent`. It may cut any weapon attack's recovery short, only a dodge cuts its own, and it costs no mana and recharges for `Recharge` seconds after it ends. The recharge is spent as the move starts, so neither cutting it short nor changing gear refunds it, and it is saved with the run.

| Class | Move | What it does | Recharge |
| --- | --- | --- | --- |
| Barbarian | **War Cry** | Monsters within 4 m cower for 2 s, then 6 s of rage: +25% damage, +25% speed and +50% armor; hits neither interrupt, stagger nor push and drain no poise (`ActorState.Steadfast`). The Scroll of Rage gives any class the rage for 15 s, without the armor; the two share a look, so they never stack | 15 s |
| Mage | **Protective Burst** | Throws everything within 3 m back 3 m without damage and leaves a ward (`WardEffect`) that takes damage worth 10% of the Mage's health for 3 s | 8 s |
| Rogue | **Smoke Bomb** | A blinding flash and a 4 m wide cloud, as wide as melee monsters stand off, that stays for 3 s: monsters inside stumble about unable to attack or defend and are [Vulnerable](combat-system.md#facing-and-sneak-attacks); a gatekeeper is only Vulnerable | 12 s |
| Knight | **Shield Charge** | Rushes 5 m where the Knight faces, with or without a shield: everything in the half circle ahead takes half a normal hit once, is thrown 2 m to the side it stands on and is Vulnerable for 2 s | 10 s |

Every move grows at hero levels 8 and 16 (`ClassAction.StageLevels`). The stage follows from the hero's level alone, so nothing is chosen or saved, and it is the spell level the move casts at. The recharge never changes. Reaching a stage writes a log line and flashes the move's button; the Hero page's [Skill page](user-interface.md) lists all stages.

| Move | From level 8 | From level 16 |
| --- | --- | --- |
| **War Cry** | The cry reaches 5.5 m and monsters cower for 2.5 s | Each kill keeps the rage going 1 s longer, at most 4 s a cry (`LastingEffect.KillSecondsByLevel`) |
| **Protective Burst** | The air explodes: half a normal hit of air damage, with a heavier impact | Radius and push grow to 4 m, damage to three quarters of a hit |
| **Smoke Bomb** | The smoke turns green and also poisons: 4 damage a second, 7 from level 16, past armor, until 2 s after leaving it; gatekeepers too | The cloud is 6 m wide and stays 4.5 s |
| **Shield Charge** | Rushes 6.5 m at the same speed and reaches 2.6 m ahead instead of 2.2 m | What it throws is also stunned for 1.5 s; it takes twice the poise (40), which is what a gatekeeper feels, as none can be stunned |

- **As a spell:** the cry, the burst and the smoke are spells without a mana price (`SpellClassAction`): two `BurstSpellEffect`s and a `StandingGroundSpellEffect`.
- **As an attack:** the charge is a travelling melee attack (`ChargeClassAction`, one `AttackDefinition` a stage) with `ThrowsAside`. Ordinary hits do not stop it. A wall ends it, and so does a gatekeeper in its way, which cannot be thrown and loses poise instead. It throws a monster out of a committed swing, which no ordinary hit can; its recharge keeps that to one swing at a time. A monster in an uninterruptible attack cannot be thrown and blocks the way. Neither armor nor a slow weapon shortens it.
- **Confusion:** a confused monster drops what it does and staggers at half speed in turning directions, off pits and walls (`EnemyBehaviorComponent.IsDisoriented`). Being carried through an uninterruptible attack, staggered or held comes first.
- **Cowering:** under the same conditions, a cowering monster stops where it stands, ducks and neither attacks nor defends (`EnemyBehaviorComponent.IsCowering`). It is not Vulnerable. Brutes, gatekeepers and [monsters immune to fear](stats-and-itemization.md#buffs-and-status-conditions), such as ghosts, ghouls and demons, never cower.

The [balance model](balance-model.md#gear) prices the moves (`MOVES`).

## Special bolts

A crossbow fires plain bolts on J without limit. K fires one bolt of the hero's loaded stack of special bolts (`BoltShotAction`). Bolts are `CrossbowBolt` items under `scenes/items/bolts/`: they stack to 20, have no tiers and need no identifying. Each kind reshapes the crossbow's own plain shot (`CrossbowBolt.Shape`), which then plays the crossbow's special clip but gains none of a melee heavy attack's damage, poise, hit-stop or hyper-armor. Its `DamageScale` multiplies the crossbow's hit, and its other fields add homing, a fan of bolts, piercing, an element, an impact scene (a blast is that scene's `ImpactRadius` and `SplashDamageScale`), extra poise damage or on-hit statuses.

| Kind | Damage | Effect |
| --- | --- | --- |
| Seeker | 1.6× | Homes in on its target |
| Triple | 1.0× each | Three bolts in a 24° fan |
| Blast | 1.4× | Explodes over 2.2 m: the full hit on what it strikes, 50% on the rest |
| Fire | 1.6× | Fire; burns for 2 s, 30% of the crossbow's maximum damage a second |
| Frost | 1.2× | Water; freezes for 1.5 s |
| Shock | 1.4× | Air; four times the poise damage, a stagger |
| Piercing | 1.4× | Passes through two monsters, striking each, and stops in the third |

Elemental bolts pass armor, as spells do. The hero's loaded stack (`Inventory.LoadedBolts`) is a crossbow's [load](#loads), and **Load** picks another. When the loaded one runs out, the next stack in pack order loads, the same kind first. A bolt is spent when the shot starts, so an interrupted shot keeps it spent, as a spell keeps its mana. A special shot is a plain shot with a better bolt: it takes the crossbow's own timing and has no cooldown, since the bolts run out, so K pressed again fires the next as fast as a plain bolt (`BoltShotAction`). Each kind carries an effect icon (`CrossbowBolt.Badge`, shown as its `Item.EffectIcon`; `assets/ui-kit/`): the K hand slot shows the bolt icon at the upper left and the count at the upper right. The hand slot dims when the bolts run out. Item details show the icon above the description. Chests, skeleton crossbowmen and the [Quartermaster](shops.md) supply stacks, and the Rogue starts with eight triple bolts. The [balance model](balance-model.md#gear) prices them (`BOLTS`).

### Weapon coatings

A known harmful potion coats the melee weapon or crossbow in hand (**Coat Weapon** in the Inventory, `PlayerInventoryController.TryCoat`). Wands, staves and bare hands take none. The coating's entries then ride every attack of that weapon, plain, heavy or a bolt of any kind:

| Potion | Chance | What takes hold |
| --- | --- | --- |
| Poison | 100% | a fifth of the weapon's maximum damage a second for 5 s, past armor, whatever the hit dealt |
| Slowness | 100% | half speed for 5 s |
| Amnesia | 50% | the monster forgets the hero for 6 s and walks away, and hits do not remind it ([amnesiac monsters](stats-and-itemization.md#buffs-and-status-conditions)) |
| Confusion | 35% | the monster staggers about for 2 s without attacking or defending |

A small bottle lasts 6 hits, a medium 10, a large 16; size changes nothing else. An attack on which the coating takes hold costs one hit however many monsters it strikes (`WeaponCoatingComponent`). A miss, a blocked or killing blow, a failed chance and a gatekeeper that refuses the effect cost none, so a chance never wastes a bottle. A repeat restarts the effect and never stacks. A new coating replaces the old one. It stays on its weapon through swaps, drops and saves; on an off-hand weapon it waits, since a pair strikes with the main weapon's effects. The weapon shows the potion's badge and the hits left in play and in the menus, except in play on a crossbow with special bolts loaded, which shows the bolts. Its details list the coating first among its bonuses.

The entries are shared `WeaponCoating` files in [`scenes/items/coatings/`](../scenes/items/coatings/); each potion names its coating and `CoatingHits`.

### Held aim

A crossbow stays raised while the hero keeps shooting. A shot raises the crossbow during its action's delay (0.15 s for J), fires, holds its aim and lowers it at the end. From 70% of the shot (the binding's `RefireStart`, where `1H_Ranged_Shoot` starts lowering) a press of J or K, or a held J, cuts the rest short: the next shot, plain or special, starts already raised and skips the delay (`AttackController.CanRefire`). Shots then follow every 0.56 s instead of 0.95 s, and the action gate lets any shot replace another's recovery (`TryAcquire`'s `refire`). A dodge still cancels any shot; a pause longer than the hold lowers the crossbow.

## Paired melee attacks

Two one-handed melee weapons attack together on J and K as one combined hit. The main weapon supplies the attack definition, reach, contact shape, combo, timing, critical chance and cooldown; the off-hand weapon adds its `OffhandDamageScale` share of its damage, raised by the hero's own damage percentages (rage) as the main hand's is. The defender resolves one hit, never a second roll or cooldown. Eligible pairs play paired styles (`dualwield.chop`, `dualwield.slice`, `dualwield.stab`) that animate both arms. The second weapon has no action of its own.

## Spell weapons (wands and staves)

Wands and staves are spell weapons. Each holds one spell crystal (`MagicStaff.Crystal`), whose spell is its bound spell (`MagicStaff.BoundSpell`); the spell sets the weapon's element and its item name ("of Fireball"), and the weapon's tier sets the spell's level. Spells are never learned as skills: they come in crystals, one signature spell per element, so every crystal and spell weapon shows its spell name from pickup while a dropped crystal's [curse status](item-identification-system.md#per-item-knowledge) stays hidden until revealed. Any class can cast; Intelligence sizes the [mana pool](stats-and-itemization.md#mana).

- **Crystals, rarity & passive resistance.** A `SpellCrystal` item holds one of the four elemental spells and has no tier: a Flash Freeze crystal is the same in any wand or staff. Instead, crystals roll **Normal**, **Magic**, or **Rare** rarity from `QualityLadder`, boosting spell hit and `ScalesWithPower` primary effect strength by `+0%` / `+15%` / `+30%` on top of the bound weapon's own quality and affixes. **Socket** sets a crystal into a wand or staff the hero wields, as its [load](#loads), and binds the new spell as re-equipping would. A staff holds one crystal, like a wand: it trades the off hand for a stronger hit. Wielding a socketed elemental crystal also grants **0% / 5% / 10% / 15% / 20%** passive resistance to its element across Tiers 1–5 (matching the armor rule). A cursed weapon keeps its crystal, and a cursed crystal curses the weapon it goes into. **Break**, which replaces Destroy on a wand or staff that is not worn, gives up the weapon for its crystal, so a spell can move to a better one without a spare crystal; the curse of a spell weapon is its crystal's, so it comes out with it. Crystals drop from chests and monsters as their own loot category (`loot/pools/crystals.tres`, all four un-gated from Realm 1), and a wand or staff found in the dungeon holds a crystal drawn from the same pool (`MagicStaff.Crystals`); fixed creation, such as the Mage's starting Wand of Fireball, keeps the authored Normal spell.
- **Badges.** Spells have none: a crystal's color shows its element (`GamePalette.Element`) and its name the spell. A bolt shows its effect in the hand slot; an elemental bolt's icon takes its element's tint, the others keep their gold.

- **Missiles (J).** The main-hand spell weapon's free primary is the magic missile of its element, from a shared `MissileSet`: a staggered fan of small homing darts, the caster's dependable jab, always free. Each dart deals a fraction of the weapon's hit (its missile's `ProjectileDamageScale`). A wand fires small volleys quickly and a two-handed staff big ones slowly from a higher hit, making up for the lost off hand: both deal the same missile damage a second for their hit, so a wand's darts refill mana faster and a staff's spells, which scale off its hit, strike harder. At the first release the ranged aim query picks one target (nearest to facing inside the aiming cone, in range and sight); a missile that spreads (`AttackDefinition.SpreadsOverTargets`, every shipped one) adds up to one more hostile per dart from the same query and deals the darts out evenly among them, each dart homing on the one that matches its place in the fan, so a pack takes one dart each and a lone monster takes them all. Without a target, the darts fly straight along the fan. A dart whose target died before it left picks a new one; once in flight it gives the target up for good when it dies or falls more than 90° off its nose, never retargets, and otherwise behaves as an ordinary projectile: walls stop it, it hits the first eligible body it touches, it can be dodged and guarded but not parried, deals light poise damage and no hit-stop, and carries the element, so it passes armor. An off-hand wand never fires missiles. The [magic missile plan](specs/magic-missile-plan.md) holds the unfinished look.
- **Bound spell (K).** `SpellCastAction` rejects an unequipped focus, a missing level or short mana without spending anything (a shortfall raises `ManaComponent.ManaShortfall`, which flashes the HUD's mana bar). Otherwise it captures the wand's own `ResolveAttack` hit as the spell's power (`SpellPower`), starts the cast and then spends the mana; an interruption before release keeps it spent. The cast is an ordinary attack whose prepared snapshot carries the spell, and `AttackController` casts it once at the contact time. Depleted mana never switches K to the missile, and a held K does not repeat a costly cast.
- **Spell power.** Spells author damage as scales of that hit, so weapon damage, quality, affixes and crit raise them as they raise the missiles, while the martial secondary's damage multiplier does not apply. Because tier already raises the hit, each level adds only a tenth of the level-1 scale and otherwise grows reach, targets or radius. Later stat changes never alter a released spell.
- **Mana alone.** Spells have no cooldowns; mana is their only limit.
- **Off-hand wands are switched off** (`Inventory.AllowsOffhandWands`): only the main hand takes a wand. Switched on, an off-hand wand casts on L in place of the class move, and as soon as one wand's cast releases, the other can take over its recovery (`AttackController.CanHandoffSpell`) without cancelling the first spell's projectiles or effects.
- **Tooltip.** Wands and staves show the bound spell name and icon. Crystals show the detailed spell description, including damage when a compatible focus with known stats is available.
- **Focus lifetime.** The actor's `SpellCaster` holds each equipped focus's own spell scene. Unequipping releases it, which ends its in-flight projectiles and pending strikes at once; completed damage and world-owned standing ground are not undone, and equipping another weapon with the same spell restores nothing.

## Loads

Bolts and crystals are one concept, a weapon's **load**: what feeds a weapon's special (K). A weapon says which loads it takes (`Weapon.Accepts`, named by `Weapon.LoadName`), and one operation fills it (`Inventory.Load`, through `PlayerInventoryController.TryLoad`), into the hand asked for or else the first whose weapon takes it. A worn staff whose crystal changes rebinds its spell itself (`EquipableItem.OnChangedWhileWorn`). Two policies differ by kind, for gameplay reasons:

| | Bolts | Crystals |
| --- | --- | --- |
| Lives | In the pack, the hero's loaded stack | Inside the wand or staff, which it names |
| Spent | One a shot; the next stack takes over | Never; a swap or breaking the weapon returns it to the pack |
| Empty | Possible: the special is unavailable | Never |
| Survives a weapon swap | Yes | Stays with its weapon |

The [run menu](user-interface.md#in-run-screens) shows each hand's load above it and fills it with **Load** (bolts) or **Socket** (crystals).

## Attack audio

The prepared attack captures its audio cues. Explicit attack or spell cues take priority over the acting weapon's primary or secondary fallback. Paired melee has one release. Spell casts use the focus in the acting hand. See [attack audio](audio-system.md#attack-preparation-and-release).

## Authoring attacks

A weapon supplies stats, timing, poise damage and knockback (both derived from its kind), an attack style, a grip and an optional custom attack definition. `AttackDefinition` describes delivery, projectile pattern, targeting and effects without depending on quality, a particular rig or session state. Its impact fields cover poise damage, knockback, push, a hyper-armor interval, a commit share and hit-stop (see [poise](combat-system.md#poise-and-hit-reactions)); the `BreaksGuard` defense trait makes it [Heavy](combat-system.md#threat-tiers-and-telegraphs). Its tracking fields cover facing lock lead and wind-up turn rate. Preparation and monster validation share the same rules: they reject negative or non-finite values, a reversed armor interval, and a lead that is ranged or longer than the wind-up. Runtime attacks snapshot definitions rather than mutate shared Resources.

Attacks can carry authored on-hit status payloads, applied only after a direct contact deals damage and the target survives, or, for an attack without damage (a spider's web), after it gets past guards and wards; see [status conditions](stats-and-itemization.md#buffs-and-status-conditions).

Reuse the generic projectile patterns, single and spread, before adding new mechanics. Projectile scenes carry movement, collision, effects and impact area; attack definitions set the contacts' damage element. Shots fly at chest height and only world geometry crossing that line stops them, so they clear low furniture, while an upright lane (`GroundReach`) still hits short monsters such as rats. Direct targets are excluded from the same projectile's splash, defended direct hits included; everyone else in it takes the projectile's `SplashDamageScale` share of the hit wherever they stand, and a burst at a wall or the end of the range deals that share to everyone. A piercing projectile (`ProjectilePierceCount`) passes through that many monsters, striking each once in full as a direct hit, and stops in the next; walls and props always stop it.

Optional flight settings shape single and spread shots; all are off by default.

- **Stagger** releases a spread one projectile at a time on the attack clock, from the current muzzle. Cancelling the attack discards projectiles not yet released, and the last must leave within the prepared duration.
- **Homing** turns each projectile horizontally toward the target captured by the release-time aim query, at a limited rate after a short delay. It uses no randomness.
- **Launch ramp** starts a projectile at a fraction of its speed.
- **Lob.** An arc height (`ProjectileArcHeight`) turns a single unhoming shot into a parabola to the ground where its target stood at release, or a full range ahead without one, over anything between, so it can aim at a target behind cover. An optional `LandingMarker` on the projectile scene marks the spot for the whole flight, and the landing is the shot's one contact: everyone within its impact radius takes full damage with its defense traits and statuses. The gelatinous cube's goo and the acid blob's globs are lobs.

Every hit rolls through `AttackStats`: an amount from the damage range, then a critical check that doubles it. Melee contacts, projectiles (once directly, again per splash owner) and spells share that rule, so a seeded run draws in the same order wherever a hit lands.

## Shared spell definitions

Players, items and monsters use the same `SpellDefinition`, `ICombatSpell` and `SpellEffect` behavior. `SpellCaster` prepares the shared effect; the activation source supplies its timing, target choice, animation and costs. Wands and staves spend mana at accepted cast start. Scrolls and potions commit through item use and then run the same spell effect immediately. `MonsterSpellAction` aims at a hostile, self or ally target through its target selector and plays the actor's authored cast through `AttackController`; a missing target or unavailable spell rejects it before the cast begins, and at release `SpellRelease.Revalidate` lets the source re-check its target, so the shared executor never depends on monster types. The cast warns with the spell's own [aim cone or area](combat-system.md#spell-warnings).

Monsters cast spells of their own: each monster spell is a `SpellDefinition` in the monster's folder with one level and no mana cost, and an attack spell has its own spell scene and combat definition (`<monster>_<spell>_spell.tres`, `_spell.tscn`, `_combat.tres`). It can share a hero spell's visual, but its values are the monster's, so retuning a wand's spell, a potion or a scroll never changes a monster; the validator rejects a hero spell on a monster. Monsters have no mana: the action's cooldown alone limits how often a monster casts, and its hits are the action's damage, not a scale of a weapon hit.

## Elemental spells

Four core elemental crystals give each element one distinct signature spell across **Tempo** and **Control** roles; Arcane crystals are currently retired for players (`scenes/effects/shaders/radial_wave.gdshader` remains only for monster VFX). Each spell scene lives under `scenes/magic/<element>/`, its definition under `scenes/magic/spells/`:

| Element | Role | Spell & mechanics |
| --- | --- | --- |
| Fire | Tempo | **Fireball**: 1–3 projectiles (`SecondaryShotDamageScale = 0.5` on side shots, tier-scaled visuals) + burning craters (`Burning`) |
| Air | Tempo | **Chain Lightning**: arcing hops (`RelaysThroughCaster`) + `Stagger` (scales with crystal rarity) |
| Water | Control | **Flash Freeze**: fixed 10 m ring + lingering frost ground (`Slowed`, `GroundBorne = true`) + T2+ `Stunned` freeze + `Vulnerable` mark |
| Earth | Control | **Tremor**: fixed 10 m `GroundBorne` ring + lingering quaking zone + outward `Push` + T2+ `Stagger` + `Vulnerable` mark |

- **Deliveries & standing ground.** Targeted spells use projectile, traveling strike, falling strike, or chain deliveries. Self-centered waves use `AreaCastLifecycle`. Both can leave a `StandingGroundProfile` patch that survives swapping or unequipping the focus. Each side can have six active spell patches. A new patch evicts the oldest on that side. Monster puddles are exempt. Ground-borne patches skip flyers. A patch can inherit the spell's effects, apply its own, or hold a state while enemies remain inside.
- **Forward-targeted** spells (*Fireball*, *Chain Lightning*) share the missiles' range and aiming cone. At release they pick visible hostiles in the cone by angle to the caster's facing, then distance, each at most once per cast. Fan shots beyond targets (`FanDelivery`, `ScatterSpacing` 8°, optional `SecondaryShotDamageScale = 0.5` and 83 ms between launches on *Fireball*) fly ahead around the aimed hostile, or straight forward with none; a cast without targets is valid and paid.
- **Direct hits and splash.** The hostile a shot strikes takes the full hit (or `SecondaryShotDamageScale` on side bolts), so rear hits count; everyone else within `HitRadius` takes `SplashDamageScale` of that shot's hit (half for the hero's spells, all of it for monsters'). A strike that hits no one directly splashes everyone it reaches; splashes from several strikes stack.
- **Chain Lightning** arcs from the aimed hostile to the nearest unvisited one within its delivery's `ChainBounceRadius`, one hop every `HopInterval` (0.06 s). The hero's chain relays (`RelaysThroughCaster`): with no hostile left in hop range it returns to the caster, using up that hop, and strikes again from there with every hostile eligible again, so a lone monster takes every other hop. A monster's chain ends instead.
- **Area-targeted** monster spells (such as demon meteors / rockfalls) drop strikes each wave (`WavesByLevel`, `WaveInterval` apart): one on each distinct visible hostile within their radius and the rest at random clear spots.
- **Reach to the body's edge.** Every spell contact (captures, strikes, rings, standing ground and Chain Lightning hops) measures the flat distance to the target's body edge (`AreaSpellTargets.Reaches`, a monster's `BodyRadius` or the hero's 0.5 m capsule), so a big monster is caught from farther than a small one and a monster's area reaches the hero where its warning shows. A Fireball's own contacts are physics shapes and already reach the edge.
- **Self-centered areas** (*Flash Freeze*, *Tremor*) fix their center at the caster at release and hit every eligible hostile then inside (skipping flyers when `GroundBorne` is set, as on *Tremor*), with no target cap and at most one contact per enemy per cast. An expanding wave (`WaveFront`, shared by the visual's shader and `AreaCastLifecycle`) hits each occupant as its front arrives, spares anyone behind cover (columns and furniture included, except for *Tremor*, whose `PassesProps` lets its hit, wave, dust and crater run on under them; walls, partitions and shut doors stop every area), and [exposes](combat-system.md#facing-and-sneak-attacks) targets on active hits. Effects whose `AmountByLevel` is `0` at a given level are gated uniformly by `Effect.ActsAt(level)` so T1 hides T2-only freezes/staggers from combat and tooltips. *Flash Freeze* chills at T1, unlocks long `Stunned` freezes at T2+, and leaves a frost ground zone; *Tremor* pushes enemies physically outward (`PushEffect`) at T1, unlocks poise `Stagger` at T2+, and slows grounded enemies while inside the crater. Only the initial wave damages and requests camera shake.
- **Boundaries.** Area visuals capture a sampled line-of-sight boundary at cast time (`AreaVisibility`) and clip waves, cracks, rocks and particles to it, so nothing shows beyond a blocking wall; contacts follow the same obstruction checks.

**Look.** The four core spells follow `.agents/skills/game-vfx/SKILL.md` (`frost_nova.tscn`, `burning_ground_flames.gdshader`, `chain_lightning_arc.tscn`, `QuakingGroundVisual.cs`, body-throw jolt on `CombatVisualMotionComponent`) built from element-neutral pieces in `scenes/magic/shared/toon/` (ramps, alpha-eroded cards, stretched sparks, dissolving faceted cores, ramp-banded ribbons, clear-centred shells and floor cracks), with wakes drawn by `Trail3D` (`trail_billboard.gdshaderinc`). Monster-owned projectile visuals (`sorceress_ice_lance.tscn`, `cultist_lightning_orb.tscn`) live beside their monsters, while `scenes/effects/shaders/radial_wave.gdshader` serves monster radial waves. Bodies blend rather than add, glow stays on hot bands, lights and lightning, and level-4/5 variants grow intensity without hiding telegraphs or actors.

## Attack styles, rig profiles, and timing

Attack style is independent of handedness and damage delivery. A weapon requests a semantic style; a nonempty definition override takes precedence. The actor's animation profile (`scenes/attacks/animation_profiles/`) maps that style to a native clip and a normalized contact or release window. Monsters bind only the styles their actions name.

Contact windows must match the visible strike: `ContactStart` opens as the weapon comes down, not while it is raised, and `ContactEnd` closes as the swing settles. Use `.agents/skills/godot-mcp/scripts/sample_attack_clip.gd` to print a bone's height, reach and speed through a clip and place the window on it.

Preparation validates the definition, animation and local dependencies before acceptance. Playback, contact or projectile release and recovery use one gameplay clock, and a cancelled wind-up cannot release a projectile later. Invalid mappings reject the action rather than silently choosing another clip. Profile edits affect the next accepted attack.

Everything that strikes the floor plays a `GroundImpact` (`scenes/effects/GroundImpact.cs`): dust rolls away and the camera shakes, always both, so neither can be left out. Pick a shared weight from `scenes/effects/ground_impacts/` instead of authoring one: `light` (rats, spiders, the hero), `medium` (man-sized brutes, boulders, a falling door seal), `heavy` (gatekeepers), `breaking` (heavy, and it leaves a crater) or `entrance` (a gatekeeper's closing blow in its cutscene). Attack bindings, lobbed projectiles, falling rocks, bursts, door seals and staged entrances all take one.

On an animation binding, assign it as `Ground`, set `GroundContact` to the fraction of the full action when the hands or feet touch down, `GroundOffset` to the forward distance in metres and `GroundRadius` to suit the actor. The impact stays where it occurred and plays on a miss too; an interruption before landing cancels it. Its shake falls off with the hero's distance, except in a cutscene, whose camera looks straight at it. Damage timing is independent. The tests reject a clip that slams its hands down or leaps without one; a weapon swing that never meets the floor needs none.

An animation binding can assign an optional `WindUpClip`, played during preparation up to the contact start before the main `Clip` plays through the rest; the skeleton crossbowman aims with `1H_Ranged_Aiming` and shoots with `1H_Ranged_Shoot`. Both clips are validated on acceptance, and the split changes neither timing nor aim locking. A binding's `RefireStart` marks where a shot's clip still holds its aim before lowering the weapon, from which the next shot may cut it short ([held aim](#held-aim)).

Grip adapters and visual wrappers preserve attachment axes: melee bones expect the blade along local +Y, while a raw crossbow's barrel follows local +Z, so never reuse a blade's attachment for a crossbow. Monster crossbows mount on `handslot.r` with the same transform as the player's `kaykit_crossbow.tres` grip. Verify equipped items on the actual rig, not only in a floating catalog preview. Runtime grip edits require re-equipping. Bow animations exist, but there are no bows.

## Primary combos

A melee weapon may assign a `PrimaryCombo` (`AttackCombo`): ordered `AttackComboStep`s shared by its weapon family under `scenes/attacks/combos/`. Each step requests its own style (empty keeps the weapon's) and scales the weapon's own primary attack (duration, damage, poise damage and hit-stop), so every weapon keeps its stats, speed and contact shape. The families open with the weapon's style, follow with a second swing (`<family>.combo2`) and end with a slower, harder finisher (`<family>.combo3`); the rig profile binds those styles to clips.

The next step chains when the player attacks again within the combo's `ChainWindow` of the previous step's recovery starting. A fresh press, buffered or made during recovery, cancels that recovery into the next step; a held button lets recovery finish first. Interruption, any other action, switching weapons or letting the window lapse returns to the opener, and the finisher always plays its full recovery. `PlayerAttackController` owns the step index. Weapons without a combo, ranged weapons and unarmed attacks repeat their single primary.

## Reliable melee contact

`MeleeAttackProfile` defines actor-relative arc, box, forward-capsule or radial contact. A definition may override the weapon's profile; actors may provide a default. The actor scene assigns its detector explicitly. Gameplay contact is independent of exact blade motion.

Melee uses horizontal reach and one shared vertical contact envelope, so visual height, crouching or blade position never create safe pockets, including beside the attacker's own body. Stacked combat floors and height-based dodging are unsupported.

During the contact window, stationary and moving overlaps resolve to one damage owner and one result per swing, and crossing a whole window in one physics step still counts. Walls and blocking props obstruct damage; low railings, such as those along a bank, do not, for either side. Facing commits at contact, or `FacingLockLead` seconds earlier when a melee attack authors a lead; an AI attacker tracks its target until then, no faster than `WindUpTurnRate`. Interruption stops further queries. Forward reach and engagement settings must agree with the visible attack.

Optional swooshes follow `TrailBase`/`TrailTip` markers on the equipped weapon or, for a monster whose weapon is baked into its model, on the node its `AttackController.BakedWeapon` names. A monster can also hold one of the game's weapon or shield scenes on a hand-slot `BoneAttachment3D` through the KayKit grip transform, and a `Muzzle` marker under its `BakedWeapon` is where its projectiles leave (the orc spearman's javelins). Natural attacks can use a generic arc; thrusts can omit effects. A ring (`MeleeSwoosh.Ring`) is a shockwave instead of a trail: it spreads all around over its contact's footprint (the slam). Fading or disabling the visual never extends or removes damage.

## Review

Run the [combat harness](combat-harness.md) to review equipment, contact volumes, moving targets, slow motion, defense and spells at gameplay scale: wind-up, contact or release, recovery, interruption and grip. Persistent spawns need clear supported space, while short-lived effect landings may overlap decorations as long as they keep wall margins.
