# Steel Plate

Tier 3 heavy armor on the shared Knight bind. The [segmented plate study](../segmented/README.md) informed the overlapping chest bands. The suit uses broad three-piece pauldrons and three wraparound plates per hip. Red cloth separates the hip plates at the front. The shoulder lames follow the rig's existing shoulder-cap animation.

The editable [Blender source](steel_plate.blend) retains the cloth, plate segments, and straps as named parts. Per-corner height-and-slope ramps sample the shared dungeon atlas. The one-surface worn model uses the hero's bind, and the static model shows the torso for inventory and floor use.

Stage the saved source using Asset Studio's pinned Blender runner.

```bash
./.venv/bin/python asset-studio/costumes/steel_plate/export.py /tmp/steel-plate
```

Use `--install` after reviewing the worn and display exports. The game equips the result through its existing Steel Plate item.
