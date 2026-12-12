# Realm monster roster

Status: partly implemented; rewritten 2026-12-09 as the realm-by-realm monster plan. The [monster catalog](../monster-catalog/README.md) lists the landed casts, [monster design and authoring](../monster-authoring-design.md) their capabilities, [level design](../level-design.md#encounters) their encounters and the [balance model](../balance-model.md) their strength; each monster's attacks are in the [attack kits](monster-attack-kits-plan.md). This plan keeps the monsters still to come, their capabilities and the decisions. It authorizes design, not implementation; building a monster's art needs the user's approval, since Tripo generations cost credits.

## Goals

- Each realm gets a cast of classic roguelike monsters (Rogue, NetHack) that reads at a glance in the KayKit style: chunky silhouettes, big heads, simple shapes. No complex anatomies (dragons, centaurs, griffins).
- **Reuse models first.** Like the skeletons, orcs, spiders, rats and blobs, a landed monster grows a family: a recolor, a larger tier, one new capability. A monster gets a model of its own only when it needs a body no landed model has, such as the goblins and the werewolf.
- **Most roles in every realm.** A realm's own cast mixes fodder, swarmers, standards, brutes, shooters and casters, so a floor mixes bodies to sweep with monsters to focus. A realm may leave a role empty when another monster does its job: the Sewer needs no caster while the Spitting Slime lobs acid from range.
- **Elites between brutes and gatekeepers.** A few named, recolored, larger tiers of landed bodies are rare, tough fights with a richer drop, made rare by their weight rather than by special logic (see [Elites](#elites)).
- **The last realms are short and the hardest.** The Cathedral (three floors) and the Sanctum (two) close the run and must be really hard: their floors are the deadliest of the run, not just deeper ones.
- **Late realms fight in hordes.** The Cathedral and the Sanctum bring the run's largest packs, each with a member worth focusing (a ward, a leader, a caster), so the hero keeps switching between sweeping and focusing.
- **No monster is locked to one realm.** Every pack returns below its realm, and the [world atlas](world-placement-plan.md) lets a pack also prefer a motif or a kind of room, or wander through several realms.
- Each realm introduces a recognizable cast, something new on most floors, as the [realm arc](../realms-and-monster-design.md#the-realm-arc) describes, and ends on a gatekeeper with a signature mechanic.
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

Mimics wait in chests from the Prison to the Mines. The largest packs hold five monsters down to the Mines (rat hordes, spider swarms, bat flocks), but the Cathedral's hold two and the Sanctum's three. The Garrison and the Prison field every role; the Sewer lacks a brute, the Mines fodder and a shooter, the Cathedral fodder, swarmers, brutes and a nest, and the Sanctum almost everything, so returning monsters fill most of its budget.

## Elites

Between a brute and a gatekeeper stand the elites: a named, larger tier of a landed body with colors of its own and a signature move. They are ordinary packs, rare through a low weight and `MaximumPerFloor` 1, with no special logic. Each costs a large share of its floor's budget, and the floor draw places the most expensive pack first ([encounter pacing](encounter-pacing-plan.md#open-decisions), decision 3), so an elite comes as often as its weight says.

- **Strength.** An elite keeps its family's archetype, brute or, for those that call offspring, caster, but is derived a few floors deeper than it appears (`BalanceDepth`). It outclasses its floor's brutes without matching a gatekeeper. This is the one deliberate case of drifting up, kept fair by its rarity. A new elite archetype in the balance model only if this prices them badly.
- **Look.** The family's model with colors of its own, so it stands apart from the monsters it leads. Recolors keep the family's contrast and gradients.
- **Reward.** A richer `LootDropProfile` on its definition, and the XP its threat earns.
- **How often.** Weights first, tuned in playtests. If meeting the same elite twice in a run feels cheap, cap it at one a run: the run seed then picks at most one floor in its window up front, since each floor is generated on its own and cannot count the floors before it.

| Realm | Elite | Fight | Look | Build |
| --- | --- | --- | --- | --- |
| Garrison | Brood mother | A larger, slower giant spider with an egg sac; spits webs and calls spiderlings; lives in `ruins` | A red body with black legs, or the reverse | Variant: giant spider |
| Prison | Orc warlord | The captain's named tier with a bodyguard of warriors he rallies | A darker hide and heavier gear | Variant: orc captain |
| Sewer | Rat king | A bloated giant rat that calls rat hordes | Fur of another hue | Variant: giant rat |
| Mines | Ant queen | Twice a soldier ant's size, with a swollen abdomen; calls soldier and black ants | Bolder stripes | Variant: soldier ant |
| Cathedral | Werewolf | The vampire's hunter: upright and human in figure, the Minotaur's size and a little slower; claws and a leaping pounce | Its own model | Concept, Tripo, on the Minotaur's proportions |
| Sanctum | Fiend | The Horned Demon's kin at a brute's size: a burning greatsword cleave; leads manes | The demon's colors darkened | Variant: Horned Demon, smaller |

The fiend is the one elite that is not rare: the Sanctum's two floors are the run's hardest, so its brute is an elite and comes at an ordinary weight.

## The plan by realm

Build: a **variant** reuses a landed model (recolor, rescale, a swapped part) and needs no generation; **procedural** is built as Studio objects like the Gelatinous Cube (`asset-studio/items/creatures.py`); a **kit** has a scripted kit recipe in `asset-studio/characters/`; a **concept** has approved reference art; **Tripo** needs a generation. Floors count within the realm; ◆ prefers a motif, and a room tag names the rooms a monster prefers or lives in.

### Garrison

Every role is filled; the mummy adds a grabbing brute to the graves.

| Monster | Role | Where | Build |
| --- | --- | --- | --- |
| Mummy | Brute: slow, in loose wraps; its grab binds the hero | Floor 4 on, in `graves` and `crypt` ◆ `undead` | Kit |

### Prison

Every role is filled; goblins bring the realm's horde of walkers.

| Monster | Role | Where | Build |
| --- | --- | --- | --- |
| Goblin | Swarmer: the orcs' small, cowardly kin, in rabbles of five or six that scatter once half have fallen | Floor 2 on | Concept, own model |
| Leprechaun | Fodder thief, visiting from the Mines | Floor 3 on, at most one a floor | Variant: kobold |

### Sewer

The giant rat is the brute. No caster: the Spitting Slime lobs acid that leaves poison pools, the realm's ranged pressure.

| Monster | Role | Where | Build |
| --- | --- | --- | --- |
| Gas spore | Fodder: the Vigil Eye's grey-green twin; bursts into confusing spores | Floor 2 on, a wanderer at most one a floor | Variant: Vigil Eye |
| Giant rat | Brute: a hero-sized rat leading a sewer rat horde | Floor 3 on | Variant: plague rat |
| Aquator | Standard: shambles out of the water; its touch rusts armor | Floor 3 on, ◆ `flooded`, in `water` | Concept, Tripo |
| Lichen | Fodder: fuzzy green fungus whose touch roots the hero | Floor 4 on, ◆ `moss` | Variant: acid blob |

### Mines

Slingers and lights fill the missing shooter and fodder.

| Monster | Role | Where | Build |
| --- | --- | --- | --- |
| Kobold slinger | Shooter: keeps its distance slinging stones | Floor 1 on | Variant: kobold |
| Leprechaun | Fodder thief: darts in, steals gold and blinks away; killing it drops the gold | Floor 1 on, at most one a floor | Variant: kobold |
| Black ant | Standard: the soldier ant's darker, heavier-plated tier | Floor 3 on, ◆ `crystals` | Variant: soldier ant |
| Yellow light | Fodder: a glowing orb that bursts into a blinding flash | Floor 3 on, ◆ `crystals` | Variant: Vigil Eye |
| Piercer | Standard: clings to cavern ceilings, drops on whoever walks beneath, then crawls | Floor 3 on, in `caverns` | Concept, Tripo |
| Rattlesnake | Swarmer: a sandy snake; a rattle warns, the venom saps strength | Floor 4 on, in `ruins` | Variant: snake |

### Cathedral

The temple's faithful bring fodder in mobs, the gargoyle and the ancient mummy bring brutes, and the reliquary is the nest.

| Monster | Role | Where | Build |
| --- | --- | --- | --- |
| Cultist | Caster: the temple's fallen faithful; a blinding flash, a ward on nearby allies | Floor 1 on | Concept (dark wizard) |
| Zealot | Fodder: frenzied lay faithful in mobs of five or six that a cultist wards | Floor 1 on, with a cultist | Variant: cultist |
| Gargoyle | Roaming melee and statue ambushes implemented. Flight and a dive remain proposals | Cathedral floor 2 through Sanctum | Existing |
| Phantom | Standard: always invisible but for a shimmer, its footsteps and its hits | Floor 2 on | Variant: wraith |
| Reliquary | Nest: a bone shrine that releases phantoms or zealots | Floor 2 | Procedural |
| Vampire bat | Swarmer: the giant bat in black and red, in swarms of five or six; a draining bite | Floor 3, ◆ `vampire` | Variant: giant bat |
| Ancient mummy | Brute: the mummy's Cathedral tier | Floor 3, in `crypt` | Kit, the mummy's tier |

### Sanctum

Hordes of manes, the fiend (the realm's elite) leading them, the fire elemental as the lava monster, and the brimstone rift as the nest. No shooter: the infernal priestess's fireballs reach across the room.

| Monster | Role | Where | Build |
| --- | --- | --- | --- |
| Manes | Fodder: squat, wingless lesser demons in hordes of six to eight that claw | Floor 1 on | Variant: imp, without wings |
| Fiend | Elite: the Horned Demon's kin at a brute's size; a burning greatsword cleave, no imps; leads manes | Floor 1 on, not rare | Variant: Horned Demon, smaller and recolored |
| Fire elemental | Standard: a walking column of flame that sets whatever it touches burning | Floor 1 on | Procedural, like the blobs |
| Brimstone rift | Nest: a lava vent that releases manes and imps | Floor 1 | Procedural |
| Infernal priestess | Caster: the Evil Sorceress's Sanctum tier; fireballs, and Haste on nearby demons | Floor 2, beside the Horned Demon | Variant: Evil Sorceress |

Proposed room tags (`scenes/world/tags/rooms/`, beside today's `graves`, `crypt`, `caverns`, `ruins` and `stores`):

| Tag | Rooms |
| --- | --- |
| `water` | Junction, sewer vault, cistern hall, outfall chamber, sunken shrine, lake cavern, baptistry |
| `shrine` | Chapel, side chapel, baptistry, reliquary, ruined shrine, sunken shrine, temple hall |

Wanderers keep one placement from their first floor and return everywhere below, as the ghost does from the Prison: the gas spore from the Sewer, the leprechaun at home in the Mines with a low-weight visit in the Prison; each is at most one a floor. The ghost prefers `graves` and `crypt` wherever they are built, so it gathers in the Cathedral's crypts as it returns.

## Late-game hordes

The Cathedral and the Sanctum fight in the run's largest packs, and every one of them carries a member to focus:

- **Cathedral:** zealot mobs that a cultist wards, so the hero kills the cultist or watches the mob shrug off sweeps; vampire bat swarms that drain; wraith pairs; and the reliquary.
- **Sanctum:** manes hordes; a fiend leading four manes, where sweeping the manes leaves the fiend's cleave to dodge and focusing the fiend lets the manes surround; imp swarms of five; and the brimstone rift.
- **Between the hordes,** lone elites that punish sweeping: Medusa's gaze, the gargoyle's dive, the Vigil Eye's paralysis.

The [horde density](../balance-model.md#floors-and-gatekeepers) rules hold: fodder and swarmers fall to one or two blows, a floor holds at most 20 ordinary monsters and nests stop at 32 living ones. Packs come by weight whatever they cost ([encounter pacing](encounter-pacing-plan.md#open-decisions), decision 3), so a horde's weight sets how often it comes. Crowds of this size need the [readable crowd size and performance budget](../development-roadmap.md#later-delivery) settled first.

## Threat variety

Every threat is a status payload on an attack, a spell or a passive reaction, or a way a group fights. Afflictions end with time or a cure ([status conditions](../stats-and-itemization.md#buffs-and-status-conditions)). Confusion and blindness apply to the hero only, through the conditions, `ConfusionComponent` and blindness overlay the bad potions already use; monsters are never confused or blinded. A monster's blinding or confusion lasts seconds, not a potion's minutes. *Italics* mark planned monsters.

| Threat | Garrison | Prison | Sewer | Mines | Cathedral and Sanctum | The hero's answer |
| --- | --- | --- | --- | --- | --- | --- |
| Poison | Rat and spider venom | — | Snake venom, slime pools, the cube's digestion | — | — | Armor does not stop venom: kill swarmers fast with sweeps and area spells |
| Confusion | — | — | *Gas spores* | — | — | Kill spores at range; keep away from pits and water while confused |
| Blindness | — | — | — | *Yellow lights* | *Cultists' flash* | Kill lights at range; turn away from a cultist's flash |
| Chill and freeze | — | Ghosts' chill | — | — | Vampire Overlord's and Evil Sorceress's frost | Break off while chilled; keep out of the nova's ring |
| Burn | Skeleton mage's fireball | — | — | — | The Horned Demon's cleave, the Overlord's fireball, *fiends, fire elementals, infernal priestesses* | Dodge the cone and the ring |
| Hold | Web | — | Goo bind, *lichen's root*, *the tentacle's grasp* | — | Petrification, the Vigil Eye's paralysis, *mummies' bind* | Dodge the tell; spells and bolts against what punishes melee; blunt weapons break a grasper's poise |
| Armor and attributes | — | — | Acid burn, *aquator's rust* | *Rattlesnake's sap* | Wraith drain, *vampire bat drain* | Kill them first; armor swaps |
| Theft | — | Nymph, *leprechaun* | — | *Leprechaun* | — | Kill thieves first, at range |
| Offspring | Bone nests, *brood mother* | Bat roosts | Slime vats | *Ant queen* | Medusa's snakes, the Horned Demon's imps, *reliquary*, *brimstone rift* | Kill the source; area spells for what it already called |
| Support | Skeleton mage heals | Shaman hastes, captain rallies | — | — | *Cultists ward*, *priestesses haste* | Focus and interrupt the supporter |
| Packs | Rat hordes, skeleton warbands | Orc warbands, bat swarms, ghost pairs, *goblin rabbles* | Rat hordes, blob trios, *giant rat hordes* | Kobold bands, ant pairs | Imp flocks, *zealot mobs*, *vampire bat swarms*, *manes hordes* | Sweeps, area spells, chokepoints; focus the member that wards or leads |
| Ambush | — | Mimics | Snakes, tentacles | *Piercers* | *Gargoyles*, *phantoms* | Read the tells, test chests |

Each realm adds threats the one above lacked, and returning monsters keep the earlier ones in play: the Prison theft and chill; the Sewer acid, rust, grasping and confusion; the Mines blindness, strength sap and called allies; the Cathedral and the Sanctum petrification, paralysis, drain, burning and warding.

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

## Capabilities

Each capability is a component, action, strategy or data on the monsters that use it; shared AI never names a monster. Flight, ambush, blink, contact retaliation, drain, summons, pounces and transformation reuse the landed components.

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
| Call allies | Ant queen, brood mother, rat king | `SummonSpell` with a `SummonProfile` each |
| Ambush openers | Piercer, gargoyle, mimic | `OpensAmbush` actions: the piercer's drop, its indicator marking the floor below; the gargoyle's dive from a statue disguise; the mimic's surprise chomp |
| Morale | Goblin | Once half its pack has fallen, the rest flee: a condition on the pack's losses that starts the rat's retreat behavior |
| Pounce | Werewolf | The giant spider's pounce (`MonsterDashAction`) at a brute's size and wind-up |
| Permanent invisibility | Phantom | The actor's Invisible setting, never dropped |

**Spawners.** Nests (`DestructibleNest`) and summoners (`SummonSpell`) both release a monster near their source, but their minions belong to different owners: a nest's to the floor (saved slots, never refilled, paying rewards, fighting on after the nest falls), a summoner's to its caster (unrewarded, unsaved, gone with it). They stay separate. When the first new nest lands, it names its minions with a `SummonProfile` and shares one placement search with the summon spell and the blink's landing search, passing the nest's seeded per-slot stream; decide then whether nests should be placed by room, like packs. Nests stand on each realm's second floor (`RealmEncounterProfile.NestFloor`), which in the Sanctum is the Horned Demon's, so the brimstone rift needs a nest floor set per realm.

## Balance and encounters

- **Packs:** each new pack is a `MonsterPack` in `scenes/levels/encounters/packs/`, listed in `encounter_catalog.tres`, with a matching archetype pack in `scripts/balance/params.py`; `simulate.py audit --only encounters` reports the drift.
- **Elites:** ordinary packs at a low weight, each with an archetype pack in `params.PACKS` like any other; their deeper `BalanceDepth` is what sets them apart.
- **Motif preference and the audit:** `PlacementProfile` gains the `Prefers` and `PreferWeight` the [world placement plan](world-placement-plan.md#types) designed. The audit keys each placement by its realm tag alone; it should evaluate placements over the atlas's floors as `PlacementProfile.Fits` does, so motif weighting shows in its numbers.
- **Summoners:** `derive` treats a monster's first damaging action as its primary attack, and the caster archetype prices homing darts and a heal. Derive from the game's `PrimaryOffense` instead, and price a summon as support: the summoned monster's threat times its `MaximumAlive`. This settles Medusa's hand-set threat and prices the ant queen and brood mother. Until then the summoned snake and the horned demon's summoned imp keep hand-set stats with no archetype, which `derive` leaves alone.
- **Variants:** a tier is its own definition (archetype, `BalanceDepth`, threat) on its own scene, which instances the first tier's and overrides its material or scale; it keeps its own combat profile ([attack kits](monster-attack-kits-plan.md#family-tiers)).
- **Room tags:** a new tag is a `WorldTag` of kind `Room` and an entry in each room type's `Tags`; monsters prefer it through their spawn profile and never name a room type.
- **Cathedral and Sanctum:** their nests and a `MimicChance` join their gatekeepers in `cathedral_encounters.tres` and `sanctum_encounters.tres`.

## Art

- Built with the [Asset Studio](../../asset-studio/README.md) monster pipeline in the KayKit style, with the user's approval per monster, along the build path in the tables above.
- New models: the goblin, werewolf, cultist, mummy, aquator and piercer; the fire elemental, reliquary and brimstone rift are procedural. Every other planned monster is a variant. Tripo is needed for the werewolf, aquator and piercer.
- Families share one look per rig: each tier is drawn over the family's first tier and changes gear, size, palette and one silhouette mark. Concepts stay empty-handed; tiers hold the game's own weapons on their hand slots.
- The werewolf stands on the Minotaur's proportions and large brute rig, so it shares its clips where it can.
- The piercer, the orbs and the fire elemental animate by transform and shader (bob, sway, squash and stretch, a pulsing lid, flicker), with no skeleton, like the blobs.

## Slices

Each slice lands playable and runs the checks in `AGENTS.md` and `simulate.py audit`. None adds floor generations per room tag: the catalog's weighting tests already cover preferences. Summon caps, rewards and cleanup are tested once, on `SummonSpell`.

1. **Placements without new art.** The `water` and `shrine` tags; spawn profiles for snakes, bats and Medusa (`shrine`); motif preference and the audit fix. Verify with floor fingerprints that only the intended floors change.
2. **Balance for summoners.** Derive from `PrimaryOffense` and price summons.
3. **The Sanctum.** Manes, fiend, fire elemental, infernal priestess and the brimstone rift with a nest floor per realm: the late hordes, almost all variants.
4. **The Cathedral.** Cultist and zealots (ward), gargoyle, phantom, vampire bats (drain), the reliquary with the shared spawner data, then mummies (bind) in both their tiers.
5. **Variants in the earlier realms.** Giant rat, kobold slinger, leprechaun (gold theft), black ant, rattlesnake (sap), lichen (root).
6. **Elites.** Brood mother, orc warlord, rat king and ant queen as recolored, larger tiers with richer drops; the werewolf follows with its model.
7. **Goblins.** Their own model and the pack's morale.
8. **Sewer and Mines remainder.** Aquator (rust) and piercer.
9. **The orbs.** Gas spore and yellow light (bursts).

## Decided

1. **Confusion starts in the Sewer** (2026-11-30), with the gas spores; bats do not confuse.
2. **Set aside for now** (2026-11-30): the magma blob, blue jelly, hell hound and golem tiers. The fire elemental is the `hellfire` floors' own lava monster (2026-12-09).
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
13. **Reuse models first** (2026-12-09); a monster gets its own model only when no landed body fits. Goblins get their own model rather than a smaller orc.
14. **Elites, not run chances** (2026-12-09): the weighted draw already varies runs. The rare fights are elites between brutes and gatekeepers, recolored so they stand out, and rare through their weight; no special spawn logic until playtests ask for it.
15. **Not every role in every realm** (2026-12-09): the Sewer keeps no caster, since the Spitting Slime lobs acid already, and the Sanctum no shooter.
16. **Dropped** (2026-12-09): the wererat (a casting rat) and the burning skull, too close to the Vigil Eye and to familiar flaming skulls.
17. **The werewolf** (2026-12-09): upright and human in figure, with the Minotaur's proportions and a little slower. It is the Cathedral's elite.
18. **Late realms fight in hordes** (2026-12-09), each with a member worth focusing; a demon (the fiend) and the gargoyle join them.
19. **The last realms are short and the hardest** (2026-12-09). The Sanctum's elite, the fiend, is its everyday brute rather than a rare fight. When the balance model's arrival targets are re-keyed to the gatekeepers ([remaining work](../balance-model.md#remaining-work)), the difficulty dial should rise most steeply over depths 21–25.

## Open decisions

1. **Elites.** How often each comes (its weight and window), whether to cap it at one a run, and whether deriving it deeper prices it right or it needs an archetype of its own.
2. **Families that span realms.** The mummy (Garrison and Cathedral) and the gas spore (Sewer to Cathedral) need a definition per tier. Alternative: keep each to one realm.
3. **The other wanderers.** The gas spore and the leprechaun, each at most one a floor.
4. **Grasper discovery.** Whether the trap discovery roll can reveal hidden graspers, piercers and mimics early, as it does traps.
5. **Ghosts in the Garrison's graves.** Ghosts return below the Prison, but the graveyard is the Garrison's. Placing them there means a Garrison placement on `undead` floors, above their authored depth and outside the balance model's Prison-first fodder packs.

## Idea: the hunter

Recorded 2026-12-09 as an idea, not planned. A rare run, perhaps one in eight drawn from the run seed, is haunted by one monster far too strong to fight. From some depth on it turns up on a few random floors of that run, some time after the hero arrives, announced by a sign (a sound, a creeping darkness, a narrator line), and it hunts the hero across the whole floor. The answer is to escape: reach the stairs, use doors, potions and scrolls. Its wounds stay with it for the run, like other run state, so a determined hero can wear it down over several meetings; killing it pays a huge, unique reward and ends the haunting. Unlike an elite, which is one floor's rare fight, the hunter comes after the hero across floors.

To decide before building it:

- How rare the haunted run is, from which depth it hunts, and on how many floors.
- How fast it is: faster than the hero is unfair, so likely the hero's speed with a slow start.
- Whether it follows down the stairs, and which floors are safe (shops, gatekeeper floors).
- The reward: an artifact of its own, gold and XP.
- The balance model leaves it out: an optional fight the hero can always flee.
