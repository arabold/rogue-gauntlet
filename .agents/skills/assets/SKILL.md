---
name: assets
description: Use for Rogue Gauntlet 3D art authoring, fitting, preview and export. Routes new characters, helmets and body armor to the concept-to-Blender workflow and standalone items and props to Asset Studio recipes.
---

# Asset Studio

Read the [Studio guide](../../../asset-studio/README.md) and select the workflow for the asset.

- **Monsters, helmets, body armor and heroes:** Follow the [character workflow](../../../asset-studio/character-workflow.md) step by step, from concept to the review checklist. Look up settings in the [`reconstruction.json` reference](../../../asset-studio/blender/reconstruction/README.md) and copy the recipe of the closest finished monster. What decides the quality:
  - Get the concept approved, and ask before every paid image or Tripo run.
  - Hold regular-sized humanoids to KayKit's proportions, compared beside a rendered hero.
  - Give every face the cleanup pass: cut eyes, brows and mouth in with `outlines`, never by recoloring triangles or laying shapes on top.
  - Name a material kind for every palette slot.
  - Look at the `render_closeups.gd` sheet at full size, front and both sides, before calling a monster done. The game-camera lineup hides face faults.
- **A fault on a finished monster:** Start at [face and color cleanup](../../../asset-studio/character-workflow.md#5-face-and-color-cleanup). It works on the saved Blender source, without Tripo.
- **A recolored tier of a monster:** Write a [variant](../../../asset-studio/README.md#monster-recolors).
- **Food, potions, weapons, shields, tools, and props:** Follow the [standalone item workflow](../../../asset-studio/README.md#standalone-item-workflow). Use the existing recipe, validation, lineup, publication and export commands. See the [weapon guide](../../../asset-studio/objects/weapons/README.md) and [room furnishing workflow](../../../asset-studio/README.md#room-furnishings) when applicable.
- **Existing kit characters, creature rigs, and costumes:** Use the [maintenance guide](../../../asset-studio/maintenance/character-and-wearable-recipes.md) and target named recipes. The earlier Orc Warrior kit recipe is archived. The active Orc recipe exports its saved Blender source.

Run Studio commands with `./.venv/bin/python`. Keep selected references, exact prompts, and the editable source in the authoring folder. Stage reconstructions, candidate GLBs, shots, and review artifacts in the OS temporary work root. Publish a selected result to the catalog explicitly. Game exports are a separate operation. See the [folder policy](../../../asset-studio/README.md#current-catalogs-and-folder-policy).

For new worn body armor, model a full replacement body on the compatible hero skeleton and provide a static torso-only inventory model. Fit helmets to the actual supported heads. The hero equips gear in Godot. Enemy armor and fixed weapons are baked into the enemy model. Review the worn or held item and each relevant gameplay clip after import.

Use [Blender job tooling](../../../asset-studio/README.md#scripted-item-models) for existing scripted item sources.

Room props follow the [room furnishing workflow](../../../asset-studio/README.md#room-furnishings):
- **Proportions:** exaggerate them the pack's way, never realistically. Measure against the hero, the pack's barrel, its chest and the 4 m wall.
- **Concept first:** `item reference --provider gemini` draws a world recipe against the pack render. Keep the selected concept and its prompt beside the recipe.
- **Colors:** use only the `PACK` swatches, never a per-prop shade.
- **Review:** render the model side by side with related pack props in [compare models](scripts/compare_models.gd) before export:

  ```bash
  /Applications/Godot_mono.app/Contents/MacOS/Godot --path "$PWD" --script .agents/skills/assets/scripts/compare_models.gd -- <out.png> 30 res://assets/custom-heroes/knight.glb res://assets/kaykit-dungeon-remastered/barrel_large.gltf <your model.glb>
  ```

  Absolute `.glb` paths load a staged build directly.
- **Pack render:** regenerate `asset-studio/prompts/world-props-reference.png` with the same script. Use the knight, `barrel_large`, `chest`, `bed_decorated`, `table_long`, `wall` and `crates_stacked` at yaw 30, cropped to the floor band.

Keep gameplay properties in the Godot scenes and resources. Use project-native names in code and asset identifiers. An art reference or concept prompt can name KayKit for style matching.

## Shared Dungeon Palette Policy

All newly generated assets should sample KayKit's shared `assets/kaykit-dungeon-remastered/dungeon_texture.png` 8x4 swatch sheet rather than baking duplicate per-asset `*_surface_palette.png` textures:
- **Modular tiles (`asset-studio/tilesets/`):** Set `"palette": "dungeon"` and map material slots with `"swatch"` (`"kaykit_rc"` or semantic names such as `"wood"`, `"stone_light"`) and optional `"range"`; `"colors"` is optional when swatches are specified.
- **Room furnishings & world props:** Set `"color_mode": "world"`. `items/world_surface.py` maps every slot onto a named pack swatch and exports with an external relative URI, sampled like KayKit's own props.
- **Standalone items (`asset-studio/objects/`):** Set `"atlas": "dungeon"` and name a `"swatch"` (optional `"range"`) in `"materials"` for every slot whose look matters.
- **Characters & monsters (`core.export.export`):** Pass `shared_atlas=dungeon_atlas(export_dir="res://<export folder>")`.
- **Unnamed slots:** A slot without a swatch snaps its RGB onto the nearest swatch stop only within `MAX_SWATCH_DELTA_E` (`core/export.py`); farther colors fail the build. Do not rely on snapping to pick a color: name the cell, checking its hue against the sheet, and compare the export with the original side by side.
- **Contrast before hue:** Slight hue shifts onto the palette are fine; flattened gradients and lost contrast (a skull's eye sockets) are not. Faces borrowed from the skeleton pack (`kay_skeleton_rc`) keep sampling its `skeleton_texture.png` for that reason.
- **Finish set pieces:** Rivets, straps, rope, trims and small goods make a piece; reuse `keg`, `crate`, `tied_sack`, `hoop`, `coin_heap`, `lantern` and `sweep` from `items/furnishing_kit.py`. Helms, skulls and other heads match the hero's oversized head. Every shape must say what it is at the game's angle, no scenery wears a face by accident, and none carries a lever, crank, tap or hand wheel, which players would try to use. Glass, steam, bubbles and lights are the lit scene's.
- **Grooves are geometry:** Carve lines, crosses and cracks as real grooves in the stone's own color (`chisel` and `crack` in `items/furnishing_kit.py`, slot `stone_cut`), never in a dark slot; the light draws them. Keep them shallow: steep sides read as black streaks under the game's overhead light.
