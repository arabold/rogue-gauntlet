# Modular tile families

Floor, wall and rug tiles built procedurally in the KayKit dungeon style, on the KayKit footprints, so they extend the existing dungeon set. Each recipe here is one **family**: one material with every piece and variant it needs. The family builds, validates and is reviewed as a whole because its tiles must join one another.

The studio owns the art only. Mesh libraries, collision, navigation, realm palettes and generator rules (which family a room uses, where grates go) belong to game-side wiring and are not generated here: after `tile export`, `scenes/levels/dungeon/custom_tiles/register_custom_tiles.gd` adds the tiles to the dungeon mesh libraries, and the [room assembly guide](../../scenes/levels/generators/assembly/README.md) covers styles and realms.

## Footprints

| Kind | Piece | Footprint (Godot units) | Matches |
| --- | --- | --- | --- |
| floor | `large` | x, z in [-2, 2]; slab y -0.1 to top 0.05 | `floor_*_large` |
| floor | `small` | x, z in [-1, 1]; same slab | `floor_*_small` |
| wall | `wall` | x in [-2, 2], y in [0, 4], z in [-0.5, 0.5] | `wall` |
| wall | `wall_half` | x in [0, 2] | `wall_half` |
| wall | `wall_corner` | the L: x in [-2, 0.5], z in [-0.5, 2] | `wall_corner` |
| wall (cave; gothic and waterworks without `wall_gated`) | `wall_Tsplit`, `wall_crossing`, `wall_doorway`, `wall_gated`, `wall_half_endcap`, `pillar`, `gate_leaf` | KayKit's T-split (x in [-2, 2], z in [-0.5, 2]), crossing (x, z in [-2, 2]), doorway and gate (wall footprint; KayKit's 2 by 2.8 door opening at x in [-1, 1]), half endcap (x in [-2, 0]); pillar x, z in [-0.75, 0.75]; gate leaf x in [-0.16, 1.8] about its hinge | `wall_Tsplit`, `wall_crossing`, `wall_doorway`, `wall_gated`, `wall_half_endcap` |
| overlay | `center`, `edge`, `corner`, `runner`, `runner_end` | x, z in [-2, 2], resting on a floor top (y 0.05) | none; rugs are new |
| inlay | `channel`, `pool` | KayKit's grate footprints: x in [-2, 2], z in [-1, 1] (channel) or [-2, 2] (pool), rim top at 0.05 | `floor_tile_grate`, `floor_tile_big_grate` |
| channel | `straight`, `crossing`, `end`, `corner`, `tee` | x, z in [-2, 2]; floor slab, kerbs to 0.085, liquid just below the floor top, open ends meeting at tile borders | none; channels are new |
| pool | `center`, `edge`, `corner`, `inner_corner`, `runner`, `runner_end` | x, z in [-2, 2], from the bed (about -1.65) to the quay coping or organic shore rim at the floor top (0.05) | none; pools are new |
| bridge | `straight`, `end`, `single`, `turn`, `tee`, `cross` | x, z in [-2, 2], deck top at <= 0.05 (`DECK_TOP`), lower piers/pilings to -1.35, open ends meet symmetrically along tile borders | none; bridges are new |

Builds fail when a tile leaves its footprint, is not a closed solid, or exceeds the recipe's triangle budget. Three wall styles relax this, never on the ends: gothic cresting and pinnacles rise up to 1.4 above the cap; cave boulders may sit up to 0.25 inside the footprint, and dressing on KayKit walls may stand up to 0.15 proud of the faces and 0.25 above the cap. Built walls still have to keep KayKit's face depth (below). Dressed walls keep KayKit's open panel meshes (a carving may remove a few open accent bricks, never add defects); everything added must be closed.

## The seam contract

A floor pattern repeats every **2 units** (the small tile), in pattern space anchored at large-tile centers. That is what lets the generator mix 4x4 and 2x2 tiles, and any variants, in one room:

- Cells wholly inside a tile (boards, slabs, bricks, bumps, stones) vary freely per variant.
- Cells crossing a tile edge are cut flush there and take their tone and height from their periodic class only, so the neighbor tile continues the very same board or brick. Plank joints never fall on a tile edge, so the old repeating stair-step of KayKit's wood floor cannot appear.
- Ground (dirt, cave) is a height field whose variant relief fades to zero value and slope at the edge, with normals taken from the field itself, so lighting is continuous.
- Shading uses a fixed height range per kind, so neighbors land on the same palette ramp whatever their own relief.
- Tiles share KayKit's material (no metal, matte roughness `0.85` to match `assets/kaykit_matte_import.gd`, or authored metallic/gloss for iron/gold/slime). Families setting `"palette": "dungeon"` reference KayKit's shared `dungeon_texture.png` directly via external glTF image URI (no duplicate `*_surface_palette.png` texture), mapping each material slot onto a KayKit 8x4 swatch (`"swatch": "kaykit_rc"`, optional `"range": [t0, t1]`) or preserving KayKit's source swatch/gradient UVs on derived tiles. Floors that sit beside KayKit's use its floor/dirt swatch (`kaykit_05`) so colors, grain, and VRAM DXT1 compression match seamlessly.

Tiles assume **one orientation** (only whole-room quarter turns), like the wood floors today. Variety comes from more variants, not from random rotation. Wall ends are symmetric front to back, so wall pieces still turn freely. Rug pieces turn by design: their field motif survives quarter turns and their border motifs are mirror-symmetric.

Walls stitch the same way along their length. Masonry stones crossing an end are cut flush with properties from their course only. Cave walls put a mirror-symmetric timber post (splits included) on every end, so each piece carries half of one post and boulders never cross an end. Gothic and waterworks walls split one pilaster or pier down its middle on every end. Dressed walls are original KayKit walls whose dressing keeps clear of the ends.

`tile build` checks the contract geometrically. It samples every tile edge and requires floor edges to repeat one family cross-section, wall ends to match the straight wall's end and be mirror-symmetric, rug edges to agree by role (field, border run, open end), and dressed walls' ends to be identical to their KayKit source. Colors are continuous by construction; review the lineup for them.

## Wall face depth

A wall is as thick as KayKit's: its trim, plinth and cap reach z = ±0.5, its panel lies at ±0.25, and its accent bricks stand out to ±0.33. That outer plane is where the game hangs tapestries, shields and banners (`Prop.WallInset`, 0.17 inside the trim). Between the plinth and the cap (y 0.5 to 3.2, away from the ends) of a straight or half wall, a studio-built wall must keep it:

- Nothing stands proud of ±0.33. A thicker face swallows wall decor: it clips into the stones or disappears behind them.
- The face sits no more than 0.05 behind KayKit's panel, or decor floats in front of it.

`tile build` measures the outermost surface across that band against KayKit's own wall and fails otherwise. Exceed it only on purpose: set `design.face_relief` (the units a face may stray past these limits) and keep wall decor off the family's wall style in the game. Dressed walls are KayKit's own wall, so they pass by construction; their growth has its own allowance above.

A family whose face carries structure that decor must not cover, such as cave posts, doorframes and lintels, exports its **mount spans**: segments `[x0, z0, x1, z1]` of each piece's wall line, in its local XZ, where decor may hang. They travel in the GLB as the mesh's glTF `extras.mount_spans`, which Godot imports as the mesh's `extras` metadata. The game hangs wall decor only inside them and centers it in each bay. A piece that exports none (KayKit's walls, masonry, dressed walls) takes decor along its whole length. Cave pieces export the stretches between their posts, plain gothic and waterworks pieces their whole face, and doorways and feature pieces none.

## Families

| Family | Kind / style | Use |
| --- | --- | --- |
| `floor_planks`, `floor_planks_dark` | floor / planks | Halls, barracks; staggered boards in oak or dark stain |
| `floor_planks_rotten` | floor / planks | Ruined garrison: weathered boards, some missing (real pits) |
| `floor_parquet` | floor / herringbone | Libraries, halls of rank |
| `floor_flagstones` | floor / flagstones (`random`) | General dungeon stone, in KayKit's floor-stone swatch |
| `floor_flagstones_ruined` | floor / flagstones | Ruins: chips, cracks, missing slabs with rubble |
| `floor_checker` | floor / flagstones (`grid`, `checker`) | Temples, audience halls |
| `floor_gothic` | floor / flagstones (`grid`) | Cathedral, Sanctum: polished black slabs |
| `floor_gothic_worn` | floor / flagstones | The same slabs cracked and missing: crypts, stores, corridors |
| `floor_blood_channel`, `floor_magma_channel` | channel / channel | Cathedral and Sanctum channels of blood or lava: 4x4 walkable tracery tiles (straight, crossing, end, corner, tee) with a kerbed run of the liquid |
| `floor_molten` | floor / molten | The black slabs cracked open over lava |
| `floor_sewer` | floor / drained | The Sewer's slabs with standing water in the joints |
| `floor_tracery` | floor / tracery | Naves and chapels: pale gothic tracery with crimson foils inlaid in the black slabs |
| `floor_bricks` | floor / flagstones (`running`) | Sewers, cellars |
| `floor_earth` | floor / ground | Packed earth, pebbles and clods (named apart from KayKit's `floor_dirt_*` tiles, which share the mesh libraries) |
| `floor_cave` | floor / ground | Cave ground in KayKit's floor swatch (as its rocky floors), stones in its rubble color |
| `wall_ashlar` | wall / masonry | The one well-masoned wall, for royal and noble settings. Out of the game: its stones stand out to the trim; rebuild it at KayKit's face depth |
| `wall_mossy` | wall / dressed | Jungle: KayKit dungeon wall with moss over the cap, hanging roots and leafy vines, ferns and grass |
| `wall_overgrown` | wall / dressed | Deep jungle: the same wall swallowed by moss mats, curtains of roots and vines, dense ferns (heavy: up to 18k triangles) |
| `wall_slimy` | wall / dressed | Sewer: KayKit dungeon wall with a drain pipe run through the wall leaking into a puddle, slime runs and algae |
| `wall_prison` | wall / dressed | KayKit dungeon wall with pairs of iron manacles on chains bolted to the face |
| `wall_crypt` | wall / dressed | KayKit dungeon wall with a shelved alcove holding a single KayKit skull among candles, coins and a book |
| `wall_catacomb` | wall / dressed | Catacombs: KayKit dungeon wall dressed to mix with plain stone walls — triple arched skull niches, a two-tier ossuary recess, skulls embedded in stonework pockets, stacked sealed and ajar wall tombs, a grand built-in sepulcher tomb, and a 2x2 crypt niche grid (plus matching half walls) |
| `wall_alcove` | wall / dressed | KayKit dungeon wall with one deep alcove in KayKit's proportions: books and bottles, keys and coins (a key ring hangs beside it), candles, bare shelves, or empty; each variant shows the next kind |
| `wall_cave` | wall / cave | Big stacked boulders and cracked rubble between split timber posts on stone footings, open rock top; rock matches `rubble_large`. Also builds a T-split, crossing, timber-framed doorway and gate, a wall end slumping into rubble, and a free-standing boulder pillar with a bolted collar |
| `wall_cave_crystal` | wall / cave | Mine rock wall sharing `wall_cave`'s timber seam posts, studded with faceted turquoise and cobalt crystal clusters erupting from recessed dark geode pockets |
| `wall_cave_crumbled` | wall / cave | Half-crumbled mine rock wall sharing `wall_cave`'s seam posts: V-breached ridge, slumped wall with snapped timbers, and low ruin with a broken center post stump, solidly opaque to waist height with spilled base rubble |
| `wall_cave_timbered` | wall / cave | Mine rock wall reinforced with additional timber shoring and forged iron brackets: king-post with diagonal raker struts, X-braced struts with bolted gusset, horizontal lagging with stull posts and knee braces, and a twin-post bulkhead |
| `wall_cave_ore` | wall / cave | Mine rock wall sharing `wall_cave`'s seam posts, inlaid with glinting gold-pyrite ore seams, iron mining wedges and a timber knee brace |
| `carpet_red`, `carpet_blue`, `carpet_cathedral` | overlay / carpet | Rugs of any size and runners of any length |
| `floor_water` | inlay / water | Sewer channels (4x2, laid in runs) and basins (4x4): KayKit's grate rim and shaft without the bars, still water just under the rim, scum islands on later variants |
| `floor_pool` | pool / quay | Deep water sunk into the floor: open water over a dark bed, with quay walls in KayKit's foundation profile, swatch and accent bricks on bordered sides |
| `floor_slime` | pool / quay | `floor_pool` filled almost to the rim with thick bright slime, for the Sewer's slime pits |
| `floor_basin_blood`, `floor_basin_lava` | pool / basin | Formal pools of blood or lava behind a raised black kerb with spiked corner posts |
| `wall_gothic` | wall / gothic | The Cathedral's black walls: straight walls with twin blind bays (A), tracery (B), flat ashlar (C), a roundel (D) or one broad arch (E) under an iron-crested cap, pinnacles over junctions; with flat half, short, corner, T-split, crossing and wall end, a pointed portal (A), the gabled portal of doors (B), its crimson leaf and a compound pier. As thick as KayKit's, so decor hangs flush |
| `wall_gothic_window` | wall / gothic | Glowing blood-red windows cut through the gothic wall: paired lancets (A) and a rose (B) |
| `wall_gothic_candles` | wall / gothic | Lit candles on shelves in the gothic wall's front (+z) arches |
| `wall_gothic_buttress` | wall / gothic | The gothic wall behind a stepped pier with a pinnacle, reaching the trim (`face_relief`) |
| `wall_waterworks` | wall / waterworks | The Sewer's walls in KayKit's own stone colors: straight walls with a round arch (A, C), flat ashlar (B) or a low culvert (D) between piers, iron straps over the cap; doors stand in the hooded portal (B); same pieces as `wall_gothic` and as thick as KayKit's |
| `wall_waterworks_outfall` | wall / waterworks | A pipe mouth (A), a barred drain (B) and a pipe main (C) (`face_relief`) |
| `wall_waterworks_slimy`, `_mossy`, `_overgrown` | wall / waterworks | The same walls with thick slime pouring from a pipe, the cap and a drain (`goo`), moss (`moss` motif) or vines (`roots` motif) |
| `floor_lake` | pool / shore | Natural subterranean lake sunk into cave ground: organic undulating dirt/rock banks, diagonal jagged corner headlands, `inner_corner` outer peninsula corners, shoreline boulders, embedded rim pebbles and a shoal rock variant (`center_B`); its level dry rim continues `floor_cave`'s ground (`floor`) |
| `floor_lava` | pool / shore | Molten lava pool sunk into cave ground: charred volcanic slopes, angular dark basalt shoreline boulders, diagonal headlands, `inner_corner` lava corners, rim pebbles and a basalt island variant (`center_B`); its dry rim takes the mid slab tone of the `floor_flagstones_ruined` islands it borders |
| `floor_bridge_plank` | bridge / plank | Timber plank boardwalk bridges with wooden posts and rails on closed sides (`straight`, `end`, `single`, `turn`, `tee`, `cross`) and pilings extending down into lake beds |
| `floor_bridge_stone` | bridge / stone | Gothic carved-stone bridges with stone parapets (`straight`, `end`, `single`, `turn`, `tee`, `cross`) and deep masonry piers reaching beneath molten lava |

Floor and wall families build four variants of each main piece by default; earth and cave floors build six because loose stones make repeats easier to spot. Add letters to `pieces` for more. Dressed walls derive from `assets/kaykit-dungeon-remastered` (CC0), so their exports carry that provenance. A breach is KayKit's own `wall_broken`. Their dressings follow `dungeon_walls.reference.png`, an AI concept sheet.

## Opening gates

`gate_leaf` is the cave gate's leaf as its own model, built like KayKit's door leaf (`wall_doorway_door`): its origin is the hinge axis and it closes along +x. Hang it in `wall_cave_doorway` at x = -0.82 from the doorway's center, as KayKit's doorway hangs its door, and the game's `Door` swings it 90 degrees around Y with no code changes. `wall_cave_gated` is the same doorway with the same leaf fused in closed, for openings that never open.

## Assembling rugs

Authored borders face local -z (`edge`), -z and -x (`corner`), both z sides (`runner`, which runs along x) and both z sides plus -x (`runner_end`, fringed). With Godot's Y rotation, a 3x3 rug is: corners at 0 (north-west), -90 (north-east), 180 (south-east) and 90 (south-west) degrees; edges at 0 (north), -90 (east), 180 (south) and 90 (west); centers anywhere. A runner is `runner_end` at 0, any number of `runner`, and `runner_end` at 180. Rugs lie on the floor layer's top; they do not replace the floor.

## Recipe

```json
{
  "version": 1,
  "name": "Oak plank floor",
  "kind": "floor",
  "style": "planks",
  "palette": "dungeon",
  "design": {"plank_width": 0.4, "min_length": 0.9, "max_length": 2.4, "margin": 0.45},
  "materials": {
    "plank": {"swatch": "kaykit_04", "range": [0.32, 0.68]},
    "plank_light": {"swatch": "kaykit_02", "range": [0.45, 0.8]},
    "plank_dark": {"swatch": "kaykit_04", "range": [0.55, 0.9]},
    "plank_warm": {"swatch": "kaykit_04", "range": [0.25, 0.58]},
    "grout": {"swatch": "kaykit_07", "range": [0.65, 0.96]}
  },
  "pieces": {"large": ["A", "B", "C", "D"], "small": ["A", "B", "C", "D"]},
  "budget": {"triangles": 1200},
  "export": {"folder": "res://assets/custom-tiles/dungeon"}
}
```

A recipe may name its selected concept image (`reference`, beside the recipe, with its exact prompt beside it (`wall_cave.reference.prompt.txt`)); concepts guide the design and are not geometry. `wall_cave.reference.png` is the AI concept sheet the cave pieces follow.

With `"palette": "dungeon"`, every slot resolves via `"materials.<slot>.swatch"` (`kaykit_rc` or semantic swatch names such as `"wood"`, `"stone_light"`, `"gold"`) with an optional `"range"`, and `"colors"` is optional. A slot without `"swatch"` snaps its `"colors"` RGB onto the nearest swatch stop in CIE Lab only within `MAX_SWATCH_DELTA_E` ([`core/export.py`](../core/export.py)); a farther color fails the build, so the recipe (or, for KayKit's decor, `prefabs/decor.py`'s `DUNGEON_CELLS`) names the cell that keeps its hue and tone. Faces borrowed from the skeleton pack (`kay_skeleton_rc` slots, such as the crypt skulls) keep sampling its `assets/kaykit-skeletons/skeleton_texture.png` as a second shared texture, since no dungeon cell carries their light-to-dark bone gradient. Non-dungeon recipes require `"colors"` for every slot a builder uses; `materials` overrides roughness, crease or an explicit `[light, shadow]` ramp per slot. Tiles are named after the family and piece, KayKit style: `floor_planks_large_A`, `wall_ashlar_half_B`, `carpet_red_corner_A`. `studio.py tile schema` prints the full schema.

Main `design` parameters per style (see the builders for all):

- `planks` (`tiles/floors.py`): `plank_width` (must divide 2), `min_length`/`max_length`, `margin` (joint distance from a tile edge), `stagger`, `missing`.
- `herringbone`: `brick_width` 0.5 or 0.25, the only widths whose lattice repeats every 2 units.
- `flagstones`: `layout` `random` (`smallest`, `largest`, `grid`), `grid` (`cell`, optional `checker` with four `tones`) or `running` (`course`, `length`); `chips`, `cracks`, `missing`.
- `tracery`: the `flagstones` parameters plus `line` (inlay width) and `figures` per large variant (`plain`, `quatrefoil`, `rosette`). Its bars leave every tile across the middle of each 2-unit seam, so all sizes and variants join.
- `ground`: `amplitude`, `bumps`, `stones`, `stone_size`, `clods`, `clod_size`.
- `masonry` (`tiles/walls.py`): `courses`, `min_length`/`max_length`, `quoin` (long/short corner stones), `jitter`, `tilt`, `cap_drop`; `core` and `face`, the half-depths of the mortar core and the stone faces (the default `face` of 0.47 stands proud of KayKit's 0.33, see [Wall face depth](#wall-face-depth)); `face_relief`.
- `dressed` (`tiles/dressing.py`): densities per 4 units of wall for `patches`, `cap_moss`, `vines`, `roots`, `grass`, `ferns`, `slime`, `pools`, `pipes`, `chains`; `alcove` (`chance`, `contents` from `books`, `keys`, `skulls`, `shelves`, `candles`, `empty`, and overrides of the measured `ALCOVE` shape) on straight pieces, where `pipes` also run through both faces; `moss_tones`, `thickness`; `source` maps a piece to another KayKit wall. Alcoves follow KayKit's own alcove walls, measured on its 4-unit wall: about 2 wide, from just above the plinth to just under the cap with a flattened head, 0.4 deep, with 0.19-thick boards in KayKit's plank swatch 0.7 apart. Their contents are the KayKit decor prefabs (`prefabs/decor.py`), a few different things per shelf from hand-composed `LAYOUTS`, shrunk only where a shelf or the arch leaves too little room; KayKit's own accent bricks frame the arch and line its back. Placed decor keeps KayKit's authored topology (the open book, spellbook, mug and coin stack have open or shared edges), and validation allows exactly those. Alcoves and pipe bores are real openings cut into KayKit's face panel, lined in the wall's own hue a shade darker (`recess`, `recess_side`); fixtures are sized like KayKit's exaggerated props.
- `gothic` (`tiles/gothic.py`): straight walls take their relief by variant letter (`RELIEFS`), every other piece is flat ashlar; or `feature` per variant (`lancets`, `rose`, `candles`, `buttress`). Pieces are the arms of `caves.PIECES`.
- `waterworks` (`tiles/waterworks.py`): relief by variant letter (`RELIEFS`), as `gothic`; `feature` per variant (`outfall`, `drain`, `pipe`), `goo` (slime poured from it, or from the cap) and `growth`, the dressing parameters grown over the finished wall.
- `cave` (`tiles/caves.py`): `rows` of `[height, boulder size]`, `post` half width and depth, `splits` per post face, `collar` height on pillars, `core`; `face_relief`. Pieces are arms in `caves.PIECES`: open ends carry seam posts, arms meeting at the origin share a hub post.
- `carpet` (`tiles/overlays.py`): `inset`, `band`, `stripe`, `motif`, fringe spacing.
- `water` (`tiles/inlays.py`): `source` (the KayKit grate per piece), water `level` and `depth`. Tile edges must equal the source grate's.
- `quay` (`tiles/pools.py`): `drop` (surface below the floor top), `depth` (bed below the surface), wall `thickness`. Pieces turn like rug pieces; edges are checked by role as rug edges are, walled ends against each other.
- `basin` (`tiles/pools.py`): liquid `level` and the raised kerb (`kerb_top`); pieces turn as `quay`'s do.
- `molten` (`tiles/floors.py`): the `flagstones` parameters plus `crack` (widest crack) and `level` (lava surface).
- `shore` (`tiles/pools.py`): organic sunken basin with undulating banks, diagonal jagged corner headlands, shoreline boulders, embedded rim pebbles, and an optional central shoal/island on `center_B`; every piece but the center exports its `basin_outline` for collision. `rim_top`, `drop`, `depth`, `rim` (nominal flat dry rim width), `slope`, `wave` (bank undulation), `diagonal` (diagonal headland size), `rocks`, `rim_pebbles`, `center_outcrop`; `floor` (`{"family", "slot"}`) names the floor whose ground the level dry rim continues: the rim takes that family's slot and shades as the floor does, and the bank's gradient toward the bed starts from that shade, so rim and floor sample the same atlas texels and no seam shows where they meet.

- `bridge` (`tiles/bridges.py`): six piece builders (`straight`, `end`, `single`, `turn`, `tee`, `cross`) in `"plank"` or `"stone"` style with fixed deck height `DECK_TOP = 0.05` (`FLOOR_TOP`), `FOOT_Y = -1.35`, open-end apron seams along `±HALF`, and closed guardrails/parapets along non-connected sides.

Liquid slots (`water`, `lava`) export as a translucent stand-in (`alpha` in `materials`); `register_custom_tiles.gd` replaces every translucent surface with the matching runtime shader (`lake.tres` for `floor_lake_*`, `slime.tres` for `floor_slime_*`, `lava.tres` using [lava.gdshader](../../scenes/levels/dungeon/water/lava.gdshader) for `floor_lava_*`, and `water.tres` using [water.gdshader](../../scenes/levels/dungeon/water/water.gdshader) for `floor_pool_*` and `floor_water_*`), and builds collision from the data tiles export as glTF extras: bridges collide under their deck (`deck_spans`, `tiles/bridges.py`), and lake and lava shores by their basin outline (`basin_outline`, `tiles/pools.py`), so their dry bank is walkable up to the water. Quay pools and lake and lava centers block their whole tile with a low curb; channels and basins keep their KayKit grate's collision. The script's header describes each rule.

## Commands

```bash
./.venv/bin/python asset-studio/studio.py tile list
./.venv/bin/python asset-studio/studio.py tile build dungeon/floor_planks      # or --all
./.venv/bin/python asset-studio/studio.py tile lineup dungeon/floor_planks     # windowed Godot review
./.venv/bin/python asset-studio/studio.py tile publish dungeon/floor_planks    # after inspecting lineup.png
./.venv/bin/python asset-studio/studio.py tile export dungeon/floor_planks     # GLBs to assets/custom-tiles/
./.venv/bin/python asset-studio/studio.py tile showcase                       # sample rooms with KayKit pieces
```

`build` stages GLBs plus `validation.json` in OS temporary storage. `lineup` renders the family on the game grid (random variants, mixed tile sizes, gameplay camera, a seam close-up and every variant) in the real Godot renderer. `publish` copies only the reviewed `lineup.png` and a manifest of the reviewed GLB hashes to `catalogs/tiles/`. `showcase` renders sample rooms from the current builds mixed with KayKit's floors, walls, doorway and props (a hall, a cave, and the hall by torchlight; layout in `tiles/workflow.py` `SHOWCASE`), to check that the sets combine. `export` copies the current build into the game tree and has Godot import each file; `--no-import` defers that. Exported files are art only, and the first export to `assets/custom-tiles/` needs its `assets/ATTRIBUTIONS.json` entry.
