# Hero armor lineup

The target is 24 visible body armors and 24 helmet designs. Each row below is one body and one coordinating helmet. The four class columns describe visual families. Individual pieces should still look intentional when players mix equipment or equip it on another hero.

## Proposed roster

Bold names are already in the game. The other names are working names. Tier assignments describe the intended visual progression.

| Tier | Knight | Barbarian | Rogue | Mage |
| --- | --- | --- | --- | --- |
| 1 | **Knight Armor** + **Knight Helmet** | **Barbarian Harness** + **Bear Hood** | **Ranger Coat** + **Rogue Hood** | **Mage Coat** + **Wizard Hat** |
| 2 | Watchman's Brigandine + Watchman's Sallet | Boarhide Vest + Tusk Cap | Lamellar Jack + Thief's Cowl | Wayfarer Mantle + Scribe's Cap |
| 3 | **Steel Plate** + Steel Bascinet | **Scale Mail** + Iron Boar Mask | **Studded Leather** + Scout's Browguard | Hexweave Coat + Copper Conduit Hat |
| 4 | Graveward Plate + Sepulcher Visor | Flintfang Warhide + Flintfang Mask | Briar Mantle + Thorn Hood | Stormbinder Robe + Stormbinder Gorget Hood |
| 5 | **Gilded Full Plate** + Gilded Greathelm | Oathbreaker Harness + Ironhorn Helm | **Nightweave Armor** + Nightglass Hood | Astral Vestments + Astral Circlet |

Four additional matched pairs fill out the roster without extending every family:

| Tier | Pair | Silhouette |
| --- | --- | --- |
| 2 | Pilgrim's Gambeson + Pilgrim's Kettle Helm | Warm quilted body, rolled collar, broad shallow helmet brim |
| 3 | Pit-Fighter's Leathers + Pit-Fighter's Mask | Bare shoulder, oversized forearm wraps, short iron face guard |
| 4 | Reliquary Vest + Reliquary Hood | Bone-white collar and dark quilt, deep squared hood opening |
| 5 | **Mithril Hauberk** | Bright fine mail under a silver mantle with overlapping shoulder panels |

## How the tiers read

Tier 1 uses one simple outline and broad material blocks. Tiers 2–3 introduce stronger construction through reinforced edges, segmented layers and distinctive closures. Tier 4 introduces a strong shape tied to the armor's theme. Tier 5 makes the family's defining shape visible from above as well as from the front.

- **Knight** wears symmetrical, increasingly articulated plate. The Gilded Full Plate has stepped shoulders and a closed ridged helm that read even in muted light.
- **Barbarian** gains weight through larger hide and iron shapes while keeping visible arms and asymmetric shoulders. The Ironhorn Helm is wide across the brow and keeps its horns short.
- **Rogue** keeps close shoulders and a tapered outline. Folded hems, diagonals and a hard brow give Nightweave a stronger silhouette without bulking it out.
- **Mage** gains structure through the collar, cuffs and mantle. The Astral set reads through layered cloth and an open crown.

## Blender production brief

The [concept board](concept.png) compares the Tier 1 and Tier 5 pairs for all four classes against the shipped hero proportions. It repeats the Barbarian's face as a fitting reference. Keep each shipped class's actual head for modeling and review. For the Tier 5 Rogue, push the angular brow, diagonal lapel and offset shoulder clasp farther so the upgrade reads from the gameplay camera. The [prompt](concept.prompt.txt) records the board generated with ImageGen.

Start the Blender pilot with Gilded Full Plate and Gilded Greathelm once the direction is approved. The current Knight starter pair is the control. This pilot exercises rigid plates, shoulder clearance, the helmet mount and the torso display export. Before committing to all 24 pairs, use the Astral set to check soft garments and an open-face headpiece with the same pipeline.

- Model on the shipped hero bind pose and the four supported heads. Use broad facets, deliberately thick overlaps and a few high-contrast edges. Build front, side and rear views in Blender from fitted geometry.
- Start at about 5,000 triangles per replacement body and 1,200 per helmet. Treat these as budgets to check against the pilot. Use the shared dungeon atlas and palette UVs.
- Keep the editable Blender files, the selected concept and its prompt in Asset Studio. Record direct Blender authorship in the source provenance. Keep staged exports and review captures in the OS temporary work area.
- Export the complete skinned worn body and a rigid torso-only display GLB. Keep the hero bind, bone names and baked shoulder hinges compatible. The hero drives the motion when worn. Export a rigid helmet in the existing head mount frame and fit the rim, ears, scalp and face to all four heads.
- Use the existing item scene and resource contracts. The current hero exports combine head and torso under `_Body`. Separate the head from the torso in the hero export before using that suffix for full-body replacement coverage. Review equip and unequip with the actual class head visible throughout.
- Compare with the shipped art in the combat harness at the default camera and lighting. Exercise equip and unequip, walking, dodging, attacking and casting. Catch neck and shoulder collisions when mixing suits and helmets. Inspect the torso and helmet display models at inventory and floor scale.

The current Gilded Full Plate round-tripped through Asset Studio's headless Blender runner with animation export disabled. All four shipped heroes share its 43 joint names, including the shoulder hinges. The round-trip preserved the bind transforms within 0.000001 per matrix element. The pilot still needs the gameplay fit and coverage checks above.
