# Medusa

[Approved concept](reference_v3.png) · [Turnaround](turnaround.png) · [Game-camera lineup](../../../catalogs/characters/medusa/medusa/lineup.png)

Tripo reconstructed Medusa from the four approved orthographic views. The [reconstruction settings](reconstruction.json) fit the 13 parts to the KayKit humanoid rig, with a separate head-relative bone for each crown snake. The [Blender source](medusa_rigged.blend) contains the packed palette atlas and the idle, walk, gaze, summon, hit and death clips. The idle and gaze clips move the crown snakes.

The shipped mesh has 5,186 triangles and one palette material. The face keeps the concept's charcoal button eyes, with the amber gaze cue authored separately in Godot.

The small summoned snake reuses the existing [snake rig and clips](../../snake/snake/README.md). Its Godot scene scales them down and uses a jade palette.
