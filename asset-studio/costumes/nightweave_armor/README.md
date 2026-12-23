# Nightweave Armor and Nightglass Hood

The Tier 5 Rogue pair follows the [approved hero armor concept](../../prompts/hero-armor-lineup/README.md). Nightweave uses a charcoal coat with uneven tails, an offset teal lapel, a diagonal harness, and one narrow shoulder guard. The Nightglass Hood has a lined opening, an asymmetric brow edge, and a folded half-mask.

The editable [Blender source](nightweave_armor.blend) keeps the panels, fittings, limbs, and headwear as named parts. The coat uses the shared hero bind and shoulder bone. The hood mounts on the head and hides hair and ears while leaving the eyes visible. The source uses the shared dungeon atlas with per-corner height-and-slope gradients and crease-aware normals.

Stage the saved source with the Asset Studio Blender runner.

```bash
./.venv/bin/python asset-studio/costumes/nightweave_armor/export.py /tmp/nightweave-armor
```

The staging folder gets the skinned suit, a torso-only display, a head-mounted hood, and a grounded hood display. The `--install` option publishes only the suit and torso display. The headgear stays in Studio for fit review. The combat harness pairs the suit with the Veil of the Eclipse.
