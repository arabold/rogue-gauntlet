# Realm monster roster

Status: partly implemented. The Prison's cast (the orc warrior, spearman, shaman and captain, the giant bat and its roost, the nymph and the Minotaur), the Sewer's sewer rat, acid blob, spitting slime, snake, water-lurking tentacle, slime vat and Gelatinous Cube, the Mines' stone golem and the chest mimic have landed, with the capabilities they needed: flight, lobs and ground patches, goo bind, contact corrosion, theft and escape with blinks, ambush, charge and revive. The [monster catalog](../monster-catalog/README.md) lists them, [monster design and authoring](../monster-authoring-design.md) describes their capabilities, [level design](../level-design.md#encounters) their encounters, and the [balance model](../balance-model.md) their stats and threat. This plan keeps the remaining casts, capabilities and decisions. It authorizes design, not implementation. New packs and habitats follow the [world atlas and content placement](world-placement-plan.md) model once its pack slice lands: tier bands instead of depths, and room tags instead of room types.

## Goals

- Each realm gets a cast of classic roguelike monsters (Rogue, NetHack) that reads at a glance in the KayKit style: chunky silhouettes, big heads, simple shapes. No complex anatomies (dragons, centaurs, griffins).
- Some realms field one **tiered humanoid family**: one base body whose tiers differ in gear, size, color and one capability, like the Garrison's skeletons and the Prison's orcs. Gnomes hold the Mines.
- Monsters vary in **how they move and attack**. Each realm introduces at least one new way to move, so every realm teaches the hero something.
- Every realm ends on a gatekeeper with a signature mechanic.
- Some monsters break the rules the way Rogue's best-remembered ones did: thieves that steal and run, an invisible stalker, a gaze that turns the hero to stone, and growths that grab from the floor.

Non-goals: depth-scaled stats (every monster keeps the fixed strength the balance model derives for it), realms beyond the fifth, and reusing the existing Asset Studio monster catalog. Concept art for the aquator, both graspers, the gnome, the soldier ant and the piercer is in `asset-studio/characters/`.

## Remaining roster

Each table gives the classic source, the [balance archetype](../../scenes/enemies/MonsterArchetype.cs) the monster is derived as, and how it moves and fights. **Bold** marks a capability from [remaining capabilities](#remaining-capabilities); everything else composes existing actions, strategies and components.

### Prison, depths 6–10

The cast is complete. The balance model's fodder pair has no Prison pack: the nymph is the realm's only fodder, and she is capped at one a floor.

### Sewer, depths 11–15

| Monster | Classic source | Archetype | Movement and attack |
| --- | --- | --- | --- |
| Aquator | Rogue `A` | Standard | Shambles in; its touch **rusts armor**, lowering the hero's armor for a while |

### Mines, depths 16–20: the Gnomish Mines

Stone golems and soldier ant pairs are in the Mines. Giant bats and snakes fill out the cast, and bat roosts are the realm's nests. The Mines have no gatekeeper yet (`HasGatekeeper` off).

| Monster | Classic source | Archetype | Movement and attack |
| --- | --- | --- | --- |
| Gnome | NetHack gnome | Fodder | Small; comes in mobs and flees when hurt |
| Gnome lord | NetHack gnome lord | Shooter | Carries a small crossbow |
| Gnome king | NetHack gnome king | Caster | Leads a mob and empowers gnomes near it |
| Piercer | NetHack piercer | Standard | **Ambush**: clings to the ceiling and drops on whoever walks beneath, then crawls slowly |
| Living roots | Grasper family | Standard | Burst from the earth like a trap; **grasp** and crush the hero until the hero fights free; tougher and slower to break than tentacles |
| Rattlesnake | Rogue `R` | Swarmer | The snake's dry-tunnel cousin: a rattle warns, then a lunge whose venom also **saps strength** for a while |
| Leprechaun | Rogue `L` | Fodder | Darts in, **steals gold** and escapes with short blinks; killing it before it gets away drops the gold |
| **Umber hulk** (gatekeeper) | NetHack umber hulk | Boss | **Burrows** under the floor and surfaces beside the hero; a **gaze** that confuses a hero who faces it |

Nest: an ant hill that releases soldier ants.

### Cathedral, depths 21–25: the unholy

The Cathedral has no encounter resource yet: its floors fall back to the development factory.

| Monster | Classic source | Archetype | Movement and attack |
| --- | --- | --- | --- |
| Gargoyle | NetHack gargoyle | Brute | **Ambush** as a statue until the hero passes, then flight; stone skin |
| Wraith | Rogue `W` | Standard | Floats (flight) over chasms and low obstacles; a **draining** touch heals it |
| Ghost | NetHack ghost | Fodder | **Drifts through closed doors**; slow but hard to shake |
| Vampire bat | NetHack vampire bat | Swarmer | Flight; a **draining** bite |
| Phantom | Rogue `P` | Standard | Always **invisible**: given away only by a shimmer, its footsteps and its hits |
| [Medusa](medusa-plan.md) | Rogue `M`, NetHack medusa | Caster | Harness-ready elite. Her telegraphed gaze turns the hero to stone and the small snakes she summons close in to bite. Cathedral placement is pending |
| **Lich** (gatekeeper) | NetHack lich | Boss | Teleports in short blinks, casts, and **summons** the Garrison's skeletons |

Nest: a haunted reliquary that releases ghosts.

## Remaining capabilities

Each capability is a reusable component, action or strategy, authored on the monsters that use it; shared AI never names a monster. Proposed names are marked.

| Capability | Users | Builds on |
| --- | --- | --- |
| Grasp | Living roots | Ambush, poise |
| Armor rust and strength sap | Aquator, rattlesnake | Buff modifiers on armor and attributes |
| Gold theft | Leprechaun | `TheftComponent`, gold, `MonsterBlinkAction` |
| Ambush start actions | Piercer, gargoyle | `AmbushComponent`, attack indicator |
| Burrow | Umber hulk | Ground navigation, `InvisibilityComponent` |
| Confusing gaze | Umber hulk | `GazeSpell` with a confusion effect |
| Permanent invisibility | Phantom | `InvisibilityComponent` |
| Door phasing | Ghost | Clearance grid gates |
| Drain | Wraith, vampire bat | Attack payloads, healing |
| Raise skeletons | Lich | `SummonSpell` with a skeleton profile |

Flight, ambush and blink reuse the landed components: the gargoyle, wraith and vampire bat fly on the air grid, the graspers and gargoyle wait in an `AmbushComponent`, and the lich blinks with a `Spread` of 180 to land around the target rather than away from it.

### Grasp

**Living roots** burst from the earth and hold the hero; the Sewer's tentacle, first planned as their slimy twin, landed instead as a single water lurker that strikes from its pool without grasping ([monster catalog](../monster-catalog/README.md)). Like a trap, a grasper waits hidden in the floor; unlike a trap, the hero has to fight it.

- **Family:** `scenes/enemies/grasper/` holds `grasper_roots`; a later grasper look would be a variant with its own model, health, poise and squeeze damage.
- **Hidden:** an `AmbushComponent` keeps it under the floor in a dormant clip, marked only by a disturbed patch (a bubbling drain, cracked earth); it emerges as its wake clip. The Intelligence-based trap discovery may reveal it early (open decision 5).
- **Grab (proposed):** `MonsterGraspAction : MonsterAction` erupts under the hero and applies a `grasped` `StatusCondition` (proposed). A grasped hero cannot move or dodge but can attack, guard and use items. The squeeze deals damage over time.
- **Breaking free:** the grip ends when the grasper's poise breaks (blunt weapons break it faster), when it dies, or after `MaximumHold`. After a release it sinks back and can grab again after its cooldown. It never moves, so it needs no navigation.
- **Packs:** graspers join packs as stationary members at ordinary spawn points, so the monsters around a held hero get free hits. That pressure is the point.

### Armor rust and strength sap

- **Armor rust and strength sap:** the aquator's attack payload applies a timed buff that lowers armor, and the rattlesnake's venom one that lowers Strength, both through the existing modifier system. No new component.

### Gold theft

The leprechaun steals gold instead of an item stack and escapes with blinks, as the nymph does. What an escaped thief took is gone; nothing tracks it across floors.

### Ambush, burrow, gaze and invisibility

- **Ambush start actions:** an `OpensAmbush` action (landed for the sewer tentacle's eruption) is the move a monster springs out with in place of its wake clip, and a `Tell` node hints at a waiting monster (the tentacle's bubbles). Remaining: the piercer's drop (a timed attack whose indicator marks the floor below) and the gargoyle's waking roar before it flies, as opening actions; the gargoyle uses a cathedral statue prop as its disguise.
- **Burrow (proposed):** `MonsterBurrowAction : MonsterAction`. The actor submerges (untargetable and hidden, with a moving dirt trail), travels the ground grid to a point beside the target and surfaces with a knockback burst. It moves under floors, never through walls, so it needs no digging rules.
- **Confusing gaze:** Author a confusion effect for the umber hulk using the [gaze spell](../monster-authoring-design.md#signature-capabilities).
- **Permanent invisibility:** the phantom starts invisible through `InvisibilityComponent` and never drops it. A faint shimmer, footstep sounds and its own hits give it away, so it stays fair.

### Door phasing, drain and summon

- **Door phasing (proposed):** `NavigationProfile.IgnoresDoors` makes the actor plan with every gate open, and its collision mask leaves out door bodies, so a ghost drifts through closed doors.
- **Drain:** an attack payload share that heals the attacker by part of the damage it deals.
- **Raise skeletons:** Compose the lich's call from the [summon spell](../monster-authoring-design.md#signature-capabilities) and a skeleton profile.

## Encounters

- **Mines:** its gatekeeper scene, fit and name on `mines_encounters.tres` (turning `HasGatekeeper` on), the ant hill as its nest, and packs for the gnome family, ants, piercers, roots, rattlesnakes and the leprechaun.
- **Cathedral:** `cathedral_encounters.tres` (a `RealmEncounterProfile`) in `scenes/levels/encounters/`, named as `cathedral.tres`'s `Encounters`, with its gatekeeper, the reliquary nest and a `MimicChance`. Every realm already names `boss.tres` as its `BossProfile`, so gatekeeper floors take the linear boss plan as soon as its profile plans a gatekeeper. Its first pack placed there replaces the development fallback on its floors.
- **Packs:** each new pack is a `MonsterPack` in `scenes/levels/encounters/packs/`, listed in `encounter_catalog.tres`, with a placement per realm it belongs to (the realm's tag, a floor window, a weight and, for an open window, the third it keeps on deeper floors); a monster another realm also fields gets one more placement on its existing pack. Each needs a matching archetype pack in `scripts/balance/params.py` within the realm's depths. `simulate.py derive` writes stats, threat and the placements' weights and windows; `audit` checks them against the model.

## Art

- Built with the [Asset Studio](../../asset-studio/README.md) monster pipeline in the KayKit style. Humanoids use KayKit rigs: medium for gnomes, large for the umber hulk. They share the rig's clips where possible, and missing clips (cast, throw, hover) are authored per rig.
- Families share one look per rig: each tier's concept is drawn over the family's approved first tier, so tiers keep its face, proportions and finish and change gear, size, palette and one silhouette mark. Concepts stay empty-handed: tiers hold the game's own weapons on their hand slots, so a tier can swap weapons in its scene.
- The living roots get a simple chain rig and clip set (erupt, grab, squeeze, sink); the sewer tentacle's chain rig is a starting point.
- The piercer animates by transform and shader (squash and stretch, wobble) with no skeleton, like the blobs.
- Each monster lives in its own folder: `scenes/enemies/<family>/<family>_<tier>.tscn` and `<family>_<tier>_definition.tres`.

## Slices

Each slice lands playable: its realm's floors spawn the new roster, and the harness can stage each monster. Every slice: `dotnet build "Rogue Gauntlet.sln"`, targeted GdUnit4 suites while iterating and the full suite at the end, `simulate.py audit` clean for the new monsters, `inspect_resource.gd` on new resources, and a windowed look at each monster from the game's camera. Tests check observable outcomes, never values restated from a `.tres`.

1. **Sewer remainder.** Armor rust (aquator).
   - Verify: the aquator's touch lowers armor for its duration.
2. **Mines.** Gnome family, piercer, living roots (the grasp), rattlesnake, leprechaun (gold theft), umber hulk (burrow and gaze), and the ant hill.
   - Verify: a piercer stays hidden until triggered and its drop is telegraphed; burrowing never crosses walls; facing away avoids the gaze; a leprechaun that escapes keeps the gold and one killed first drops it.
3. **Cathedral.** Gargoyle (ambush and flight), wraith (flight and drain), ghost (door phasing), vampire bat, phantom (permanent invisibility), [Medusa](medusa-plan.md) (petrifying gaze and small snakes), lich (summon and blink), and the reliquary.
   - Verify a ghost passes a closed door that stops a walker, drain heals by its share, the phantom stays invisible, and the lich's summons are capped, unrewarded and leave with their caster. See the [Medusa placement plan](medusa-plan.md#realm-placement) for her Cathedral encounter.

## Open decisions

1. **Gatekeeper choices.** The umber hulk and the lich are proposed. The [troll concept](../../asset-studio/characters/troll/) is another option for the Mines and would spare the umber hulk's burrow and gaze capabilities. For the Cathedral, the [floor progression plan](floor-progression-plan.md#open-decisions) recommends the existing Vampire Overlord, who guards the Anchor in the [realm arc](../realms-and-monster-design.md#the-realm-arc).
2. **Drain flavor.** Rogue's wraith drains experience. Draining health fits the existing experience pacing model.
3. **Grasper discovery.** Whether the trap discovery roll can reveal hidden graspers and mimics early, as it does traps.
