# Randomness and seeds

Implemented reproducibility and persistence rules. Seeds reproduce initial scenarios within the same build/content and inputs; they do not replay arbitrary combat, physics or player history. Algorithms and seed derivation live in [GenerationRandom](../scenes/levels/generators/GenerationRandom.cs) and [RunState](../scripts/RunState.cs).

## Run and level seeds

A new run chooses one random 32-bit seed (short enough to read and retype); saves retain it and the current depth. Each depth derives its own level seed, which its `Level` exposes to everything on the floor. Run-wide state (the run seed, gameplay loot counter, cleared entities and identification) lives in one `RunState` that the session hands to each level. Regeneration rebuilds the initial scenario rather than advancing a global RNG. Code, content ordering and draw-order changes between builds may change scenarios; historical seed outputs are not preserved before release.

**Replaying a run.** In debug builds the in-game debug menu shows the run seed, copies it to the clipboard, and **Replay run...** starts over from depth 1 with that seed or any pasted one. An active game restarts in its slot and class, replacing that save; a scene run without a game reloads an unsaved run. The replay reproduces floors, encounters, source rewards and disguises; gameplay-time rolls follow only if the player repeats the same actions (see below). `GameSession.StartNewGame` takes the same optional seed.

## Generation streams and source rewards

| Domain | Purpose |
| --- | --- |
| Run schedules | From the run seed alone, so every floor of a run agrees: each realm's headlines and motifs, the run's rare rooms, the floors of unique plans (the labyrinth), trap gauntlets, fountains, the Unique set and the [finds a run is owed](stats-and-itemization.md#loot-pity) |
| Layout | Floor plan choice, room selection and assembly (including secret doorways), placement and corridors |
| Encounters | Initial monsters, packs, facing and chest mimics |
| Item placement | Chests, traps, plate traps and loose finds |
| Fountains | Each floor's fountain design and position |
| Decoration | Corridor and wall mesh variants |
| Arrangements | Independent per-room furnishing choices |
| Access | Lock and key placement |
| Source loot | Rewards derived from stable source identity |
| Identification | Per-run, per-category appearance assignment |
| Cosmetic | Presentation only (fixtures lit, atmosphere, where a drop lands), never shifting gameplay streams |

Strategies receive explicit RNG inputs and retain no shared mutable sequence. Isolation prevents accidental draw-order coupling, but intentional dependencies remain: different geometry changes valid encounter or loot positions.

Generated enemies, authored spawns and reward sources receive stable identities within the supported build/content. Opening chest A before B does not change their initial rewards. Each loose-item spot is a reward source too: its own stream, its profile's chance and roll count, and reward-style instance ids. Rebuilding a floor does not consume gameplay-time loot events.

## Gameplay-time randomness

Dynamic operations such as enchantment and rewards without a stable source use a separate saved continuation counter. It advances per RNG request, not per draw, and each request hashes the requesting floor's level seed with the counter in the `gameplay-loot` domain, so a roll during a stair fade still belongs to the floor being left. Actor combat streams are local to their explicit source/identity; navigation, physics and AI decisions are not a deterministic replay system.

Secret door and plate detection use local gameplay streams separate from generation and source loot. Saved discoveries persist, but future failed/successful rolls are not a replay guarantee after reload. Identification uses separate category streams and saves both appearance assignments and discoveries. Item copies and restoration preserve actual rolls without requesting randomness.

## Saved world differences

Untouched floor content regenerates from its seed. Saves retain deviations rather than full floor snapshots:

- Cleared enemies, destroyed nests, killed finite summon slots, gatekeeper defeat, drained fountains and sold shop offers.
- Exact explored tiles, discovered plate identities and discovered/locked/current-open door deviations per depth; closing an explored door does not reopen it on restore.
- Removed or changed baseline items, added/player-dropped items and activated reward sources.
- Carried item identities, quantities, rolls, food state and equipment references.

Activated-source records retain enough authored inputs and activation location to reconstruct rewards after their owner is gone. Restoration rebuilds the baseline and rewards, applies validated changes, and restores claimed/open state without firing new pickup, reward or identification effects.

Living enemies reset health, position and tactical state on revisit; active timed buffs are not currently restored. Large-actor placement uses bounded deterministic layout retries unless an authored boss anchor supplies placement. Encounter determinism does not certify navigation or balance. See [level design](level-design.md), [items](stats-and-itemization.md#item-ownership-food-and-persistence) and [combat persistence](combat-system.md#enemy-decisions-and-persistence).

## Save compatibility and acceptance

When a run saves, and how death turns its save into a record of the fallen run, is in [runs, saving and permadeath](run-lifecycle.md). `SaveGame.CurrentVersion` in [SaveGame.cs](../scripts/saves/SaveGame.cs) is the sole supported-version value. Missing or mismatched versions require a new run. There are no migrations, legacy DTO adapters or fallback conversions. Rejecting an incompatible or invalid save must not overwrite it. Current-version inventory and floor restoration must still preserve supported state correctly.

Verify actual regenerated layouts, encounter definitions and positions and rewards, not merely equal seeds, and save, resume and revisit after changing supported world state. Test and command guidance belongs in [AGENTS.md](../AGENTS.md), with remaining acceptance in the [roadmap](development-roadmap.md).
