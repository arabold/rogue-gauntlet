# Rogue Gauntlet Architecture

This document provides a high-level overview of the Rogue Gauntlet project structure and architecture, focusing on core concepts and component interactions. For implementation details, please refer directly to the source code.

## Core Architectural Principles

Rogue Gauntlet is built upon the following key principles:

- **Composition, Strategy & Factory:** Actors and interactive props are constructed by composing focused `[GlobalClass]` child `Node` components (`HealthComponent`, `MovementComponent`, `AttackController`, etc.) behind thin root facades (`Player`, `EnemyBase`). Behavior varies via stateless `[GlobalClass] Resource` strategies (`RoomLayoutStrategy`, `UnlockMethod`, `EnemyTacticalStrategy`, `ScrollEffect`), while factories and `ScenePool` instantiate or clone runtime copies (`CreateRuntimeCopy()` / `Duplicate()`) so authored `.tres`/`.tscn` definitions remain immutable.
- **Editor-First `[Export]` Authoring:** Tunable attributes, configurable actor states, and authored `Node`/`Resource` dependencies are exposed as `[Export]` `{ get; set; }` properties with `IsNodeReady()`-guarded reactive setters rather than C#-only `GetX()`/`SetX()` methods or implicit `GetNode` lookups. Missing required references are surfaced as configuration warnings/errors; unassigned optional references cleanly disable that capability.
- **Three-Tier Notification Model:**
  - **Local component events (`[Signal]`):** Components emit Godot `[Signal]` delegates for parent/sibling coordination and editor signal wiring (using plain C# `event` only for non-`Variant` `in` struct payloads like `DamageContext`).
  - **Observed runtime data (`ObservableResource`):** Runtime-mutated resources route `[Export]` setters through `SetValue(ref field, value)` to emit `Resource.Changed`.
  - **Cross-system broadcasts (`SignalBus`):** Decoupled game/UI systems communicate via `SignalBus` static emit helpers, wrapping subscriptions to long-lived emitters in `this.SubscribeUntilExit(...)`.
- **Seeded Determinism & Delta Persistence:** Untouched floor content is reconstructed deterministically from the run seed and isolated RNG streams (`GenerationRandom.DeriveSeed`); saves record only player state and floor deviations (`LevelItemPersistence`, `FloorDiscovery`, `DoorAccessSaveData`, cleared entity IDs).
- **Effect composition:** Reusable visual scenes combine focused timing and geometry nodes. Authored strategy Resources select presentation behavior while each cast owns its mutable state.

## System Overview

The following diagram illustrates the major logical systems within Rogue Gauntlet and their primary communication pathways.

```mermaid
graph TD
    subgraph Core & Session
        SignalBus[(Signal Bus)]
        GameSession[GameSession & RunState]
        ScenePool[ScenePool]
        Resources[Authored Resources / ObservableResource]
    end

    subgraph Level & World
        Level[Level & MapGenerator]
        FloorDiscovery[FloorDiscovery & Access]
        ItemPersistence[LevelItemPersistence]
    end

    subgraph Gameplay Systems
        Player[Player & Components]
        CombatSystem[Combat & ActionGate]
        EnemyAI[EnemyBase & AI Strategies]
        ItemSystem[Inventory & ItemIdentity]
    end

    subgraph Presentation
        UISystem[HUD & Inventory UI]
        CameraSystem[Camera System]
        EffectsSystem[World & Screen Effects]
    end

    %% Session & Level Flow
    GameSession -- Configures Seed/RunState --> Level
    Level --> FloorDiscovery
    Level --> ItemPersistence
    Level -- Spawns --> Player
    Level -- Spawns --> EnemyAI

    %% Resource & Pool Usage
    ItemSystem -- Clones Runtime Copies --> Resources
    CombatSystem -- Spawns/Despawns --> ScenePool
    EffectsSystem -- Spawns/Despawns --> ScenePool

    %% Cross-System Notifications via SignalBus
    Level -- LevelLoaded / RoomEntered --> SignalBus
    Player -- PlayerSpawned / Stats --> SignalBus
    CombatSystem -- Combat / XP Events --> SignalBus
    ItemSystem -- Item / Action Slot Events --> SignalBus

    %% Systems Reacting to SignalBus
    SignalBus --> UISystem
    SignalBus --> EffectsSystem
    SignalBus --> FloorDiscovery
    SignalBus --> GameSession
    Player --> CameraSystem

    style SignalBus fill:#ccf,stroke:#333,stroke-width:2px
    style GameSession fill:#f96,stroke:#333,stroke-width:2px
    style Level fill:#9cf,stroke:#333,stroke-width:2px
    style Player fill:#9f9,stroke:#333,stroke-width:2px
    style CombatSystem fill:#f66,stroke:#333,stroke-width:2px
    style EnemyAI fill:#ff9,stroke:#333,stroke-width:2px
    style UISystem fill:#6ff,stroke:#333,stroke-width:2px
```

## Key System Descriptions

Actor appearance effects, including invisibility, share the local world-effect host and source-owned surface controller. Gameplay-facing adapters request authored effects and observe their state; they do not maintain separate rendering clocks.

Monster attacks telegraph on the shared attack clock with their wind-up and with ground warnings for attacks whose reach the body does not show.

- **Signal Bus (`SignalBus.cs`):** A central, singleton event bus. Systems emit signals (events) to the bus, and other systems subscribe to signals they care about, enabling decoupled communication.
- **Game Flow:** The `GameSession` autoload coordinates menus, save slots, run identity, level transitions and the run's end, and nothing else. It saves on floor arrival and on leaving the game; the hero's death replaces the save with a record of the fallen run ([run lifecycle](docs/run-lifecycle.md)). Run-wide state (run seed, gameplay loot counter, cleared entities, identification, statistics) is a plain `RunState` it owns and hands to each level; player capture and restore is the static `PlayerSaveCodec`. It is not a gameplay registry: components reach run and floor context through their `Level`. The `LoadingScreen` autoload shows the depth card over every floor load the session starts ([user interface](docs/user-interface.md#in-run-screens)).
- **Level Manager:** Handles seed-based procedural generation of game levels — assembling rooms from room types, connecting them with corridors, building reachability, placing traps, occlusion and the navigation grid, and spawning the player and enemies. Each realm selects its theme, room schedule, floor plans (a `FloorProfile`: a room layout strategy plus a corridor connector), encounters and corridor tiles; corridors are styled by `CorridorStep` strategies along inward-facing walls. Connectivity is doorway-driven: every doorway is connected and every room reachable. Generation hands gameplay a `GeneratedFloor` that holds the layout and answers every spatial query; the generator checks its own placements against the same instance, so the two cannot drift. Special encounters are planned once by the mob factory, before access and loot, and the realm's shop keepers stand as solid props before loot. See `docs/level-design.md` for the full pipeline.
- **Door Access:** Door scenes compose optional per-instance locks, secret discovery and interior-gate identity with motion/navigation; components announce state changes and the door presents them. Ways to unlock are authored strategy Resources on the lock definition, and passive discovery is a reusable component shared by secret doors and pressure plates. The actor-neutral interaction executor supplies actor context for reserved, atomic key/pick spending. Level-local generation validates matching key sources and persists access separately from exploration. See [Door access](docs/door-access.md).
- **Room Assembly:** A `RoomType` Resource composes one strategy Resource per axis (shape, doorways, wall style, floor style, columns, furnishing steps); `RoomAssembler` runs them in a fixed order on separate streams against a per-attempt blueprint that validates every piece and keeps doorways reachable. A room owns its doorways: assembly hands it its tile map as data and fills each doorway with its wall style's door, opening frame or nothing for good, and the level only connects, places and locks what rooms built. Rooms and styles are shared across realms via theme tags. Sunken pools, water channels, and basins integrate directly into room assembly with animated water shaders. Content is data: props, groups and styles are small `.tres` files; new behaviour is a new strategy class, not a new room class. A shared walkability grid also gives the floor its reachable space for spawns and loot. See [Level design](docs/level-design.md#room-assembly).
- **Generation Randomness:** A per-generation context owns independent layout, monster, item-placement, and decoration streams. Resource strategies receive RNGs explicitly; stable reward sources derive their loot streams from source identity. Gameplay-time randomness retains its own saved continuation counter. See `docs/randomness-and-seeds.md` for current behavior and persistence limits.
- **Map Visibility (Fog of War):** The level's `FloorDiscovery` node discovers space through bounded top-down line of sight, stopping at walls and at thresholds whose doors are closed, read from the doors themselves. Persistent sub-tile exploration history feeds a world-aligned screen shader with smooth inward edges and reveal fades; permanent caps cover void. Room entry remains independent of discovery. Tile-based content gates and x-ray indicators read explored history only through `ExplorationVisibility`; the level saves it per depth together with door and plate discoveries. See [Level design](docs/level-design.md#map-occlusion-and-fog-of-war).
- **Actor/item VFX:** Actor-local hosts own burst/sustained scene lifetimes and cosmetic randomness. One surface controller arbitrates cloak and skin materials; death restores their baseline before corpse fading. Item auras follow runtime item knowledge and extend to inventory slot and equipment previews, and emissive weapons carry short-range `FlickeringLight` sources. Committed inventory notifications drive consumable feedback. See [world effects](docs/world-effects.md).
- **Presentation Fades:** A reusable `FadeOutComponent` eases 3D content out via instance-local material/modulate alpha overrides (compatible with the Mobile renderer). It backs dying enemies (`DeathComponent`) and is available for props or other despawning actors. Fog presentation owns its separate sample-based fade, and multi-mesh actor shader fades use a two-pass depth pre-pass + color pass (`SurfaceAppearanceController`).
- **Scene Pooling (`ScenePool.cs`):** Short-lived combat and presentation scenes (projectiles, floating damage numbers, hit effects, world effects) are spawned and recycled via `ScenePool.Spawn<T>` / `ScenePool.Despawn` and reset per-spawn state in `IPooledNode.OnSpawnedFromPool()`.
- **Player Controller:** The player root acts as a thin facade for its authored scene. Input, stats synchronization, inventory side effects, interactions, buffs, attacks, movement, health, and hit detection live in focused child components, with runtime player resources copied from authored defaults on spawn. Locomotion animation and movement cues consume resolved motion through sibling presentation components; they remain independent of movement mechanics. See [movement presentation](docs/movement-feedback.md).
- **Combat System:** Governs combat mechanics, including attack execution, damage calculation, hit detection (often using attack nodes and `HurtBox` components), and status effect application (`Buffs`). On-hit payloads resolve at the hurtbox after surviving direct damage. Actor-local status presenters reconcile source-owned conditions with movement and visual effects; hurtboxes can also accept a source-owned shield that absorbs and reflects resolved damage. Player weapons, items and innate monster actions use shared spell definitions and effects through their existing activation owners. Actor-specific controllers resolve authored attack definitions and rig animation profiles; a shared execution clock coordinates animation, contact, projectiles, recovery, and interruption. A shared token-owned pose component handles attacks, defenses and forced reactions while the actor AnimationTree handles locomotion. Actor-local action gates arbitrate commitment, and movement enforces their restrictions for both players and enemies. Weapon grip Resources adapt canonical item axes to shared rig sockets. Melee contact uses actor-local physics queries configured by Resource profiles; optional swooshes trace authored weapon markers on the same contact timeline without owning collision.
- **Enemy AI:** Controls the behavior of non-player characters. Enemies are scene-composed actors with reusable behavior components and resource-driven behavior profiles for monster-specific tuning such as detection, roaming and action choices. Each enemy's brain is a small state machine (idle, patrol, chase, search, flee) sitting above dedicated perception (sight/hearing) and navigation (shared clearance-grid flow fields) components, with a timed-action layer gating animations and attacks. Definition-driven monsters separate immutable identity/defaults and strategy Resources from per-instance component state. An authored tactical strategy creates an isolated selector per actor to resolve bounded retreat and attack opportunities. Actions are polymorphic Resources (attack, spell, dash) with target selectors, conditions and weights; a per-actor runtime keeps their cooldowns and chooses one, and each action starts its own executor, so new action kinds never change the behavior host. Optional components add capabilities such as health phases, dashes, ambushes and theft, and movement strategies cover gaits such as erratic flight; shared AI code never names a particular monster. Existing action gates retain execution authority. Strategies request movement, attacks and defenses through existing actor-local executors; scenes compose capabilities independently. The roster, tactical policies and editable assemblies are described in [Monster authoring](docs/monster-authoring-design.md). More specialized monsters should prefer new scenes/resources before adding global systems.
- **Traps and Triggers:** Every trap derives from `Trap` (depth-scaled damage in the trap faction, seeded rolls). Visible hazards (`TrapHazard`: wall spouts, pendulum blades) never keep their own time: a `TrapGauntlet` drives its member hazards from one clock, so a gauntlet room reads as one rhythm. Hidden mechanisms use the trigger model: a source (a `PressurePlate`) reports on/off changes to its `TriggerOutputComponent`, whose stateless `TriggerMode` (pulse, hold or latch) carries them to `ITriggerable` receivers such as spike bursts and wall launchers. See [triggers](docs/level-design.md#triggers), [trap gauntlets](docs/level-design.md#trap-gauntlets) and [combat](docs/combat-system.md#trap-hazards).
- **Debug Tools and Harnesses:** Each debug capability exists once, as a `DebugTool` in the HUD's debug menu acting on an `IDebugWorld` (a `Level`, or the `DebugArena` of a harness). The combat, room and map harnesses host that same menu and add only their own staging, and tests drive the same tools. See [debug harnesses](scenes/debug/README.md).
- **Item System:** Manages game items, including inventory, equipment, consumables, and their effects. Item Resources define authored behavior; a factory creates independent runtime copies under explicit Resource policies. The player inventory controller coordinates ownership and use; a level-local component reconstructs seeded items and persists differences. Inventory resources and item-slot resources are runtime state copied per player instance. Item events are emitted when items are used, equipped, picked up, dropped, or destroyed.
- **Stats & Itemization:** Actor stats are composable rather than fixed fields. Player primary attributes (Strength, Dexterity, Vitality, Intelligence) plus base secondary stats resolve as `base + attribute derivation + active modifiers` (additive then multiplicative); a `StatProfile` resource holds the attribute-to-stat derivation rules and is the seam classes plug into. Buffs target actor-neutral health and optional stat-modifier capabilities, while equipment contributes `StatModifier`s registered under its source object, so each effect reverses exactly without drift. Equipment that drops rolls an always-visible quality from a `QualityLadder` whose qualities are introduced by depth: Poor and Superior get a word and a base-stat scale, while Magic and Rare get affixes from the definition's `EquipmentRollTable` (depth-gated `Affix` tiers produce per-instance `RolledAffix`es), plus a possible hidden, sticky curse, all from the per-run seeded loot RNG at creation; a rolled item is a duplicate of the shared definition and is persisted with its quality, adjective, scale, affixes, curse and what the player knows about them. Weapons and armor also carry a `Tier` (the base item's ladder rung, independent of rolled quality), and shared loot pools carry each entry's depth eligibility so one authored pool serves every table and depth. Tables give each category pool its own probability budget before choosing a variety, keeping supply rates independent of the number of equipment definitions; a drop profile adds a source's chance, roll count and creation policy. This is distinct from the type-level identification disguise system. See `docs/stats-and-itemization.md`.
- **Item Identification:** Potions, scrolls, and jewelry (rings/amulets) hide their true identity behind a per-run disguise (a random appearance — descriptor plus model — assigned to each item *type*, not each instance; identity definitions have no model of their own) until discovered by use, wearing, or a scroll of identify — drawing on the original *Rogue*. `IIdentifiable` is the shared contract across the two identity-bearing branches (`IdentifiableItem` for consumables, `IdentifiableEquipableItem` for jewelry), since C# single inheritance keeps them from sharing a base class. Scroll effects that aren't stat buffs (identify, enchant, teleport, summon) are authored `ScrollEffect` strategies rather than bespoke item subclasses; effects needing a chosen item route through an inventory targeting mode. See `docs/item-identification-system.md`.
- **Character Classes:** Playable classes are designer-authored `CharacterClass` resources (visual model, attribute block, class `StatProfile`, starting gear, pre-identified item types) collected in an ordered `CharacterCatalog`. The class is chosen in a menu carousel at new-game start, persisted per save slot by id, resolved by `GameSession`, and applied by the player on spawn — including swapping the shared-rig KayKit model at runtime. Classes supply the `StatProfile` seam described above. See `docs/character-classes.md`.
- **UI System:** Responsible for displaying all user interface elements, such as the HUD, menus, inventory screens, and dialog boxes. Primarily reacts to signals from the `SignalBus` to update displayed information based on game state changes.
- **Audio:** The existing session scene composes playback/music controllers. Actor-local audio components adapt accepted execution and resolved movement into presentation broadcasts. Target contact outcomes supply material impacts. Cue Resources remain editor-authored configuration, and mixing/preferences stay separate from gameplay state. The shared camera rig supplies the player-centered listener. See [audio system](docs/audio-system.md).
- **Camera System:** One `GameCameraRig` scene follows the hero with a Phantom Camera at the angle and zoom of a shared `GameCameraProfile`; the game and the combat arena instance it, and workbench cameras start at the same angle.
- **World Lighting and Navigation:** A world (a generated level, a debug arena or a workbench) implements `ILitWorld` and owns one `WorldLighting` node: the game's shared environment and darkness. The hero's light and torch fixtures find it through their ancestor world and follow its `DarknessChanged`, so every scene lights and darkens the same way. An equipped torch or lamp enables the hero's forward shadow light. On unlit dark floors, overhead fill and a player-centered screen effect define the visible area. Monsters find their grid the same way, through an `INavigableWorld` ancestor, so a level and an arena navigate alike.
- **Floor Atmosphere:** A realm selects an authored collection of effect scenes. The level-local atmosphere host owns their lifetime and shared lighting gate; individual effect nodes own rendering and Inspector tuning. Shared cosmetic floor context supplies spatial fields without affecting gameplay or generation. Haze and particle layers compose independently. A world-local airflow drives opted-in prop motion components, with shared force profiles and per-prop response state. See [level atmosphere](docs/level-design.md#lighting-and-atmosphere) and [ambient motion](docs/ambient-motion.md).
- **Effects System:** Manages visual effects, such as particle effects for attacks or screen shakes, often triggered by signals from other systems (e.g., `CombatSystem`). There is no audio yet. Full-screen status overlays live on a screen-effects layer in the gameplay scene, between the 3D world and the HUD. `Main` binds the spawned player to it, and drivers map player health and the `StatusCondition`s that buffs declare to effects, so status sources never reference presentation.

## Directory Structure Overview

- [`/asset-studio`](asset-studio/README.md) owns visual authoring, including Blender character sources and item recipes. Selected concepts, sources, and published catalogs live here. Temporary reviews go to the OS work root and game-ready art goes to `/assets`. Gameplay definitions and scene composition live under `/scenes`.
- `/scenes`: Contains Godot scene files (`.tscn`) representing game entities, levels, UI elements, and reusable component assemblies. Scenes often have a root node with attached C# scripts.
  - Subdirectories (`/player`, `/enemies`, `/items`, etc.) organize scenes by feature area.
- `/scripts`: Holds core C# script files (`.cs`), particularly singleton/event infrastructure such as `SignalBus`, base classes, interfaces, and logic not directly tied to a specific scene node initially.
- `/common`: Contains reusable C# code, utility classes, interfaces, and base classes that are generally applicable across different parts of the project (e.g., `ObservableResource`, `NodeSubscriptionExtensions`).
- `/tests`: Contains GdUnit4 C# unit and integration test suites compiled into the `Debug` configuration.
- `/assets`: Stores all raw art, audio, 3D models, fonts, and other media files used by the game. Godot's import files (`.import`) will reside alongside them.
- `/addons`: Includes third-party plugins or extensions integrated into the project via Godot's addon system (e.g., Phantom Camera, Lines and Trails 3D).
- `/docs`: Contains supplementary documentation files, feature deep-dives, and implementation specs (`docs/specs/`).

## Contribution Guidelines

When adding new features or modifying existing ones:

- Adhere to the **Composition, Strategy & Factory** and **Editor-First `[Export]`** principles: build functionality from `[GlobalClass]` node components and `[GlobalClass] Resource` strategies wired via `[Export]` properties.
- Follow the **Three-Tier Notification Model**: `[Signal]` delegates for local component events, `ObservableResource` for observed runtime data, and `SignalBus` (with `SubscribeUntilExit`) for cross-system broadcasts.
- Consult `AGENTS.md`, `.agents/skills/godot-csharp/SKILL.md`, and `README.md` for project setup, Godot 4.8 C# idioms, Mobile renderer rules, and testing workflows.
- Keep this `ARCHITECTURE.md` updated if significant changes are made to the core structure or principles.
