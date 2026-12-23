# Debug harnesses

Open the scene in Godot and run it with **F6**. Each feature folder keeps its scene, scripts and supporting fixtures together. Harnesses author their own staging; the generic standalone-scene bootstrap skips this directory.

| Harness | Entry point | Purpose |
| --- | --- | --- |
| Room generation | [rooms/room_generation_harness.tscn](rooms/room_generation_harness.tscn) | Play any realm's room types and room groups, trap gauntlets included, with the game's hero, HUD, camera and lighting |
| Map generation | [maps/map_generation_harness.tscn](maps/map_generation_harness.tscn) | Preview production floors for every realm and floor profile from above |
| Combat | [combat/combat_harness.tscn](combat/combat_harness.tscn) | Interactive combat and spells with the game's debug menu, monster tactics and scripted traces; [guide](../../docs/combat-harness.md) |
| World effects | [effects/world_effect_harness.tscn](effects/world_effect_harness.tscn) | Replay and tune production trap/secret discovery, loot glow, blood hit and prop x-rays |
| Actor/item effects | [effects/actor_item_effect_preview.tscn](effects/actor_item_effect_preview.tscn) | Inspect one effect/subject, skin finishes, teleport fades and fitted curse wisps; [guide](../../docs/world-effects.md) |
| Scroll reading | [effects/runes/scroll_rune_study.tscn](effects/runes/scroll_rune_study.tscn) | Preview the production ring with its assigned scroll appearance; [guide](../../docs/world-effects.md#scroll-reading-preview) |
| Screen effects | [effects/screen_effect_harness.tscn](effects/screen_effect_harness.tscn) | Exercise overlays in gameplay; [guide](../../docs/screen-effects.md) |
| Loot supply probe | [balance/loot_supply_probe.tscn](balance/loot_supply_probe.tscn) | Headless: samples every loot source on seeded floors for the balance model's `simulate.py supply` |
| Encounter pacing probe | [balance/encounter_pacing_probe.tscn](balance/encounter_pacing_probe.tscn) | Headless: prints, per depth over seeded floors (`--pacing-depths=1-5 --pacing-seeds=50`), the share of floors each pack appears on, residents marked |
| Threat probe | [balance/threat_probe.tscn](balance/threat_probe.tscn) | Headless: plays monsters, packs and gatekeeper phases in the combat arena and records the damage they deal, for the balance model's `simulate.py measure`; `HeroBot` plays the hero there for `simulate.py bot` |

Shared pieces live beside them: `stage/` (the `DebugArena` world, its `DebugStage` wall arrangements and the sample floor), and the helpers behind two debug tools, `navigation/` (the clearance-grid overlay) and `playtest/` (the playtest recorder).

## Lighting, camera and floor

Every harness except map generation shows its subject as the game does. It lights through `scenes/levels/lighting/world_lighting.tscn`, the game's own environment with the **Dark level** switch, and the hero carries `scenes/player/player_light.tscn`; workbenches without a playing hero place that light beside their subject. The combat arena and the room harness use the game camera (`scenes/main/camera/game_camera.tscn`, its angle and zoom in `game_camera_profile.tres`), and the workbench cameras start at the same angle. Subjects stand on `scenes/debug/stage/sample_floor.tscn`, paved with the dungeon's stone floor tile; the room harness stands its rooms on their own floors. Map generation keeps its bright top-down overview, set on its level's lighting node.

## In-game debug menu

The **Debug** button in the gameplay HUD (debug builds only) has one submenu per tool in [`scenes/ui/debug/`](../ui/debug/). Each tool is a `DebugTool` child of `debug_menu.tscn`, listed in the menu's `Tools`, and its entries only call the tool's public methods, which harness scenarios and tests call directly. The menu's `World` names the `IDebugWorld` the tools act in: the `Level` in `main.tscn`, or the `DebugArena` at the root of the combat or room harness, which builds monster navigation from its own walls or its staged room. Entries a world cannot serve are disabled.

- **Items** (`ItemSpawnTool`): any authored item, with quality, curse and wand/staff spell pickers, a **Delivery** choice of drop, backpack or equip, and **Fill backpack**. Items authored into a folder of its `Categories` appear without code changes.
- **Spells** (`SpellCastTool`): any spell in its pool at a chosen level, cast with the hero's weapon hit, no wand or mana needed.
- **Monsters** (`MonsterTool`): spawn any monster under `scenes/enemies/` or the practice dummy, 1, 3 or 5 at a time in a ring around the hero, or scattered across an arena; toggles for AI, riposte, invulnerability and rewards; a forced defense mode; **Clear spawned** and **Kill all enemies**. In the game a spawned monster plays like a regular one: it targets the hero at once, attacks, defends, counterattacks and drops its rewards. The combat arena authors them passive instead (AI, riposte and rewards off). Either way a floor never saves them, and **Invulnerable** stops every hit, poison and burn ticks included.
- **Hero** (`HeroTool`): restore health, kill the hero, a **Loot magnet** switch that leaves loot where it lies until the hero walks onto it (for staging pickups), and **Statuses**: one switch per look in `scenes/buffs/conditions/`, held on the hero until switched off or **Clear all**. A look with an entry in the tool's `StatusEffects` brings its rules (frozen and the other holds stop the hero, chilled slows them, a mark makes them Vulnerable, weakened weakens them); one without shows alone, as burning and poison do, so no damage ticks while it is held. **Upgrade to match floor** makes the hero the balance model's expected hero of the world's depth (a level's floor, the arena's `Depth`), replacing what they had: their class at that depth's level with its share of attribute potions, at full health, and each worn weapon and armor piece swapped for a Normal, uncursed one of the same kind at the newest tier the floor drops (or the kind's highest below it), keeping a wand's crystal; a cursed piece stays. Better gear then comes from **Items**. The level and potion table is `expected_hero_profile.tres`, which `simulate.py derive --only classes --match expected_hero` writes.
- **Combat** (`CombatDisplayTool`): debug meshes (attack hit volumes and helpers), hurtboxes, hit effects, movement effects, camera shake, plain swing warnings, slow motion, and the combat and AI logs.
- **Level** (`LevelTool`): the navigation overlay, **Dark level**, an arena's **Walls**, map reveal, restart, **Change floor...** and the run seed (copy, or replay a run from one). Floor travel and the run seed need a generated `Level`.
- **Visual effects** (`VisualEffectsTool`): **Hide interface** for recording footage, door, monster and loot x-rays, atmospheric fog, ambient occlusion, focus blur, the realm effects (surface marks, drips, dust, wind, reflections), and a **Frame rate limit** of 30, 60, 90 or 120 FPS or the display's own rate for the session (the project runs at the display's rate on desktop and caps phones at 60 through `application/run/max_fps.mobile`; headless test runs and Movie Maker recordings run no slower for it). Hide interface hides every control in the `interface` group (the HUD with this menu, and the combat and room harness panels) and the labels drawn in the world on the `interface` render layer (prompts, monster names and health bars, notices), which the cameras stop drawing; damage numbers stay, as part of the action. **F1** (`debug_toggle_interface`; Fn+F1 on a Mac keyboard) switches it in debug builds, also while the menu is hidden, and it stays on across floors until switched off.
- **Playtest** (`PlaytestTool`): records a run across floors for the balance model's `simulate.py playtest` report; see [Calibration](../../docs/balance-model.md#calibration).

**Change floor...** jumps to any positive floor number, beyond current content too, keeping the hero, equipment, run seed and visited-floor state. It bypasses stair gates for testing; ordinary stairs keep their requirements.

Traps have no tool: gauntlet rooms play in the [room harness](#room-generation), floors place plate traps, and tests stage single hazards and plate traps themselves (`tests/TrapStaging.cs`).

## Room generation

The room harness is an arena (`DebugArena`) with the game's hero, HUD and debug menu, camera and lighting, in which you play one room at a time. Its panel picks the **Realm** (the [world atlas](../world/world_atlas.tres)'s realms, from the surface down) and the **Room**: the rooms placed in the realm, then the pool's other rooms of its look, entrances, exits and gauntlets, then room groups and every other room type under `room_types/` that suits it, so a new room type is playable before any floor places it. The production `RoomAssembler` builds the room in the realm's look, and the harness stands it with a two-tile corridor of the realm's floor and walls outside every doorway, between a group's rooms too. The hero waits in the corridor before the doorway nearest the camera, facing in; **Back to entrance** restores the hero and puts them there again.

- **Overrides:** Shape, Walls, Floor and Columns (the type's chance, off, or a specific pattern), the seed, quarter-turn rotation, **Furnishings** and **Motifs**, which furnishes as a floor carrying every motif (the default), none, or one of the realm's motifs. Overrides never change production Resources.
- **Walkability overlay** colours standable floor: green is reachable from the doorways, blue is reserved circulation or a stair landing, red is an inaccessible pocket.
- **Overview camera** frames the whole room from above instead of following the hero, for layout reviews and screenshots.
- **Play:** hazards, doors and furnishings act as on a floor, and monsters spawned from the debug menu navigate the room (the arena rebuilds its navigation from the room's collision on every rebuild). Trap gauntlets wake as the hero nears them; gauntlet rooms live in `scenes/levels/rooms/room_types/gauntlets/`.
- Generation errors appear in the status panel and Godot output.

The [level folder guide](../levels/README.md) identifies where to change generator code, room presets and furnishing assets. Rebuild after editing a preset; the shared Resource remains the authored definition.

## Map generation

The map harness instances the production level and lists the realms of its generator's world atlas; it keeps no catalog of its own. It builds the selected floor of the selected realm with the production generation, corridor, wall and furnishing pipeline and frames it from above. The **Floor** picker reaches every floor of the realm; its last floor shows the descent room in the next realm's look, which the status line names. The **Profile** picker builds from **Realm's plans**, as the game does (a gatekeeper floor's boss plan included), or pins any floor profile in `scenes/levels/generators/floor_profiles/`, each with its own layout, map size and room count. R advances the run seed; the panel also takes a manual run seed and rebuilds without advancing it. **World report** audits the whole world without generating a floor (`WorldAudit`) and writes `user://world_report.md`: floors that cannot be built, content no floor can draw, stand-ins, and per realm floor the plans, motifs, rooms, headline candidates and packs it can hold. **Play floor** launches `main.tscn` in an unsaved run at the exact previewed run seed, depth, and optional floor profile override (subsequent floors resume normal realm plans).

## World effects

World, actor/item and scroll previews share tabs through `effect_harness_navigation.tscn`; open any of the three entry scenes and the tabs navigate among them. `EffectPreviewCamera` starts at the game camera's angle and provides right-drag orbit and wheel zoom plus the game's camera bindings; **Game view** returns to the game's angle and zoom.

The **World effects** tab stages production trap/secret discovery, loot glow, blood hits and prop x-rays. Select a world effect, then use its reveal/replay or visibility button. Discovery starts concealed; choosing an option resets the original surface. Loot loops continuously. Glow and blending options belong to discovery, and wall styles to secret-door and x-ray previews. These are preview-only settings: x-rays honor production behavior and do not alter AI, discovery or the global debug toggles.

The **Actor / item effects** tab shows one effect on one subject with replay/clear, actor pose, playback and **Dark level**. Subject labels and scenes are authored together in its `Subjects` dictionary; `EffectPreviewStage` and `EffectPreviewControls` prepare actors and build controls. Replay restarts bursts and sustained effects. **Faceted shading** and **Polished steel** appear only for the applicable skins, and **Preview full teleport** only for teleport effects on actors, running the gameplay fade, relocate and fade-in. Emissive effects have matching local lights; material-only skins and invisibility do not. Frozen changes only the appearance here; Flash Freeze shows the paused pose in play.

The **Scroll reading** tab shows the approved ring and its assigned paper appearance, with replay, slow motion/pause, still-frame inspection and **Dark level**. It uses the production renderer and the current run's appearance assignments.

Review movement dust and dash feedback in the combat harness: move and dodge the hero, toggle **Combat → Movement effects**, and add walls under **Level → Walls**; see the [movement presentation guide](../../docs/movement-feedback.md). The [screen-effect harness](../../docs/screen-effects.md) exercises fullscreen overlays in gameplay.

## Recording footage

[`recording/shot_recorder.tscn`](recording/shot_recorder.tscn) films one scripted shot for trailers and clips. A shot is a JSON file ([`recording/shots/`](recording/shots/) holds the teaser's): a world, a generated floor (`"world": "floor"` at a `seed` and `depth`), one `room` of a `realm` in the room harness, the open combat `arena` (its practice target removed, monster AI off until an `ai` step) or the `map` harness, whose `map` step shows a `realm`'s `floor` at a `seed`, and a timeline of `steps` at video seconds. The steps act through the debug tools and the hero's own input actions: `teleport` (to a room's middle, by type id or slot, or `largest`), `goto` (walks the floor's navigation to a room at a `strength` pace), `walk`, `press` (any input action, such as `secondary_action` to cast a staff's spell), `give`, `spawn`, `hurt` (takes a share of the nearest monster's health, to show what it does when wounded), `cast`, `dark`, `reveal`, `doors`, `invulnerable`, `mana`, `heal`, `kill_all`, `ai`, `target` (narrows every "nearest monster" below, the camera's and walks' included, to scenes whose path contains `path`, such as a boss among its escorts), `hide_hero` (hides the hero's model, so a monster performs for the camera alone) and `debug` (`navigation`, `hurtboxes` or `hit_volumes`; a deterministic take recorded with and without them lines up frame for frame). `camera` eases the view over `seconds` to a `size`, `yaw` and `pitch` (the game's view is 20, 45° and 50°; a lower pitch shows a monster's height), looking at the `hero`, the nearest `enemy` or the middle `between` them, raised by `lift`; the hit shake still plays on top. `timescale` eases the world's speed for slow motion while the timeline keeps running in video time. The interface is always hidden, the labels in the world with it; `"plates": true` brings back monster names and health bars and the prompts over doors and chests, and `"xray": false` hides the outlines through walls. Run it windowed under Movie Maker, which renders every frame at a fixed rate however slow the scene, so a take repeats exactly:

```bash
/Applications/Godot_mono.app/Contents/MacOS/Godot --path "$PWD" res://scenes/debug/recording/shot_recorder.tscn \
  --resolution 1920x1080 --fixed-fps 60 --write-movie /tmp/shot.avi -- --shot="$PWD/scenes/debug/recording/shots/battle_open.json"
```

The log's `SHOT_START frame=N` marks the timeline's first frame, so the loading before it can be trimmed. Write the movie outside the project. The [`gameplay-video` skill](../../.agents/skills/gameplay-video/SKILL.md) records shots in batches, reviews them and cuts them into a video; [`recording/cuts/teaser.json`](recording/cuts/teaser.json) is the teaser's cut.

## Rendering regression check

Run `scripts/verify_helper_rendering.gd` windowed after changing actor helper passes or world fog:

```bash
.agents/skills/godot-mcp/scripts/godot.sh --path "$PWD" --windowed --audio-driver Dummy --fixed-fps 30 \
  --script res://scripts/verify_helper_rendering.gd -- /tmp/rogue-helper-rendering
```

It uses the combat harness's production skeleton and x-ray component, checks emerging and standing actors for unwanted helper color under fog, checks the teleport depth pass, and checks the silhouette behind a low wall at two camera clip ranges. It saves comparison PNGs and exits nonzero on failure. Headless rendering cannot run this pixel check. Add `--rendering-method mobile` to verify the Mobile renderer too.

## Spells

Cast spells in the [combat harness](combat/combat_harness.tscn): **Spells** casts any spell at any level with the hero's weapon hit, and a wand or staff from **Items** casts its bound spell for mana. **Monsters → Count** places several targets around the hero, **Level → Walls** switches the arena's wall arrangement (Default, One wall, Open or Small room, `DebugArrangement` resources on the shared `debug_stage.tscn`; the arena starts open), and **Level → Dark level** darkens it as a dark floor; equip a torch or lamp to open up the view. The arena rebuilds monster navigation for each arrangement. Spell scenes compose `VisualEffectTimeline` with focused motion components whose exports and materials tune in the Inspector; the walls show how [area visuals clip](../../docs/weapon-attack-system.md#elemental-spells) around corners and through doorways.
