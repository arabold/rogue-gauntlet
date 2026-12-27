# Mithril Hauberk

The Tier 5 hauberk has a silver mantle with overlapping shoulder panels and a pointed back panel, visible mail links, and a split indigo skirt with silver hems. The hauberk deforms on the shared hero rig, with the sides of the mantle following the shoulders. Both pieces use the shared dungeon atlas for KayKit-style height and slope gradients.

Stage the [editable Blender source](mithril_hauberk.blend) with Asset Studio's pinned Blender runner.

```bash
./.venv/bin/python asset-studio/costumes/mithril_hauberk/export.py /tmp/mithril-hauberk
```

The export produces the skinned hauberk and its separate pickup model. The game wears two [restyled tiers](../README.md#looks-of-the-ordinary-armor) of it. In the combat harness, **Hero → Builds → Barbarian: Mithril Hauberk** equips the hauberk with a battleaxe.
