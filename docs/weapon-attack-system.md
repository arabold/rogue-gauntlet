# Weapon and attack system

Players and monsters share one attack executor for melee contact, projectiles and spell casts. [Combat actions and defense](combat-system.md) owns action conflicts and damage outcomes; [monster authoring](monster-authoring-design.md) owns AI requests; [stats and itemization](stats-and-itemization.md) owns weapon stats, tiers and mana. Authored Resources and scenes remain the source of tuning values.

## Equipment and hand capabilities

- **One-handed weapons:** swords, daggers, axes, maces and wands go in either the main hand (`EquipmentSlot.WeaponHand`) or the off hand (`EquipmentSlot.ShieldHand`).
- **Two-handed weapons:** greatswords, two-handed axes, polearms, warhammers, crossbows and staves take the main hand and occupy both.
- **Off-hand only:** shields and [portable lights](stats-and-itemization.md#portable-light-equipment) (torches, lanterns, lamps, candles, the candelabrum).
- **Equipping:** in the run menu, what either hand can hold offers **Main Hand** and **Off Hand**; everything else offers **Equip** and goes where it belongs. Auto-equipping uses the main hand, so the off hand is always an explicit choice.

| Main hand | Off hand | J: primary | K: secondary | L: off-hand action |
| --- | --- | --- | --- | --- |
| One-handed melee | Shield | Quick attack | Heavy attack (leap slam) | Shield guard/parry |
| One-handed melee | One-handed melee | Paired quick attack | Paired leap slam | None |
| One-handed melee | Wand | Quick attack | Heavy attack (leap slam) | Off-hand wand's spell |
| One-handed melee | Portable light | Quick attack | Heavy attack (leap slam) | Makeshift guard/parry |
| Wand A | Wand B | A's free missiles | A's spell | B's spell |
| Wand | Shield or portable light | Free missiles | Bound spell | Shield or makeshift guard |
| Two-handed staff | Occupied | Free missiles | Bound spell | None |
| Two-handed melee | Occupied | Primary | Heavy attack (spin) | Weapon or innate guard |

The HUD's two hand slots ([user interface](user-interface.md#in-run-screens), `HandActionPanel`) mirror this table: J and K on the main hand, L on the off hand, each with its own cooldown bar and a spell's mana cost or the loaded bolts' count; a two-handed item fills both, and an unusable action dims only its own glyph.

## Heavy attack

K with a melee weapon is its heavy attack: a blow on everything around the hero, slower than a swing and on a cooldown, for clearing a crowd. One-handed weapons leap and slam the ground (`slam.tres`, a 2.5 m [radial](#reliable-melee-contact) contact with a shockwave ring, `melee_swoosh_slam.tscn`); two-handed weapons spin (`spin.tres`, 3 m). It deals the weapon's hit times `SecondaryDamageMultiplier` (2.5) to each target, breaks raised guards, holds hyper-armor through most of its motion, deals `SecondaryPoiseScale` times the primary's poise damage and pushes everything it hits `SecondaryPush` (2.5 m) back, flinching or not; a gatekeeper resists the push and loses its poise instead. It lasts as long as two of its weapon kind's swings (`SecondaryPerformDuration`, which the [balance model](balance-model.md#gear) derives), so every kind trades the same single-target damage for it and gains only against packs, and it recharges for `SecondaryCooldownDuration` (4 s) after it ends. Monsters that dodge see it coming and may step out of reach.

The leap slam's clip comes from KayKit's medium-rig combat pack, imported as an animation library: `AttackAnimationProfile.Libraries` names it and `InstallLibraries` moves its bone tracks onto each hero's own skeleton when the hero's combat animation resolves, so hero models need no re-export.

## Special bolts

A crossbow fires plain bolts on J without limit. K fires one bolt of the hero's loaded stack of special bolts (`BoltShotAction`). Bolts are `CrossbowBolt` items under `scenes/items/bolts/`: they stack to 20, have no tiers and need no identifying. Each kind reshapes the crossbow's own plain shot (`CrossbowBolt.Shape`), which then plays the crossbow's special clip but gains none of a melee heavy attack's damage, poise, hit-stop or hyper-armor. Its `DamageScale` multiplies the crossbow's hit, and its other fields add homing, a fan of bolts, piercing, an element, an impact scene (a blast is that scene's `ImpactRadius` and `SplashDamageScale`), extra poise damage or on-hit statuses.

| Kind | Damage | Effect |
| --- | --- | --- |
| Seeker | 1.6× | Homes in on its target |
| Triple | 1.0× each | Three bolts in a 24° fan |
| Blast | 1.4× | Explodes over 2.2 m: the full hit on what it strikes, 50% on the rest |
| Fire | 1.6× | Fire; burns for 3 s |
| Frost | 1.2× | Water; freezes for 1.5 s |
| Shock | 1.4× | Air; four times the poise damage, a stagger |
| Piercing | 1.4× | Passes through two monsters, striking each, and stops in the third |

Elemental bolts pass armor, as spells do. The loaded stack belongs to the hero (`Inventory.LoadedBolts`), so swapping crossbows keeps it. **Load** in the Pack, or the Gear tab's bolts slot, picks another stack. When the loaded one runs out, the next stack in pack order loads, the same kind first. A bolt is spent when the shot starts, so an interrupted shot keeps it spent, as a spell keeps its mana. A special shot is a plain shot with a better bolt: it takes the crossbow's own timing and has no cooldown, since the bolts run out, so K pressed again fires the next as fast as a plain bolt (`BoltShotAction`). Each kind carries an effect icon in the style of the monsters' [wind-up icons](combat-system.md#monster-wind-up-icons) (`CrossbowBolt.Badge`, shown as its `Item.EffectIcon`; [`bolts/icons/`](../scenes/items/bolts/icons/)): the K hand slot shows the loaded kind's to the left of the bolts' count, and dims when there are none. Every inventory slot holding bolts shows it the same way, beside the count, since the stacks' models look alike, and the item details show it above the bolt's lines. Chests, skeleton crossbowmen and the [Quartermaster](shops.md) supply stacks, and the Rogue starts with eight triple bolts. The [balance model](balance-model.md#gear) prices them (`BOLTS`).

### Held aim

A crossbow stays raised while the hero keeps shooting. A shot raises the crossbow during its action's delay (0.15 s for J), fires, holds its aim and lowers it at the end. From 70% of the shot (the binding's `RefireStart`, where `1H_Ranged_Shoot` starts lowering) a press of J or K, or a held J, cuts the rest short: the next shot, plain or special, starts already raised and skips the delay (`AttackController.CanRefire`). Shots then follow every 0.56 s instead of 0.95 s, and the action gate lets any shot replace another's recovery (`TryAcquire`'s `refire`). A dodge still cancels any shot; a pause longer than the hold lowers the crossbow.

## Paired melee attacks

Two one-handed melee weapons attack together on J and K as one combined hit. The main weapon supplies the attack definition, reach, contact shape, combo, timing, critical chance and cooldown; the off-hand weapon adds its `OffhandDamageScale` share of its damage. The defender resolves one hit, never a second roll or cooldown. Eligible pairs play paired styles (`dualwield.chop`, `dualwield.slice`, `dualwield.stab`) that animate both arms. Holding a melee weapon in the off hand removes guard: L does nothing and never falls back to an innate guard.

## Spell weapons (wands and staves)

Wands and staves are spell weapons. Each holds one spell crystal, its bound spell (`MagicStaff.BoundSpell`, a `SpellDefinition`); the spell sets the weapon's element and its item name ("of Fireball"), and the weapon's tier sets the spell's level. Spells are never learned: they come in crystals. Any class can cast; Intelligence sizes the [mana pool](stats-and-itemization.md#mana).

- **Crystals.** A `SpellCrystal` item holds one spell and has no tier: a Frost Nova crystal is the same in any wand or staff. **Socket** in the Pack sets a crystal into a wand or staff the hero wields, through the scroll targeting flow (`ITargetingItem`, `PlayerInventoryController.TrySetCrystal`): the crystal it held takes the set one's place in the pack, so crystals are kept, never spent, and a weapon is never empty, and the swap binds the new spell as re-equipping would. A cursed weapon keeps its crystal. Crystals drop from chests and monsters as their own loot category (`loot/pools/crystals.tres`), banded by realm so stronger spells drop only deeper, and a wand or staff found in the dungeon holds a crystal drawn from the same pool as the floor drops them (`MagicStaff.Crystals`); fixed creation, such as the Mage's starting Wand of Fireball, keeps the authored spell.
- **Badges.** Each spell has a shape badge (`SpellDefinition.Badge`: aimed, area for the spells that mark, or ward; [`badges/`](../scenes/magic/badges/)), drawn uncolored and tinted by its element (`GamePalette.Element`). A crystal and the weapon holding it show it as their `Item.EffectIcon`, where a bolt shows its effect: the slot's corner, the hand slot beside the mana cost, and the item details. An elemental bolt's icon is drawn white and takes its element's tint the same way; the others keep their cream.

- **Missiles (J).** The main-hand spell weapon's free primary is the magic missile of its element, from a shared `MissileSet`: a staggered fan of small homing darts, the caster's dependable jab, always free and never the best answer to a crowd. Each dart deals a fraction of the weapon's hit; a two-handed staff fires a wand's three darts from a higher hit, making up for the lost off hand. At the first release the ranged aim query picks one target (nearest to facing inside the aiming cone, in range and sight), and every dart homes on it; without one, they fly straight along the fan. A dart gives the target up for good once it dies or falls more than 90° off its nose, never retargets, and otherwise behaves as an ordinary projectile: walls stop it, it hits the first eligible body it touches, it can be dodged and guarded but not parried, deals light poise damage and no hit-stop, and carries the element, so it passes armor. An off-hand wand never fires missiles. The [magic missile plan](specs/magic-missile-plan.md) holds the unfinished look.
- **Bound spell (K, or L for an off-hand wand).** `SpellCastAction` rejects an unequipped focus, a missing level or short mana without spending anything (a shortfall raises `ManaComponent.ManaShortfall`, which flashes the HUD's mana bar). Otherwise it captures the wand's own `ResolveAttack` hit as the spell's power (`SpellPower`), starts the cast and then spends the mana; an interruption before release keeps it spent. The cast is an ordinary attack whose prepared snapshot carries the spell, and `AttackController` casts it once at the contact time. Depleted mana never switches K to the missile, and a held K does not repeat a costly cast.
- **Spell power.** Spells author damage as scales of that hit, so weapon damage, quality, affixes and crit raise them as they raise the missiles, while the martial secondary's damage multiplier does not apply. Because tier already raises the hit, each level adds only a tenth of the level-1 scale and otherwise grows reach, targets or radius. Later stat changes never alter a released spell.
- **Mana alone.** Spells have no cooldowns; mana is their only limit.
- **Two wands.** As soon as one wand's cast releases, the other can take over its recovery (`AttackController.CanHandoffSpell`) without cancelling the first spell's projectiles or effects.
- **Tooltip.** Each spell describes its level for the item tooltip: name, level, mana per cast and damage per hit from the viewer's actual hit. For a weapon in the backpack that is the hit it would deal in place of the current one (`PlayerStats.PreviewAttack`), left out while its stats are unidentified.
- **Focus lifetime.** The actor's `SpellCaster` holds each equipped focus's own spell scene. Unequipping releases it, which ends its in-flight projectiles, pending strikes, fields and ward at once; completed damage is not undone, and equipping another weapon with the same spell restores nothing. An active ward is the one effect saves keep: its remaining capacity is stored with the player and raised again on the restored weapon after a load or the stairs.

## Off-hand defenses

Shields give dedicated directional blocking and a tight opening parry window on L. A portable light gives a weaker makeshift guard with a parry window, so a torch-bearer can defend without a shield. With an empty off hand, L falls back to the weapon's or the player's innate guard. [Guard and parry](combat-system.md#dodge-guard-and-parry) owns the rules.

## Authoring attacks

A weapon supplies stats, timing, poise damage and knockback (both derived from its kind), an attack style, a grip and an optional custom attack definition. `AttackDefinition` describes delivery, projectile pattern, targeting and effects without depending on quality, a particular rig or session state. Its impact fields cover poise damage, knockback, push, a hyper-armor interval, a commit share and hit-stop (see [poise](combat-system.md#poise-and-hit-reactions)); the `BreaksGuard` defense trait makes it [Heavy](combat-system.md#threat-tiers-and-telegraphs). Its tracking fields cover facing lock lead and wind-up turn rate. Preparation and monster validation share the same rules: they reject negative or non-finite values, a reversed armor interval, and a lead that is ranged or longer than the wind-up. Runtime attacks snapshot definitions rather than mutate shared Resources.

Attacks can carry authored on-hit status payloads, applied only after a direct contact deals damage and the target survives; see [status conditions](stats-and-itemization.md#buffs-and-status-conditions).

Reuse the generic projectile patterns, single and spread, before adding new mechanics. Projectile scenes carry movement, collision, effects and impact area; attack definitions set the contacts' damage element. Shots fly at chest height and only world geometry crossing that line stops them, so they clear low furniture, while an upright lane (`GroundReach`) still hits short monsters such as rats. Direct targets are excluded from the same projectile's splash, defended direct hits included; everyone else in it takes the projectile's `SplashDamageScale` share of the hit wherever they stand, and a burst at a wall or the end of the range deals that share to everyone. A piercing projectile (`ProjectilePierceCount`) passes through that many monsters, striking each once in full as a direct hit, and stops in the next; walls and props always stop it.

Optional flight settings shape single and spread shots; all are off by default.

- **Stagger** releases a spread one projectile at a time on the attack clock, from the current muzzle. Cancelling the attack discards projectiles not yet released, and the last must leave within the prepared duration.
- **Homing** turns each projectile horizontally toward the target captured by the release-time aim query, at a limited rate after a short delay. It uses no randomness.
- **Launch ramp** starts a projectile at a fraction of its speed.
- **Lob.** An arc height (`ProjectileArcHeight`) turns a single unhoming shot into a parabola to the ground where its target stood at release, or a full range ahead without one, over anything between, so it can aim at a target behind cover. An optional `LandingMarker` on the projectile scene marks the spot for the whole flight, and the landing is the shot's one contact: everyone within its impact radius takes full damage with its defense traits and statuses. The gelatinous cube's goo and the spitting slime's globs are lobs.

Every hit rolls through `AttackStats`: an amount from the damage range, then a critical check that doubles it. Melee contacts, projectiles (once directly, again per splash owner) and spells share that rule, so a seeded run draws in the same order wherever a hit lands.

## Shared spell definitions

Players, items and monsters use the same `SpellDefinition`, `ICombatSpell` and `SpellEffect` behavior. `SpellCaster` prepares the shared effect; the activation source supplies its timing, target choice, animation and costs. Wands and staves spend mana at accepted cast start. Scrolls and potions commit through item use and then run the same spell effect immediately. `MonsterSpellAction` aims at a hostile, self or ally target through its target selector and plays the actor's authored cast through `AttackController`; a missing target or unavailable spell rejects it before the cast begins, and at release `SpellRelease.Revalidate` lets the source re-check its target, so the shared executor never depends on monster types. The cast warns with the spell's own [aim cone or area](combat-system.md#spell-warnings).

Monsters cast spells of their own: each monster spell is a `SpellDefinition` in the monster's folder with one level and no mana cost, and an attack spell has its own spell scene and combat definition (`<monster>_<spell>_spell.tres`, `_spell.tscn`, `_combat.tres`). It can share a hero spell's visual, but its values are the monster's, so retuning a wand's spell, a potion or a scroll never changes a monster; the validator rejects a hero spell on a monster. Monsters have no mana: the action's cooldown alone limits how often a monster casts, and its hits are the action's damage, not a scale of a weapon hit.

## Elemental spells

Four elements each have five spells with distinct tactical roles; their first levels offer comparable value. Each spell scene lives under `scenes/magic/<element>/`, its definition under `scenes/magic/spells/`.

| Element | Targeted | Self-centered area | Protective |
| --- | --- | --- | --- |
| Fire | Fireball (quick projectile), Meteor (falling impacts) | Fire Nova (expanding ring of flame), Fire Serpent (circling serpent that sets enemies burning) | Ember Ward |
| Earth | Rockfall (falling stones) | Tremor (quick ground shock), Stone Spears (wider delayed eruption) | *Stone Ward, Thorn Ward* |
| Air | Lightning Orb (fast travelling orb), Chain Lightning (arcs between distinct enemies) | Gust (damaging outward push), Thunderstorm (wide lightning field) | *Storm Ward* |
| Water | Ice Lance (crystalline strike) | Frost Nova (burst that briefly freezes), Hailstorm (lingering storm that slows) | *Frost Ward*, Ice Wall (ring that holds enemies out) |

The wards in italics are switched off for now: their code and spells stay, but no crystal or staff holds them, so Ember Ward is the one ward in play.

- **Deliveries.** A targeted spell's `TargetedSpellDefinition` and a lingering field's `LingeringAreaDefinition` hold its targets, damage and reach; how it gets to its enemies is its `Delivery`, a strategy from `scenes/magic/shared/deliveries/` authored as a sub-resource with its own settings, which also decides which visual scenes can show it (checked once per scene). Targeted spells fly a `ProjectileDelivery` (Fireball), land a `TravelingStrikeDelivery` when their visual's flight arrives (Ice Lance, Lightning Orb), arc a `ChainDelivery` (Chain Lightning) or drop waves of a `FallingStrikeDelivery` from above (Meteor, Rockfall, onto any `IFallingStrikeVisual`). Lingering fields sweep a `SweepingFlameDelivery` (Fire Serpent's flame heads), rain a `FallingShardDelivery` (Hailstorm) or stand a `RepellingWallDelivery` (Ice Wall). A new spell shape is a definition and, at most, one new delivery.
- **Forward-targeted** spells (Fireball, Ice Lance, Lightning Orb, Chain Lightning) share the missiles' range and aiming cone. At release they pick visible hostiles in the cone by angle to the caster's facing, then distance, each at most once per cast. Shots beyond the targets fly a fixed fan the delivery's `ScatterSpacing` (8°) apart, centred on the aimed hostile, or straight ahead without one so casting stays responsive, and land like any shot on their line at its distance; a Fireball bursts on whatever it touches first. Nothing turns toward a hostile, so a close or big one takes several direct hits and a far one the splashes. A cast without targets is valid and paid.
- **Direct hits and splash.** The hostile a shot strikes takes the full hit as a projectile, so rear hits count: a Fireball strikes what its flight touches, and a strike on a point (Ice Lance, Lightning Orb, Meteor, Rockfall) the hostile whose body edge lies within `StrikeRadius` (0.4 m) of it. Everyone else within `HitRadius` takes `SplashDamageScale` of the hit: half for the hero's spells, all of it for monsters'. A strike that hits no one directly splashes everyone it reaches; splashes from several strikes stack. A strike is escaped, not dodged through, its direct hit included.
- **Chain Lightning** arcs from the aimed hostile to the nearest unvisited one within its delivery's `ChainBounceRadius`, one hop every `HopInterval` (0.06 s). The hero's chain relays (`RelaysThroughCaster`): with no hostile left in hop range it returns to the caster, using up that hop, and strikes again from there as far as its radius with every hostile eligible again, so a lone monster takes every other hop. A monster's chain ends instead.
- **Area-targeted** spells (Rockfall, Meteor) drop the level's count of strikes each wave (`WavesByLevel`, `WaveInterval` apart): one on each of that many distinct visible hostiles within their radius, in every direction, and the rest at random clear spots. Every landing strikes directly and splashes as above, so it catches moving targets and overlapping blasts hit again; smaller falling rocks and meteors are cosmetic.
- **Reach to the body's edge.** Every spell contact (captures, strikes, rings, Hailstorm shards, Fire Serpent touches, Ice Wall and Chain Lightning hops) measures the flat distance to the target's body edge (`AreaSpellTargets.Reaches`, a monster's `BodyRadius` or the hero's 0.5 m capsule), so a big monster is caught from farther than a small one and a monster's area reaches the hero where its warning shows. A Fireball's own contacts are physics shapes and already reach the edge.
- **Self-centered areas** fix their center at the caster at release and hit every eligible hostile then inside, with no target cap and at most one contact per enemy per cast. An expanding wave (`WaveFront`, shared by the visual's shader and `AreaCastLifecycle`) hits each occupant as its front arrives, and anyone behind cover is spared. Areas never hurt the caster or allies. Gust, the novas, Tremor and Ice Wall push outward ([spell pushes](combat-system.md#poise-and-hit-reactions)); Frost Nova freezes survivors, with each source owning and refreshing its own freeze, so removing one source never thaws an enemy another still holds. Lingering fields (Fire Serpent, Hailstorm, Ice Wall) query occupants throughout their life: Hailstorm slows everyone inside and drops evenly spread shards (`HailPattern`) that pass armor and cause no hit reactions, and Ice Wall stays where it was cast and shoves enemies out again while they push in. Every hero area and lingering spell [exposes](combat-system.md#facing-and-sneak-attacks) what it hits, so direct hits that follow land as rear hits; a resisted push wears down poise instead ([resisted pushes](combat-system.md#poise-and-hit-reactions)).
- **Wards** raise a pool of shield hit points, not a timed buff. After defenses and armor, the ward absorbs up to its remaining capacity before health and reflects a fraction of what it absorbed to a living hostile attacker through normal damage resolution; reflected contacts cannot reflect again, and environmental or missing sources get nothing back. One ward per actor: a new cast replaces it at full capacity. It ends when depleted or when its weapon is unequipped.
- **Boundaries.** Area visuals capture a sampled line-of-sight boundary at cast time (`AreaVisibility`) and clip waves, cracks, rocks and particles to it, so nothing shows beyond a blocking wall; contacts follow the same obstruction checks.

**Look.** Spells share a KayKit-matched toon language built from element-neutral pieces in `scenes/magic/shared/toon/` (ramps, alpha-eroded cards, stretched sparks, dissolving faceted cores, ramp-banded ribbons, clear-centred shells and floor cracks), with each element supplying its own hard-banded palettes. Bodies blend rather than add, so they keep their hue on bright floors; glow is reserved for hot bands, lights and lightning; fades erode or dissolve rather than turn translucent; wards, storms and fields keep thin, crisp lines with clear centres so actors stay readable. Impacts punch with a first-frame flash and a brief light spike, and `ImpactFlash` rate-limits spikes so showers never strobe; spell lights use the shared [light flicker](level-design.md#lighting-and-atmosphere) presets. Every level-one spell is a polished base, and higher levels grow the same signature in scale and intensity without hiding the player, enemies, telegraphs or floor hazards. `VisualEffectTimeline` owns instance-local materials, timed fades and sustained lifetimes; presentation never decides damage or targeting. The [elemental spell plan](specs/elemental-spells-plan.md) lists the remaining visual and balance work.

## Attack styles, rig profiles, and timing

Attack style is independent of handedness and damage delivery. A weapon requests a semantic style; a nonempty definition override takes precedence. The actor's animation profile (`scenes/attacks/animation_profiles/`) maps that style to a native clip and a normalized contact or release window. Monsters bind only the styles their actions name.

Contact windows must match the visible strike: `ContactStart` opens as the weapon comes down, not while it is raised, and `ContactEnd` closes as the swing settles. Use `.agents/skills/godot-mcp/scripts/sample_attack_clip.gd` to print a bone's height, reach and speed through a clip and place the window on it.

Preparation validates the definition, animation and local dependencies before acceptance. Playback, contact or projectile release and recovery use one gameplay clock, and a cancelled wind-up cannot release a projectile later. Invalid mappings reject the action rather than silently choosing another clip. Profile edits affect the next accepted attack.

An animation binding can assign an optional `WindUpClip`, played during preparation up to the contact start before the main `Clip` plays through the rest; the skeleton crossbowman aims with `1H_Ranged_Aiming` and shoots with `1H_Ranged_Shoot`. Both clips are validated on acceptance, and the split changes neither timing nor aim locking. A binding's `RefireStart` marks where a shot's clip still holds its aim before lowering the weapon, from which the next shot may cut it short ([held aim](#held-aim)).

Grip adapters and visual wrappers preserve attachment axes: melee bones expect the blade along local +Y, while a raw crossbow's barrel follows local +Z, so never reuse a blade's attachment for a crossbow. Monster crossbows mount on `handslot.r` with the same transform as the player's `kaykit_crossbow.tres` grip. Verify equipped items on the actual rig, not only in a floating catalog preview. Runtime grip edits require re-equipping. Bow animations exist, but there are no bows.

## Primary combos

A melee weapon may assign a `PrimaryCombo` (`AttackCombo`): ordered `AttackComboStep`s shared by its weapon family under `scenes/attacks/combos/`. Each step requests its own style (empty keeps the weapon's) and scales the weapon's own primary attack (duration, damage, poise damage and hit-stop), so every weapon keeps its stats, speed and contact shape. The families open with the weapon's style, follow with a second swing (`<family>.combo2`) and end with a slower, harder finisher (`<family>.combo3`); the rig profile binds those styles to clips.

The next step chains when the player attacks again within the combo's `ChainWindow` of the previous step's recovery starting. A fresh press, buffered or made during recovery, cancels that recovery into the next step; a held button lets recovery finish first. Interruption, any other action, switching weapons or letting the window lapse returns to the opener, and the finisher always plays its full recovery. `PlayerAttackController` owns the step index. Weapons without a combo, ranged weapons and unarmed attacks repeat their single primary.

## Reliable melee contact

`MeleeAttackProfile` defines actor-relative arc, box, forward-capsule or radial contact. A definition may override the weapon's profile; actors may provide a default. The actor scene assigns its detector explicitly. Gameplay contact is independent of exact blade motion.

Melee uses horizontal reach and one shared vertical contact envelope, so visual height, crouching or blade position never create safe pockets, including beside the attacker's own body. Stacked combat floors and height-based dodging are unsupported.

During the contact window, stationary and moving overlaps resolve to one damage owner and one result per swing, and crossing a whole window in one physics step still counts. Walls and blocking props obstruct damage. Facing commits at contact, or `FacingLockLead` seconds earlier when a melee attack authors a lead; an AI attacker tracks its target until then, no faster than `WindUpTurnRate`. Interruption stops further queries. Forward reach and engagement settings must agree with the visible attack.

Optional swooshes follow `TrailBase`/`TrailTip` markers on the equipped weapon or, for a monster whose weapon is baked into its model, on the node its `AttackController.BakedWeapon` names. A monster can also hold one of the game's weapon or shield scenes on a hand-slot `BoneAttachment3D` through the KayKit grip transform, and a `Muzzle` marker under its `BakedWeapon` is where its projectiles leave (the orc spearman's javelins). Natural attacks can use a generic arc; thrusts can omit effects. Fading or disabling the visual never extends or removes damage.

## Review

Run the [combat harness](combat-harness.md) to review equipment, contact volumes, moving targets, slow motion, defense and spells at gameplay scale: wind-up, contact or release, recovery, interruption and grip. Persistent spawns need clear supported space, while short-lived effect landings may overlap decorations as long as they keep wall margins.
