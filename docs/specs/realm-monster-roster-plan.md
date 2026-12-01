# Realm monster roster

Status: partly implemented; revised 2026-11-30 for the world atlas. The [monster catalog](../monster-catalog/README.md) lists the landed casts, [monster design and authoring](../monster-authoring-design.md) their capabilities, [level design](../level-design.md#encounters) their encounters and the [balance model](../balance-model.md) their strength; each monster's attacks are in the [attack kits](monster-attack-kits-plan.md). This plan keeps the remaining casts, capabilities and decisions. It authorizes design, not implementation; building a monster's art needs the user's approval, since Tripo generations cost credits.

## Goals

- Each realm gets a cast of classic roguelike monsters (Rogue, NetHack) that reads at a glance in the KayKit style: chunky silhouettes, big heads, simple shapes. No complex anatomies (dragons, centaurs, griffins).
- **Variety from variants first.** Like the skeletons, orcs, spiders, rats and blobs, a landed monster grows a family: a stronger recolor, a larger tier, one new capability. New models go mainly to the Cathedral, whose cast is still missing.
- **No monster is locked to one realm.** Every pack returns below its realm, and the [world atlas](world-placement-plan.md) lets a pack also follow a motif, prefer a kind of room or wander through several realms.
- Each realm still introduces a recognizable cast, something new on most floors, as the [realm arc](../realms-and-monster-design.md#the-realm-arc) describes, and ends on a gatekeeper with a signature mechanic.
- **Threats the hero plans for.** Monsters poison, confuse, blind, chill, burn and hold the hero, steal, call offspring, come in packs and support each other, and each realm adds threats of its own, so which weapons, spells and potions to carry changes from realm to realm.

Non-goals: depth-scaled stats (every monster keeps the fixed strength the balance model derives for it) and realms beyond the fifth.

## How a monster finds its floors

Every pack is a `MonsterPack` in the [encounter catalog](../../scenes/levels/encounters/encounter_catalog.tres) with one `PlacementProfile` per place it belongs to:

| Kind | Placement | Below its window | Today |
| --- | --- | --- | --- |
| **Realm cast** | The realm's tag, a floor window, a weight, `AfterwardsWeight` 0.33 | Returns on every deeper floor, together at most `ReturningShare` (a quarter) of a floor's draws | Every landed pack |
| **Motif-bound** | The realm's tag and a motif, required today (`Requires`) or preferred (decision 1) | Returns on deeper floors carrying the motif | None |
| **Room dweller** | Any placement, plus a `MonsterSpawnProfile` with `PreferredRoomTags` and a low `OutsideHabitatWeight` | As its placement | Zombies and ghouls (`graves`, `crypt`), soldier ants (`caverns`) |
| **Wanderer** | One low-weight placement in each of several realms, usually with `MaximumPerFloor` 1 | Returns from each | Bats (Prison and Mines) |

Fixed strength sets two rules:

- **Drifting down is safe, drifting up is not.** The budget prices a monster by its threat at the floor's depth, so a shallow monster on a deep floor is cheap filler, while a deep one on a shallow floor eats the budget and outclasses the hero. A family that spans tiers gets a definition per tier, as the sewer rat's scene instances the plague rat's with a definition of its own.
- **A wanderer's danger is its trick, not its stats.** Thieves and the floating eye hurt by what they do, so one definition, authored for the first realm it appears in, serves every realm. A wanderer whose trick deals damage needs a definition per tier.

## Threat variety

Every threat is a status payload on an attack, a spell or a passive reaction, or a way a group fights. Healing cures every affliction ([status conditions](../stats-and-itemization.md#buffs-and-status-conditions)). Confusion and blindness apply to the hero only, through the conditions, `ConfusionComponent` and blindness overlay the bad potions already use; monsters are never confused or blinded. A monster's blinding or confusion lasts seconds, not a potion's minutes.

| Threat | Garrison | Prison | Sewer | Mines | Cathedral | The hero's answer |
| --- | --- | --- | --- | --- | --- | --- |
| Poison | Rat and spider venom | — | Snake venom, slime pools, the cube's digestion | — | — | Armor does not stop venom: kill swarmers fast with sweeps and area spells |
| Confusion | — | — | *Gas spores* | *Umber hulk's gaze (decision 4)* | — | Kill spores at range; keep away from pits and water while confused |
| Blindness | — | — | — | *Yellow lights* | *Cultists' flash*, *yellow lights* | Kill lights at range; turn away from a cultist's flash |
| Chill and freeze | — | — | — | — | *Ghosts' chill*, Vampire Overlord's frost nova | Break off before the chill freezes; keep out of the nova's ring |
| Burn | Skeleton mage's fireball | — | — | — | *Horned demon's fire stomp* | Dodge the cone and the ring |
| Hold | Web | *Floating eye's paralysis* | Goo bind, *lichen's root*, *roots' grasp* | — | Petrification, *mummies' bind* | Dodge the tell; spells and bolts against what punishes melee; blunt weapons break a grasper's poise |
| Armor and attributes | — | — | Acid burn, *aquator's rust* | *Rattlesnake's sap* | *Wraith and vampire bat drain* | Kill them first; armor swaps |
| Theft | — | Nymph, *leprechaun* | — | *Leprechaun* | — | Kill thieves first, at range |
| Offspring | Bone nests, *brood mother* | Bat roosts | Slime vats | *Ant queen*, *gnome king*, *ant hill* | Medusa's snakes, *reliquary* | Kill the source; area spells for what it already called |
| Support | Skeleton mage heals | Shaman heals, captain rallies | — | — | *Cultists ward* | Focus and interrupt the supporter |
| Packs | Rat hordes, skeleton warbands | Orc warbands, bat swarms | Rat hordes, blob trios | *Gnome mobs*, ant pairs | *Imp flocks* | Sweeps, area spells, chokepoints |
| Ambush | — | Mimics | Snakes, tentacles | *Piercers* | *Gargoyles*, *phantoms* | Read the tells, test chests |

Each realm adds threats the one above lacked, and returning monsters keep the earlier ones in play: the Prison theft and paralysis; the Sewer acid, rust, roots and confusion; the Mines blindness, strength sap and called allies; the Cathedral petrification, drain, chill, burning and warding.

## Proposed monsters

*Italics* everywhere in this plan mark proposed monsters. Build: a **variant** reuses a landed model (recolor, rescale, a swapped part) and needs no generation; a **kit** has a scripted kit recipe in `asset-studio/characters/`; a **concept** has approved reference art; **Tripo** needs a generation.

| Monster | Classic source | Archetype | Identity | Build |
| --- | --- | --- | --- | --- |
| Black ant | NetHack soldier ant | Standard | The soldier ant's darker, heavier-plated tier | Variant: soldier ant |
| Ant queen | — | Caster | Twice the size, slow, swollen abdomen; calls soldier ants | Variant: soldier ant |
| Giant rat | Rogue, NetHack | Brute | A hero-sized rat that leads a horde | Variant: plague rat |
| Brood mother | — | Caster | A larger, slower giant spider with an egg sac; calls spiderlings | Variant: giant spider |
| Lichen | NetHack `F` | Fodder | Fuzzy green fungus whose touch roots the hero | Variant: acid blob |
| Rattlesnake | Rogue `R` | Swarmer | A sandy snake; a rattle warns, the venom saps strength | Variant: snake |
| Vampire bat | NetHack | Swarmer | The giant bat in black and red; a draining bite | Variant: giant bat |
| Floating eye | NetHack | Fodder | Hovers and never attacks; whoever strikes it in melee is paralyzed | Procedural orb |
| Gas spore | NetHack | Fodder | The eye's grey-green twin; bursts into confusing spores | Variant: floating eye |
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
| Wraith | Rogue `W` | Standard | Floats over chasms and low obstacles; a draining touch | Kit |
| Ghost | NetHack | Fodder | Drifts through closed doors; a chilling touch; haunts crypts | Variant: wraith |
| Phantom | Rogue `P` | Standard | Always invisible but for a shimmer, its footsteps and its hits | Variant: wraith |

Medusa has landed. The gatekeepers are decision 4.

## Where they appear

Proposed room tags (`scenes/world/tags/rooms/`; today `graves`, `crypt` and `caverns`):

| Tag | Rooms |
| --- | --- |
| `water` | Junction, sewer vault, cistern hall, outfall chamber, sunken shrine, lake cavern, baptistry |
| `shrine` | Chapel, side chapel, baptistry, reliquary, ruined shrine, sunken shrine, temple hall |
| `ruins` | Ruins, ruined shrine, temple hall, in every realm from the Garrison's third floor |
| `stores` | Storage, partitioned stores and depots, kitchen, root cellar |
| `roots` | Root cellar, root passage |

What each floor adds; ◆ follows a motif, and a tag names the rooms a monster prefers. The landed casts per floor are in [realm content](../realm-content.md#realm-by-realm).

| Floor | Garrison | Prison | Sewer | Mines | Cathedral |
| --- | --- | --- | --- | --- | --- |
| 1 | Rats prefer `stores` | — | — | Gnome mobs and lords ◆ `worked`; leprechauns | Cultists; gargoyles in `shrine`; ghosts |
| 2 | — | Floating eyes begin to wander | Gas spores begin to wander | Gnome king ◆ `worked`; the ant hill (decision 2) | The reliquary; wraiths; phantoms |
| 3 | Spiderlings ◆ `decay`; ghoul and zombie ◆ `undead` (decision 1) | Leprechauns visit | Aquators ◆ `flooded`, in `water`; giant rats in the rat king's nest | Black ants and yellow lights ◆ `crystals`; piercers in `caverns` | Imps; vampire bats ◆ `vampire` |
| 4 | Brood mother ◆ `decay`; mummies in `graves` and `crypt` ◆ `undead` | — | Lichens ◆ `moss` | The ant queen; rattlesnakes in `ruins` | Horned demons ◆ `hellfire`; ancient mummies in `crypt` |
| 5 | — | — | Living roots ◆ `roots`, in `roots` | The gatekeeper | The gatekeeper |

Wanderers keep one placement per realm from their first floor down: the floating eye from the Prison, the gas spore from the Sewer, the leprechaun at home in the Mines with low-weight visits in the Prison and the Cathedral, each at most one a floor.

## Capabilities

Each capability is a component, action, strategy or data on the monsters that use it; shared AI never names a monster. Flight, ambush and blink reuse the landed components.

| Capability | Users | Proposal |
| --- | --- | --- |
| Root | Lichen, living roots | A harmful `rooted` condition that `SlowStatusComponent` maps to a speed factor of 0 (its validation allows only factors above 0 today): the hero cannot move or dodge but can attack, guard and use items. The held statuses lock every action, so they do not fit |
| Grasp | Living roots | The erupt opener (`MonsterAttackAction` with `OpensAmbush`, as the tentacle's) roots the hero as a hold its source keeps (`BuffController.SetPersistentStatus`), with a squeeze over time, as the cube's engulf binds and digests. The source lets go when its poise breaks, it dies or a maximum hold runs out. No new action |
| Bind and paralysis | Mummy, floating eye | Hard held statuses like petrification; the eye's through `ContactRetaliationComponent` |
| Escalating chill | Ghost | `Buff.EscalatesTo`: reapplying an active buff replaces it with the next, chaining `slowed_1`–`slowed_3` into `frozen` |
| Confusion and blindness | Gas spore, yellow light, cultist, umber hulk | Payloads on the hero: `OnHitStatuses`, or a `GazeSpell` with a buff effect for the cultist's flash and the hulk's gaze |
| Burst | Gas spore, yellow light | The fuse is the orb's one attack, a self-centred cast sourced as Environment, as traps are, so it reaches the hero; dying plays the same burst. It affects the hero only |
| Rust and sap | Aquator, rattlesnake | `StatModifierBuff`s with harmful conditions, so healing cures them: the scroll of weakness's `weakened` buff at a duration of seconds for the sap, the same class on Armor for rust |
| Drain | Wraith, vampire bat | A component on the attacker that heals it by a share of each hit it lands, listening to `AttackController.ContactDamaged` as `TheftComponent` does, once that event carries the amount |
| Gold theft | Leprechaun | `TheftComponent` takes gold as a `Gold` item, so carrying it, escaping and dropping it on death work as for stolen items |
| Ward allies | Cultist | `MonsterSpellAction` with `AllyTargetSelector` and `BuffSpellEffect`, as the captain's rally, casting an Armor `StatModifierBuff` that shows `iron_skin`. Its cooldown is at least its duration, and cultists join only some packs, so idle wards cost no per-frame ally scans |
| Call allies | Ant queen, brood mother, gnome king, lich | `SummonSpell` with a `SummonProfile` each |
| Ambush openers | Piercer, gargoyle | `OpensAmbush` actions: the piercer's drop, its indicator marking the floor below, and the gargoyle's dive from a statue disguise |
| Door phasing | Ghost | A navigation layer whose gates stay open, chosen per monster through `NavigationComponent.Layer` as flyers choose the air layer, with door bodies left out of its collision mask |
| Permanent invisibility | Phantom | The actor's Invisible setting, never dropped |
| Burrow, confusing gaze | Umber hulk | Only if decision 4 picks it: burrow extends `MonsterBlinkAction` (departure, a concealed transit with `EnemyBase.IsConcealed`, arrival), and the gaze is a `GazeSpell` with confusion |

**Spawners.** Nests (`DestructibleNest`) and summoners (`SummonSpell`) both release a monster near their source, but their minions belong to different owners: a nest's to the floor (saved slots, never refilled, paying rewards, fighting on after the nest falls), a summoner's to its caster (unrewarded, unsaved, gone with it). They stay separate. When the first new nest (the ant hill or the reliquary) lands, it names its minions with a `SummonProfile` and shares one placement search with the summon spell and the blink's landing search, passing the nest's seeded per-slot stream; decide then whether nests should be placed by room, like packs.

## Balance and encounters

- **Packs:** each new pack is a `MonsterPack` in `scenes/levels/encounters/packs/`, listed in `encounter_catalog.tres`, with a matching archetype pack in `scripts/balance/params.py`; `simulate.py audit --only encounters` checks them.
- **The audit and motifs:** the audit keys each placement by its realm tag alone, so a realm-and-motif placement is checked as if it spawned on every floor of its window. Evaluate placements over the atlas's floors as `PlacementProfile.Fits` does before the first motif-bound pack lands.
- **Summoners:** `derive` treats a monster's first damaging action as its primary attack, and the caster archetype prices homing darts and a heal. Derive from the game's `PrimaryOffense` instead, and price a summon as support: the summoned monster's threat times its `MaximumAlive`. This settles Medusa's hand-set threat and the summoned snake's off-target stats, and prices the ant queen, brood mother and gnome king.
- **Variants:** a tier is its own definition (archetype, `BalanceDepth`, threat) on its own scene, which instances the first tier's and overrides its material or scale; it keeps its own combat profile ([attack kits](monster-attack-kits-plan.md#family-tiers)).
- **Room tags:** a new tag is a `WorldTag` of kind `Room` and an entry in each room type's `Tags`; monsters prefer it through their spawn profile and never name a room type.
- **Mines and Cathedral:** the Mines' gatekeeper and the ant hill on `mines_encounters.tres` (turning `HasGatekeeper` on); a `cathedral_encounters.tres` named as `cathedral.tres`'s `Encounters`, with its gatekeeper, the reliquary and a `MimicChance`. Until then the Cathedral has no nests, gatekeeper or mimics.

## Art

- Built with the [Asset Studio](../../asset-studio/README.md) monster pipeline in the KayKit style, with the user's approval per monster, along the build path in the table above. Tripo is needed only for the gargoyle, aquator, piercer and living roots, and the umber hulk if chosen.
- Families share one look per rig: each tier is drawn over the family's first tier and changes gear, size, palette and one silhouette mark. Concepts stay empty-handed; tiers hold the game's own weapons on their hand slots.
- The living roots get a simple chain rig (erupt, grab, squeeze, sink), starting from the sewer tentacle's. The piercer and the orbs animate by transform and shader (squash and stretch, wobble, a pulsing lid), with no skeleton, like the blobs.

## Slices

Each slice lands playable and runs the checks in `AGENTS.md` and `simulate.py audit`. None adds floor generations per room tag: the catalog's weighting tests already cover preferences, and the floors the undead dweller test generates can count every dweller. Door phasing is a `ClearanceGrid` test; summon caps, rewards and cleanup are tested once, on `SummonSpell`.

1. **Placements without new art.** The room tags; spawn profiles for rats, snakes, bats and Medusa (`shrine`); motif binding per decision 1, with the audit fix. Verify with floor fingerprints that only the intended floors change, then playtest Medusa on a generated Cathedral floor: her gaze indicator on decor and stairs, the turn-away window, and her snakes around doors and pillars.
2. **Balance for summoners.** Derive from `PrimaryOffense` and price summons.
3. **Variants.** Black ant, ant queen, giant rat, brood mother, lichen (root), rattlesnake (sap), vampire bat (drain).
4. **The Cathedral's hellish cast.** Imp and horned demon, with the `hellfire` motif from the [floor progression plan](floor-progression-plan.md#the-hellish-depths).
5. **The Cathedral's temple cast.** Cultist (ward), gargoyle, wraith, ghost (chill, door phasing), phantom, mummies, the reliquary with the shared spawner data, and the gatekeeper.
6. **Sewer and Mines remainder.** Aquator (rust), living roots (grasp), the gnome family, leprechaun (gold theft), piercer, the ant hill and the Mines' gatekeeper.
7. **The orbs.** Floating eye (paralysis), gas spore and yellow light (bursts).

## Decided

1. **Confusion starts in the Sewer** (2026-11-30), with the gas spores; bats do not confuse.
2. **Set aside for now** (2026-11-30): the magma blob, blue jelly, hell hound and golem tiers. The `hellfire` floors still want a lava monster of their own design.

## Open decisions

1. **Requiring or preferring motifs.** Binding the undead and spider packs to `undead` and `decay` (`Requires`) themes those floors but leaves floors without the motif with fewer zombies and spiders. Recommended: a soft preference instead, the `Prefers` and `PreferWeight` the [world placement plan](world-placement-plan.md#open-decisions) designed and deferred to this work, so packs gather on their motif's floors without vanishing elsewhere.
2. **The ant queen: elite or nest.** A lone elite from Mines 4 who calls soldier ants (recommended), or the heart of the ant hill nest on Mines 2, where destroying her stops the calls.
3. **Families that span realms.** The mummy (Garrison and Cathedral) and the gas spore (Sewer to Cathedral) need a definition per tier. Alternative: keep each to one realm.
4. **Gatekeepers.** The Mines: the troll (recommended: approved concept, no new capabilities) or the umber hulk (burrow and a confusing gaze, a generation). The Cathedral: the Vampire Overlord, whom the [realm arc](../realms-and-monster-design.md#the-realm-arc) makes the Anchor's guardian ([floor progression](floor-progression-plan.md#open-decisions) recommends him), or a lich who calls skeletons.
5. **Which wanderers.** The floating eye, gas spore and leprechaun, each at most one a floor. The eye's paralysis is the harshest; 2 s matches petrification.
6. **Grasper discovery.** Whether the trap discovery roll can reveal hidden graspers, piercers and mimics early, as it does traps.
7. **Drain flavor.** Rogue's wraith drains experience; draining health (proposed) fits the experience pacing model.
