# Oathbreaker Harness and Ironhorn Helm

The Tier 5 Barbarian pair follows the [approved hero armor concept](../../prompts/hero-armor-lineup/README.md). A worn leather baldric and layered hide panels frame the bare upper arms. A fur mantle and a three-lame iron shoulder guard give each side its own shape. Iron sockets anchor the pale horns of the open-face helm.

The editable [Blender source](oathbreaker_harness.blend) keeps the hide, pelt, iron, and helm components separate. The harness uses the shared hero bind and the existing shoulder-cap animation. It covers the base tunic and replaces the default limbs. The separate helm leaves the face and beard visible. All four staged exports use per-corner height-and-slope gradients from the shared dungeon atlas and crease-aware normals.

Stage the saved source with Asset Studio's pinned Blender runner.

```bash
./.venv/bin/python asset-studio/costumes/oathbreaker_harness/export.py /tmp/oathbreaker-harness
```

The staging folder gets the skinned suit, a torso-only display, a head-mounted helm, and a grounded helm display. The `--install` option publishes only the suit and torso display. The headgear stays in Studio for fit review. The combat harness pairs the suit with the Bear Hood.
