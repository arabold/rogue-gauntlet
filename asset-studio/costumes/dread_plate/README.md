# Dread Plate

Dark plate with light steel edges, broad spiked pauldrons, a low gorget and a wide torn cape to the heels. The cape hangs on three chains of cloth bones, which `WornCloth` swings in the game. It keeps the Gilded cuirass, tassets and limbs in dark swatches.

The matching helm is the Gilded greathelm with a glowing red slit, two great horns and an armored comb over its dome.

[source.py](source.py) models the suit on the shipped Knight bind and shares its plain parts with the [Gilded Full Plate](../gilded_full_plate/README.md). The saved [Blender source](dread_plate.blend) is what the export reads. The outline was judged at the game camera with the [silhouette sheet](../../objects/weapons/README.md).

```bash
./.venv/bin/python asset-studio/costumes/dread_plate/export.py /tmp/dread_plate
```

The staging folder gets the skinned suit, the torso-only display, the head-mounted headgear and its grounded pickup. `--install` publishes all four.
