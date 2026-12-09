# Realm monster roster

Status: partly implemented; revised 2026-12-09 with today's casts, late-game hordes and new proposals. The [monster catalog](../monster-catalog/README.md) lists the landed casts, [monster design and authoring](../monster-authoring-design.md) their capabilities, [level design](../level-design.md#encounters) their encounters and the [balance model](../balance-model.md) their strength; each monster's attacks are in the [attack kits](monster-attack-kits-plan.md). This plan keeps the remaining casts, capabilities and decisions. It authorizes design, not implementation; building a monster's art needs the user's approval, since Tripo generations cost credits.

## Goals

- Each realm gets a cast of classic roguelike monsters (Rogue, NetHack) that reads at a glance in the KayKit style: chunky silhouettes, big heads, simple shapes. No complex anatomies (dragons, centaurs, griffins).
- **Variety from variants first.** Like the skeletons, orcs, spiders, rats and blobs, a landed monster grows a family: a stronger recolor, a larger tier, one new capability. New models go mainly to the Cathedral and the Sanctum, whose casts are the thinnest.
- **Every realm fields every role.** Each realm's own cast covers fodder, swarmers, standards, a brute, a shooter and a caster, so a floor mixes bodies to sweep with monsters to focus.
- **Late realms fight in hordes.** The Cathedral and the Sanctum bring the run's largest packs, each with a member worth focusing (a ward, a shooter, a brute), so the hero keeps switching between sweeping and focusing.
- **No monster is locked to one realm.** Every pack returns below its realm, and the [world atlas](world-placement-plan.md) lets a pack also prefer a motif or a kind of room, or wander through several realms.
- Each realm still introduces a recognizable cast, something new on most floors, as the [realm arc](../realms-and-monster-design.md#the-realm-arc) describes, and ends on a gatekeeper with a signature mechanic.
- **Threats the hero plans for.** Monsters poison, confuse, blind, chill, burn and hold the hero, steal, call offspring, come in packs and support each other, and each realm adds threats of its own, so which weapons, spells and potions to carry changes from realm to realm.

Non-goals: depth-scaled stats (every monster keeps the fixed strength the balance model derives for it) and realms beyond the Sanctum.

## Today's casts

The [monster catalog](../monster-catalog/README.md) lists each landed monster and its packs. By archetype, each realm's own cast (returning monsters aside) is:

| Realm | Fodder | Swarmer | Standard | Brute | Shooter | Caster | Gatekeeper | Nest |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Garrison 1–5 | Skeleton Minion | Plague Rat, Spiderling | Skeleton Warrior, Ghoul, Giant Spider | Zombie Walker | Skeleton Crossbowman | Skeleton Mage | Forsaken Warden | Bone nest |
| Prison 6–10 | Nymph, Ghost | Giant Bat | Orc Warrior | Orc Captain, Mimic | Orc Spearman | Orc Shaman | Minotaur | Bat roost |
| Sewer 11–15 | Acid Blob | Sewer Rat, Snake | Sewer Tentacle | — | Spitting Slime | — | Gelatinous Cube | Slime vat |
| Mines 16–20 | — | Soldier Ant, Giant Bat, Snake | Kobold | Troll, Kobold Foreman | — | Kobold Shaman | Stone Golem | Bat roost |
| Cathedral 21–23 | — | — | Wraith | — | Vigil Eye | Medusa, Evil Sorceress | Vampire Overlord | — |
| Sanctum 24–25 | — | Imp | Succubus | — | — | — | Horned Demon | — |

Mimics wait in chests from the Prison to the Mines. The largest packs hold five monsters down to the Mines (rat hordes, spider swarms, bat flocks), but the Cathedral's hold two and the Sanctum's three. The gaps:

- **Sewer:** no brute and no caster.
- **Mines:** no fodder and no shooter.
- **Cathedral:** no fodder, swarmer or brute, and no nest or mimic.
- **Sanctum:** only imps and succubi, and no nest or mimic. Returning monsters fill most of its budget.

## How a monster finds its floors

Every pack is a `MonsterPack` in the [encounter catalog](../../scenes/levels/encounters/encounter_catalog.tres) with one `PlacementProfile` per place it belongs to:

| Kind | Placement | Below its window | Today |
| --- | --- | --- | --- |
| **Realm cast** | The realm's tag, a floor window, a weight, `AfterwardsWeight` 0.33 | Returns on every deeper floor, together at most `ReturningShare` (a quarter) of a floor's draws | Every landed pack |
| **Motif-preferring** | A realm placement that weighs floors carrying a motif up (`Prefers`, `PreferWeight`, to add) | As its placement | None |
| **Room dweller** | Any placement, plus a `MonsterSpawnProfile` with `PreferredRoomTags`; the pack's `Residence` says whether it prefers those rooms or lives only in them ([level design](../level-design.md#encounters)) | As its placement | Prefer: rats (`stores`), spider broods (`ruins`), ghosts (`graves`, `crypt`), wraiths (`crypt`), soldier ants (`caverns`). Reside: zombies and ghouls (`graves`, `crypt`), spider swarms and giant spiders (`ruins`) |
| **Wanderer** | A low-weight placement, usually with `MaximumPerFloor` 1, that its returning share carries through every realm below | Returns everywhere below | None yet; bats and snakes have a placement in each realm they fly or crawl through |

Fixed strength sets two rules:

- **Drifting down is safe, drifting up is not.** The budget prices a monster by its threat at the floor's depth, so a shallow monster on a deep floor is cheap filler, while a deep one on a shallow floor eats the budget and outclasses the hero. A family that spans tiers gets a definition per tier, as the sewer rat's scene instances the plague rat's with a definition of its own.
- **A wanderer's danger is its trick, not its stats.** Thieves and the ghost hurt by what they do, so one definition, authored for the first realm it appears in, serves every realm. A wanderer whose trick deals damage needs a definition per tier.

## Threat variety

Every threat is a status payload on an attack, a spell or a passive reaction, or a way a group fights. Afflictions end with time or a cure ([status conditions](../stats-and-itemization.md#buffs-and-status-conditions)). Confusion and blindness apply to the hero only, through the conditions, `ConfusionComponent` and blindness overlay the bad potions already use; monsters are never confused or blinded. A monster's blinding or confusion lasts seconds, not a potion's minutes.

| Threat | Garrison | Prison | Sewer | Mines | Cathedral and Sanctum | The hero's answer |
| --- | --- | --- | --- | --- | --- | --- |
| Poison | Rat and spider venom | — | Snake venom, slime pools, the cube's digestion | — | — | Armor does not stop venom: kill swarmers fast with sweeps and area spells |
| Confusion | — | — | *Gas spores* | — | — | Kill spores at range; keep away from pits and water while confused |
| Blindness | — | — | — | *Yellow lights* | *Cultists' flash*, *yellow lights* | Kill lights at range; turn away from a cultist's flash |
| Chill and freeze | — | Ghosts' chill | — | — | Vampire Overlord's frost nova | Break off while chilled; keep out of the nova's ring |
| Burn | Skeleton mage's fireball | — | — | — | The Horned Demon's burning cleave, the Overlord's fireball, *fiends' cleaves, fire elementals, burning skulls* | Dodge the cone and the ring |
| Hold | Web | — | Goo bind, *lichen's root*, *the tentacle's grasp* | — | Petrification, the Vigil Eye's paralysis, *mummies' bind* | Dodge the tell; spells and bolts against what punishes melee; blunt weapons break a grasper's poise |
| Armor and attributes | — | — | Acid burn, *aquator's rust* | *Rattlesnake's sap* | Wraith drain, *vampire bat drain* | Kill them first; armor swaps |
| Theft | — | Nymph, *leprechaun* | — | *Leprechaun* | — | Kill thieves first, at range |
| Offspring | Bone nests, *brood mother* | Bat roosts | Slime vats, *wererat* | *Ant queen* | Medusa's snakes, the Horned Demon's imps, *reliquary*, *brimstone rift* | Kill the source; area spells for what it already called |
| Support | Skeleton mage heals | Shaman hastes, captain rallies | — | — | *Cultists ward* | Focus and interrupt the supporter |
| Packs | Rat hordes, skeleton warbands | Orc warbands, bat swarms, ghost pairs, *goblin rabbles* | Rat hordes, blob trios | Kobold bands, ant pairs | Imp flocks, *vampire bat swarms*, *zealot mobs*, *manes hordes* | Sweeps, area spells, chokepoints; focus the member that wards, shoots or leads |
| Ambush | — | Mimics | Snakes, tentacles | *Piercers* | *Gargoyles*, *phantoms* | Read the tells, test chests |

Each realm adds threats the one above lacked, and returning monsters keep the earlier ones in play: the Prison theft and chill; the Sewer acid, rust, grasping and confusion; the Mines blindness, strength sap and called allies; the Cathedral and the Sanctum petrification, paralysis, drain, burning and warding.

## Proposed monsters

*Italics* everywhere in this plan mark proposed monsters. Build: a **variant** reuses a landed model (recolor, rescale, a swapped part) and needs no generation; **procedural** is built as Studio objects like the Gelatinous Cube (`asset-studio/items/creatures.py`); a **kit** has a scripted kit recipe in `asset-studio/characters/`; a **concept** has approved reference art; **Tripo** needs a generation.

| Monster | Classic source | Archetype | Identity | Build |
| --- | --- | --- | --- | --- |
| Black ant | NetHack soldier ant | Standard | The soldier ant's darker, heavier-plated tier | Variant: soldier ant |
| Ant queen | — | Caster | A lone elite, twice the size, with a swollen abdomen; calls soldier ants | Variant: soldier ant |
| Giant rat | Rogue, NetHack | Brute | A hero-sized rat that leads a horde | Variant: plague rat |
| Brood mother | — | Caster | A larger, slower giant spider with an egg sac; calls spiderlings | Variant: giant spider |
| Lichen | NetHack `F` | Fodder | Fuzzy green fungus whose touch roots the hero | Variant: acid blob |
| Rattlesnake | Rogue `R` | Swarmer | A sandy snake; a rattle warns, the venom saps strength | Variant: snake |
| Vampire bat | NetHack | Swarmer | The giant bat in black and red; a draining bite | Variant: giant bat |
| Gas spore | NetHack | Fodder | The Vigil Eye's grey-green twin; bursts into confusing spores | Variant: Vigil Eye |
| Yellow light | NetHack | Fodder | A glowing orb that bursts into a blinding flash | Variant: Vigil Eye |
| Leprechaun | Rogue `L` | Fodder | Darts in, steals gold and blinks away; killing it first drops the gold | Variant: a kobold tier |
| Mummy, ancient mummy | NetHack | Brute | Slow, in loose wraps; its grab binds the hero. The ancient tier is the Cathedral's | Kit |
| Aquator | Rogue `A` | Standard | Shambles out of the water; its touch rusts armor | Concept, Tripo |
| Piercer | NetHack | Standard | Clings to cavern ceilings, drops on whoever walks beneath, then crawls | Concept, Tripo |
| Cultist | NetHack aligned priest | Caster | The temple's fallen faithful: a blinding flash, a ward on nearby allies | Concept (dark wizard) |
| Gargoyle | NetHack | Brute | Waits as a statue in shrines, then dives and flies; stone skin | Tripo |
| Phantom | Rogue `P` | Standard | Always invisible but for a shimmer, its footsteps and its hits | Variant: wraith |
| Goblin | Rogue, NetHack | Swarmer | The orcs' small, cowardly kin in rabbles of five or six; they scatter once half have fallen | Variant: orc warrior, smaller |
| Wererat | NetHack | Caster | A hunched rat-man in rags: calls sewer rats to its side and slips away behind them | Concept, Tripo |
| Kobold slinger | NetHack kobolds | Shooter | A kobold that keeps its distance slinging stones | Variant: kobold |
| Zealot | NetHack aligned priest's flock | Fodder | The temple's frenzied lay faithful, in mobs of five or six that a cultist wards | Variant: cultist |
| Fiend | NetHack major demons | Brute | The Horned Demon's kin at a brute's size: a burning greatsword cleave, no imps | Variant: Horned Demon, smaller and recolored |
| Manes | NetHack | Fodder | Squat, wingless lesser demons that come in hordes of six to eight and claw | Variant: imp, without wings |
| Fire elemental | NetHack | Standard | A walking column of flame that sets whatever it touches burning; the Sanctum's lava monster | Procedural, like the blobs |
| Burning skull | — | Shooter | A flaming skull that hovers on the air grid and spits fire bolts | Procedural on the KayKit skull |
| Infernal priestess | — | Caster | The Evil Sorceress's Sanctum tier: fireballs, and Haste on nearby demons | Variant: Evil Sorceress |

Every gatekeeper has landed, the Cathedral's Vampire Overlord changing into his winged form at half health (`TransformationComponent`).

With them every realm fields every role: the Sewer gains a brute (giant rat) and a caster (wererat), the Mines fodder (yellow lights, gas spores) and a shooter (kobold slinger), the Cathedral fodder (zealots), swarmers (vampire bats) and brutes (gargoyles, ancient mummies), and the Sanctum fodder (manes), a brute (fiend), a standard (fire elemental), a shooter (burning skull) and a caster (infernal priestess).

## Where they appear

Proposed room tags (`scenes/world/tags/rooms/`; today `graves`, `crypt`, `caverns`, and `ruins` and `stores`, which the [encounter pacing plan](encounter-pacing-plan.md) added with the rats' and spiders' profiles):

| Tag | Rooms |
| --- | --- |
| `water` | Junction, sewer vault, cistern hall, outfall chamber, sunken shrine, lake cavern, baptistry |
| `shrine` | Chapel, side chapel, baptistry, reliquary, ruined shrine, sunken shrine, temple hall |

What each floor would add; ◆ prefers a motif, and a tag names the rooms a monster prefers. The landed casts per floor are in [realm content](../realm-content.md#realm-by-realm).

| Floor | Garrison | Prison | Sewer | Mines | Cathedral | Sanctum |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | — | — | — | Leprechauns; kobold slingers | Cultists; gargoyles in `shrine` | Manes hordes; fiends; burning skulls; the brimstone rift (nest) |
| 2 | — | Goblin rabbles | Gas spores; wererats | — | The reliquary; phantoms; zealot mobs with a cultist | Fire elementals; infernal priestesses |
| 3 | — | Leprechauns visit | Aquators ◆ `flooded`, in `water`; giant rats in the rat king's nest | Black ants and yellow lights ◆ `crystals`; piercers in `caverns` | Vampire bat swarms ◆ `vampire`; ancient mummies in `crypt` | — |
| 4 | Brood mother ◆ `decay`; mummies in `graves` and `crypt` ◆ `undead` | — | Lichens ◆ `moss` | The ant queen; rattlesnakes in `ruins` | — | — |

Wanderers keep one placement from their first floor and return everywhere below, as the ghost does from the Prison: the gas spore from the Sewer, the leprechaun at home in the Mines with a low-weight visit in the Prison; each special is at most one a floor. The ghost prefers `graves` and `crypt` wherever they are built, so it gathers in the Cathedral's crypts as it returns (decision 4 covers the Garrison's graves).

## Capabilities

Each capability is a component, action, strategy or data on the monsters that use it; shared AI never names a monster. Flight, ambush, blink, contact retaliation, drain and transformation reuse the landed components.

| Capability | Users | Proposal |
| --- | --- | --- |
| Root | Lichen, tentacle | A harmful `rooted` condition that `SlowStatusComponent` maps to a speed factor of 0 (its validation allows only factors above 0 today): the hero cannot move or dodge but can attack, guard and use items. The held statuses lock every action, so they do not fit |
| Grasp | Tentacle | The erupt opener (`MonsterAttackAction` with `OpensAmbush`) roots the hero as a hold its source keeps (`BuffController.SetPersistentStatus`), with a squeeze over time, as the cube's engulf binds and digests. The source lets go when its poise breaks, it dies or a maximum hold runs out. No new action |
| Bind | Mummy | A harmful hold on the hero (`HeldStatusProfile`) applied by its grab, like the Vigil Eye's paralysis |
| Drain | Vampire bat | The wraith's `DrainComponent` on its bite |
| Confusion and blindness | Gas spore, yellow light, cultist | Payloads on the hero: `OnHitStatuses`, or a `GazeSpell` with a buff effect for the cultist's flash |
| Burst | Gas spore, yellow light | The fuse is the orb's one attack, a self-centred cast sourced as Environment, as traps are, so it reaches the hero; dying plays the same burst. It affects the hero only |
| Rust and sap | Aquator, rattlesnake | `StatModifierBuff`s with harmful conditions, so cures end them: the scroll of weakness's `weakened` buff at a duration of seconds for the sap, the same class on Armor for rust |
| Gold theft | Leprechaun | `TheftComponent` takes gold as a `Gold` item, so carrying it, escaping and dropping it on death work as for stolen items |
| Ward allies | Cultist | `MonsterSpellAction` with `AllyTargetSelector` and `BuffSpellEffect`, as the captain's rally, casting an Armor `StatModifierBuff` that shows `iron_skin`. Its cooldown is at least its duration, and cultists join only some packs, so idle wards cost no per-frame ally scans |
| Call allies | Ant queen, brood mother | `SummonSpell` with a `SummonProfile` each |
| Ambush openers | Piercer, gargoyle, mimic | `OpensAmbush` actions: the piercer's drop, its indicator marking the floor below; the gargoyle's dive from a statue disguise; the mimic's surprise chomp |
| Permanent invisibility | Phantom | The actor's Invisible setting, never dropped |

## Late-game hordes

The Cathedral and the Sanctum fight in the run's largest packs, and every one of them carries a member to focus:

- **Cathedral:** vampire bat swarms of five or six that drain; zealot mobs of five or six that a cultist wards, so the hero kills the cultist or watches the mob shrug off sweeps; wraith pairs; and the reliquary, the realm's nest.
- **Sanctum:** manes hordes of six to eight; a fiend leading four manes, where sweeping the manes leaves the fiend's cleave to dodge and focusing the fiend lets the manes surround; imp swarms of five; and the *brimstone rift*, a lava vent that releases manes and imps as the realm's nest. Nests stand on each realm's second floor (`RealmEncounterProfile.NestFloor`), which in the Sanctum is the Horned Demon's, so the rift needs a nest floor set per realm.
- **Between the hordes,** lone elites that punish sweeping: Medusa's gaze, the gargoyle's dive, the Vigil Eye's paralysis.

The [horde density](../balance-model.md#floors-and-gatekeepers) rules hold: fodder and swarmers fall to one or two blows, a floor holds at most 20 ordinary monsters and nests stop at 32 living ones. Since packs come by weight whatever they cost ([encounter pacing](encounter-pacing-plan.md#open-decisions), decision 3), a horde's weight sets how often it comes. Each new pack needs a matching archetype pack in `params.PACKS`, and crowds of this size need the [readable crowd size and performance budget](../development-roadmap.md#later-delivery) settled first.

**Spawners.** Nests (`DestructibleNest`) and summoners (`SummonSpell`) both release a monster near their source, but their minions belong to different owners: a nest's to the floor (saved slots, never refilled, paying rewards, fighting on after the nest falls), a summoner's to its caster (unrewarded, unsaved, gone with it). They stay separate. When the first new nest (the reliquary) lands, it names its minions with a `SummonProfile` and shares one placement search with the summon spell and the blink's landing search, passing the nest's seeded per-slot stream; decide then whether nests should be placed by room, like packs.

## Balance and encounters

- **Packs:** each new pack is a `MonsterPack` in `scenes/levels/encounters/packs/`, listed in `encounter_catalog.tres`, with a matching archetype pack in `scripts/balance/params.py`; `simulate.py audit --only encounters` checks them.
- **Motif preference and the audit:** `PlacementProfile` gains the `Prefers` and `PreferWeight` the [world placement plan](world-placement-plan.md#types) designed. The audit keys each placement by its realm tag alone; it should evaluate placements over the atlas's floors as `PlacementProfile.Fits` does, so motif weighting shows in its numbers.
- **Summoners:** `derive` treats a monster's first damaging action as its primary attack, and the caster archetype prices homing darts and a heal. Derive from the game's `PrimaryOffense` instead, and price a summon as support: the summoned monster's threat times its `MaximumAlive`. This settles Medusa's hand-set threat and prices the ant queen and brood mother. Until then the summoned snake and the horned demon's summoned imp keep hand-set stats with no archetype, which `derive` leaves alone.
- **Variants:** a tier is its own definition (archetype, `BalanceDepth`, threat) on its own scene, which instances the first tier's and overrides its material or scale; it keeps its own combat profile ([attack kits](monster-attack-kits-plan.md#family-tiers)).
- **Room tags:** a new tag is a `WorldTag` of kind `Room` and an entry in each room type's `Tags`; monsters prefer it through their spawn profile and never name a room type.
- **Cathedral:** the reliquary and a `MimicChance` join the Vampire Overlord in `cathedral_encounters.tres`; until then the Cathedral has no nests or mimics.

## Art

- Built with the [Asset Studio](../../asset-studio/README.md) monster pipeline in the KayKit style, with the user's approval per monster, along the build path in the table above. Tripo is needed only for the gargoyle, aquator and piercer.
- Families share one look per rig: each tier is drawn over the family's first tier and changes gear, size, palette and one silhouette mark. Concepts stay empty-handed; tiers hold the game's own weapons on their hand slots.
- The piercer and the orbs animate by transform and shader (bob, sway, squash and stretch, a pulsing lid), with no skeleton, like the blobs.

## Slices

Each slice lands playable and runs the checks in `AGENTS.md` and `simulate.py audit`. None adds floor generations per room tag: the catalog's weighting tests already cover preferences, and the floors the undead dweller test generates can count every dweller. Summon caps, rewards and cleanup are tested once, on `SummonSpell`.

1. **Placements without new art.** The `water` and `shrine` tags; spawn profiles for snakes, bats and Medusa (`shrine`); motif preference and the audit fix. Verify with floor fingerprints that only the intended floors change, then playtest Medusa on a generated Cathedral floor: her gaze indicator on decor and stairs, the turn-away window, and her snakes around doors and pillars.
2. **Balance for summoners.** Derive from `PrimaryOffense` and price summons.
3. **Variants.** Black ant, ant queen, giant rat, brood mother, lichen (root), rattlesnake (sap), vampire bat (drain).
4. **The Cathedral's cast.** Cultist (ward), gargoyle, phantom, mummies and the reliquary with the shared spawner data.
5. **Sewer and Mines remainder.** Aquator (rust), leprechaun (gold theft) and piercer.
6. **The other orbs.** Gas spore and yellow light (bursts).
7. **The Sanctum's cast and the late hordes.** Manes, fiend, fire elemental, burning skull, infernal priestess and the brimstone rift; zealots and vampire bat swarms in the Cathedral; goblin rabbles, wererats and kobold slingers fill the earlier realms' gaps.

## Decided

1. **Confusion starts in the Sewer** (2026-11-30), with the gas spores; bats do not confuse.
2. **Set aside for now** (2026-11-30): the magma blob, blue jelly, hell hound and golem tiers. The `hellfire` floors still want a lava monster of their own design; the fire elemental is proposed for it (2026-12-09).
3. **Motifs are preferences** (2026-11-30): packs weigh their motif's floors up instead of requiring them.
4. **The ant queen is a lone elite** (2026-11-30) who calls soldier ants. The Mines themselves are the ant hill; there is no ant hill nest.
5. **Gatekeepers** (2026-11-30, revised 2026-12-07): the Stone Golem for the Mines, with the troll as the Mines' brute, and the Vampire Overlord for the Cathedral. The umber hulk and the lich are out, and with them burrow and the confusing gaze.
6. **The Vigil Eye replaces the floating eye** (2026-12-01): a Cathedral shooter whose gaze ray hurts at range and whose melee contact paralyzes.
7. **No living roots** (2026-12-01): the tentacle is the only grasper for now.
8. **No revive and no fire weakness for the troll** (2026-12-01): the Stone Golem already rises again; a fire weakness can wait.
9. **Kobolds replace the gnome family** (2026-12-01) as the Mines' workers: kobolds and their shamans; the leprechaun becomes a kobold tier.
10. **The horned demon calls imps** (2026-12-01) instead of a fire stomp ([catalog](../monster-catalog/README.md)).
11. **The Cathedral splits** (2026-12-01): the Vampire Overlord guards depth 23, and the Sanctum (24–25) follows with the Horned Demon as the final gatekeeper; the demon no longer roams.
12. **The Evil Sorceress and the succubus** (2026-12-01): the sorceress is the vampire's court caster on the Cathedral's vampire floors (ice lance, frost nova); the succubus holds the Sanctum, her kiss pulling the hero to draining dagger stabs ([catalog](../monster-catalog/README.md)).

## Open decisions

1. **Families that span realms.** The mummy (Garrison and Cathedral) and the gas spore (Sewer to Cathedral) need a definition per tier. Alternative: keep each to one realm.
2. **The other wanderers.** The gas spore and the leprechaun, each at most one a floor.
3. **Grasper discovery.** Whether the trap discovery roll can reveal hidden graspers, piercers and mimics early, as it does traps.
4. **Ghosts in the Garrison's graves.** Ghosts return below the Prison, but the graveyard is the Garrison's. Placing them there means a Garrison placement on `undead` floors, above their authored depth and outside the balance model's Prison-first fodder packs.

## Idea: the hunter

Recorded 2026-12-09 as an idea, not planned. A rare run, perhaps one in eight drawn from the run seed, is haunted by one monster far too strong to fight. From some depth on it turns up on a few random floors of that run, some time after the hero arrives, announced by a sign (a sound, a creeping darkness, a narrator line), and it hunts the hero across the whole floor. The answer is to escape: reach the stairs, use doors, potions and scrolls. Its wounds stay with it for the run, like other run state, so a determined hero can wear it down over several meetings; killing it pays a huge, unique reward and ends the haunting.

To decide before building it:

- How rare the haunted run is, from which depth it hunts, and on how many floors.
- How fast it is: faster than the hero is unfair, so likely the hero's speed with a slow start.
- Whether it follows down the stairs, and which floors are safe (shops, gatekeeper floors).
- The reward: an artifact of its own, gold and XP.
- The balance model leaves it out: an optional fight the hero can always flee.
