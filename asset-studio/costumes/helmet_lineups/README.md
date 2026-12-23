# Ironward and Veilguard

Each base helmet has an editable Blender file. Color variants share that source. The [Ironward concept sheet](ironward.reference.jpg) follows iron and steel helmets from an open kettle brim to a cathedral greathelm. The [Veilguard concept sheet](veilguard.reference.jpg) follows stitched leather and folded hoods through silver face guards and the spellward helm. Gemini generated the selected sheets. The original prompts are beside them.

| Tier | Ironward | Veilguard |
| --- | --- | --- |
| 1 | [Kettle Helm](ironward_kettle/wearable.json) | [Leather Cap](veilguard_leather_cap/wearable.json) |
| 2 | [Nasal Helm](ironward_nasal_helm/wearable.json) | [Trail Hood](veilguard_trail_hood/wearable.json) |
| 3 | [Sallet](ironward_sallet/README.md) | [Half-Helm](veilguard_half_helm/wearable.json) |
| 4 | [Bascinet](ironward_bascinet/wearable.json) | [Mask](veilguard_mask/wearable.json) |
| 5 | [Cathedral Helm](ironward_cathedral_helm/wearable.json) | [Spellward Helm](veilguard_spellward_helm/wearable.json) |

The Ironward Sallet joins a long swept bowl to a formed visor with a sight opening. The [Bascinet](bascinet.py) has three closed, recessed visor slots and a separate bronze brace. The [Cathedral Helm](cathedral.py) has a vaulted comb, a tapered steel crown and a gold-edged T opening between folded cheek plates. Veilguard uses individually shaped leather and cloth pieces with stitched seams, silver frames, and folded wraps.

The Blacksteel and Bloodiron finishes share the Ironward steel geometry. Use `export.py metals /tmp/metal-colors` to stage the finishes together. Wizard Hat colors use the original `mage_hat` prefab in the [headgear recipes](../../objects/headgear/) and change only the cloth swatch.

The [Rogue hoods](hoods.py) share two editable Blender sources. [Emberfall](emberfall_hood/wearable.json) supplies leather trim and saddle stitching for tiers 1–3. [Tideveil](tideveil_hood/wearable.json) supplies gold leaves and a stone for tiers 3–5. Each variant maps the hood and mask independently using dungeon atlas row, column, highlight and shadow. The lining and decorations retain their authored UVs. Run `export.py hoods /tmp/rogue-hoods` to stage the full family or pass an individual variant name.

The shell comes from the green cloth island of KayKit’s CC0 `Rogue_Hooded.glb`. Run `python asset-studio/costumes/helmet_lineups/extract_hood.py` with the Studio dependencies to regenerate `rogue_cowl.npz`. The recipe adjusts the crown and brow for the custom hero and adds the separate mask.

For future hinged helmets, design the raised visor and face opening together from the first sketch.

The meshes use the shared adventurer hat frame. The four fit references are hidden in each source file and excluded from export. Broad gradients use the shared dungeon atlas. Dents are shaped into selected metal shells and plates. Leather has sewn seams and folded edges.

For full helmets, use the approved Cathedral fit as a starting point. In Blender hat-frame units the equipped heads reach Z 0.96–0.97. Aim for a shell top near 1.07 before ornament, a sight centered near 0.44 and a tapered chin near −0.06. The reference heads include hair. Check the actual custom heroes with hair and ears hidden and the scalp visible where present. Keep the head mount offset at −0.0255 on Godot Y.

From the repository root, use the recipe directory name to stage one helmet from its editable source, or pass `all` for both lineups.

```bash
./.venv/bin/python asset-studio/costumes/helmet_lineups/export.py ironward_sallet /tmp/helmet-preview
```

The staging directory gets separate worn and grounded pickup models. Pass `--install` to publish the two game GLBs for each selected recipe. Pass `--model` to rebuild Blender sources in staging from the family modeling scripts.

Only the Kettle Helm and Cathedral Helm families from the two concept sheets are active. The remaining designs stay in Studio for fit and sight opening review. Studio-only manifests set `studio_only` so batch exports skip installation. See the [helmet gallery](../../../docs/item-catalog/helmets.md) for the active lineup.
