# Sewer Tentacle

One tentacle of the Sewer's ambush grasper. It lies in wait under a pool, bursts out, then slams down or sweeps at the hero. It follows the tall middle tentacle of the [Sewer Tentacles concept](../sewer_tentacles/reference.png) ([prompt](../sewer_tentacles/reference.prompt.txt)) without the plinth: a faceted dusky mauve tube with a pink underside, two rows of chunky ring suckers, a hooked tip and lime slime dripping off its end. A tapered tube with modeled suckers needs no image-to-3D reconstruction, so the body is procedural, and the [scripted reconstruction](../../../character-workflow.md#scripted-reconstruction) rigs it from its `procedural` part.

| Source | Content |
| --- | --- |
| [`sewer_tentacle` in `items/creatures.py`](../../../items/creatures.py) | The body: a nine-sided D-section tube, its flat front pink and its rounded back mauve, tapering from 0.29 m to 0.09 m radius over the 3.22 m above its pivot. Below the pivot, an untapered base runs 0.9 m down into the water. Two rows of octagonal ring suckers with carved pits stand on the front from the water surface up, and a slime cap with two drops sits on the blunt tip |
| [`reconstruction.json`](reconstruction.json) and the [built Blender source](sewer_tentacle_rigged.blend) | Palette, the chain rig, its weights and every clip; the rigged source they build |
| [`character.json`](character.json) and [`provenance.json`](provenance.json) | The `blender_source` export recipe and the record of what the source was built from |
| [Godot GLB](../../../../assets/custom-monsters/grasper/sewer_tentacle.glb) | The imported model. The monster scene and its gameplay are game-side |

It fits the game's pool pieces (`floor_pool_center_A`, `floor_pool_edge_A`): bank floor at y = 0, water surface at y = −0.56 and the opaque pool bottom at y = −1.65. The origin is the pivot at the bank's floor level, and the actor stands about 0.9 m inside the pool from the bank, facing it. The base continues down through the water to y = −0.9. Everything below −1.65 is hidden by the pool bottom.

The model has 4,632 triangles and one matte palette material. It faces +Z like the other monsters, so clips strike toward the hero along +Z. The rig is one chain: `Root` sits at the origin and points 0.9 m down into the pool. It carries the base, and translating it raises or sinks the whole tentacle. `Segment1` to `Segment8` and `Tip` run up the tentacle, and `Tip`'s tail is 3.22 m above the origin at rest. The body takes inverse-distance weights over the whole chain, so it bends smoothly and bends out of the base at the pivot. Clips are keyed at 24 fps:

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

`Slam`, `Sweep`, `Hit` and `Death` start on `Idle`'s first frame. `Emerge`, `Erupt`, `Slam`, `Sweep` and `Hit` end on it exactly: `reconstruction.json` keys that pose with the idle's sway already composed in, so returning to `Idle` never pops.

```bash
./.venv/bin/python asset-studio/studio.py reconstruct build grasper/sewer_tentacle   # no Tripo job: the body is procedural
./.venv/bin/python asset-studio/studio.py lineup grasper/sewer_tentacle
./.venv/bin/python asset-studio/studio.py export grasper/sewer_tentacle
```

A rebuild reproduces the GLB byte for byte, but Blender writes a new `.blend` each time, which marks the published catalog entry stale. Rebuild only when the design, palette or clips change, then export again.
