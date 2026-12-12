# Medusa

[Approved concept](reference_v3.png) · [Turnaround](turnaround.png) · [Game-camera lineup](../../../catalogs/characters/medusa/medusa/lineup.png)

Tripo reconstructed Medusa from the four approved orthographic views. The [reconstruction settings](reconstruction.json) fit the 13 parts to the KayKit humanoid rig, with a separate head-relative bone for each crown snake. The [Blender source](medusa_rigged.blend) contains the packed palette atlas and the idle, walk, gaze, summon, hit and death clips. The idle and gaze clips move the crown snakes.

The shipped mesh has 6,291 triangles and one palette material. The recipe widens the head by 31% and adds depth and height to match the heroes' proportions. Rounded arm rings form simple fists, and the sandals retain their modeled straps. The brows use the existing sculpted facets, and the fitted button eyes follow the head. Each of the five snakes carries a pair of amber eyes with directional pupils. The amber gaze cue is authored in Godot.

The small summoned snake reuses the existing [snake rig and clips](../../snake/snake/README.md). Its Godot scene scales them down and uses a jade palette.
