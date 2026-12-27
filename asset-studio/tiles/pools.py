"""Pools: water sunk into the floor, laid like rugs, with KayKit quay walls toward the floor around it.

A pool is a rectangle of whole 4x4 tiles cut out of the floor and filled with these pieces, turned the way
rug pieces turn (`overlays.BORDERS`): open water in the middle, a quay wall along every side that meets
floor. The walls are KayKit's floor foundation (`floor_foundation_front`, CC0) at pool depth: its coping
and plinth lips standing proud of a recessed face, its own accent bricks, and its wall swatch with the
same gradient from a light coping to a dark foot. The water's surface lies `drop` under the floor top
over a bed `depth` further down. The game draws the surface with its water shader, which turns murky
with depth; the exported material is only a translucent stand-in.

The Cathedral's pools (`basin`) hold blood or lava behind a raised black kerb with spiked corner posts.
"""

from functools import lru_cache

import manifold3d as mf
import numpy as np

from core import kit
from core.color_math import ramp_coordinates
from core.export import corner_normals
from tiles import dressing, kaykit, overlays
from tiles.geometry import block, box, ground_slab, rng, rock, smoothstep

HALF = 2.0
TOP = overlays.FLOOR_TOP
PIECES = [*overlays.BORDERS, "inner_corner"]
SOURCE = "floor_foundation_front"
# The foundation's front, measured: plinth (0-.2) and coping (top .2) stand .1 proud of a face recessed between
# .1 bevels, and its swatch runs from .72 at the foot to .28 at the coping's top.
HEIGHTS = (0, .2, .3, -.3, -.2, 0)
SHADES = (.72, .68, .65, .35, .32, .28)
# Actors walk a shore's bank down to this far below the floor top, about .15 short of the water line; deeper, the bank
# falls steeply toward the liquid, and the game's curb keeps them out.
WALK_DEPTH = .14
# The spikes on a formal basin's corner posts, the highest any pool stands above its floor.
POST_TOP = .72


def section(height, thick):
    """The wall's cross-section in (out from its back, up from its foot)."""
    lip = thick + .1
    return [(0, 0), (lip, 0), (lip, .2), (thick, .3), (thick, height - .3), (lip, height - .2), (lip, height), (0, height)]


def turn(side):
    """Degrees about Y that bring a wall authored on the -z side to `side` (an outward x, z normal)."""
    return float(np.degrees(np.arctan2(-side[0], -side[1])))


def turned(piece, degrees):
    """A piece turned about Y, its authored corner normals with it."""
    rotation = kit.rotation((0, 1, 0), degrees)
    normals = None if piece.normals is None else np.asarray(piece.normals) @ rotation.T
    return kit.Piece(piece.verts @ rotation.T, piece.faces, piece.slots, normals=normals, uv_t=piece.uv_t)


@lru_cache(maxsize=None)
def bricks():
    """KayKit's accent bricks off the foundation's face, each closed at its back, their backs at z = 0."""
    mesh, _ = kaykit.load(SOURCE)
    labels = dressing.label_of_faces(mesh)
    out = []
    for label, (lo, hi) in dressing.accents(mesh, labels).items():
        keep = labels == label
        used, faces = np.unique(mesh.faces[keep], return_inverse=True)
        brick = dressing.capped(kit.Piece(mesh.verts[used], faces.reshape(-1, 3), mesh.slots[keep], normals=mesh.normals[keep],
                                          uv_t=mesh.uv_t[keep]))
        center = (lo + hi) / 2
        out.append(kit.Piece(brick.verts - [center[0], center[1], lo[2]], brick.faces, brick.slots, normals=brick.normals,
                             uv_t=brick.uv_t))
    return tuple(out)


def quay(design, piece, variant, family):
    """One pool piece: bed and water across the tile, a quay wall on each of its bordered sides."""
    drop, depth, thick = design.get("drop", .6), design.get("depth", 1.0), design.get("thickness", .3)
    level = TOP - drop
    floor = level - depth
    # The walls' foot sinks a little into the bed, so no wall edge lies on a bed edge.
    foot = floor - .05
    height = TOP - foot
    r = rng(family, variant, piece, "quay")
    parts = [box(-HALF, floor - .1, -HALF, HALF, floor, HALF, "bed"), box(-HALF, level - .02, -HALF, HALF, level, HALF, "water")]
    sides = overlays.BORDERS[piece]
    if sides:
        prism = mf.Manifold.extrude(mf.CrossSection([np.array(section(height, thick))]), 2 * HALF)
        # Extruded along +z from (out, up); turned so the run lies along x and the back on z = -HALF.
        wall = prism.rotate((0, -90, 0)).translate((HALF, foot, -HALF))
        walls = mf.Manifold.batch_boolean([wall.rotate((0, turn(side), 0)) for side in sides], mf.OpType.Add)
        mesh = walls.to_mesh()
        stone = kit.Piece(np.asarray(mesh.vert_properties[:, :3], float), np.asarray(mesh.tri_verts), dressing.STONE)
        marks = [h if h >= 0 else height + h for h in HEIGHTS]
        stone.uv_t = np.interp(stone.verts[stone.faces][:, :, 1] - foot, marks, SHADES)
        parts.append(stone)
        shapes = bricks()
        rows = [level + .14, level - .32, level - .7]
        for side in sides:
            for _ in range(int(r.integers(4, 7))):
                along, y = r.uniform(-HALF + .55, HALF - .55), rows[int(r.integers(len(rows)))]
                brick = shapes[int(r.integers(len(shapes)))]
                at = np.array([along, y, -HALF + thick - .01])
                parts.append(turned(kit.Piece(brick.verts + at, brick.faces, brick.slots, normals=brick.normals, uv_t=brick.uv_t),
                                    turn(side)))
    return kit.Piece.merge(*parts)


def basin(design, piece, variant, family):
    """One piece of a formal pool: a square-cut shaft filled to `level`, under a kerb of bevelled stones that stands
    `kerb_top` above the floor, with a spiked post at each of the pool's own corners."""
    level, depth = TOP - design.get("drop", .3), design.get("depth", .8)
    width, top = design.get("kerb", .46), design.get("kerb_top", .2)
    floor, shaft = level - depth, width - .1
    r = rng(family, variant, piece, "basin")
    parts = [box(-HALF, floor - .1, -HALF, HALF, floor, HALF, "bed"), box(-HALF, level - .02, -HALF, HALF, level, HALF, "liquid")]
    sides = [np.array(side) for side in overlays.BORDERS[piece]]
    if not sides:
        return kit.Piece.merge(*parts)
    walls = [mf.Manifold.cube((2 * HALF, TOP - floor, shaft)).translate((-HALF, floor - .05, -HALF)).rotate((0, turn(side), 0)) for side in sides]
    mesh = mf.Manifold.batch_boolean(walls, mf.OpType.Add).to_mesh()
    parts.append(kit.Piece(np.asarray(mesh.vert_properties[:, :3], float), np.asarray(mesh.tri_verts), "shaft"))
    corners = [a + b for i, a in enumerate(sides) for b in sides[i + 1:] if a @ b == 0]
    for side in sides:
        along = np.array([-side[1], side[0]])
        ends = [HALF - width if any(c @ side > 0 and c @ along == sign for c in corners) else HALF for sign in (-1, 1)]
        count = 4
        marks = np.linspace(-ends[0], ends[1], count + 1)
        marks[1:-1] += r.uniform(-.1, .1, count - 1)
        for u0, u1 in zip(marks, marks[1:]):
            points = [side * v + along * u for u, v in ((u0, HALF), (u1, HALF), (u1, HALF - width), (u0, HALF - width))]
            parts.append(block(np.array(points), [True] * 4, top - r.uniform(0, .012), TOP - .1, "kerb", bevel=.04, gap=.02))
    for corner in corners:
        center = corner * (HALF - width / 2)
        square = np.array([(-1, -1), (1, -1), (1, 1), (-1, 1)]) * width / 2
        parts.append(block(square + center, [True] * 4, top + .16, TOP - .1, "kerb", bevel=.03, gap=.0))
        cap = np.array([(x, y, z) for x, z in square * .84 for y in (top + .13, top + .2)] + [(0, POST_TOP, 0)])
        parts.append(kit.hull(cap + [center[0], 0, center[1]], "rib"))
    return kit.Piece.merge(*parts)


def _bank_height(u, rim, slope, bed_y, top=TOP):
    """Canonical shore height profile: flat rim at `top` for u <= rim, sloping down to bed_y across `slope`."""
    return top - (top - bed_y) * smoothstep(u - rim, max(slope, 1e-6))


def basin_outline(heights, limit, step=.02, tolerance=.04):
    """Where walking ends on a shore tile: the area whose ground lies below `limit`, as simple XZ polygons
    `[[x, z], ...]` clipped to the tile and simplified within `tolerance`. It follows the bank's true, concave
    shoreline, so every bay of dry ground stays walkable, and is exported as the tile's `basin_outline` extras."""
    from skimage.measure import find_contours
    axis = np.linspace(-HALF, HALF, int(round(2 * HALF / step)) + 1)
    x, z = np.meshgrid(axis, axis, indexing="ij")
    # Dry ground all around the tile closes every contour; the square then cuts them back to its edges.
    depth = np.pad(limit - heights(x, z), 1, constant_values=-1.0)
    contours = [(c - 1) * step - HALF for c in find_contours(depth, 0.0)]
    basin = mf.CrossSection([c.tolist() for c in contours], mf.FillRule.EvenOdd) ^ mf.CrossSection.square((2 * HALF, 2 * HALF), True)
    polygons = basin.simplify(tolerance).to_polygons()
    # The game covers the dry ground beside the basin with convex floor pieces, which cannot surround an inland pond.
    if any(np.abs(polygon).max() < HALF - 1e-3 for polygon in polygons):
        raise ValueError("A shore basin must reach a tile edge")
    return [[[round(float(a), 4), round(float(b), 4)] for a, b in polygon] for polygon in polygons]


def rim_shading(floor, looks, bank_slot, heights, ups, rim_top, below):
    """Ramp positions of corners shaded as the floor a shore's dry rim continues, and where the bank's ramp starts.

    `floor` is that floor family's slot and shading height range, which the tile workflow resolves from the recipe's
    `design.floor`; `looks` holds both slots' swatch ranges. Shaded this way, the rim samples exactly the atlas texels
    of the floor's own ground, so the two read as one surface. The bank's gradient toward the bed starts at the rim's
    shade, so no band shows where they meet; `below`, the bank's position just under the rim, must stay darker."""
    ground, bank = looks[floor["slot"]], looks[bank_slot]
    if ground.get("swatch") != bank.get("swatch") or "range" not in ground or "range" not in bank:
        raise ValueError(f"The shore's {bank_slot} and the floor's {floor['slot']} must share one swatch, each with a range")
    # The rim is level: one shade, the floor's ground at the rim's height, which the bank starts from.
    flat_t = float(ramp_coordinates(np.array([rim_top]), np.ones(1), floor["height_range"])[0])
    (g0, g1), (b0, b1) = ground["range"], bank["range"]
    start = (g0 + flat_t * (g1 - g0) - b0) / (b1 - b0)
    if not 0 <= start <= below:
        raise ValueError(f"The floor's {floor['slot']} shade falls outside the top of the shore's {bank_slot} range")
    return ramp_coordinates(heights, ups, floor["height_range"]), start


def _smin(a, b, k):
    """Smooth minimum so shore transitions curve naturally without sharp Voronoi creases."""
    h = np.clip(0.5 + 0.5 * (b - a) / max(k, 1e-6), 0.0, 1.0)
    return b * (1.0 - h) + a * h - k * h * (1.0 - h)


def shore(design, piece, variant, family):
    """Natural sunken lake or lava pool with diagonal corners, uneven undulating dirt/rock banks and
    shoreline boulders. Honors the pool seam contract (`overlay_seams`) so variants mix and turn freely."""
    rim_top = float(design.get("rim_top", TOP))
    drop = design.get("drop", .42)
    depth = design.get("depth", .90)
    rim = design.get("rim", .22)
    slope = design.get("slope", .78)
    steps = int(design.get("steps", 24))
    level = TOP - drop
    bed_y = level - depth
    base = bed_y - .12
    sides = overlays.BORDERS.get(piece, [])
    r = rng(family, variant, piece, "shore")
    v_idx = ord(variant) - ord("A")

    # Variant-specific organic shoreline parameters (waves, diagonal cuts, rocky relief).
    wave_amp = float(design.get("wave", .58))
    diag_cut = float(design.get("diagonal", 2.35)) + (v_idx % 3 - 1) * .24
    # Multi-frequency harmonic shoreline waves whose interior shape varies clearly per variant.
    p1, p2 = float(r.uniform(0, 2 * np.pi)), float(r.uniform(0, 2 * np.pi))
    skew = float([-0.32, 0.28, -0.10][v_idx % 3])
    bumps = [(float(r.uniform(-1.45, 1.45)), float(r.uniform(-1.45, 1.45)),
              float(r.uniform(.28, .62)), float(r.normal(0, 1))) for _ in range(9)]
    bump_x = np.array([b[0] for b in bumps])
    bump_z = np.array([b[1] for b in bumps])
    bump_inv = 1.0 / (2.0 * np.array([b[2] for b in bumps]) ** 2)
    bump_s = np.array([b[3] for b in bumps])

    def relief(x, z):
        """Rocky ground & bed undulation fading cleanly to 0 at every tile edge."""
        x = np.asarray(x, float)
        z = np.asarray(z, float)
        w = smoothstep(HALF - np.abs(x), .45) * smoothstep(HALF - np.abs(z), .45)
        dx = x[..., None] - bump_x
        dz = z[..., None] - bump_z
        return w * np.sum(bump_s * np.exp(-(dx * dx + dz * dz) * bump_inv), axis=-1)

    def edge_wave(s):
        """Gentle organic cove/promontory meander along one tile edge, smoothly 0 at s = +-HALF."""
        w = smoothstep(HALF - np.abs(s), .58)
        u = s / HALF
        primary = np.sin(np.pi * u + p1) * .65 + np.cos(np.pi * u + p2) * .25 + skew * (1.0 - u * u)
        return w * wave_amp * primary

    def shore_distance(x, z):
        """Effective distance `u` from the nearest dry shore; 0 on bordered edges, canonical on open seams."""
        x = np.asarray(x, float)
        z = np.asarray(z, float)
        dx_w, dx_e = x + HALF, HALF - x
        dz_n, dz_s = z + HALF, HALF - z
        if piece == "center":
            return np.full_like(x, 10.0)
        if piece == "edge":
            # Border on -Z: canonical bank_profile(dz_n) on x = +-HALF, flat bed on z = +HALF.
            w_open = smoothstep(dz_n, .20) * smoothstep(dz_s, .55)
            shift = edge_wave(x) * w_open
            return np.maximum(0.0, dz_n - shift)
        if piece == "corner":
            # Borders on -Z and -X: rounded organic headland sweeping across the corner,
            # fading smoothly to exact canonical `dz_n` on x = +HALF and `dx_w` on z = +HALF.
            d_box = np.minimum(dx_w, dz_n)
            w_open = smoothstep(dx_e, .55) * smoothstep(dz_s, .55)
            t_diag = (x - z) / (2 * HALF)
            jag = wave_amp * .30 * (np.sin(np.pi * 1.5 * t_diag + p1) * .70 + np.cos(np.pi * 2.0 * t_diag + p2) * .30)
            d_diag = (dx_w + dz_n - diag_cut) * .72 - jag
            d_blended = _smin(d_box, np.maximum(0.0, d_diag), .45)
            return np.maximum(0.0, d_box + w_open * (d_blended - d_box))
        if piece == "runner":
            # Borders on -Z and +Z: meandering rocky channel / lava fissure; symmetric on x = +-HALF.
            w_x = smoothstep(HALF - np.abs(x), .55)
            u_x = x / HALF
            snake = wave_amp * .54 * np.sin(np.pi * u_x + p1) * w_x
            pinch = wave_amp * .24 * np.cos(np.pi * u_x + p2) * w_x
            d_n = np.maximum(0.0, dz_n - (snake + pinch) * smoothstep(dz_n, .18) * smoothstep(dz_s, .35))
            d_s = np.maximum(0.0, dz_s - (-snake + pinch) * smoothstep(dz_s, .18) * smoothstep(dz_n, .35))
            return np.maximum(0.0, _smin(d_n, d_s, .35))
        if piece == "inner_corner":
            # NW diagonal land tip at (-HALF, -HALF): hypot(dx_w, dz_n) matches edge's run seam on -Z and -X,
            # and deepens smoothly past rim + slope to match center's field seam on +X and +Z.
            d_rad = np.hypot(dx_w, dz_n)
            w_in = smoothstep(dx_w, .20) * smoothstep(dz_n, .20) * smoothstep(dx_e, .50) * smoothstep(dz_s, .50)
            angle = np.arctan2(dz_n, dx_w)
            jag = wave_amp * .14 * np.sin(2.0 * angle + p1)
            return np.maximum(0.0, d_rad - w_in * jag)
        # "runner_end": borders on -Z, +Z, -X -> rounded organic rocky cove closing the channel.
        w_e = smoothstep(dx_e, .55)
        d_box = np.minimum(dx_w, np.minimum(dz_n, dz_s))
        jag_n = wave_amp * .22 * np.sin(np.pi * (x - z) / HALF + p1)
        jag_s = wave_amp * .22 * np.cos(np.pi * (x + z) / HALF + p2)
        d_diag_n = (dx_w + dz_n - (diag_cut - .25)) * .74 - jag_n
        d_diag_s = (dx_w + dz_s - (diag_cut - .25)) * .74 - jag_s
        d_cove = _smin(d_diag_n, d_diag_s, .45)
        d_blended = _smin(d_box, np.maximum(0.0, d_cove), .45)
        return np.maximum(0.0, d_box + w_e * (d_blended - d_box))

    def heights(x, z):
        u = shore_distance(x, z)
        h = _bank_height(u, rim, slope, bed_y, top=rim_top)
        r_val = relief(x, z)
        # Keep the dry flat rim strictly level at `rim_top` (matching adjacent floor_cave's seam height)
        # and only apply subtle organic vertical bumpiness once the bank begins sloping down.
        slope_mask = smoothstep(u - rim * .85, .28)
        h = h + slope_mask * r_val * .055
        return np.minimum(rim_top, np.maximum(bed_y - .10, h))

    bank_slot = design.get("bank_slot", "bank")
    bed_slot = design.get("bed_slot", "bed")
    rock_slots = list(design.get("rock_tones", ["rock", "rock_dark"]))
    liquid_slot = design.get("liquid_slot", "water")

    if piece == "center":
        # Open deep-basin centers have no shoreline; a single flat bed box keeps large lakes and lava seas lightweight.
        terrain = box(-HALF, base, -HALF, HALF, bed_y, HALF, bed_slot)
    else:
        # Shade the entire heightfield through one continuous vertical gradient on `bank_slot` so
        # alternating triangle diagonals never split into contrasting light/dark zig-zag bands.
        terrain = ground_slab(HALF, heights, lambda *_: bank_slot, base=base, steps=steps)
        vy = terrain.verts[terrain.faces][:, :, 1]
        marks_y = [bed_y, level - .14, level + .08, rim_top - .055, rim_top]
        marks_t = [.95, .78, .56, .24, .05]
        floor = design.get("floor")
        if floor:
            # The level dry rim continues the floor around the pool: it takes that floor's slot and shading.
            rim_t, marks_t[-1] = rim_shading(floor, design["looks"], bank_slot, vy, terrain.normals[:, :, 1], rim_top,
                                             marks_t[-2])
            dry = np.all(vy >= rim_top - 1e-9, axis=1)
            terrain.slots[dry] = floor["slot"]
            terrain.uv_t = np.where(dry[:, None], rim_t, np.interp(vy, marks_y, marks_t))
        else:
            terrain.uv_t = np.interp(vy, marks_y, marks_t)
    parts = [terrain]

    # Chunky faceted shoreline rocks and dry-rim pebbles, kept strictly inside the tile footprint and y <= TOP.
    def place_rock(bx, center_y, bz, radius, squash, crease, cap, key):
        b = rock((bx, center_y, bz), radius, rock_slots[int(r.integers(len(rock_slots)))], key, squash=squash, facets=7)
        if b.verts[:, 1].max() > cap:
            b = kit.Piece(b.verts - [0.0, b.verts[:, 1].max() - cap, 0.0], b.faces, b.slots)
        b.normals = corner_normals(b.verts, b.faces, crease=crease)
        parts.append(b)

    def scatter(target, attempts, r_lo, r_hi, margin, min_y, max_y, clearance, neighbors, placed_list,
                squash_fn, center_fn, crease, cap, tag=None):
        for _ in range(attempts):
            if len(placed_list) >= target:
                break
            rad = float(r.uniform(r_lo, r_hi))
            lim = HALF - rad * 1.15 - margin
            bx, bz = float(r.uniform(-lim, lim)), float(r.uniform(-lim, lim))
            by = float(heights(np.array(bx), np.array(bz)))
            if by < min_y or by > max_y:
                continue
            if any(np.hypot(bx - px, bz - pz) < (rad + pr) * clearance for group in neighbors for px, pz, pr in group):
                continue
            placed_list.append((bx, bz, rad))
            sq = squash_fn()
            key = (family, variant, piece, round(bx, 3), round(bz, 3)) if tag is None else (
                family, variant, piece, tag, round(bx, 3), round(bz, 3))
            place_rock(bx, center_fn(by, rad, sq), bz, rad, sq, crease, cap, key)

    if piece != "center":
        # Sample candidate spots along the shoreline slope (where y sits around the liquid level).
        placed = []
        target_rocks = max(3, int(design.get("rocks", 10)) // 3) if piece == "inner_corner" else int(design.get("rocks", 10))
        scatter(target_rocks, 180, .24, .46, .05, level - .55, TOP - .04, .80, (placed,), placed,
                lambda: float(r.uniform(.62, .88)), lambda by, rad, sq: min(by + rad * .18, TOP - rad * sq - .005),
                24.0, TOP - .003)
        # Low rocky pebbles embedded into the upper dry headland rim so broad diagonal corners match floor_cave.
        pebbles = []
        target_pebbles = max(2, int(design.get("rim_pebbles", 8)) // 4) if piece == "inner_corner" else int(design.get("rim_pebbles", 8))
        scatter(target_pebbles, 110, .10, .20, .08, rim_top - .02, float("inf"), 1.15, (pebbles, placed), pebbles,
                lambda: .34, lambda by, rad, sq: rim_top - rad * .12, 32.0, TOP - .001, tag="peb")
    elif v_idx > 0 and design.get("center_outcrop", True):
        # Secondary center variant: a small jagged rocky shoal / basalt island rising from the deep basin.
        ox, oz = float(r.uniform(-.55, .55)), float(r.uniform(-.55, .55))
        for dx, dz, rad, sq in ((0.0, 0.0, .62, .75), (.38, .22, .40, .68), (-.34, .26, .36, .62), (.12, -.38, .32, .58)):
            bx, bz = ox + dx, oz + dz
            center_y = level - .10 + (rad * .25 if dx == 0 else -.06)
            center_y = min(center_y, TOP - rad * sq - .02)
            b = rock((bx, center_y, bz), rad, rock_slots[int(r.integers(len(rock_slots)))],
                     (family, variant, "island", round(dx, 2), round(dz, 2)), squash=sq, facets=7)
            # Extend base downward so the island is anchored solidly down into the basin bed.
            verts = b.verts.copy()
            low = verts[:, 1] < center_y - rad * sq * .15
            verts[low, 1] = bed_y - .04
            b = kit.Piece(verts, b.faces, b.slots)
            b.normals = corner_normals(b.verts, b.faces, crease=22.0)
            parts.append(b)

    # Liquid slab: meets exact +-HALF on open edges, pulled 0.03 inward on bordered ("end") edges so it
    # never creates coplanar duplicate faces on the outer earth wall.
    lx0 = -HALF + (.03 if (-1, 0) in sides else 0.0)
    lx1 = HALF - (.03 if (1, 0) in sides else 0.0)
    lz0 = -HALF + (.03 if (0, -1) in sides else 0.0)
    lz1 = HALF - (.03 if (0, 1) in sides else 0.0)
    parts.append(box(lx0, level - .02, lz0, lx1, level, lz1, liquid_slot))
    result = kit.Piece.merge(*parts)
    if piece != "center":
        result.extras = {"basin_outline": basin_outline(heights, TOP - WALK_DEPTH)}
    return result


STYLES = {"quay": quay, "basin": basin, "shore": shore}
