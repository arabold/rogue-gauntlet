# Bonehunter Harness

A horned beast skull rides the left shoulder on a hide pad, three tusks sweep up from the right one, and ribs and a ridge of vertebrae cover the trunk. The trophies hang on the chest bone, so arms swing clear of them.

The matching helm is a horned, faceted skull over a fur hood, with an angry brow and large teeth. The shoulder skull sits just clear of it.

[source.py](source.py) models the suit on the shipped Barbarian bind and shares its plain parts with the [Oathbreaker Harness](../oathbreaker_harness/README.md). The saved [Blender source](bonehunter_harness.blend) is what the export reads. The outline was judged at the game camera with the [silhouette sheet](../../objects/weapons/README.md).

```bash
./.venv/bin/python asset-studio/costumes/bonehunter_harness/export.py /tmp/bonehunter_harness
```

The staging folder gets the skinned suit, the torso-only display, the head-mounted headgear and its grounded pickup. `--install` publishes all four.
