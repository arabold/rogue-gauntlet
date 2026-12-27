# Studded Leather

Tier 3 light armor on the shared Rogue bind. The [brigandine study](../brigandine/README.md) informed the stud rows and reinforced closure. The long coat opens at the front and rear, and two short leather panels overlap at the left hip. Tapered bracers follow the forearm bones, and the lower corners of the coat follow their adjacent thigh.

The editable [Blender source](studded_leather.blend) keeps the leather, lining, studs, and limbs as named parts. Per-corner height-and-slope gradients and crease-aware normals give the materials depth using the shared dungeon atlas.

Stage the saved source with Asset Studio's pinned Blender runner.

```bash
./.venv/bin/python asset-studio/costumes/studded_leather/export.py /tmp/studded-leather
```

The game wears [newer looks](../README.md#looks-of-the-ordinary-armor), so the export only stages.
