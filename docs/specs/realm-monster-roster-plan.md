# Realm monster roster

Status: partly implemented; revised 2026-11-30 for the world atlas. The [monster catalog](../monster-catalog/README.md) lists the landed casts, [monster design and authoring](../monster-authoring-design.md) their capabilities, [level design](../level-design.md#encounters) their encounters and the [balance model](../balance-model.md) their strength; each monster's attacks are in the [attack kits](monster-attack-kits-plan.md). This plan keeps the remaining casts, capabilities and decisions. It authorizes design, not implementation; building a monster's art needs the user's approval, since Tripo generations cost credits.

## Goals

- Each realm gets a cast of classic roguelike monsters (Rogue, NetHack) that reads at a glance in the KayKit style: chunky silhouettes, big heads, simple shapes. No complex anatomies (dragons, centaurs, griffins).
- **Variety from variants first.** Like the skeletons, orcs, spiders, rats and blobs, a landed monster grows a family: a stronger recolor, a larger tier, one new capability. New models go mainly to the Cathedral, whose cast is still missing.
- **No monster is locked to one realm.** Every pack returns below its realm, and the [world atlas](world-placement-plan.md) lets a pack also prefer a motif or a kind of room, or wander through several realms.
- Each realm still introduces a recognizable cast, something new on most floors, as the [realm arc](../realms-and-monster-design.md#the-realm-arc) describes, and ends on a gatekeeper with a signature mechanic.
- **Threats the hero plans for.** Monsters poison, confuse, blind, chill, burn and hold the hero, steal, call offspring, come in packs and support each other, and each realm adds threats of its own, so which weapons, spells and potions to carry changes from realm to realm.

Non-goals: depth-scaled stats (every monster keeps the fixed strength the balance model derives for it) and realms beyond the fifth.

## How a monster finds its floors

Every pack is a `MonsterPack` in the [encounter catalog](../../scenes/levels/encounters/encounter_catalog.tres) with one `PlacementProfile` per place it belongs to:

| Kind | Placement | Below its window | Today |
| --- | --- | --- | --- |
| **Realm cast** | The realm's tag, a floor window, a weight, `AfterwardsWeight` 0.33 | Returns on every deeper floor, together at most `ReturningShare` (a quarter) of a floor's draws | Every landed pack |
| **Motif-preferring** | A realm placement that weighs floors carrying a motif up (`Prefers`, `PreferWeight`, to add) | As its placement | None |
| **Room dweller** | Any placement, plus a `MonsterSpawnProfile` with `PreferredRoomTags` | As its placement | Zombies and ghouls (`graves`, `crypt`), soldier ants (`caverns`) |
| **Wanderer** | A low-weight placement, usually with `MaximumPerFloor` 1, that its returning share carries through every realm below | Returns everywhere below | Bats (Prison and Mines) |

Fixed strength sets two rules:

- **Drifting down is safe, drifting up is not.** The budget prices a monster by its threat at the floor's depth, so a shallow monster on a deep floor is cheap filler, while a deep one on a shallow floor eats the budget and outclasses the hero. A family that spans tiers gets a definition per tier, as the sewer rat's scene instances the plague rat's with a definition of its own.
- **A wanderer's danger is its trick, not its stats.** Thieves, the floating eye and the ghost hurt by what they do, so one definition, authored for the first realm it appears in, serves every realm. A wanderer whose trick deals damage needs a definition per tier.

## Threat variety

Every threat is a status payload on an attack, a spell or a passive reaction, or a way a group fights. Healing cures every affliction ([status conditions](../stats-and-itemization.md#buffs-and-status-conditions)). Confusion and blindness apply to the hero only, through the conditions, `ConfusionComponent` and blindness overlay the bad potions already use; monsters are never confused or blinded. A monster's blinding or confusion lasts seconds, not a potion's minutes.

| Threat | Garrison | Prison | Sewer | Mines | Cathedral | The hero's answer |
| --- | --- | --- | --- | --- | --- | --- |
| Poison | Rat and spider venom | — | Snake venom, slime pools, the cube's digestion | — | — | Armor does not stop venom: kill swarmers fast with sweeps and area spells |
| Confusion | — | — | *Gas spores* | — | — | Kill spores at range; keep away from pits and water while confused |
| Blindness | — | — | — | *Yellow lights* | *Cultists' flash*, *yellow lights* | Kill lights at range; turn away from a cultist's flash |
| Chill and freeze | — | *Ghosts' chill* | — | — | Vampire Overlord's frost nova | Break off before the chill freezes; keep out of the nova's ring |
| Burn | Skeleton mage's fireball | — | — | — | *Horned demon's fire stomp*, the Overlord's fireball | Dodge the cone and the ring |
| Hold | Web | *Floating eye's paralysis* | Goo bind, *lichen's root*, *the tentacle's and roots' grasp* | — | Petrification, *mummies' bind* | Dodge the tell; spells and bolts against what punishes melee; blunt weapons break a grasper's poise |
| Armor and attributes | — | — | Acid burn, *aquator's rust* | *Rattlesnake's sap* | *Wraith and vampire bat drain* | Kill them first; armor swaps |
| Theft | — | Nymph, *leprechaun* | — | *Leprechaun* | — | Kill thieves first, at range |
| Offspring | Bone nests, *brood mother* | Bat roosts | Slime vats | *Ant queen*, *gnome king* | Medusa's snakes, *reliquary* | Kill the source; area spells for what it already called |
| Support | Skeleton mage heals | Shaman heals, captain rallies | — | — | *Cultists ward* | Focus and interrupt the supporter |
| Packs | Rat hordes, skeleton warbands | Orc warbands, bat swarms, *ghost pairs* | Rat hordes, blob trios | *Gnome mobs*, ant pairs | *Imp flocks* | Sweeps, area spells, chokepoints |
| Ambush | — | Mimics | Snakes, tentacles | *Piercers* | *Gargoyles*, *phantoms* | Read the tells, test chests |

Each realm adds threats the one above lacked, and returning monsters keep the earlier ones in play: the Prison theft, paralysis and chill; the Sewer acid, rust, grasping and confusion; the Mines blindness, strength sap and called allies; the Cathedral petrification, drain, burning and warding.

## Proposed monsters

*Italics* everywhere in this plan mark proposed monsters. Build: a **variant** reuses a landed model (recolor, rescale, a swapped part) and needs no generation; **procedural** is built as Studio objects like the Gelatinous Cube (`asset-studio/items/creatures.py`); a **kit** has a scripted kit recipe in `asset-studio/characters/`; a **concept** has approved reference art; **Tripo** needs a generation.

| Monster | Classic source | Archetype | Identity | Build |
| --- | --- | --- | --- | --- |
| Floating eye | NetHack | Fodder | Hovers slowly and never attacks; whoever strikes it in melee is paralyzed | Procedural ([next builds](#next-builds)) |
| Ghost | NetHack | Fodder | A pale sheet that drifts through closed doors; its touch chills, then freezes | Procedural ([next builds](#next-builds)) |
| Wraith | Rogue `W` | Standard | A dark hooded shape in shackles that floats over pits and drains with its touch | Kit ([next builds](#next-builds)) |
| Black ant | NetHack soldier ant | Standard | The soldier ant's darker, heavier-plated tier | Variant: soldier ant |
| Ant queen | — | Caster | A lone elite, twice the size, with a swollen abdomen; calls soldier ants | Variant: soldier ant |
| Giant rat | Rogue, NetHack | Brute | A hero-sized rat that leads a horde | Variant: plague rat |
| Brood mother | — | Caster | A larger, slower giant spider with an egg sac; calls spiderlings | Variant: giant spider |
| Lichen | NetHack `F` | Fodder | Fuzzy green fungus whose touch roots the hero | Variant: acid blob |
| Rattlesnake | Rogue `R` | Swarmer | A sandy snake; a rattle warns, the venom saps strength | Variant: snake |
| Vampire bat | NetHack | Swarmer | The giant bat in black and red; a draining bite | Variant: giant bat |
| Gas spore | NetHack | Fodder | The floating eye's grey-green twin; bursts into confusing spores | Variant: floating eye |
| Yellow light | NetHack | Fodder | A glowing orb that bursts into a blinding flash | Variant: floating eye |
| Gnome, gnome lord, gnome king | NetHack | Fodder, shooter, caster | The mine's workers: mobs that flee when hurt, lords with small crossbows, a king who calls more gnomes | Concept (gnome) |
| Leprechaun | Rogue `L` | Fodder | Darts in, steals gold and blinks away; killing it first drops the gold | Variant: a gnome tier |
| Mummy, ancient mummy | NetHack | Brute | Slow, in loose wraps; its grab binds the hero. The ancient tier is the Cathedral's | Kit |
| Aquator | Rogue `A` | Standard | Shambles out of the water; its touch rusts armor | Concept, Tripo |
| Living roots | Grasper | Standard | Burst from the floor and grasp; tougher and slower to break than the tentacle | Concept, Tripo |
| Piercer | NetHack | Standard | Clings to cavern ceilings, drops on whoever walks beneath, then crawls | Concept, Tripo |
| Imp | NetHack | Swarmer | A small flying demon that blinks around the hero and claws | Kit |
| Horned demon | — | Brute | A hellfire brute with a cleave and a fire stomp | Variant: the Minotaur, or new |
| Cultist | NetHack aligned priest | Caster | The temple's fallen faithful: a blinding flash, a ward on nearby allies | Concept (dark wizard) |
| Gargoyle | NetHack | Brute | Waits as a statue in shrines, then dives and flies; stone skin | Tripo |
| Phantom | Rogue `P` | Standard | Always invisible but for a shimmer, its footsteps and its hits | Variant: wraith |
| Troll (Mines gatekeeper) | NetHack troll | Boss | A hulking club-wielder that regenerates and rises again unless the killing blow is fire | Concept, Tripo |

The Cathedral's gatekeeper is the landed Vampire Overlord, who changes into his winged form at half health (`TransformationComponent`). Medusa has landed.

## Where they appear

Proposed room tags (`scenes/world/tags/rooms/`; today `graves`, `crypt` and `caverns`):

| Tag | Rooms |
| --- | --- |
| `water` | Junction, sewer vault, cistern hall, outfall chamber, sunken shrine, lake cavern, baptistry |
| `shrine` | Chapel, side chapel, baptistry, reliquary, ruined shrine, sunken shrine, temple hall |
| `ruins` | Ruins, ruined shrine, temple hall, in every realm from the Garrison's third floor |
| `stores` | Storage, partitioned stores and depots, kitchen, root cellar |
| `roots` | Root cellar, root passage |

What each floor adds; ◆ prefers a motif, and a tag names the rooms a monster prefers. The landed casts per floor are in [realm content](../realm-content.md#realm-by-realm).

| Floor | Garrison | Prison | Sewer | Mines | Cathedral |
| --- | --- | --- | --- | --- | --- |
| 1 | Rats prefer `stores` | — | — | Gnome mobs and lords ◆ `worked`; leprechauns | Wraiths in `crypt`; cultists; gargoyles in `shrine` |
| 2 | — | Floating eyes; ghost pairs in `graves` and `crypt` | Gas spores | Gnome king ◆ `worked` | The reliquary; phantoms |
| 3 | Spiderlings ◆ `decay`; ghoul and zombie ◆ `undead` | Leprechauns visit | Aquators ◆ `flooded`, in `water`; giant rats in the rat king's nest | Black ants and yellow lights ◆ `crystals`; piercers in `caverns` | Imps; vampire bats ◆ `vampire` |
| 4 | Brood mother ◆ `decay`; mummies in `graves` and `crypt` ◆ `undead` | — | Lichens ◆ `moss` | The ant queen; rattlesnakes in `ruins` | Horned demons ◆ `hellfire`; ancient mummies in `crypt` |
| 5 | — | — | Living roots ◆ `roots`, in `roots` | The troll | The Vampire Overlord |

Wanderers keep one placement from their first floor and return everywhere below: the floating eye and the ghost from the Prison, the gas spore from the Sewer, the leprechaun at home in the Mines with a low-weight visit in the Prison; each special is at most one a floor. A ghost prefers `graves` and `crypt` wherever they are built, so it gathers in the Cathedral's crypts as it returns (decision 4 covers the Garrison's graves).

## Capabilities

Each capability is a component, action, strategy or data on the monsters that use it; shared AI never names a monster. Flight, ambush, blink and transformation reuse the landed components.

| Capability | Users | Proposal |
| --- | --- | --- |
| Root | Lichen, tentacle, living roots | A harmful `rooted` condition that `SlowStatusComponent` maps to a speed factor of 0 (its validation allows only factors above 0 today): the hero cannot move or dodge but can attack, guard and use items. The held statuses lock every action, so they do not fit |
| Grasp | Tentacle, living roots | The erupt opener (`MonsterAttackAction` with `OpensAmbush`) roots the hero as a hold its source keeps (`BuffController.SetPersistentStatus`), with a squeeze over time, as the cube's engulf binds and digests. The source lets go when its poise breaks, it dies or a maximum hold runs out. No new action |
| Paralysis and bind | Floating eye, mummy | A harmful `paralyzed` condition held hard on the hero (`HeldStatusProfile`), like petrification; the eye's through `ContactRetaliationComponent` |
| Escalating chill | Ghost | `Buff.EscalatesTo`: reapplying an active buff replaces it with the next, chaining `slowed_1`–`slowed_3` into `frozen` |
| Door phasing | Ghost | A navigation layer whose gates stay open, chosen per monster through `NavigationComponent.Layer` as flyers choose the air layer, with door bodies left out of its collision mask |
| Drain | Wraith, vampire bat | A component on the attacker that heals it by a share of each hit it lands, listening to `AttackController.ContactDamaged` as `TheftComponent` does, once that event carries the amount |
| Confusion and blindness | Gas spore, yellow light, cultist | Payloads on the hero: `OnHitStatuses`, or a `GazeSpell` with a buff effect for the cultist's flash |
| Burst | Gas spore, yellow light | The fuse is the orb's one attack, a self-centred cast sourced as Environment, as traps are, so it reaches the hero; dying plays the same burst. It affects the hero only |
| Rust and sap | Aquator, rattlesnake | `StatModifierBuff`s with harmful conditions, so healing cures them: the scroll of weakness's `weakened` buff at a duration of seconds for the sap, the same class on Armor for rust |
| Gold theft | Leprechaun | `TheftComponent` takes gold as a `Gold` item, so carrying it, escaping and dropping it on death work as for stolen items |
| Ward allies | Cultist | `MonsterSpellAction` with `AllyTargetSelector` and `BuffSpellEffect`, as the captain's rally, casting an Armor `StatModifierBuff` that shows `iron_skin`. Its cooldown is at least its duration, and cultists join only some packs, so idle wards cost no per-frame ally scans |
| Call allies | Ant queen, brood mother, gnome king | `SummonSpell` with a `SummonProfile` each |
| Ambush openers | Piercer, gargoyle, mimic | `OpensAmbush` actions: the piercer's drop, its indicator marking the floor below; the gargoyle's dive from a statue disguise; the mimic's surprise chomp |
| Rise unless burned | Troll | `ReviveComponent`, skipping its revive when the killing blow is fire |
| Permanent invisibility | Phantom | The actor's Invisible setting, never dropped |

**Spawners.** Nests (`DestructibleNest`) and summoners (`SummonSpell`) both release a monster near their source, but their minions belong to different owners: a nest's to the floor (saved slots, never refilled, paying rewards, fighting on after the nest falls), a summoner's to its caster (unrewarded, unsaved, gone with it). They stay separate. When the first new nest (the reliquary) lands, it names its minions with a `SummonProfile` and shares one placement search with the summon spell and the blink's landing search, passing the nest's seeded per-slot stream; decide then whether nests should be placed by room, like packs.

## Balance and encounters

- **Packs:** each new pack is a `MonsterPack` in `scenes/levels/encounters/packs/`, listed in `encounter_catalog.tres`, with a matching archetype pack in `scripts/balance/params.py`; `simulate.py audit --only encounters` checks them.
- **Motif preference and the audit:** `PlacementProfile` gains the `Prefers` and `PreferWeight` the [world placement plan](world-placement-plan.md#types) designed. The audit keys each placement by its realm tag alone; it should evaluate placements over the atlas's floors as `PlacementProfile.Fits` does, so motif weighting shows in its numbers.
- **Summoners:** `derive` treats a monster's first damaging action as its primary attack, and the caster archetype prices homing darts and a heal. Derive from the game's `PrimaryOffense` instead, and price a summon as support: the summoned monster's threat times its `MaximumAlive`. This settles Medusa's hand-set threat and the summoned snake's off-target stats, and prices the ant queen, brood mother and gnome king.
- **Variants:** a tier is its own definition (archetype, `BalanceDepth`, threat) on its own scene, which instances the first tier's and overrides its material or scale; it keeps its own combat profile ([attack kits](monster-attack-kits-plan.md#family-tiers)).
- **Room tags:** a new tag is a `WorldTag` of kind `Room` and an entry in each room type's `Tags`; monsters prefer it through their spawn profile and never name a room type.
- **Mines:** the troll as gatekeeper on `mines_encounters.tres`, turning `HasGatekeeper` on.
- **Cathedral:** a `cathedral_encounters.tres` named as `cathedral.tres`'s `Encounters`, with the Vampire Overlord as gatekeeper, the reliquary and a `MimicChance`. Today the audit reports the Overlord far off target (threat 1 against 38), so his two forms need a `derive` pass and a gatekeeper fit for his hall first. Until then the Cathedral has no nests, gatekeeper or mimics.

## Art

- Built with the [Asset Studio](../../asset-studio/README.md) monster pipeline in the KayKit style, with the user's approval per monster, along the build path in the table above. Tripo is needed only for the gargoyle, aquator, piercer, living roots and the troll.
- Families share one look per rig: each tier is drawn over the family's first tier and changes gear, size, palette and one silhouette mark. Concepts stay empty-handed; tiers hold the game's own weapons on their hand slots.
- The living roots get a simple chain rig (erupt, grab, squeeze, sink), starting from the sewer tentacle's. The piercer, the orbs and the ghost animate by transform and shader (bob, sway, squash and stretch, a pulsing lid), with no skeleton, like the blobs.

## Next builds

The floating eye, the ghost and the wraith are built next, in parallel. None needs a Tripo generation, and none needs a new model pack in `params.py`. Each lands as its own PR with its scene, definition, combat profile, pack and tests in simulated time, and runs `derive` and `simulate.py audit`.

The three PRs share a few files. Each appends its own pack to `encounter_catalog.tres` and adds its own rows to the monster catalog. Each bumps `SaveGame.CurrentVersion`, so the later PRs bump it again when they merge. They leave this plan alone; it is updated as they land.

**Floating eye.**
- **Look and build:** a chunky eyeball with a heavy lid and a short fleshy stalk, procedural like the cube. It blinks, its pupil tracks the hero, and it bobs.
- **Behaviour:** fodder authored for depth 8 (the Prison). It flies on the air layer at a slow drift and keeps to the hero's path without attacking. Its combat profile has no attack; check that the monster validator and `MonsterActionRuntime` accept that.
- **Paralysis:** a `ContactRetaliationComponent` on its hurtbox applies a new `paralyzed` buff (2 s, `Harmful`) to whoever lands a direct melee hit. The player holds it through a hard `HeldStatusProfile` in `player.tscn`'s `AdditionalHolds`, with a look of its own and narrator lines.
- **Placement:** a `lone_floating_eye` pack placed in the Prison from floor 2 (weight 2, `AfterwardsWeight` 0.33), with `MaximumPerFloor` 1. It matches the model's lone fodder, as the nymph does, so the audit notes two Prison placements of that pack.
- **Balance:** with no damaging action, `derive` cannot set its threat; hand-set a low threat, as Medusa's is today.
- **Tests:** striking it in melee holds the hero for 2 s; a bolt or spell hit does not; it never attacks; it crosses water and pits.

**Ghost.**
- **Look and build:** a pale, translucent rounded sheet with two arm nubs and dark eye holes, procedural with no skeleton. It sways and bobs, and lunges for its touch. It reads apart from the wraith: pale and soft, never dark and hooded.
- **Behaviour:** fodder authored for depth 8. Its kit is one chilling touch whose payload escalates: `slowed_1`, `slowed_2`, `slowed_3`, then `frozen`, through `Buff.EscalatesTo`. Healing cures every step.
- **Door phasing:** a navigation layer with every gate open, chosen through `NavigationComponent.Layer`, with door bodies out of the ghost's collision mask. `Level` builds one `FloorNavigation` per layer. The walls stay solid.
- **Placement:** a `ghost_pair` pack placed in the Prison from floor 2 (weight 2, `AfterwardsWeight` 0.33). It fills the model's fodder pair, which the Prison lacks, and returns everywhere below. A `MonsterSpawnProfile` prefers `graves` and `crypt` with `OutsideHabitatWeight` 1, so the Prison, which has neither room, does not draw it less.
- **Tests:** a ghost passes a closed door that stops a walker, as a `ClearanceGrid` unit test plus one chase in game time; successive touches step the slow, then freeze; healing ends the chill.

**Wraith.**
- **Look and build:** the scripted kit recipe in `asset-studio/characters/undead/wraith/` (robe, belt, shackles) on a humanoid rig. It is posed afloat, with its legs lost in the robe and glowing eyes under the hood.
- **Behaviour:** standard, authored for depth 23 (the Cathedral). It flies on the air layer. Its kit is one draining touch: a drain component heals it by a share of each hit, listening to `AttackController.ContactDamaged` once that event carries the damage dealt.
- **Placement:** a `lone_wraith` pack (weight 2, the model's lone standard) and a `wraith_pair` from Cathedral floor 3 (weight 3, the standard pair), both with `AfterwardsWeight` 0.33. A spawn profile prefers `crypt`. Both fill gaps the audit reports in the Cathedral today.
- **Tests:** a hit it lands heals it by its share; it crosses a pit a walker cannot.

## Slices

Each slice lands playable and runs the checks in `AGENTS.md` and `simulate.py audit`. None adds floor generations per room tag: the catalog's weighting tests already cover preferences, and the floors the undead dweller test generates can count every dweller. Summon caps, rewards and cleanup are tested once, on `SummonSpell`.

1. **The next builds.** Floating eye, ghost and wraith, in parallel.
2. **Placements without new art.** The room tags; spawn profiles for rats, snakes, bats and Medusa (`shrine`); motif preference and the audit fix. Verify with floor fingerprints that only the intended floors change, then playtest Medusa on a generated Cathedral floor: her gaze indicator on decor and stairs, the turn-away window, and her snakes around doors and pillars.
3. **Balance for summoners.** Derive from `PrimaryOffense` and price summons.
4. **Variants.** Black ant, ant queen, giant rat, brood mother, lichen (root), rattlesnake (sap), vampire bat (drain).
5. **Gatekeepers.** The troll in the Mines, and the Vampire Overlord with the Cathedral's encounter profile.
6. **The Cathedral's cast.** Imp and horned demon with the `hellfire` motif from the [floor progression plan](floor-progression-plan.md#the-hellish-depths); cultist (ward), gargoyle, phantom, mummies and the reliquary with the shared spawner data.
7. **Sewer and Mines remainder.** Aquator (rust), living roots (grasp), the gnome family, leprechaun (gold theft) and piercer.
8. **The other orbs.** Gas spore and yellow light (bursts).

## Decided

1. **Confusion starts in the Sewer** (2026-11-30), with the gas spores; bats do not confuse.
2. **Set aside for now** (2026-11-30): the magma blob, blue jelly, hell hound and golem tiers. The `hellfire` floors still want a lava monster of their own design.
3. **Motifs are preferences** (2026-11-30): packs weigh their motif's floors up instead of requiring them.
4. **The ant queen is a lone elite** (2026-11-30) who calls soldier ants. The Mines themselves are the ant hill; there is no ant hill nest.
5. **Gatekeepers** (2026-11-30): the troll for the Mines and the Vampire Overlord for the Cathedral. The umber hulk and the lich are out, and with them burrow and the confusing gaze.
6. **The next builds** (2026-11-30): the floating eye, the ghost (in the Prison first, wherever graves are built) and the Cathedral's wraith.

## Open decisions

1. **Families that span realms.** The mummy (Garrison and Cathedral) and the gas spore (Sewer to Cathedral) need a definition per tier. Alternative: keep each to one realm.
2. **The other wanderers.** The gas spore and the leprechaun, each at most one a floor.
3. **Grasper discovery.** Whether the trap discovery roll can reveal hidden graspers, piercers and mimics early, as it does traps.
4. **Ghosts in the Garrison's graves.** Ghosts return below the Prison, but the graveyard is the Garrison's. Placing them there means a Garrison placement on `undead` floors, above their authored depth and outside the balance model's Prison-first fodder packs.
5. **Drain flavor.** Rogue's wraith drains experience; draining health (proposed) fits the experience pacing model.
