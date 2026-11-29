# Zombie Walker

The [original concept](reference.png) and [four-view turnaround](turnaround.png) give the zombie an oversized uneven stare, a slack jaw, torn clothing, and a single boot. The boot stays on its left foot. The [Blender source](zombie_walker_rigged.blend) uses separate Tripo parts and the fitted KayKit humanoid rig. The round pupils are painted onto the modeled eyeballs.

The [catalog preview](../../../catalogs/characters/undead/zombie_walker/lineup.png) shows the shared rig's unarmed idle, shamble, attack and death. The source also carries the hit reaction and held death pose.

Edit the saved Blender source or reproduce it from [the reconstruction settings](reconstruction.json) and the Tripo mesh in Studio temporary storage. [Provenance](provenance.json) records the task and input views.

```bash
./.venv/bin/python asset-studio/studio.py lineup undead/zombie_walker
./.venv/bin/python asset-studio/studio.py export undead/zombie_walker
```
