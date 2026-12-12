# Imp

A small mischievous crimson dungeon imp reworked into KayKit proportions with the [scripted reconstruction](../../../character-workflow.md#scripted-reconstruction) on KayKit's humanoid skeleton (`skeleton`).

| Source | Content |
| --- | --- |
| [Approved concept](reference.png) and [prompt](reference.prompt.txt) | Reworked KayKit-proportion concept and prompt |
| [Turnaround](turnaround.png), [prompt](turnaround.prompt.txt), and [four views](turnaround/) | Aligned front, left, back, and right image-to-3D inputs (3-toed feet, tail omitted) |
| [Editable rigged Blender source](imp_rigged.blend) | 11 named parts (from 15 Tripo pieces), palette UVs, and 15 humanoid clips |
| [Godot GLB](../../../../assets/custom-monsters/demon/imp.glb) | Imported model exported at scale `0.68` |

The turnaround was reconstructed with Tripo H3.1 (`v3.1-20260211`, seed 1) using untextured, separate parts; [`provenance.json`](provenance.json) records the inputs. [`reconstruction.json`](reconstruction.json) decimates each part (6,047 triangles total), replaces the projected pupils with fitted shapes and separates the teeth with a dark mouth crease, weights the bat wings rigidly to `chest`, and omits the tail so template locomotion/death clips play cleanly without extra bone tracks.

Rebuild the source after editing `reconstruction.json` (the Tripo result must be in temporary storage; `reconstruct tripo` recreates it for 40 credits), then review and export it.

```bash
./.venv/bin/python asset-studio/studio.py reconstruct build demon/imp
./.venv/bin/python asset-studio/studio.py lineup demon/imp
./.venv/bin/python asset-studio/studio.py export demon/imp
```
