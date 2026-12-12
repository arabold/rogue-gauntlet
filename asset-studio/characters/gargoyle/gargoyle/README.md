# Gargoyle

A stone guardian with a carved muzzle, amber eyes and an inset chest jewel. The wings follow the chest as rigid stone. Its humanoid rig uses grounded movement and unarmed melee clips.

- [Concept](reference.png) and [Studio prompt](reference.prompt.txt)
- [Turnaround](turnaround.png), [prompt](turnaround.prompt.txt) and [four Tripo inputs](turnaround/)
- [Source provenance](provenance.json) and [reconstruction recipe](reconstruction.json)
- [Editable Blender source](gargoyle_rigged.blend) and [Godot model](../../../../assets/custom-monsters/gargoyle/gargoyle.glb)

Use the [character workflow](../../../character-workflow.md) to edit the source. For a local rebuild with the original dense mesh in the Studio work folder, run `studio.py reconstruct build gargoyle/gargoyle`. The shoulder, elbow, hip, wing and jewel checks test the fit across the clips. Inspect the snarl from the side before exporting. Use `studio.py export gargoyle/gargoyle` to publish from the saved Blender source without another Tripo job.
