# Raven Mantle

A long cloak of torn feathers down the back, swinging on five chains of [cloth bones](../README.md#loose-cloth), and a wing on each shoulder that follows the arm. Feathers are ridged, arched meshes with one dark and one sheen vane, mirrored left and right. They carry the `iridescent` material kind, which runs from teal to violet as they turn; cloth and pewter keep to other texture cells, since a cell has one kind.

The matching hood is a dark cowl behind a great raven skull worn as a mask, with hollow eyes and three broad crest feathers.

[source.py](source.py) models the suit on the shipped Rogue bind and shares its plain parts with the [Nightweave Armor](../nightweave_armor/README.md). The saved [Blender source](raven_mantle.blend) is what the export reads. The outline was judged at the game camera with the [silhouette sheet](../../objects/weapons/README.md).

```bash
./.venv/bin/python asset-studio/costumes/raven_mantle/export.py /tmp/raven_mantle
```

The staging folder gets the skinned suit, the torso-only display, the head-mounted headgear and its grounded pickup. `--install` publishes all four.
