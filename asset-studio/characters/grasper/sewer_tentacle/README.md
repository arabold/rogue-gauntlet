# Sewer Tentacle

One tentacle of the Sewer's ambush grasper, after the tall middle one of the [Sewer Tentacles concept](../sewer_tentacles/reference.png). The body is procedural: `sewer_tentacle` in [`items/creatures.py`](../../../items/creatures.py) builds the tube, suckers and slime, and the `procedural` part of [`reconstruction.json`](reconstruction.json) rigs it. It needs no Tripo job, so it can always be rebuilt with `reconstruct build` ([character workflow](../../../character-workflow.md)).

- It fits the game's pool pieces: bank floor at y = 0, water at y = −0.56, opaque pool bottom at y = −1.65, which hides everything below it. The origin is the pivot at floor level, about 0.9 m inside the pool from the bank, and it strikes along +Z.
- The rig is one chain. `Root` points 0.9 m down into the pool and raises or sinks the whole tentacle; `Segment1` to `Segment8` and `Tip` run up to 3.22 m.
- `Slam`, `Sweep`, `Hit` and `Death` start on the first frame of `Idle`. `Emerge`, `Erupt`, `Slam`, `Sweep` and `Hit` end on it exactly, so returning never pops.
- Blender writes a new `.blend` on every build, which marks the catalog entry stale. Rebuild only for a real change, then export.

Clips are keyed at 24 fps. The attack timings in the game follow these numbers:

| Clip | Length | Motion |
| --- | --- | --- |
| `Submerged` | hold | Root sunk 4.45 m and the hook held compact and leaning back: the whole mesh lies between y = −5.35 and −1.84, under the pool bottom |
| `Emerge` | 0.54 s | Rises hook first: it shows above the pool bottom from 0.05 s and above the water from 0.12 s. It overshoots to 2.75 m and settles into the first frame of `Idle`. Anything inside the pool stays within 0.77 m of the axis |
| `Idle` | 2.5 s, loops | Stands 2.35–2.55 m tall with the tip hooked over about 0.7 m in front. It sways and curls and uncurls the hook |
| `Slam` | 1.42 s | Rears back and up until 0.54 s, reaching 3.1 m with the tip 1.8 m behind. It whips over the top and lands at about 0.71 s (frame 17). The front 1.1 m then lies on the bank from 1.65 m to 3.08 m in front, the tip bone ending 2.87 m out. It holds until 1.0 s and recovers into `Idle` |
| `Erupt` | 1.08 s | The trap strike, `Emerge` and `Slam` in one motion. It starts on `Submerged` and bursts up in place, showing above the pool bottom from 0.02 s, above the water from 0.08 s and above the bank from 0.10 s. While inside the pool it stays within 0.76 m of the axis. It rears only briefly, whips over the top and lands at 0.42 s (frame 10) on the same spot as `Slam`: the front from 1.66 m to 3.08 m in front, the tip bone ending 2.87 m out. It holds on the ground until 0.58 s and recovers into `Idle` |
| `Sweep` | 1.08 s | Winds up low to its +X side (95°) by 0.33 s, then swipes across to −X (−95°) by 0.67 s. It crosses the front ±60° between about 0.41 s and 0.55 s and is dead ahead at 0.48 s. The swiping part runs 0.3–1.1 m above the floor and reaches 2.6 m (2.7 m with the drips). It recovers into `Idle` |
| `Hit` | 0.29 s | Jerks back and uncurls, then returns to `Idle` |
| `Death` | 1.21 s | Thrashes side to side, then sinks straight down within 0.81 m of the axis. It is under the water by 0.97 s and under the pool bottom by 1.12 s, ending between y = −5.29 and −1.84 |
| `Dead` | hold | `Death`'s last frame: y = −5.30 to −1.85 |
