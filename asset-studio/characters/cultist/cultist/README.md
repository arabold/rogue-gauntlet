# Hooded Cultist

Regular-sized Cathedral hooded cleric / heretic, built with the [scripted reconstruction](../../../character-workflow.md#scripted-reconstruction) on KayKit's standard `skeleton` humanoid rig so Godot can equip different weapons and shields on `handslot.r` / `handslot.l` across enemy variants (`Cultist`, `Zealot`).

| Source | Content |
| --- | --- |
| [Approved concept](reference.png) and [prompt](reference.prompt.txt) | Design locked 1:1 to a rendered 3-view KayKit hero (`mage.glb`) proportion anchor |
| [Turnaround](turnaround.png), [prompt](turnaround.prompt.txt), and [four views](turnaround/) | Aligned front, left, back, and right image-to-3D inputs |
| [Editable rigged Blender source](cultist_rigged.blend) | 17 reconstructed parts, interior `CoreTorso` cavity liner, palette UVs, and 25 humanoid clips |
| [Godot GLB](../../../../assets/custom-monsters/cultist/cultist.glb) | Imported model exported at scale `1.0` (~2.15 m to hood crown) with empty weapon/shield sockets |

The turnaround was reconstructed with Tripo H3.1 (`v3.1-20260211`, seed 1, task `89e72b0f-e258-4bdb-8694-ad11a90ccd29`) using untextured, separate parts; [`provenance.json`](provenance.json) records the inputs. [`reconstruction.json`](reconstruction.json) decimates each Tripo piece to its budget (`6,007` triangles total, well under the `7,000` budget) and maps each part onto clean albedo swatches (`robe_dark`, `mantle`, `void`, `stole_red`, `brass`, `brass_buckle`, `belt_leather`, `glove`, `boot`, `hem_under`).

To keep all boundaries sharp and free of color bleed, the faceless hood cavity (`Void`), shoulder mantle (`Mantle`), brass bottom hem (`RobeHem`, with downward cap faces routed to `hem_under`), sleeve cuffs (`Sleeve_L`/`Sleeve_R`), brass cuff bands (`CuffTrim_L`/`CuffTrim_R`), and empty mitten fists (`Fist_L`/`Fist_R`) are assigned to dedicated parts. Front and back stole strips are split into `StoleFront` and `StoleBack` (matching `Robe`'s `hips`/`upperleg` weights on the back skirt), and an interior `CoreTorso` support (`hips` + `spine`) seals the chest/belt cavity across bent combat and spellcast animations.

Rebuild, review, and export from the repository root (requires the Tripo reconstruction in temporary storage; `reconstruct tripo` recreates it for 40 credits):

```bash
./.venv/bin/python asset-studio/studio.py reconstruct build cultist/cultist
./.venv/bin/python asset-studio/studio.py lineup cultist/cultist
./.venv/bin/python asset-studio/studio.py export cultist/cultist
```
