# Werewolf

The Cathedral's elite hunter ("the vampire's hunter"), built with the [scripted reconstruction](../../../character-workflow.md#scripted-reconstruction) on KayKit's large rig like the [Minotaur](../../minotaur/minotaur/README.md).

| Source | Content |
| --- | --- |
| [Approved concept](reference.png) and [prompt](reference.prompt.txt) | Design and KayKit low-poly style reference |
| [Turnaround](turnaround.png), [prompt](turnaround.prompt.txt), and [four views](turnaround/) | Aligned front, left, back, and right image-to-3D inputs |
| [Editable rigged Blender source](werewolf_rigged.blend) | 12 reconstructed parts, five skinned supports (`ChestCore`, `Shoulder_L`, `Shoulder_R`, `Fang_L`, `Fang_R`), palette UVs, and 9 clips |
| [Godot GLB](../../../../assets/custom-monsters/werewolf/werewolf.glb) | Imported model exported at scale `0.9` (~3.15 m to ear tips) |

The turnaround was reconstructed with Tripo H3.1 (`v3.1-20260211`, seed 1, task `b59535b9-3cdb-48d1-8921-dee436381542`) using untextured, separate parts; [`provenance.json`](provenance.json) records the inputs. [`reconstruction.json`](reconstruction.json) decimates each Tripo part to its budget (10,585 triangles total) and colors each face from the turnaround with albedo swatches (`fur_dark`, `fur_light`, `nose`, emissive `eye`, `fang`, `claw`, `leather`, `iron`, `brass`, `cloth`). Tripo merged the head, fur ruff, and torso into one piece (`Head`), which is weighted smoothly across `hips`, `spine`, `chest`, and `head`.

To keep the shoulders and armpits sealed during `Running_A` and `Melee_Unarmed_Smash`, an internal `ChestCore` volume (`chest`) intersects `Head` inside the shoulder cavities and meets `Shoulder_L` (`upperarm.l`) and `Shoulder_R` (`upperarm.r`). Symmetric tapered `Fang_L` and `Fang_R` cones seated inside the upper lip (matching the nearby snout bone weights) keep the fangs crisp in close-ups. Cleanup bands and regions keep the wrist cuffs brown leather with iron rims, clean up the brass buckle and rear loincloth, keep the snout bridge dark and free of stray `nose` triangles, and keep `claw` off the ankles and wrists.

The rig is KayKit's large brute skeleton fitted to the werewolf's joints and exported at `scale: 0.9` so it reads slightly smaller than the 3.9 m Minotaur. It plays the rig's `Idle_A`, `Running_A`, `Melee_Unarmed_Punch`, `Melee_Unarmed_Smash`, `Hit_A`, `Death_A`, and `Death_A_Pose`, plus authored `PounceWindup` and `Pounce` clips layered over `Melee_Unarmed_Idle` and `Running_A`.

Rebuild, review, and export from the repository root (requires the Tripo reconstruction in temporary storage; `reconstruct tripo` recreates it for 40 credits):

```bash
./.venv/bin/python asset-studio/studio.py reconstruct build werewolf/werewolf
./.venv/bin/python asset-studio/studio.py lineup werewolf/werewolf
./.venv/bin/python asset-studio/studio.py export werewolf/werewolf
```
