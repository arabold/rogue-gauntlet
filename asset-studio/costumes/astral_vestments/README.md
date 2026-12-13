# Astral Vestments and Astral Circlet

The Tier 5 Mage pair follows the [approved hero armor concept](../../prompts/hero-armor-lineup/README.md). The vestments combine an indigo tunic, a split plum coat, and a raised collar with a short lined mantle. A pale-stone clasp repeats the shape of the amethyst on the three-point crown. The cap leaves the face, ears and beard visible.

The editable [Blender source](astral_vestments.blend) keeps the coat, limbs, cap and crown as named parts. The sleeves bend with the shared hero rig. The coat's hem follows the hips with limited thigh influence so its opening and overlapping layers hold their shape in motion. Per-corner UVs use the same dungeon atlas and height-and-slope ramps as the [Gilded set](../gilded_full_plate/README.md).

Stage the saved source with the pinned Asset Studio Blender runner.

```bash
./.venv/bin/python asset-studio/costumes/astral_vestments/export.py /tmp/astral-vestments
```

The staging folder gets the skinned suit, a torso-only display, a head-mounted circlet, and a grounded circlet display. The `--install` option publishes only the suit and torso display. The headgear stays in Studio for fit review. The combat harness pairs the suit with the Midnight Hat.
