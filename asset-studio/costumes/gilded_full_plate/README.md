# Gilded Full Plate and Gilded Greathelm

Tier 5 Knight gear from the approved [hero armor concept](../../prompts/hero-armor-lineup/README.md). The suit uses stepped shoulder lames, a dark livery tab, and a raised sun badge. The matching helm repeats the shoulders' stepped construction in the brow and adds an angular split crest.

The editable [Blender source](gilded_full_plate.blend) contains separate torso, limb, and helmet components. The armor uses the shipped Knight bind pose and shoulder-cap bones. Its coat goes over the base tunic, so the item can use the existing arm and leg coverage while retaining the hero's own head. The helmet mounts rigidly and suppresses hair and ears. Each of the four runtime exports uses one mesh surface and the shared dungeon palette. Per-corner UVs use the Studio's height-and-slope ramp, with smooth normals on curved plates and sharp edges at the bigger creases.

Stage the saved source with Asset Studio's pinned Blender runner.

```bash
./.venv/bin/python asset-studio/costumes/gilded_full_plate/export.py /tmp/gilded-full-plate
```

The staging directory gets the skinned suit, a grounded torso display, the head-mounted helmet, and a grounded helmet display. The `--install` option publishes only the suit and torso display. The headgear stays in Studio for fit review. The combat harness pairs the suit with the Ironward Cathedral Helm.

Use **Knight: Gilded Full Plate** in the combat harness's **Hero → Builds** debug menu to equip the pair together. The preset also includes a longsword and shield for testing motion.
