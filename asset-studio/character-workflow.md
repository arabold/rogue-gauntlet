# Monsters, heroes, helmets and body armor

How to take a monster from an idea to finished game art, and to the same quality every time. Helmets, body armor and heroes follow the same steps, with the differences under [Rig and fit](#rig-and-fit-for-the-assets-role). A recolored tier of a landed monster is a [variant](README.md#monster-recolors); weapons, food and props use the [item workflow](README.md#standalone-item-workflow).

Each monster lives in `characters/<family>/<name>/`:

| File | Holds |
| --- | --- |
| `reference.png`, `reference.prompt.txt` | Approved concept and its exact prompt |
| `turnaround.png`, `turnaround.prompt.txt`, `turnaround/` | Approved four-view sheet, its prompt and the split views |
| `provenance.json` | How the images and the reconstruction were made; its `reconstruction` block sets the Tripo job |
| `reconstruction.json` | Parts, budgets, palette, rig, cleanup ([every setting](blender/reconstruction/README.md)) |
| `<name>_rigged.blend` | The editable source the export reads |
| `character.json` | Export recipe: rig, clips, roles, scale, triangle budget, material kinds |
| `README.md` | Only what is special about this model |

Copy the JSON files from the closest finished monster: [orc captain](characters/orc/orc_captain/reconstruction.json) (humanoid), [minotaur](characters/minotaur/minotaur/reconstruction.json) (large brute), [giant bat](characters/bat/giant_bat/reconstruction.json) (creature rig), [snake](characters/snake/snake/reconstruction.json) (rig of its own). Drafts, renders and reconstructions stay in temporary storage, never in the repository.

## 1. Concept

Draw the monster in KayKit's style from the [shared style prompt](prompts/stylized-fantasy.txt) and the brief, with renders of real KayKit models as reference images. Text alone drifts toward realism.

- Regular-sized humanoids take the hero's proportions: head about 45% of the height and 1.3 times as wide as the torso. Compare the draft beside a render of `knight.glb` or `mage.glb` at the same height.
- A brute keeps the toy proportions too. State them in the brief and leave its size to the export scale; "bigger and heavier" alone gives a small head and long legs.
- Tiers of one family are drawn over the approved base monster and differ in gear, palette and one silhouette mark.
- Exaggerate accessories: big buckles, tall crown points, massive pauldrons. Realistic sizes look dull at game distance.
- Faces carry the character: clear eyes, short thick brows, one or two bold features. Leave out thin painted lines, which break up at this triangle count. Mitten fists are right for hands.

**Get the concept approved before going on.**

## 2. Turnaround

Write `turnaround.prompt.txt` for a 2 × 2 sheet of the same design: front, its left side, back, its right side, on white, level camera, one scale, arms 25–30° out from the body, **empty hands** (a held weapon fuses with the fist). Say which edge of the picture each side view faces; image models often draw both the same way. The [cultist's prompt](characters/cultist/cultist/turnaround.prompt.txt) is a good template.

```bash
./.venv/bin/python asset-studio/studio.py reconstruct turnaround <family>/<name> --count 2     # paid image drafts
./.venv/bin/python asset-studio/studio.py reconstruct views <family>/<name> --image <draft>
```

Check that the four views agree, the side views face opposite ways, nothing touches its neighbor, and gear stays on its side. Leave out a view drawn from the wrong camera with `omit_views` in the provenance. Straighten a body the rig will bend, such as a snake's.

## 3. Reconstruction

```bash
./.venv/bin/python asset-studio/studio.py reconstruct tripo <family>/<name>     # spends about 40 Tripo credits
./.venv/bin/python asset-studio/studio.py reconstruct parts <family>/<name>
```

**Ask before each paid run.** Request untextured, separate parts. `parts` renders every piece with its number; name them all in `parts`. The result lies in temporary storage, so finish step 4 before it is cleaned away.

## 4. Build

Fill in `reconstruction.json` and `character.json`, [material kinds](#6-material-kinds) included, then build and review until the shape, rig and broad colors are right:

```bash
./.venv/bin/python asset-studio/studio.py reconstruct build <family>/<name>
./.venv/bin/python asset-studio/studio.py lineup <family>/<name>
```

- **Triangles.** Small creatures end at 3,000–5,000, regular monsters at 6,000–8,500, large ones at 10,000–15,000. Give the head the largest share, then hands and the parts that make the silhouette.
- **Palette.** Entries are the colors before lighting. The sheet is already shaded, so sampled pixels come out too dark: brighten them to KayKit's level (its steel is about `[120, 130, 135]`) and let `shades` match the sheet's darker tones. Use `match` where the game should show another color than the sheet.
- **Slots.** One slot per material and color. Metal trim gets its own slot even in the color of the leather beside it, since a slot has one material kind.
- **Regions.** Limit eyes, brows, mouth, tusks and other small or pale details to the area where the sheet draws them; shaded skin matches them otherwise. Measure on a gridded crop of the front view.
- **Contrast.** Keep the light-to-dark ramp on every surface. A limited palette is fine; flat patches are not.

`build` overwrites the saved source. Use it while the Tripo result exists and nobody has edited the `.blend` by hand. After that, change the saved source with `cleanup` and `palette`.

## 5. Face and color cleanup

Each triangle gets one color from the sheet, so an eye bleeds into the triangle beside it. **Every face needs this pass.** Never recolor whole triangles to approximate an outline or lay shapes over the surface: cut the outline into the mesh.

```bash
./.venv/bin/python asset-studio/studio.py reconstruct audit <family>/<name>       # open edges, stray patches, missed contacts
./.venv/bin/python asset-studio/studio.py reconstruct cleanup <family>/<name>     # writes a candidate, changes nothing
./.venv/bin/python asset-studio/studio.py reconstruct cleanup <family>/<name> --apply
```

1. Return the badly projected marks to the base color with a `regions` entry over the whole part.
2. Cut each eye, brow and mouth back in with `outlines`. Later outlines lie on earlier ones: eye white, iris, pupil. Read the coordinates off the saved source in Blender's front view, in the rest pose: X across, Z up.
3. Remove what is left: `max_area` for specks, `straighten` for jagged borders, a region with `cut` for straight color edges, `close` for wrists left open under a cuff.
4. Where a flat mark is not enough (tusks, fangs, bulging eyes, spikes), seat a real volume in the surface with `supports` and list it with its host in `contacts`.

```json
"Head": {
  "regions": [{"bounds": [[0, 99], [-99, 99], [-99, 99]], "from": ["eye", "tusk"], "slot": "skin"}],
  "outlines": [{"slot": "eye", "center": [0.128, 1.768], "radii": [0.027, 0.033], "tone": 0.5}]
}
```

Applied edits stay in the `.blend`, and removing a rule does not undo them: commit the source before `--apply` and restore it to try again. `reconstruct palette` recolors the saved source without touching anything else. `reconstruct clips` adds clips newly listed in `reconstruction.json` (template clips in `rig.clips`, new ones in `rig.actions`) the same way; list them in `character.json` too, or the export leaves them out.

## 6. Material kinds

`kinds` in `character.json` names what each palette slot is made of, such as `{"skin": "skin", "eye": "eye", "iron": "iron_cast"}`; [`core/material_kinds.py`](core/material_kinds.py) lists the names. The export bakes them into the model and fails on a slot without one. The game then finishes each face by its kind: horn shines, cloth stays dull, iron looks beaten. How a kind looks is set [in the game](../docs/level-design.md), never in a recipe.

- Two materials need two slots.
- Glowing slots listed in `emissive_slots` keep their glow; name the kind of the thing that glows (`eye`, `crystal`).
- Art without a `reconstruction.json` or `surface.json` palette names its palette columns under `palette_slots`.
- KayKit's own monsters and weapons get theirs from [`kaykit.json`](characters/kaykit.json) through `studio.py kaykit`. Run it again after replacing one of those models. White metal that glows, such as the skeletons' eyes, takes `none`.

## 7. Export and review

```bash
./.venv/bin/python asset-studio/studio.py export <family>/<name>
.agents/skills/godot-mcp/scripts/godot.sh --path "$PWD" --script asset-studio/godot/render_closeups.gd -- <outdir> res://assets/custom-monsters/<family>/<name>.glb
```

Look at the close-up sheet at full size, then at the monster [in the combat harness](../docs/combat-harness.md) at the default distance and lighting. It is done when:

- [ ] Eyes, brows and mouth have clean outlines from the front and both sides, with no color on a neighboring triangle.
- [ ] No stray patches on the body, back or underside, and no pale or dark triangle inside a plain surface.
- [ ] Hands read as closed mittens, with no open wrist.
- [ ] Each material looks like itself, and the colors are neither washed out nor nearly black beside a KayKit monster.
- [ ] Shoulders, elbows, hips and neck stay closed in every clip the game plays, seen from all sides and between the key poses.
- [ ] Held weapons sit in the fist at their real size: never scale them with the monster.
- [ ] The silhouette is recognizable at game distance.

Judge color at the game's brightness; a brighter preview hides faults and invents others. Fix what fails in step 5 and export again. Then build the actor by the [monster authoring guide](../docs/monster-authoring-design.md).

## Rig and fit for the asset's role

- **Humanoid monsters** use the KayKit skeleton (`"rig": "skeleton"`), brutes KayKit's large one (`"large"`). The build moves the joints and keeps bone directions, so the template clips play unchanged. Ship only the clips the scene and its defense profile play; clips are most of the file. Fixed armor is baked in. Weapons are the game's items on the hand slots, so another weapon is a scene change.
- **Creatures** use a rig from [`rigs/creatures/`](rigs/creatures/README.md), or one written in `reconstruction.json` with its clips (`"rig": "authored"`). A death that ends in a pose needs a hold clip (`rig.holds`), or the dead state replays it.
- **Joints that open.** Prefer one continuous skin across a bend. Otherwise overlap the shells and fill the gap with a `supports` volume weighted to both bones, checked through `contacts`.
- **Helmets** are fitted on the game heads in [`rigs/hosts/`](rigs/hosts/) and exported in the head attachment frame. Check rim, ears, face, neck and hair on each supported head.
- **Body armor** is a full replacement body with arms and legs on the hero rig, plus a static torso-only model for the inventory. Check in the game that it hides exactly the body parts it covers.
- **Heroes** keep the shared skeleton, slots and coverage regions, so armor and weapons still fit.

When replacing a shipped model, keep its clip names, loop modes, node names, attachment frames, GLB path and Godot UID.
