# Demon

A large menacing horned demon brute and imp-summoner built with the [scripted reconstruction](../../../character-workflow.md#scripted-reconstruction) on KayKit's `large` brute rig.

| Source | Content |
| --- | --- |
| [Approved concept](reference.png) and [prompt](reference.prompt.txt) | Design and KayKit large-brute style reference |
| [Turnaround](turnaround.png), [prompt](turnaround.prompt.txt), and [four views](turnaround/) | Aligned front, left, back, and right image-to-3D inputs (tail omitted) |
| [Editable rigged Blender source](demon_rigged.blend) | 17 named parts (from 22 Tripo pieces), palette UVs, and 14 clips including `Summon` and sword clips |
| [Godot GLB](../../../../assets/custom-monsters/demon/demon.glb) | Imported model exported at scale `1.0` (~3.9 m to horn tips) |

The turnaround was reconstructed with Tripo H3.1 (`v3.1-20260211`, seed 1) using untextured, separate parts; [`provenance.json`](provenance.json) records the inputs. [`reconstruction.json`](reconstruction.json) decimates each part (10,908 triangles total, with the obsidian shoulder ridges separated from the red hide by rest-space regions), uses `emissive_slots` (`ember`, `eye_glow`) for the molten-amber bracer rune gems, belt core, and front-projected eyes, and authors the `Summon` clip over `Idle_A` (`rig.actions`) raising both bracered arms to summon imps.

Rebuild the source after editing `reconstruction.json` (the Tripo result must be in temporary storage; `reconstruct tripo` recreates it for 40 credits), then review and export it.

```bash
./.venv/bin/python asset-studio/studio.py reconstruct build demon/demon
./.venv/bin/python asset-studio/studio.py lineup demon/demon
./.venv/bin/python asset-studio/studio.py export demon/demon
```
