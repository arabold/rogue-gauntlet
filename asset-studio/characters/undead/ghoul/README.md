# Ghoul

The [original concept](reference.png) and [four-view turnaround](turnaround.png) give the ghoul pale blue-grey skin, a narrow ribbed torso, long claws, and yellow eyes. The [Blender source](ghoul_rigged.blend) uses separate Tripo parts and the fitted KayKit humanoid rig. Its eye material glows using the same palette atlas as the body.

The [catalog preview](../../../catalogs/characters/undead/ghoul/lineup.png) shows the shared rig's unarmed idle, run, attack and death. The source also carries the walk, a second unarmed attack, hit reaction and held death pose.

Edit the saved Blender source or reproduce it from [the reconstruction settings](reconstruction.json) and the Tripo mesh in Studio temporary storage. [Provenance](provenance.json) records the task and input views.

```bash
./.venv/bin/python asset-studio/studio.py lineup undead/ghoul
./.venv/bin/python asset-studio/studio.py export undead/ghoul
```
