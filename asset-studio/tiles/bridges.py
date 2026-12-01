"""Bridge tile builders on the 4x4 dungeon tile footprint: timber plank bridges and gothic stone arch bridges.

Six topological pieces share one symmetric seam contract at every open bridge end (`OPEN_ENDS`):
  - `straight`: open -X, +X
  - `end`: land abutment -X, open +X
  - `single`: land abutments -X, +X (1-tile span)
  - `turn`: open -X, -Z
  - `tee`: open -X, +X, -Z
  - `cross`: open -X, +X, -Z, +Z

Walkway deck top sits at `DECK_TOP = 0.05` (matching `FLOOR_TOP`), with `CLEAR_HALF = 1.35` (2.7 m clear width)
between side rails/parapets. Pilings and stone piers descend to `FOOT_Y = -1.35` so they anchor solidly
into lake and lava beds.
"""

import numpy as np

from core import kit
from core.export import corner_normals
from tiles.geometry import block, box, rect, rng, union
from tiles.overlays import FLOOR_TOP

HALF = 2.0
DECK_TOP = FLOOR_TOP
FOOT_Y = -1.35

PIECES = ["straight", "end", "single", "turn", "tee", "cross"]

OPEN_ENDS = {
    "straight": [(-1, 0), (1, 0)],
    "end": [(1, 0)],
    "single": [],
    "turn": [(-1, 0), (0, -1)],
    "tee": [(-1, 0), (1, 0), (0, -1)],
    "cross": [(-1, 0), (1, 0), (0, -1), (0, 1)],
}

LAND_ENDS = {
    "straight": [],
    "end": [(-1, 0)],
    "single": [(-1, 0), (1, 0)],
    "turn": [],
    "tee": [],
    "cross": [],
}


def _arm_ranges(piece, half_w, land_inset=0.0):
    """XZ intervals covered by the bridge deck or sub-deck along each axis."""
    open_ends = set(OPEN_ENDS[piece])
    land_ends = set(LAND_ENDS[piece])
    rects = []
    # X-axis span (always present on straight/end/single/turn/tee/cross, bounded when an arm is absent)
    x0 = -HALF + (land_inset if (-1, 0) in land_ends else 0.0) if ((-1, 0) in open_ends or (-1, 0) in land_ends) else -half_w
    x1 = HALF - (land_inset if (1, 0) in land_ends else 0.0) if ((1, 0) in open_ends or (1, 0) in land_ends) else half_w
    rects.append((x0, -half_w, x1, half_w))
    if (0, -1) in open_ends or (0, 1) in open_ends:
        z0 = -HALF if (0, -1) in open_ends else -half_w
        z1 = HALF if (0, 1) in open_ends else half_w
        rects.append((-half_w, z0, half_w, z1))
    return rects


def deck_spans(piece, half_w):
    """The deck's walkable rectangles `[x0, z0, x1, z1]`, exported as the tile's `deck_spans` extras: the game gives the
    bridge floor collision there only, so nothing rests on invisible floor over the water or lava beside it."""
    return [[round(float(v), 4) for v in rect] for rect in _arm_ranges(piece, half_w)]


def _rail_runs(piece, r_in, r_out, land_stop=1.88):
    """Axis-aligned (x0, z0, x1, z1) rectangles for every railing/parapet segment, meeting open ends at +-HALF."""
    open_ends = set(OPEN_ENDS[piece])
    land_ends = set(LAND_ENDS[piece])
    runs = []

    # Helper to emit a rail along X at z in [za, zb]
    def add_x(x0, x1, s_z):
        za, zb = (r_in, r_out) if s_z > 0 else (-r_out, -r_in)
        if x1 - x0 > 1e-4:
            runs.append((x0, za, x1, zb))

    # Helper to emit a rail along Z at x in [xa, xb]
    def add_z(z0, z1, s_x):
        xa, xb = (r_in, r_out) if s_x > 0 else (-r_out, -r_in)
        if z1 - z0 > 1e-4:
            runs.append((xa, z0, xb, z1))

    lx = -HALF if (-1, 0) in open_ends else (-land_stop if (-1, 0) in land_ends else -r_out)
    rx = HALF if (1, 0) in open_ends else (land_stop if (1, 0) in land_ends else r_out)
    tz = -HALF if (0, -1) in open_ends else -r_out
    bz = HALF if (0, 1) in open_ends else r_out

    # Z sides (-Z, +Z)
    for s_z in (-1, 1):
        if (0, s_z) not in open_ends:
            add_x(lx, rx, s_z)
        else:
            if (-1, 0) in open_ends or (-1, 0) in land_ends:
                add_x(lx, -r_in, s_z)
            if (1, 0) in open_ends or (1, 0) in land_ends:
                add_x(r_in, rx, s_z)

    # X sides (-X, +X)
    for s_x in (-1, 1):
        if (s_x, 0) not in open_ends and (s_x, 0) not in land_ends:
            add_z(tz, bz, s_x)
        elif (0, -1) in open_ends or (0, 1) in open_ends:
            if (0, -1) in open_ends:
                add_z(tz, -r_in, s_x)
            if (0, 1) in open_ends:
                add_z(r_in, bz, s_x)

    return runs


def _add_end_aprons(parts, ends, inner, half_w, bottom_y, slot, axes=("x", "z")):
    """Flush apron/threshold slabs extending out to +-HALF along active cardinal ends."""
    if "x" in axes:
        if (-1, 0) in ends:
            parts.append(box(-HALF, bottom_y, -half_w, -inner, DECK_TOP, half_w, slot))
        if (1, 0) in ends:
            parts.append(box(inner, bottom_y, -half_w, HALF, DECK_TOP, half_w, slot))
    if "z" in axes:
        if (0, -1) in ends:
            parts.append(box(-half_w, bottom_y, -HALF, half_w, DECK_TOP, -inner, slot))
        if (0, 1) in ends:
            parts.append(box(-half_w, bottom_y, inner, half_w, DECK_TOP, HALF, slot))


def _post_positions(piece, r_mid):
    """(x, z, is_abutment) post locations along railings and land abutments."""
    open_ends = set(OPEN_ENDS[piece])
    land_ends = set(LAND_ENDS[piece])
    pts = []
    if piece == "straight":
        for x in (-1.35, 0.0, 1.35):
            pts.extend([(x, -r_mid, False), (x, r_mid, False)])
    elif piece == "end":
        pts.extend([(-1.78, -r_mid, True), (-1.78, r_mid, True), (-0.45, -r_mid, False), (-0.45, r_mid, False),
                    (1.15, -r_mid, False), (1.15, r_mid, False)])
    elif piece == "single":
        pts.extend([(-1.78, -r_mid, True), (-1.78, r_mid, True), (0.0, -r_mid, False), (0.0, r_mid, False),
                    (1.78, -r_mid, True), (1.78, r_mid, True)])
    else:
        # Four hub corner posts at (+-r_mid, +-r_mid), plus outer corner/edge posts on closed arms.
        for sx in (-1, 1):
            for sz in (-1, 1):
                pts.append((sx * r_mid, sz * r_mid, False))
        if (0, -1) not in open_ends and (0, 1) not in open_ends:
            pts.extend([(0.0, -r_mid, False), (0.0, r_mid, False)])
        elif (0, -1) not in open_ends:
            pts.append((0.0, -r_mid, False))
        elif (0, 1) not in open_ends:
            pts.append((0.0, r_mid, False))
        if (-1, 0) not in open_ends and (-1, 0) not in land_ends:
            pts.append((-r_mid, 0.0, False))
        if (1, 0) not in open_ends and (1, 0) not in land_ends:
            pts.append((r_mid, 0.0, False))
    return pts


def plank(design, piece, variant, family):
    """Sturdy mine timber plank bridge over water: longitudinal stringers, staggered beveled boards,
    corner/mid pilings with iron collars, and two-tier horizontal timber handrails."""
    r = rng(family, variant, piece, "plank")
    deck_half = 1.52
    r_in, r_out = 1.43, 1.55
    r_mid = (r_in + r_out) * 0.5
    stringer_off = 1.14
    stringer_hw = 0.13
    tones = ["plank", "plank_light", "plank_dark", "plank_warm"]

    parts = []
    # Continuous deck slab & longitudinal stringers (guarantee exact open-end cross-sections).
    for x0, z0, x1, z1 in _arm_ranges(piece, deck_half):
        parts.append(box(x0, -0.06, z0, x1, DECK_TOP - 0.015, z1, "timber_dark"))

    open_ends = set(OPEN_ENDS[piece])
    land_ends = set(LAND_ENDS[piece])
    # Stringers along X
    sx0 = -HALF if ((-1, 0) in open_ends or (-1, 0) in land_ends) else -deck_half
    sx1 = HALF if ((1, 0) in open_ends or (1, 0) in land_ends) else deck_half
    for sz in (-stringer_off, stringer_off):
        parts.append(box(sx0, -0.22, sz - stringer_hw, sx1, -0.05, sz + stringer_hw, "timber_dark"))
    # Stringers along Z when Z arms exist
    if (0, -1) in open_ends or (0, 1) in open_ends:
        sz0 = -HALF if (0, -1) in open_ends else -deck_half
        sz1 = HALF if (0, 1) in open_ends else deck_half
        for sx in (-stringer_off, stringer_off):
            parts.append(box(sx - stringer_hw, -0.22, sz0, sx + stringer_hw, -0.05, sz1, "timber_dark"))

    # Horizontal two-tier timber rails along every rail run.
    for x0, z0, x1, z1 in _rail_runs(piece, r_in, r_out):
        parts.append(box(x0, 0.72, z0, x1, 0.82, z1, "timber"))
        parts.append(box(x0, 0.36, z0, x1, 0.44, z1, "timber_dark"))

    # Individual beveled transverse planks across the deck, inset slightly from open ends so the open-end
    # seam cross-section remains identical across all pieces and variants.
    plank_w = 0.36
    gap = 0.014
    bevel = 0.018

    def add_plank(x0, z0, x1, z1, joints=None):
        j = [True, True, True, True] if joints is None else joints
        top = DECK_TOP - 0.006 - float(r.uniform(0.0, 0.004))
        tilt = (float(r.uniform(-0.002, 0.002)), float(r.uniform(-0.002, 0.002)))
        slot = tones[int(r.integers(len(tones)))]
        blk = block(rect(x0, z0, x1, z1), j, top, -0.05, slot, bevel=bevel, gap=gap, tilt=tilt)
        if blk is not None:
            parts.append(blk)

    # X-arm deck planks (running across Z, stepped along X)
    px0 = -1.96 if (-1, 0) in land_ends else (-1.80 if (-1, 0) in open_ends else -1.42)
    px1 = 1.96 if (1, 0) in land_ends else (1.80 if (1, 0) in open_ends else 1.42)
    x_cur = px0
    while x_cur < px1 - 0.12:
        step = min(plank_w, px1 - x_cur)
        # Keep the middle clear of overlap if Z arms cross here
        z_a, z_b = -1.42, 1.42
        add_plank(x_cur, z_a, x_cur + step, z_b)
        x_cur += step
    # Flush plank aprons at open X ends (exact seam height) and sill planks at land ends.
    _add_end_aprons(parts, open_ends, 1.80, 1.43, -0.05, "timber", axes=("x",))
    _add_end_aprons(parts, land_ends, 1.84, 1.52, -0.08, "timber_dark", axes=("x",))

    # Z-arm deck planks on turn/tee/cross
    for dz in (-1, 1):
        if (0, dz) not in open_ends:
            continue
        za, zb = (1.42, 1.80) if dz > 0 else (-1.80, -1.42)
        z_cur = za
        while z_cur < zb - 0.12:
            step = min(plank_w, zb - z_cur)
            add_plank(-1.42, z_cur, 1.42, z_cur + step)
            z_cur += step
        if dz < 0:
            parts.append(box(-1.43, -0.05, -HALF, 1.43, DECK_TOP, -1.80, "timber"))
        else:
            parts.append(box(-1.43, -0.05, 1.80, 1.43, DECK_TOP, HALF, "timber"))

    # Vertical posts, deep underwater pilings, and iron collar bands.
    posts = _post_positions(piece, r_mid)
    for px, pz, is_abut in posts:
        pw = 0.13 if is_abut else 0.10
        top_h = 1.02 if is_abut else 0.92
        parts.append(box(px - pw, FOOT_Y, pz - pw, px + pw, top_h, pz + pw, "timber_dark"))
        parts.append(box(px - pw - 0.015, top_h - 0.06, pz - pw - 0.015, px + pw + 0.015, top_h + 0.04, pz + pw + 0.015, "timber"))
        parts.append(box(px - pw - 0.015, 0.12, pz - pw - 0.015, px + pw + 0.015, 0.22, pz + pw + 0.015, "iron"))
        parts.append(box(px - pw - 0.015, 0.64, pz - pw - 0.015, px + pw + 0.015, 0.71, pz + pw + 0.015, "iron"))

    # Transverse cross-beams underneath at piling stations
    beam_xs = sorted({round(px, 2) for px, _, _ in posts if abs(px) <= 1.85})
    for bx in beam_xs:
        parts.append(box(bx - 0.10, -0.34, -r_mid - 0.08, bx + 0.10, -0.18, r_mid + 0.08, "timber_dark"))

    solid = union(parts)
    solid.normals = corner_normals(solid.verts, solid.faces, crease=28.0)
    solid.extras = {"deck_spans": deck_spans(piece, deck_half)}
    return solid


def stone(design, piece, variant, family):
    """Volcanic/cathedral gothic stone arch bridge: flagstone-paved deck, beveled stone parapets with
    coping caps, recessed vaulted stone piers descending into the lava sea, and iron/gold trim bollards."""
    r = rng(family, variant, piece, "stone")
    deck_half = 1.56
    r_in, r_out = 1.38, 1.62
    r_mid = (r_in + r_out) * 0.5
    stone_tones = ["stone", "stone_light", "stone_dark"]

    parts = []
    # Heavy stone bridge bed/deck core (grout surface sits at DECK_TOP - 0.025 so beveled pavers read cleanly)
    for x0, z0, x1, z1 in _arm_ranges(piece, deck_half):
        parts.append(box(x0, -0.24, z0, x1, DECK_TOP - 0.025, z1, "stone_dark"))

    # Flush stone seam aprons at open ends so all pieces share one exact open-end cross-section
    open_ends = set(OPEN_ENDS[piece])
    land_ends = set(LAND_ENDS[piece])
    _add_end_aprons(parts, open_ends, 1.75, deck_half, -0.06, "stone")

    # Parapet side walls + beveled coping along every closed rail run.
    for x0, z0, x1, z1 in _rail_runs(piece, r_in, r_out, land_stop=1.92):
        parts.append(box(x0, -0.24, z0, x1, 0.64, z1, "stone_dark"))
        # Coping overhang slightly proud on top
        cx0 = x0 if abs(abs(x0) - HALF) < 1e-4 else x0 - 0.02
        cx1 = x1 if abs(abs(x1) - HALF) < 1e-4 else x1 + 0.02
        cz0 = z0 if abs(abs(z0) - HALF) < 1e-4 else z0 - 0.02
        cz1 = z1 if abs(abs(z1) - HALF) < 1e-4 else z1 + 0.02
        parts.append(box(cx0, 0.64, cz0, cx1, 0.76, cz1, "stone_light"))

    # Individual beveled stone paver tiles on the interior deck (keeping open-end cross-sections flush).
    px0 = -1.86 if (-1, 0) in land_ends else (-1.75 if (-1, 0) in open_ends else -1.38)
    px1 = 1.86 if (1, 0) in land_ends else (1.75 if (1, 0) in open_ends else 1.38)
    step_x = (px1 - px0) / max(1, round((px1 - px0) / 0.85))
    x_cur = px0
    while x_cur < px1 - 0.1:
        x_next = min(px1, x_cur + step_x)
        splits = [-1.35, -0.45, 0.45, 1.35] if r.random() < 0.5 else [-1.35, 0.0, 1.35]
        for za, zb in zip(splits[:-1], splits[1:]):
            blk = block(rect(x_cur, za, x_next, zb), [True, True, True, True],
                        DECK_TOP - float(r.uniform(0.0, 0.004)), -0.04,
                        stone_tones[int(r.integers(len(stone_tones)))], bevel=0.028, gap=0.012)
            if blk is not None:
                parts.append(blk)
        x_cur = x_next

    for dz in (-1, 1):
        if (0, dz) not in open_ends:
            continue
        za, zb = (1.35, 1.75) if dz > 0 else (-1.75, -1.35)
        for xa, xb in ((-1.35, 0.0), (0.0, 1.35)):
            blk = block(rect(xa, za, xb, zb), [True, True, True, True],
                        DECK_TOP - float(r.uniform(0.0, 0.004)), -0.04,
                        stone_tones[int(r.integers(len(stone_tones)))], bevel=0.028, gap=0.012)
            if blk is not None:
                parts.append(blk)

    # Stone piers descending into the lava sea & arched corbel ribs.
    if piece in ("straight", "end", "single"):
        pier_xs = (-1.65, 1.65)
        for px in pier_xs:
            parts.append(box(px - 0.24, FOOT_Y, -1.56, px + 0.24, -0.22, 1.56, "stone_dark"))
            parts.append(box(px - 0.30, -0.48, -1.60, px + 0.30, -0.22, 1.60, "stone"))
        # Arch spandrel ribs along sides
        for sz in (-1.48, 1.48):
            parts.append(box(-1.55, -0.44, sz - 0.12, -0.80, -0.22, sz + 0.12, "stone"))
            parts.append(box(0.80, -0.44, sz - 0.12, 1.55, -0.22, sz + 0.12, "stone"))
    else:
        # Central pier under junctions
        parts.append(box(-1.25, FOOT_Y, -1.25, 1.25, -0.22, 1.25, "stone_dark"))
        parts.append(box(-1.35, -0.46, -1.35, 1.35, -0.22, 1.35, "stone"))

    # Land-end threshold stone slabs & wing-wall bollards
    _add_end_aprons(parts, land_ends, 1.80, 1.62, -0.10, "stone_light", axes=("x",))

    # Stone bollards with dark iron band & finial caps at posts
    for px, pz, is_abut in _post_positions(piece, r_mid):
        pw = 0.18 if is_abut else 0.15
        top_h = 0.96 if is_abut else 0.88
        parts.append(box(px - pw, 0.05, pz - pw, px + pw, top_h, pz + pw, "stone_dark"))
        parts.append(box(px - pw - 0.02, top_h - 0.08, pz - pw - 0.02, px + pw + 0.02, top_h + 0.04, pz + pw + 0.02, "stone_light"))
        parts.append(box(px - pw - 0.01, 0.42, pz - pw - 0.01, px + pw + 0.01, 0.50, pz + pw + 0.01, "trim"))

    solid = union(parts)
    solid.normals = corner_normals(solid.verts, solid.faces, crease=25.0)
    solid.extras = {"deck_spans": deck_spans(piece, deck_half)}
    return solid


STYLES = {"plank": plank, "stone": stone}
