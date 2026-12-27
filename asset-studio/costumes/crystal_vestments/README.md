# Crystal Vestments

A belled robe with bordered panels front and back and a few large ice crystals on the shoulders, more on the right than on the left. Each crystal facet has its own tone.

The matching hood is a plum cowl with a faceted ice brow. One great shard and a few small ones sweep back from it.

[source.py](source.py) models the suit on the shipped Mage bind and shares its plain parts with the [Astral Vestments](../astral_vestments/README.md). The saved [Blender source](crystal_vestments.blend) is what the export reads. The outline was judged at the game camera with the [silhouette sheet](../../objects/weapons/README.md).

```bash
./.venv/bin/python asset-studio/costumes/crystal_vestments/export.py /tmp/crystal_vestments
```

The staging folder gets the skinned suit, the torso-only display, the head-mounted headgear and its grounded pickup. `--install` publishes all four.
