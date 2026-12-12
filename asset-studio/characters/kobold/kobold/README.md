# Kobold

A scrappy reptilian/draconic dungeon scavenger built with the [scripted reconstruction](../../../character-workflow.md#scripted-reconstruction) on KayKit's humanoid skeleton (`skeleton`).

| Source | Content |
| --- | --- |
| [Approved concept](reference.png) and [prompt](reference.prompt.txt) | Design and KayKit style reference |
| [Turnaround](turnaround.png), [prompt](turnaround.prompt.txt), and [four views](turnaround/) | Aligned front, left, back, and right image-to-3D inputs |
| [Editable rigged Blender source](kobold_rigged.blend) | 13 separated parts, palette UVs, and 20 humanoid clips |
| [Godot GLB](../../../../assets/custom-monsters/kobold/kobold.glb) | Imported model exported at scale `0.78` |

The turnaround was reconstructed with Tripo H3.1 (`v3.1-20260211`, seed 1) using untextured, separate parts; [`provenance.json`](provenance.json) records the inputs. [`reconstruction.json`](reconstruction.json) decimates each Tripo part to its budget (6,786 triangles after fitting the eyes and nostrils and cutting both horn boundaries), keeps the upturned reptilian tail weighted to `hips`, and colors each face from the turnaround with albedo swatches.

Rebuild the source after editing `reconstruction.json` (the Tripo result must be in temporary storage; `reconstruct tripo` recreates it for 40 credits), then review and export it.

```bash
./.venv/bin/python asset-studio/studio.py reconstruct build kobold/kobold
./.venv/bin/python asset-studio/studio.py lineup kobold/kobold
./.venv/bin/python asset-studio/studio.py export kobold/kobold
```
