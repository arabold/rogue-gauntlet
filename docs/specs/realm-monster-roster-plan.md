# Realm monster roster

Status: partly implemented, roster revised 2026-11-30 for the world atlas. Landed: the Prison's cast (orc warrior, spearman, shaman and captain, giant bat and roost, nymph, the Minotaur), the Sewer's sewer rat, acid blob, spitting slime, snake, tentacle, slime vat and Gelatinous Cube, the Mines' stone golem and soldier ant, the Cathedral's Medusa and the chest mimic, with flight, lobs and ground patches, goo bind, contact corrosion, theft and blinks, ambush, charge, revive, gaze, petrification and summoning. The [monster catalog](../monster-catalog/README.md) lists them, [monster design and authoring](../monster-authoring-design.md) describes their capabilities, [level design](../level-design.md#encounters) their encounters, and the [balance model](../balance-model.md) their stats and threat. This plan keeps the remaining casts, capabilities and decisions. It authorizes design, not implementation; building a monster's art needs the user's approval, since Tripo generations cost credits.

## Goals

- Each realm gets a cast of classic roguelike monsters (Rogue, NetHack) that reads at a glance in the KayKit style: chunky silhouettes, big heads, simple shapes. No complex anatomies (dragons, centaurs, griffins).
- **Variety from variants first.** Like the skeletons, orcs, spiders, rats and blobs, a landed monster grows a family: a stronger recolor, a larger tier, one new capability. Families give each realm variety without a new model per monster; new models go mainly to the Cathedral, whose cast is still missing.
- **No monster is locked to one realm.** Every pack returns below its realm, and the [world atlas](world-placement-plan.md) lets a pack also follow a motif, prefer a kind of room or wander through several realms.
- Each realm still introduces a recognizable cast, something new on most floors, so walking down a realm reads as the [realm arc](../realms-and-monster-design.md#the-realm-arc) describes.
- Monsters vary in **how they move and attack**; each realm teaches at least one new way, and every realm ends on a gatekeeper with a signature mechanic.
- Some monsters break the rules the way Rogue's and NetHack's best-remembered ones did: thieves, an invisible stalker, a gaze that petrifies, growths that grab, an eye you must not hit.
- **Threats the hero plans for.** Across the run monsters poison, confuse, blind, freeze, burn and hold the hero, steal, call offspring, come in packs and support each other. Each realm adds threats of its own ([threat variety](#threat-variety)), so which weapons, spells and potions to carry down changes from realm to realm.

Non-goals: depth-scaled stats (every monster keeps the fixed strength the balance model derives for it) and realms beyond the fifth.

## How a monster finds its floors

Every pack is a `MonsterPack` in the [encounter catalog](../../scenes/levels/encounters/encounter_catalog.tres) with one `PlacementProfile` per place it belongs to. Four kinds of placement cover the roster below:

| Kind | Placement | Below its window | Today |
| --- | --- | --- | --- |
| **Realm cast** | The realm's tag, a floor window, a weight, `AfterwardsWeight` 0.33 | Returns on every deeper floor, together at most `ReturningShare` (a quarter) of a floor's draws | Every landed pack |
| **Motif-bound** | The realm's tag and a motif tag (only that realm's floors carrying the motif), or the motif alone (any realm's floors carrying it) | Realm and motif: returns only on deeper floors carrying the motif. Motif alone: never returns (an afterwards share needs exactly one realm) | None |
| **Room dweller** | Any placement, plus a `MonsterSpawnProfile` with `PreferredRoomTags` and a low `OutsideHabitatWeight` | As its placement | Zombies and ghouls (`graves`, `crypt`), soldier ants (`caverns`) |
| **Wanderer** | One low-weight placement in each of several realms, usually with `MaximumPerFloor` 1 | Returns from each | Bats (Prison and Mines) |

Fixed strength sets two rules:

- **Drifting down is safe, drifting up is not.** The budget prices a monster by its threat at the floor's depth, so a shallow monster on a deep floor is cheap filler, while a deep one on a shallow floor eats the budget and outclasses the hero. A family that spans tiers gets a definition per tier, as the plague rat and the sewer rat share one scene.
- **A wanderer's danger is its trick, not its stats.** Thieves and the floating eye hurt by what they do, so one definition, authored for the first realm it appears in, serves every realm. A wanderer whose trick deals damage (the gas spore's burst) needs a definition per tier.

## Threat variety

Every threat is a status payload on an attack, a spell or a passive reaction, or a way a group fights. Confusion and blindness need no new code: the `confused` and `blinded` conditions, the player's `ConfusionComponent` and the blindness overlay already serve the bad potions, and an attack's `OnHitStatuses` or a buff spell applies them like venom. A monster's blinding or confusion lasts seconds, not a potion's minutes.

| Threat | Garrison | Prison | Sewer | Mines | Cathedral | The hero's answer |
| --- | --- | --- | --- | --- | --- | --- |
| Poison | Rat and spider venom | — | Snake venom, slime pools, the cube's digestion | — | — | Healing cures it; armor does not stop venom, so kill swarmers fast with sweeps and area spells |
| Confusion | — | — | *Gas spore bursts* | *Umber hulk's gaze* | — | Healing cures it; kill spores at range, keep away from pits and water while confused |
| Blindness | — | — | — | *Yellow lights (◆ `crystals`)* | *Cultists' flash*, *yellow lights* | Healing cures it; kill lights at range |
| Freeze and chill | — | — | — | — | *Ghosts' chill*, Vampire Overlord's frost nova | Healing cures it; break off before the ghost's chill freezes, keep out of the nova's ring |
| Burn | Skeleton mage's fireball | — | — | — | *Imps*, *horned demon's stomp* | Dodge the cone and the ring |
| Hold | Web | *Floating eye's paralysis* | Goo bind, *lichen*, *living roots* | — | Petrification, *mummies' bind* | Dodge the tell; spells and bolts against what punishes melee; blunt weapons break a grasper's poise |
| Armor and attributes | — | — | Acid burn, *aquator's rust* | *Rattlesnake's sap* | *Wraith and vampire bat drain* | Kill them first; armor swaps |
| Theft | — | Nymph | — | *Leprechaun* | — | Kill thieves first, at range |
| Offspring | Bone nests, *the brood mother* | Bat roosts | Slime vats | *Ant queen*, *gnome king*, ant hill | Medusa's snakes, *lich*, reliquary | Kill the source; area spells for what it already called |
| Support | Skeleton mage heals | Shaman heals, captain rallies | — | *Gnome king* | *Cultists ward* | Focus and interrupt the supporter |
| Packs | Rat hordes, skeleton warbands | Orc warbands, bat swarms | Rat hordes, blob trios | *Gnome mobs*, ant pairs | *Imp flocks* | Sweeps, area spells, chokepoints |
| Ambush | — | Mimics | Snakes, tentacles | *Piercers* | *Gargoyles*, *phantoms* | Read the tells, test chests |

Each realm adds at least two threats the realm above lacked, and returning monsters keep the earlier ones in play: the Prison brings theft and paralysis; the Sewer acid, rust, grasping and confusion; the Mines blindness, strength sap and gold theft; the Cathedral petrification, drain, chill, burning and the dead raised. All healing cures every affliction, so healing potions answer most of them.

## Proposed roster

*Italics* mark proposed monsters; the rest are in the game. A **variant** reuses a landed model (recolor, rescale, a swapped part) and needs no generation; **concept** means approved reference art is in `asset-studio/characters/`; **new** needs a concept first.

### Families and variants

| Family | Landed | Proposed variants | Where the variants go |
| --- | --- | --- | --- |
| Ants | Soldier ant (swarmer, pairs) | *Black ant*: a darker, heavier-plated tier (standard) with one heavy mandible crush that breaks guard, and no charge. *Ant queen*: twice the size, slow, with a swollen abdomen (caster); she **calls** soldier ants (the summon spell) and stays near her room | Soldier ants Mines 1–5 in `caverns`; black ants from Mines 3, often with a soldier pair; the queen alone from Mines 4, or as the centre of the ant hill nest on Mines 2 (open decision 2) |
| Rats | Plague rat (Garrison), sewer rat (Sewer) | *Giant rat*: a hero-sized rat (brute) that leads a horde | The rat king's nest headline and rooms tagged `stores` in the Sewer, returning below |
| Blobs | Acid blob, spitting slime | *Lichen*: fuzzy green fungus whose touch **sticks** the hero in place (the goo bind) | Sewer `moss` floors |
| Snakes | Snake, summoned snake | *Rattlesnake*: sandy recolor; a rattle warns, then a bite whose venom **saps strength** | Mines ruins (`ruins`) from Mines 4 |
| Bats | Giant bat | *Vampire bat*: black and red, a **draining** bite | Cathedral `vampire` floors |
| Spiders | Spiderling, giant spider | *Brood mother*: a larger, slower giant spider with an egg sac that **calls** spiderlings instead of spitting webs | Garrison 4–5 on `decay` floors: the run's first monster with offspring |
| Golems | Stone golem | — (tiers to rework, open decision 9) | — |
| Skeletons, orcs | Four tiers each | — | — |

Families with a new first model, then tiers of it:

| Family | Tiers | Art | Where |
| --- | --- | --- | --- |
| *Gnomes* | Gnome (fodder, mobs, flees), gnome lord (shooter, small crossbow), gnome king (caster, **calls** gnomes) | Concept for the gnome | Mines `worked` floors |
| *Demons* | *Imp* (NetHack imp: small, flying, blinks around the hero and claws), *horned demon* (a large-rig brute with a fiery cleave) | Concept for the imp; new for the demon | Cathedral from floor 3, more on `hellfire` floors |
| *Mummies* | *Mummy* (slow brute whose grab **binds** the hero, like the web), *ancient mummy* (its Cathedral tier) | Concept | `graves` and `crypt`: Garrison `undead` floors, the Cathedral's crypts |
| *Orbs* | *Floating eye* (paralyzes whoever melees it), *gas spore* (bursts into **confusing** spores), *yellow light* (NetHack yellow light: bursts into a **blinding** flash) | New: one floating orb; the spore and the light are recolors with their own glow | Wanderers, below; yellow lights on Mines `crystals` floors and in the Cathedral |

### Wanderers

| Monster | Classic source | Archetype | Where | Movement and attack |
| --- | --- | --- | --- | --- |
| *Floating eye* | NetHack floating eye | Fodder | Prison 2 to Cathedral, at most one a floor | Hovers slowly on the air grid and never attacks. A hero who strikes it in melee is **paralyzed** for a few seconds, a hard hold like petrification, while the floor's other monsters close in. Spells, bolts and walking past are safe |
| *Gas spore* | NetHack gas spore | Fodder | Sewer 2 to Cathedral, at most one a floor | The floating eye's twin in grey and green, so the hero has to tell them apart. Drifts toward the hero and **bursts** when killed or after a short fuse beside the hero, **confusing** everything around it, monsters included: a confused pack swings at each other |
| *Leprechaun* | Rogue `L` | Fodder | Mines at home; Prison 3–5 and Cathedral at a low weight; at most one a floor | Darts in, **steals gold** and escapes with short blinks; killing it first drops the gold. New model |
| Nymph | NetHack nymph | Fodder | Prison, returning below | Steals a pack item and blinks away |
| Giant bat | NetHack giant bat | Swarmer | Prison and Mines | Flies erratically; *prefers `caverns`* |

### Motif-bound

| Motif | Realm today | Monsters | Notes |
| --- | --- | --- | --- |
| `undead` | Garrison | Ghoul and zombie packs; *mummy* | Today the undead packs hold floors 3–4 whatever the floor's motif; bound to `undead` they come with the crypts and bone piles |
| `decay` | Garrison | Spiderling broods and swarms | Webs and rubble already switch on with `decay`; the spiders would come with them instead of on fixed floors |
| `warband` | Prison | *Goblin* pairs (optional) | Goblins (NetHack goblin, concept) as camp followers would fill the Prison's missing fodder pair; the nymph covers fodder today |
| `flooded` | Sewer | *Aquator* | Rogue's `A`, concept: shambles out of the water and its touch **rusts armor**. Prefers `water`; follows `flooded` and the planned Mines lake floors |
| `moss` | Sewer | *Lichen* | The blob variant above |
| `roots` | Sewer | *Living roots* | The grasper (concept) moves from the Mines to the roots floors: it bursts from the floor and **grasps** where roots grow, preferring a `roots` room tag, so it reaches the Mines' root passages too |
| `worked` | Mines | *Gnomes* | The gnomes work the mine on its worked floors |
| `crystals` | Mines | *Black ants*, *yellow lights* | The ants' tougher tier comes with the crystal caves, and the Anchor's glow gathers into lights that blind |
| `vampire` | Cathedral | *Vampire bat* | Swarms the vampire's floors |
| `hellfire` (planned) | Cathedral | *Imp*, *horned demon* | The hellish depths around the Anchor; a lava monster is still to design (open decision 9) |

### Room dwellers

Room tags are resources in `scenes/world/tags/rooms/`; a room type lists its own in `Tags`. Today: `graves`, `crypt` and `caverns`. Proposed:

| Tag | Rooms | Dwellers |
| --- | --- | --- |
| `water` | Junction, sewer vault, cistern hall, outfall chamber, sunken shrine, lake cavern, baptistry | Aquator |
| `shrine` | Chapel, side chapel, baptistry, reliquary, ruined shrine, sunken shrine, temple hall | *Gargoyle*; Medusa (pillars to break her gaze behind) |
| `ruins` | Ruins, ruined shrine, temple hall, in every realm from the Garrison's third floor | Snakes and *rattlesnakes* in the rubble |
| `stores` | Storage, partitioned stores and depots, kitchen, root cellar | Rats of every tier |
| `roots` | Root cellar, root passage | Living roots |
| `caverns` (landed) | Cavern, ore chamber, lake cavern, crystal cavern | Soldier ants (landed) and their tiers; bats, *piercers* |
| `graves`, `crypt` (landed) | Graveyard; crypt | Zombies and ghouls (landed); *mummies*, *ghosts* |

### Realm by realm

Each row is what a floor adds; earlier realms' packs also return on it. A ◆ follows a motif, so it lands on that motif's floors.

**Garrison, depths 1–5: the keep sinking into its tombs.** Complete; the proposals only rebind and add dwellers.

| Floor | New arrivals |
| --- | --- |
| 1 | Rats, skeleton pairs and warriors |
| 2 | Rat hordes, patrols, crossbow sentries, bone nests; *rats favour `stores`* |
| 3 | Warbands; spiderling broods (*◆ `decay`*); ghoul and zombie (*◆ `undead`*) |
| 4 | Spiderling swarms; *the brood mother (◆ `decay`)*; *mummies in graves and crypts (◆ `undead`)* |
| 5 | Giant spiders; the Warden |

**Prison, depths 6–10: the orc warband's jail.** Complete.

| Floor | New arrivals |
| --- | --- |
| 1 | Orc grunts, spearmen, warbands and guard posts; bats; the nymph |
| 2 | Bat roosts; *the floating eye begins to wander*; *goblin pairs (◆ `warband`, optional)* |
| 3 | Grunt trios; *the leprechaun's first visits* |
| 4 | — (the labyrinth floor when it lands here) |
| 5 | The Minotaur |

**Sewer, depths 11–15: the prison's drains, down into the classical city's cisterns.**

| Floor | New arrivals |
| --- | --- |
| 1 | Sewer rats, acid blobs, snakes, spitting slime sentries, tentacles in pools |
| 2 | Slime vats, blob trios, snake pairs; *gas spores* |
| 3 | *Aquators (◆ `flooded`, in water rooms)*; *giant rats in the rat king's nest* |
| 4 | *Lichens (◆ `moss`)* |
| 5 | *Living roots (◆ `roots`)*; the Gelatinous Cube |

**Mines, depths 16–20: a gnome mine giving way to crystal caves and a jungle people's ruins.**

| Floor | New arrivals |
| --- | --- |
| 1 | Stone golems, bats, lone snakes, soldier ant pairs in caverns; *gnome mobs and lords (◆ `worked`)*; *leprechauns* |
| 2 | Bat roosts (*or the ant hill*); *the gnome king (◆ `worked`)* |
| 3 | Golem pairs; *black ants and yellow lights (◆ `crystals`)*; *piercers in caverns* |
| 4 | *The ant queen*; *rattlesnakes in the ruins* |
| 5 | *The gatekeeper: umber hulk or troll* |

**Cathedral, depths 21–25: the faithful's temple, then the vampire's seat and the hellish depths.** The realm that still needs new models.

| Floor | New arrivals |
| --- | --- |
| 1 | Medusa; *cultists*; *gargoyles in shrines*; *ghosts* |
| 2 | *The reliquary (nest)*; *wraiths*; *phantoms* |
| 3 | *Imps*; *vampire bats (◆ `vampire`)* |
| 4 | *Horned demons (◆ `hellfire`)*; *ancient mummies in the vampire's crypts* |
| 5 | *The gatekeeper: the Vampire Overlord or a lich* |

The Cathedral's realm cast, beyond the families above:

| Monster | Classic source | Archetype | Movement and attack |
| --- | --- | --- | --- |
| Gargoyle | NetHack gargoyle | Brute | **Ambush** as a statue in shrines until the hero passes, then flight; stone skin |
| Wraith | Rogue `W` | Standard | Floats (flight) over chasms and low obstacles; a **draining** touch heals it |
| Cultist | NetHack aligned priest, the temple's fallen faithful | Caster | Concept (the dark wizard). Keeps its distance; a **blinding** flash, a ward that hardens nearby allies (Iron Skin), a staff shove. Comes with the realm's packs as their support |
| Ghost | NetHack ghost | Fodder | **Drifts through closed doors**; slow but hard to shake; its touch **chills**, each touch slowing the hero one step more (`slowed_1` to `slowed_3`, an escalating stack to add) until a fourth freezes them; haunts crypts |
| Phantom | Rogue `P` | Standard | Always **invisible**: given away only by a shimmer, its footsteps and its hits |
| Medusa | Rogue `M`, NetHack medusa | Caster | Landed ([Medusa encounter](medusa-plan.md)) |

The Mines' remaining realm cast: the **piercer** (NetHack, concept; clings to cavern ceilings and drops on whoever walks beneath, then crawls slowly) and the **ant hill** nest releasing soldier ants.

## Remaining capabilities

Each capability is a reusable component, action or strategy authored on the monsters that use it; shared AI never names a monster.

| Capability | Users | Builds on |
| --- | --- | --- |
| Grasp | Living roots | Ambush, poise, the held statuses (`HeldStatusProfile`) |
| Bind, stick and paralysis | Mummy, lichen, floating eye | The held statuses; the floating eye's through `ContactRetaliationComponent` |
| Confusion and blindness | Gas spore, umber hulk, yellow light, cultist | No new code: `OnHitStatuses` or a buff spell with the `confused` or `blinded` condition, at durations of seconds |
| Escalating chill | Ghost | A buff stacking mode that steps `slowed_1` to `slowed_3`, then `frozen` |
| Ward allies | Cultist | The Iron Skin buff cast on allies, as the shaman heals |
| Death burst | Gas spore, yellow light | An area effect on death (as the Rockfall's ring), hitting monsters too |
| Armor rust and strength sap | Aquator, rattlesnake | Buff modifiers on armor and attributes |
| Gold theft | Leprechaun | `TheftComponent`, gold, `MonsterBlinkAction` |
| Ambush start actions | Piercer, gargoyle | `AmbushComponent`, attack indicator |
| Burrow | Umber hulk | Ground navigation, `InvisibilityComponent` |
| Confusing gaze | Umber hulk | `GazeSpell` with a confusion effect |
| Permanent invisibility | Phantom | `InvisibilityComponent` |
| Door phasing | Ghost | Clearance grid gates |
| Drain | Wraith, vampire bat | Attack payloads, healing |
| Call allies | Ant queen, gnome king, lich | `SummonSpell` with an ant, gnome or skeleton profile |

Flight, ambush and blink reuse the landed components: the gargoyle, wraith, vampire bat, imp and floating eye fly on the air grid, the graspers and gargoyle wait in an `AmbushComponent`, and the lich and imp blink. Each monster's attacks follow the [attack kits](monster-attack-kits-plan.md): one attack, sometimes two, and a close defense for shooters and casters.

### Grasp

Living roots burst from the earth and hold the hero; the Sewer's tentacle landed instead as a water lurker that strikes from its pool without grasping. Like a trap, a grasper waits hidden in the floor; unlike a trap, the hero has to fight it.

- **Hidden:** an `AmbushComponent` keeps it under the floor in a dormant clip, marked only by a disturbed patch of cracked earth and roots; it emerges as its wake clip. The trap discovery roll may reveal it early (open decision 7).
- **Grab (proposed):** `MonsterGraspAction : MonsterAction` erupts under the hero and applies a `grasped` hold (a soft `HeldStatusProfile`): the hero cannot move or dodge but can attack, guard and use items. The squeeze deals damage over time.
- **Breaking free:** the grip ends when the grasper's poise breaks (blunt weapons break it faster), when it dies, or after `MaximumHold`. It never moves, so it needs no navigation.
- **Packs:** graspers join packs as stationary members, so the monsters around a held hero get free hits.

### Spawners: nests and summoners

Three things release monsters during play today. **Nests** (`DestructibleNest`): the bone nest (plague rats), bat roost (giant bats) and slime vat (acid blobs), one kind per realm, two of them on its second floor. **Summoners**: Medusa's call snakes (`SummonSpell` with a `SummonProfile`). And the cursed **summon scroll**, which draws from the floor's packs. The proposed roster adds two nests (the ant hill and the reliquary) and four summoners (the brood mother, ant queen, gnome king and lich).

A summoner is a nest that walks and fights, and both answer the same three questions: which monster, how many at once, and where it appears. They differ in what the minions belong to:

| | Nest | Summoner |
| --- | --- | --- |
| What it is | A destructible prop placed in place of a pack; no AI, poise or defense | A monster ability; the caster's AI picks the cast |
| When it releases | On a timer once revealed and the hero is near, up to a finite total | When its action wins, capped by its living summons |
| Minions belong to | The floor: saved slot IDs, never refilled, paying XP and loot, fighting on after the nest falls | The caster: no rewards, never saved, gone with the caster; priced into its threat |

**Proposed: share the data and the placement, keep the owners apart.**

1. A nest names its minions with a `SummonProfile` (monster, batch, living cap, distance) in place of its own `MinionScene` and `MaximumAlive`, and keeps its timer, activation range, total and persistence.
2. Both place minions with one routine: the summon spell's search for a reachable free spot in clear line of the source. Today the nest drops them on a fixed ring and takes the nearest free floor point.
3. The ownership differences stay deliberate. Nests fill pack slots, so their minions pay like packs. Summons are part of their caster's threat, so they pay nothing.

Unifying the two into one spawner component would mix a prop's persistence with an actor's AI and lifetime for little gain. The ant queen shows the line between them: as an elite she summons (open decision 2), and as the ant hill's heart she would be a nest with a body.

### The rest

- **Death burst (proposed):** a component that, on death or when its fuse runs out beside the hero, applies an area effect around the actor through the same damage path spells use. It hits monsters too, so a hero can lure a spore into a pack.
- **Armor rust and strength sap:** the aquator's attack payload applies a timed buff that lowers armor, and the rattlesnake's venom one that lowers Strength, through the existing modifier system.
- **Gold theft:** the leprechaun steals gold instead of an item stack and escapes with blinks, as the nymph does. What an escaped thief took is gone.
- **Ambush start actions:** the piercer's drop (a timed attack whose indicator marks the floor below) and the gargoyle's waking roar before it flies, as `OpensAmbush` actions; the gargoyle uses a cathedral statue prop as its disguise.
- **Burrow (proposed):** `MonsterBurrowAction : MonsterAction`. The actor submerges (untargetable and hidden, with a moving dirt trail), travels the ground grid to a point beside the target and surfaces with a knockback burst. It moves under floors, never through walls.
- **Permanent invisibility:** the phantom starts invisible and never drops it; a faint shimmer, footsteps and its own hits give it away.
- **Door phasing (proposed):** `NavigationProfile.IgnoresDoors` plans with every gate open, and the collision mask leaves out door bodies.
- **Drain:** an attack payload share that heals the attacker by part of the damage it deals.

## Encounters

- **Packs:** each new pack is a `MonsterPack` in `scenes/levels/encounters/packs/`, listed in `encounter_catalog.tres`, with a placement per realm or motif it belongs to. Each realm-placed pack needs a matching archetype pack in `scripts/balance/params.py` within the realm's depths; `simulate.py audit --only encounters` checks them. The audit reads only realm placements today; motif-only placements need the [balance export](world-placement-plan.md#slices) before it can see them.
- **Variants:** a tier is its own definition (archetype, `BalanceDepth`, threat) on its own scene, which may instance the first tier's scene and override the model's material or scale, as the sewer rat does the plague rat's. `simulate.py derive` writes its stats.
- **Room tags:** a new tag is a `WorldTag` of kind `Room` and an entry in each room type's `Tags`; a monster prefers it through its spawn profile. No monster names a room type.
- **Mines:** its gatekeeper scene, fit and name on `mines_encounters.tres` (turning `HasGatekeeper` on), and the ant hill as its nest.
- **Cathedral:** `cathedral_encounters.tres` (a `RealmEncounterProfile`) named as `cathedral.tres`'s `Encounters`, with its gatekeeper, the reliquary nest and a `MimicChance`. Until then its floors have no nests, gatekeeper or mimics.

## Art

- Built with the [Asset Studio](../../asset-studio/README.md) monster pipeline in the KayKit style, with the user's approval per monster. Humanoids use KayKit rigs: medium for gnomes, goblins and mummies, large for the horned demon, umber hulk and troll. Missing clips (cast, throw, hover) are authored per rig.
- **Cheapest first:** variants need no generation: black ant and ant queen (recolor, rescale and a larger abdomen), giant rat, lichen, rattlesnake, vampire bat, brood mother, and later the gas spore, yellow light and ancient mummy from their first tiers. Approved concepts exist for the gnome, goblin, mummy, aquator, living roots, piercer, imp, troll and the cultist (the dark wizard). The floating eye, leprechaun, horned demon, gargoyle, wraith, ghost, phantom and umber hulk need concepts first.
- Families share one look per rig: each tier is drawn over the family's approved first tier and changes gear, size, palette and one silhouette mark. Concepts stay empty-handed; tiers hold the game's own weapons on their hand slots.
- The living roots get a simple chain rig (erupt, grab, squeeze, sink), starting from the sewer tentacle's. The piercer, floating eye and gas spore animate by transform and shader (squash and stretch, wobble, a pulsing lid), with no skeleton, like the blobs.
- Each monster lives in its own folder: `scenes/enemies/<family>/<family>_<tier>.tscn` and `<family>_<tier>_definition.tres`.

## Slices

Each slice lands playable: its floors spawn the new monsters and the harness can stage each one. Every slice: `dotnet build "Rogue Gauntlet.sln"`, targeted GdUnit4 suites while iterating and the full suite at the end, `simulate.py audit` clean for the new monsters, `inspect_resource.gd` on new resources, and a windowed look at each monster from the game's camera. Tests check observable outcomes, never values restated from a `.tres`.

1. **Placements without new art.** The `stores`, `ruins`, `shrine`, `water` and `roots` room tags; spawn profiles for rats, snakes, bats and Medusa; the undead and spider packs bound to their motifs if decision 1 agrees.
   - Verify with floor fingerprints that only the intended floors change, and that preferences land monsters in their rooms on generated floors.
2. **Variants.** After the [attack kits'](monster-attack-kits-plan.md#slices) shared tier kits and the [shared spawner data](#spawners-nests-and-summoners): black ant and ant queen (call allies), brood mother, giant rat, lichen (stick), rattlesnake (strength sap), vampire bat (drain).
   - Verify: the queen's and the brood mother's calls are capped and unrewarded; drain heals by its share; the sap lowers Strength for its duration; a stuck hero can still attack.
3. **The Cathedral's hellish cast.** Imp and horned demon, together with the `hellfire` motif from the [floor progression plan](floor-progression-plan.md#the-hellish-depths).
   - Verify: the imp's blinks land beside the hero, never behind walls; the demon's fire stomp warns like the Warden's tremor.
4. **The Cathedral's temple cast.** Cultist (blinding flash, ward), gargoyle, wraith, ghost (escalating chill), phantom, mummies (both tiers), the reliquary and the gatekeeper.
   - Verify: a ghost passes a closed door that stops a walker; the phantom stays invisible; summons are capped, unrewarded and leave with their caster.
5. **Sewer and Mines remainder.** Aquator (armor rust), living roots (grasp), gnome family, piercer, ant hill, the Mines' gatekeeper.
   - Verify: a grasped hero breaks free when the grasper's poise breaks; a piercer stays hidden until triggered and its drop is telegraphed; burrowing never crosses walls.
6. **Wanderers and orbs.** Floating eye (paralysis on melee contact), gas spore and yellow light (death bursts that confuse and blind), leprechaun (gold theft).
   - Verify: hitting the eye with a spell or bolt never paralyzes; a spore's burst confuses monsters too, and a light's flash blinds for seconds; an escaped leprechaun keeps the gold and one killed first drops it.

## Decided

1. **Confusion starts in the Sewer** (2026-11-30), with the gas spores; bats do not confuse.
2. **Healing cures every affliction and no boon** (2026-11-30): poison, blindness, confusion, weakness, chill and the holds, through healing potions, the Healing Light spell and health fountains ([status conditions](../stats-and-itemization.md#buffs-and-status-conditions)).
3. **Set aside for now** (2026-11-30): the magma blob, the blue jelly, the hell hound and the golem tiers (open decision 9).

## Open decisions

1. **Rebinding the Garrison's packs to motifs.** Binding the undead and spider packs to `undead` and `decay` makes those floors feel themed but leaves floors without the motif with fewer zombies and spiders than today. Recommended: bind them, and keep their returning share.
2. **The ant queen: elite or nest.** A lone elite from Mines 4 that calls soldier ants, or the heart of the ant hill nest on Mines 2, where destroying her stops the calls. Recommended: elite, and the ant hill as a plain nest.
3. **Realm and motif, or motif alone.** A motif alone lets a monster follow its motif into any realm once the [realm transitions](realm-transitions-plan.md) carry motifs over borders, but it never returns below its window and the balance audit cannot see it yet. Recommended: realm and motif now, motif alone once a motif spans realms.
4. **Tiers for families that span realms.** The mummy (Garrison and Cathedral) and the gas spore (Sewer to Cathedral) need a definition per tier. Alternative: keep them to one realm each.
5. **Which wanderers.** The floating eye, gas spore and leprechaun are proposed; each is at most one a floor. The floating eye's paralysis is the harshest; 2 s matches petrification.
6. **Gatekeepers.** The Mines: the umber hulk (burrow and confusing gaze) or the troll, whose concept is approved and which needs neither capability. The Cathedral: the Vampire Overlord, whom the [realm arc](../realms-and-monster-design.md#the-realm-arc) makes the Anchor's guardian ([floor progression](floor-progression-plan.md#open-decisions) recommends him), or a lich.
7. **Grasper discovery.** Whether the trap discovery roll can reveal hidden graspers, piercers and mimics early, as it does traps.
8. **Drain flavor.** Rogue's wraith drains experience. Draining health fits the experience pacing model.
9. **To rework: golem tiers, a lava monster and fire beasts.** The crystal and magma golems, a magma blob and a hell hound from the dire wolf were proposed and set aside on 2026-11-30. The Cathedral still wants a monster of its lava and brimstone; it needs a design of its own.
10. **Nests by place, not only by realm.** Each realm names one nest kind (`RealmEncounterProfile.NestScene`) for its second floor. Nests could instead be placed like packs, by realm or motif and a room tag: rat nests in any realm's `stores`, bone nests on `undead` floors in crypts and graves, ant hills in `caverns`. Recommended: keep one nest per realm until the ant hill and the reliquary land, then decide whether a realm needs more than one kind.
