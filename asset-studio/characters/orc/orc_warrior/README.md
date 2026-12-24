# Orc Warrior

The base of the orc family: the [spearman](../orc_spearman/README.md), [shaman](../orc_shaman/README.md) and [captain](../orc_captain/README.md) are drawn over its [concept](reference.png). It is also a style reference for new monsters.

- It was retopologized by hand before `reconstruct` existed, so it has no `reconstruction.json`: edit [the Blender source](orc_warrior_rigged.blend) and export.
- The axe is baked onto the right hand slot. Its handle still slightly overlaps the gripping forearm in some poses.
- Two rigid pauldron pivots are added to the KayKit skeleton.
- It exports at 1.25 × 1.15 × 1.25, slightly taller than a hero in its combat stance and a quarter broader. The other tiers build on that scale.
- The [earlier kit recipe](../../../maintenance/orc-warrior-kit/README.md) is archived.

```bash
./.venv/bin/python asset-studio/studio.py lineup orc/orc_warrior
./.venv/bin/python asset-studio/studio.py export orc/orc_warrior
```
