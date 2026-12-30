# `reconstruction.json` settings

What `studio.py reconstruct build` and `cleanup` read. The [character workflow](../../character-workflow.md) says when to use them. `core/reconstruction.py` checks every file before Blender starts and names what is wrong.

Coordinates are metres in the Blender rig frame: the monster faces −Y, its left is +X, +Z is up, feet on Z = 0. They are before the export scale. Colors are RGB, 0–255.

## Parts and shape

| Key | Meaning |
| --- | --- |
| `name`, `height` | Object name prefix; height of the whole reconstruction |
| `parts` | `{part: [piece numbers]}`, every piece exactly once |
| `center_on`, `offset` | Parts whose middle becomes X = Y = 0; shift applied after that |
| `budgets` | Triangles per part |
| `symmetric`, `by_island` | Parts reduced as mirror images; parts whose overlapping lobes are reduced one by one |
| `drop_islands` | `{part: {"min", "max"}}`: leaves out loose shells centered in the box |
| `joints` | Landmarks by name; `.l` is mirrored to `.r` |
| `chains`, `rings` | Rebuild a limb as clean loops along its joints. `rings`: `chain`, `fractions` or `heights` (one station each), `sides`, and optionally `radii` (`[half width, half depth]`, `null` follows the reconstruction), `width_axis`, and `strip_slots` for color bands on loop edges |
| `part_scales` | `{part: {"pivot", "scale"}}`, after coloring, so a face grows with its paint |
| `smooth_angle` | Hard-edge angle: 35 for facets, 60 for soft bodies |
| `procedural` | Instead of `parts`: bodies built by [`items/creatures.py`](../../items/creatures.py) |
| `props` | Studio-built gear on the large rig's hand slots: `prefab`, `args`, `frame`, `slots` |

## Color

| Key | Meaning |
| --- | --- |
| `palette` | Slot colors, unshaded: an RGB triple, or `{"base", "light", "shadow", "match"}`. `light` and `shadow` go together and shift the ramp's hue; `match` is the tone the sheet draws |
| `slots` | The palette slots each part may use |
| `shades` | Brightness steps matched against the sheet, such as `[0.5, 0.62, 0.75, 0.88, 1.0]` |
| `regions` | `{slot: {"z": [low, high], "half_width", "facing"}}`: the only place a slot may appear, on the front. `half_width` as `[inner, outer]` is a band on both sides of the middle |
| `min_island` | Absorbs patches of fewer faces |
| `detail_slots`, `detail_borders` | Small details kept by the size filter; `{slot: neighbor}` drops a detail that does not touch its neighbor |
| `soft_slots` | Slots whose small stray facets are smoothed |
| `undersides` | `{part: {"slot", "facing"}}` for faces turned down, which no view shows |
| `emissive_slots` | Slots that glow in their palette color |
| `front_fill`, `front_marks`, `facet_slots` | Restore a slot in a front area; lay ellipses on the front; color single facets by a point inside them. For new faces prefer `cleanup.outlines` |

## Rig

| Key | Meaning |
| --- | --- |
| `rig.kind` | `humanoid` (default), `creature` or `authored` |
| `rig.clips`, `rig.idle` | Template clips to keep; the resting clip |
| `rig.arm_fractions`, `rig.head_length` | Elbow, wrist and hand along the arm; length of the head bone |
| `rig.weights` | Per part: a bone, a list to blend by distance, `{"blend", "anchor_share"}` to hold a share on the first bone, or `{"split": [lower, upper], "z"}` for a piece fused across a hinge. `weights` in [`rig.py`](rig.py) lists the rest |
| `rig.extra_bones` | Bones added to a template: `head`, `tail`, `parent` |
| `rig.bones` | The whole skeleton of an `authored` rig |
| `rig.fit`, `rig.chains` | Move a creature rig's joints and bend its limbs onto the mesh |
| `rig.actions` | New clips: poses per frame at 24 fps (`location`, `scale`, `rotation` in degrees). `waves` runs a sine down a bone chain; `base` (with `repeat`) offsets an existing clip, and `still` drops its rotation from the bones it names. `author_actions` in [`rig.py`](rig.py) has the fields |
| `rig.holds` | `{"Dead": "Death"}`: a clip holding another's last frame |

## Cleanup

`cleanup` is per part. It runs at the end of a build and on a saved source with `reconstruct cleanup`, in this order:

| Key | Meaning |
| --- | --- |
| `close` | Caps open ends with a slot |
| `remove_mark` | Deletes a `front_marks` overlay by its slot |
| `compress` | `[height, slope, fraction]` flattens what stands above that slanted plane. Applied once per mesh |
| `cut` | A mirrored slanted color border: `z + slope * abs(x) = height`, `above` and `below` slots, only above `lower` |
| `regions` | `{"bounds": [[x, x], [y, y], [z, z]], "from": [slots], "slot"}` recolors faces in a box; X is the distance from the middle, so both sides change. `"cut": true` also splits triangles along the box |
| `bands` | `{"slot", "z": [low, high]}` colors a height band |
| `straighten` | `true` gives triangles that jut into another color to that color |
| `max_area` | Merges enclosed patches up to this share of the part |
| `outlines` | Cuts a convex shape and colors it: `slot` with `points`, or `center` and `radii` (`tilt` and `sides` optional), as `[across, up]` in the front view. `yaw` turns the view toward the monster's left side, up to 90. `mirror` (default true) repeats it on the other side, `over` limits the slots it may recolor, `depth` and `facing` keep it off surfaces behind, `tone` (0 light, 1 dark) sets one flat shade |
| `angle` | Removes vertices on surfaces flat within this many degrees |
| `protect` | Slots `straighten`, `max_area` and `angle` leave alone. Marks, glowing slots and `detail_slots` (or, without any, the slots in the top-level `regions`) are always left alone |

These apply to the whole monster:

| Key | Meaning |
| --- | --- |
| `supports` | Volumes seated in a `host` part: `slot`, bone `weights` (up to 4, sum 1) and either `center` and `radii` or `rings` (`[x, y, z, radius, radius]` along `axis` `z` or `x`). `socket` recesses the front, `pupil` (`slot`, `direction`) paints an eye |
| `contacts` | Part pairs that must touch in every frame of every clip; a miss blocks the build and `--apply`. A fully enclosed part also counts as a miss |
| `face` | Hand-built `minotaur` or `imp` face, for those two only |
