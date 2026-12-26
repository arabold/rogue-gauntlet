"""Cave walls on the KayKit wall footprints: big faceted boulders heaped between timber posts.

A piece is a set of arms. An open arm end carries a squared post on a stone footing, carved with a
few grain splits like the wooden shields; posts, footings and splits are mirror-symmetric, so the
end plane splits one post between two pieces and every end shows the same cross-section. Arms that
meet (corner, T-split, crossing) share a hub post. Boulders and cracked rubble fill stay between the
posts and vary freely per variant; the top stays open rock. Doorways and gates frame KayKit's door
opening in timber, a wall end slumps into rubble, and the pillar stands free. The gate leaf is its own
model, hinged like KayKit's door, for the game's Door to swing. Rock is faceted. Each wall piece
exports its mount spans, the stretches between posts where the game may hang wall decor.
"""

import numpy as np

from core import kit
from prefabs.details.wear import solid_gash
from tiles.geometry import rng, union
from tiles.walls import HALF_THICK, HEIGHT


def boulder(r, center, radii, along, slot):
    """A faceted rock: the hull of jittered points on an ellipsoid (radii: along, up, across)."""
    u = r.normal(0, 1, (16, 3))
    u /= np.linalg.norm(u, axis=1, keepdims=True)
    u *= r.uniform(.82, 1.05, (16, 1)) * radii
    across = np.array([along[2], 0.0, -along[0]])
    points = np.asarray(center, float) + np.outer(u[:, 0], along) + np.outer(u[:, 1], [0, 1, 0]) + np.outer(u[:, 2], across)
    return kit.hull(points, slot)


def beam(p0, p1, side, half_side, half_other, slot, chamfer=.035):
    """A squared timber from p0 to p1 with chamfered long edges; `side` orients its cross-section."""
    p0, p1 = np.asarray(p0, float), np.asarray(p1, float)
    axis = (p1 - p0) / np.linalg.norm(p1 - p0)
    a = np.asarray(side, float) - axis * (np.asarray(side, float) @ axis)
    a /= np.linalg.norm(a)
    b = np.cross(axis, a)
    w, h, c = half_side, half_other, chamfer
    octagon = [(w, h - c), (w - c, h), (c - w, h), (-w, h - c), (-w, c - h), (c - w, -h), (w - c, -h), (w, c - h)]
    ring = np.array([u * a + v * b for u, v in octagon])
    return kit.hull(np.vstack([p0 + ring, p1 + ring]), slot)


def groove(p0, p1, face, slot, depth=.02, width=.012):
    """A V-cut along a face: a thin wedge to subtract, whose walls take `slot` (`face` is the
    face's outward offset vector from the cut's center line)."""
    p0, p1, face = np.asarray(p0, float), np.asarray(p1, float), np.asarray(face, float)
    out = face / np.linalg.norm(face)
    lateral = np.cross(out, (p1 - p0) / np.linalg.norm(p1 - p0)) * width
    lips = [face + out * .01 + lateral, face + out * .01 - lateral, face - out * depth]
    return kit.hull(np.vstack([p0 + np.array(lips), p1 + np.array(lips)]), slot)


def split(cutter_verts, point, outward, lateral, slot):
    """Place a grain-split cutter laid on a face at `point`, turned toward `lateral`."""
    up = np.array([0.0, 1.0, 0.0])
    # Mirrored placements reflect the cutter, so take the hull again to keep it outward-facing.
    return kit.hull(point + np.outer(cutter_verts[:, 0], lateral) + np.outer(cutter_verts[:, 1], up) + np.outer(cutter_verts[:, 2], outward), slot)


def _rotated_gash(length, width, depth, angle, slot):
    verts = solid_gash(length, width, depth, slot).verts
    t = np.radians(angle)
    up = np.array([0.0, 1.0, 0.0])
    lateral = np.array([1.0, 0.0, 0.0])
    # Match grain = cos(t)*up + sin(t)*lateral, across = cos(t)*lateral - sin(t)*up.
    x = np.cos(t) * verts[:, 0] + np.sin(t) * verts[:, 1]
    y = -np.sin(t) * verts[:, 0] + np.cos(t) * verts[:, 1]
    return np.column_stack([x, y, verts[:, 2]])


# Arms: start (x, z), direction (x, z), length, start open, end open. Closed ends meet the hub post
# at the origin. `opening` is KayKit's door opening (s0, s1 along the arm, height); `taper` slumps
# an arm toward its closed end instead of meeting a hub.
WEST, EAST, NORTH, SOUTH = ((-2.0, 0.0), (1.0, 0.0), 2.0), ((0.0, 0.0), (1.0, 0.0), 2.0), ((0.0, 0.0), (0.0, 1.0), 2.0), ((0.0, 0.0), (0.0, -1.0), 2.0)
DOOR = (1.0, 3.0, 2.8)
PIECES = {
    "wall": {"arms": [((-2.0, 0.0), (1.0, 0.0), 4.0, True, True)]},
    "wall_half": {"arms": [((0.0, 0.0), (1.0, 0.0), 2.0, True, True)]},
    "wall_junction_short": {"arms": [((-0.5, 0.0), (1.0, 0.0), 1.5, True, True)]},
    "wall_corner": {"arms": [(*WEST, True, False), (*NORTH, False, True)]},
    "wall_Tsplit": {"arms": [(*WEST, True, False), (*EAST, False, True), (*NORTH, False, True)]},
    "wall_crossing": {"arms": [(*WEST, True, False), (*EAST, False, True), (*NORTH, False, True), (*SOUTH, False, True)]},
    "wall_doorway": {"arms": [((-2.0, 0.0), (1.0, 0.0), 4.0, True, True)], "opening": DOOR},
    "wall_gated": {"arms": [((-2.0, 0.0), (1.0, 0.0), 4.0, True, True)], "opening": DOOR, "bars": True},
    "wall_half_endcap": {"arms": [(*WEST, True, False)], "taper": True},
    "pillar": {"arms": [], "pillar": .75},
    "gate_leaf": {"arms": [], "leaf": True},
}
# The swinging leaf matches KayKit's door leaf: its origin is the hinge, set 0.82 left of the doorway
# center (wall_doorway_door's translation), and it spans x in [-0.18, 1.82] across the 2-unit opening.
LEAF_PIVOT, LEAF_SPAN, LEAF_HEIGHT = -0.82, (-0.16, 1.80), 2.72


def ends(piece):
    """The seam planes of a piece: (axis, value, along) for every open arm end."""
    out = []
    for (ox, oz), (ux, uz), length, start_open, end_open in PIECES[piece]["arms"]:
        for open_, s in ((start_open, 0.0), (end_open, length)):
            if open_:
                x, z = ox + ux * s, oz + uz * s
                out.append((0, x, 2) if ux else (2, z, 0))
    return out


def hub(piece):
    spec = PIECES[piece]
    return not spec.get("taper") and any(not (a[3] and a[4]) for a in spec["arms"])


def post(base, along, half_width, half_depth, design, family, wood, footing, height=HEIGHT):
    """A squared post on a stone footing, its splits mirrored along and across so that any two
    halves of it, cut at its center plane, are the same post."""
    across = np.array([along[2], 0.0, -along[0]])
    up = np.array([0.0, 1.0, 0.0])
    parts = [beam(base, base + up * height, across, half_depth, half_width, wood[0]),
             beam(base, base + up * .34, across, half_depth + .06, half_width + .07, footing, chamfer=.06)]
    f = rng(design.get("seam_family", family), "post-splits")
    marks = [(f.uniform(.03, half_width - .07), f.uniform(.7, 3.5), f.uniform(.22, .45), f.uniform(-7, 7))
             for _ in range(design.get("splits", 3))]
    marks = [m for m in marks if m[1] + m[2] < height - .1] or marks[:1]
    cutters = [(offset, y, _rotated_gash(length, .016, .022, angle, wood[1])) for offset, y, length, angle in marks]
    branch_offset, branch_y0, branch_length, branch_angle = marks[0]
    branch_verts = _rotated_gash(branch_length * .45, .011, .016, branch_angle - 18, wood[1])
    cuts = []
    for lateral_dir, outward_dir, reach, half in ((along, across, half_depth, half_width), (across, along, half_width, half_depth)):
        for side in (1, -1):
            for offset, y, cutter_verts in cutters:
                offset = min(offset, half - .07)
                for mirror in (1, -1):
                    point = base + up * y + outward_dir * side * reach + lateral_dir * mirror * offset
                    cuts.append(split(cutter_verts, point, outward_dir * side, lateral_dir * mirror, wood[1]))
            # One short branching split off the first, as on the shields.
            for mirror in (1, -1):
                point = base + up * (branch_y0 + branch_length * .3) + outward_dir * side * reach + lateral_dir * mirror * min(branch_offset, half - .07)
                cuts.append(split(branch_verts, point, outward_dir * side, lateral_dir * mirror, wood[1]))
    return parts, cuts


def fill(r, origin, along, lo, hi, core, slot, skip):
    """Lumpy rubble packed between the boulders, cracked by a few grooves; `skip(s, y)` leaves gaps."""
    across = np.array([along[2], 0.0, -along[0]])
    lumps, cracks = [], []
    for side in (1, -1):
        for s in np.arange(lo + .25, hi, .80):
            for y in np.arange(.45, 3.4, .68):
                if skip(s, y):
                    continue
                center = origin + along * (s + r.normal(0, .10)) + [0, y + r.normal(0, .06), 0] + across * side * (core - .025)
                lumps.append(boulder(r, center, (r.uniform(.45, .65), r.uniform(.36, .50), r.uniform(.05, .08)), along, slot))
        for _ in range(r.poisson(3 * (hi - lo) / 3.6)):
            angle = r.uniform(-.45, .45)
            s, y = r.uniform(lo + .4, hi - .4), r.uniform(.5, 3.2)
            if hi - lo < .9 or skip(s, y):
                continue
            direction = along * np.cos(angle) + np.array([0, np.sin(angle), 0])
            center = origin + along * s + [0, y, 0]
            length = r.uniform(.3, .7)
            face = across * side * (core + .06)
            cracks.append(groove(center - direction * length / 2, center + direction * length / 2, face, slot, depth=.07, width=.018))
    return lumps, cracks


def gate_leaf(wood, iron):
    """A timber gate leaf in its own frame: origin on the hinge axis, closed along +x. Stiles, three
    rails and bars, with iron straps on the hinge side; the game's Door swings it like KayKit's door."""
    x0, x1 = LEAF_SPAN
    up = np.array([0.0, 1.0, 0.0])
    side = np.array([0.0, 0.0, 1.0])
    parts = [beam([x, .05, 0], [x, LEAF_HEIGHT, 0], side, .07, .07, wood[0], chamfer=.02) for x in (x0 + .07, x1 - .07)]
    rails = (.3, 1.4, LEAF_HEIGHT - .17)
    parts += [beam([x0, y, 0], [x1, y, 0], up, .09, .06, wood[0], chamfer=.02) for y in rails]
    parts += [beam([x, .3, 0], [x, LEAF_HEIGHT - .17, 0], side, .05, .05, wood[0], chamfer=.015)
              for x in np.linspace(x0 + .07, x1 - .07, 5)[1:-1]]
    parts += [beam([x0, y, 0], [x0 + .4, y, 0], up, .065, .075, iron, chamfer=.012) for y in rails[::2]]
    return parts


def doorframe(origin, along, opening, design, family, wood, footing, iron=None):
    """Timber posts and a lintel around KayKit's door opening; with `iron`, a closed gate leaf hangs
    in it exactly where the game's Door would hinge the separate `gate_leaf`."""
    s0, s1, height = opening
    width, depth = design.get("post", [.2, .3])
    across = np.array([along[2], 0.0, -along[0]])
    up = np.array([0.0, 1.0, 0.0])
    parts, cuts = [], []
    for s in (s0 - width, s1 + width):
        timber, splits = post(origin + along * s, along, width, depth, design, family, wood, footing, height=height + .3)
        parts += timber
        cuts += splits
    lintel = origin + up * (height + .17)
    parts.append(beam(lintel + along * (s0 - 2 * width - .15), lintel + along * (s1 + 2 * width + .15), across, depth + .02, .17, wood[0]))
    if iron:
        hinge = origin + along * ((s0 + s1) / 2 + LEAF_PIVOT)
        for leaf in gate_leaf(wood, iron):
            local = leaf.verts
            parts.append(kit.hull(hinge + np.outer(local[:, 0], along) + np.outer(local[:, 1], up) + np.outer(local[:, 2], across),
                                  str(leaf.slots[0])))
    return parts, cuts


def pillar(r, radius, design, family, tones, wood, iron):
    """A free-standing heap of big boulders around a stone core, bound by a bolted timber collar."""
    up = np.array([0.0, 1.0, 0.0])
    parts = [beam(np.zeros(3), up * 3.4, [1.0, 0, 0], .28, .28, tones[2], chamfer=.1)]
    # Big round boulders stacked to fill the footprint, each overlapping the one below.
    y = .45
    while y < 3.3:
        size = r.uniform(.5, .62)
        angle = r.uniform(0, 2 * np.pi)
        along = np.array([np.cos(angle), 0.0, np.sin(angle)])
        width = radius * r.uniform(.95, 1.15)
        parts.append(boulder(r, up * y + r.normal(0, .04, 3) * [1, 0, 1], (width, size, width * .95), along, tones[r.integers(2)]))
        y += size * 1.25
    # A capstone crowns the heap at the wall height.
    parts.append(boulder(r, up * 3.55, (radius * .85, .5, radius * .8), np.array([1.0, 0, 0]), tones[r.integers(2)]))
    sides, ring, band = 8, radius * .86, design.get("collar", 2.1)
    corners = [np.array([np.cos(a), 0.0, np.sin(a)]) * ring for a in (np.arange(sides) + .5) * 2 * np.pi / sides]
    for a, b in zip(corners, corners[1:] + corners[:1]):
        mid = (a + b) / 2
        parts.append(beam(a * 1.02 + up * band, b * 1.02 + up * band, up, .17, .07, wood[0], chamfer=.02))
        parts.append(beam(mid * 1.06 + up * band, mid * 1.16 + up * band, up, .035, .035, iron, chamfer=.012))
    parts.append(beam(up * (band - .17), up * (band + .17), [1.0, 0, 0], ring - .02, ring - .02, tones[2], chamfer=.2))
    return parts


def _orthonormal(axis):
    """Two unit vectors orthogonal to `axis`."""
    d = np.asarray(axis, float)
    d = d / np.linalg.norm(d)
    helper = np.array([0.0, 1.0, 0.0]) if abs(d[1]) < .9 else np.array([1.0, 0.0, 0.0])
    u = np.cross(d, helper)
    u /= np.linalg.norm(u)
    return u, np.cross(d, u)


def crystal_spire(base, direction, radius, length, slot, sides=6):
    """A chunky faceted hexagonal crystal prism growing from `base` along `direction`."""
    d = np.asarray(direction, float)
    d = d / np.linalg.norm(d)
    u, v = _orthonormal(d)
    angles = np.arange(sides) * 2 * np.pi / sides
    ring = np.outer(np.cos(angles), u) + np.outer(np.sin(angles), v)
    base = np.asarray(base, float)
    pts = np.vstack([
        base + ring * radius,
        base + d * (length * .64) + ring * (radius * .92),
        base + d * (length * .86) + ring * (radius * .48),
        [base + d * length],
    ])
    return kit.hull(pts, slot)


def _clamp_spire_length(base, direction, length, lo_s, hi_s, origin, along, across, z_max=.475, y_max=3.92):
    """Shorten a spire only if its tip would be clipped by the wall footprint, keeping tips sharp."""
    d = np.asarray(direction, float)
    d = d / np.linalg.norm(d)
    tip = base + d * length
    rel = tip - origin
    s = float(rel @ along)
    z = float(rel @ across)
    y = float(tip[1])
    scale = 1.0
    for val, cur, lim in (
        (s, float((base - origin) @ along), hi_s),
        (-s, -float((base - origin) @ along), -lo_s),
        (z, float((base - origin) @ across), z_max),
        (-z, -float((base - origin) @ across), z_max),
        (y, float(base[1]), y_max),
        (-y, -float(base[1]), -.05),
    ):
        if val > lim and val > cur + 1e-6:
            scale = min(scale, max(.25, (lim - cur) / (val - cur)))
    return length * scale


def crystal_clusters(r, origin, along, lo, hi, variant_mode, crystal_slots, dark_rock):
    """Faceted crystal clusters erupting from recessed dark geode pockets in the rock wall."""
    # `across` points along -Z on a +X wall; use `front = -across` so hero clusters face +Z (into rooms).
    front = np.array([-along[2], 0.0, along[0]])
    up = np.array([0.0, 1.0, 0.0])
    span = hi - lo
    mid = (lo + hi) / 2
    parts, cuts = [], []

    def add_cluster(s_c, y_c, side, count, big_r, big_len, spread_s=.42, spread_y=.34, crest=False):
        # Dark recessed geode pocket behind the cluster so bright crystals pop visually.
        pocket = origin + along * s_c + up * y_c + front * (side * .30)
        cuts.append(boulder(r, pocket, (spread_s * 1.15, spread_y * 1.15, .14), along, dark_rock))
        for k in range(count):
            t = (k / max(count - 1, 1)) - .5
            s = np.clip(s_c + t * spread_s * 1.45 + r.uniform(-.07, .07), lo + .14, hi - .14)
            y = np.clip(y_c + r.uniform(-spread_y * .55, spread_y * .55), .45, 3.55 if not crest else 3.62)
            radius = big_r * (1.05 if k == count // 2 else r.uniform(.62, .92))
            length = big_len * (1.05 if k == count // 2 else r.uniform(.62, .94))
            base_z = side * r.uniform(.04, .12)
            base = origin + along * s + up * y + front * base_z
            if crest:
                dir_vec = along * (t * .80 + r.uniform(-.18, .18)) + up * r.uniform(.80, 1.10) + front * (side * r.uniform(.32, .56))
            else:
                dir_vec = along * (t * 1.00 + r.uniform(-.22, .22)) + up * r.uniform(.30, .88) + front * (side * r.uniform(.46, .72))
            # The prism's shoulder, at .64 of its length, must clear the wall's depth too or the footprint trims it flat.
            depth = abs(base_z) + max(.02, .475 - .92 * radius - abs(base_z)) / .64
            clamped = _clamp_spire_length(base, dir_vec, length, lo + .06, hi - .06, origin, along, -front, z_max=min(depth, .475))
            slot = crystal_slots[k % len(crystal_slots)]
            parts.append(crystal_spire(base, dir_vec, radius, clamped, slot))

    if span < 2.2:
        add_cluster(mid, 1.95, 1, 6, .18, .92, .34, .28)
        add_cluster(mid, 2.35, -1, 4, .14, .70, .26, .22)
        return parts, cuts

    if variant_mode == "geode":
        # One great geode low on the bay, a tuft of the same growth close above it and a stray one far off.
        add_cluster(lo + span * .40, 1.55, 1, 9, .23, 1.14, .58, .42)
        add_cluster(lo + span * .24, 2.60, 1, 4, .14, .70, .26, .22)
        add_cluster(lo + span * .84, 2.20, 1, 3, .11, .52, .18, .18)
        add_cluster(lo + span * .56, 1.75, -1, 7, .18, .88, .46, .32)
    elif variant_mode == "crest":
        # Massive crystal outcrop bursting from the upper ridge, with a secondary lower pocket.
        add_cluster(lo + span * .38, 3.05, 1, 8, .22, 1.12, .58, .28, crest=True)
        add_cluster(lo + span * .74, 1.45, 1, 6, .18, .92, .38, .30)
        add_cluster(lo + span * .55, 3.05, -1, 6, .18, .92, .46, .24, crest=True)
    elif variant_mode == "pockets":
        # Twin prominent crystal geodes perched at opposite corners of the face.
        add_cluster(lo + span * .26, 2.55, 1, 7, .21, 1.04, .44, .34)
        add_cluster(lo + span * .72, 1.35, 1, 7, .20, 1.00, .44, .32)
        add_cluster(lo + span * .30, 1.55, -1, 5, .16, .80, .34, .26)
        add_cluster(lo + span * .70, 2.55, -1, 5, .15, .76, .32, .24)
    else:  # "vein"
        # Dense central geode burst with sprawling crystal fans and crest shards.
        add_cluster(mid, 1.90, 1, 9, .22, 1.08, .62, .38)
        add_cluster(lo + span * .22, 3.05, 1, 5, .17, .88, .30, .24, crest=True)
        add_cluster(lo + span * .78, 2.95, 1, 5, .16, .84, .30, .24, crest=True)
        add_cluster(mid, 2.15, -1, 6, .16, .82, .46, .30)
    return parts, cuts


def crumbled_profile(mode, length):
    """Height profile `top(s)` for a half-crumbled cave wall; stays opaque up to ~1.45 m."""
    def top(s):
        u = np.clip(s / max(length, 1e-6), 0.0, 1.0)
        if mode == "dip":
            # Deep jagged V-breach in the middle, rising steeply back toward both intact end posts.
            dist = abs(u - .5) * 2.0
            return float(1.48 + 1.95 * (dist ** 1.55))
        if mode == "slump":
            # Left shoulder remains high while the right two-thirds collapse down to ~1.55 m.
            drop = np.clip((u - .22) / .58, 0.0, 1.0)
            return float(3.40 - 1.85 * (drop ** 1.25))
        # "stump": crumbled low across most of the span with a slight mound around the broken mid-post.
        edge = max(0.0, (abs(u - .5) - .35) / .15)
        mound = .36 * np.exp(-((u - .5) / .14) ** 2)
        return float(1.52 + mound + 1.45 * (edge ** 1.4))
    return top


def crumbled_extras(r, origin, along, lo, hi, length, mode, top, design, seam_family, tones, wood, footing):
    """Rubble heaps, jagged ridge boulders and snapped timbers on a half-crumbled rock wall."""
    across = np.array([along[2], 0.0, -along[0]])
    up = np.array([0.0, 1.0, 0.0])
    parts, cuts = [], []
    # Jagged ridge rocks crowning the broken silhouette along `top(s)`.
    s = lo + .18
    while s < hi - .12:
        rs = r.uniform(.26, .42)
        y = top(s)
        center = origin + along * s + up * (y - .04) + across * r.uniform(-.08, .08)
        parts.append(boulder(r, center, (rs, r.uniform(.18, .32), r.uniform(.24, .34)), along, tones[r.integers(2)]))
        s += rs * r.uniform(1.15, 1.55)
    # Spilled rubble boulders piled chunky along the foot on both sides, staying inside +/-0.48.
    for side in (1, -1):
        for _ in range(r.integers(6, 10)):
            s_ = r.uniform(lo + .15, hi - .15)
            rs = r.uniform(.20, .36)
            y_ = r.uniform(.14, .46)
            z_ = side * r.uniform(.22, .34)
            center = origin + along * s_ + up * y_ + across * z_
            parts.append(boulder(r, center, (rs, rs * r.uniform(.75, 1.05), r.uniform(.14, .20)), along, tones[r.integers(3)]))
    if mode == "slump" and length > 2.5:
        # Splintered top timber stub jutting from the left post and a fallen beam resting in the rubble.
        p0 = origin + along * .05 + up * 3.55
        p1 = origin + along * 1.48 + up * 3.22
        parts.append(beam(p0, p1, across, .18, .15, wood[0], chamfer=.03))
        # Jagged diagonal snap cut cleanly removing the outer end of the jutting beam.
        cuts.append(beam(p1 - along * .06 + up * .30, p1 + along * .42 - up * .30, across, .32, .22, wood[1], chamfer=.01))
        # Fallen broken timber angled down into the collapsed rubble on the front (+Z) side, rooted into the rock.
        front = -across
        f0 = origin + along * 1.80 + up * 1.26 + front * .16
        f1 = origin + along * 3.30 + up * .18 + front * .30
        parts.append(beam(f0, f1, up, .11, .11, wood[0], chamfer=.025))
    elif mode == "stump" and length > 2.5:
        # Broken central vertical timber post sticking out of the rubble mound.
        mid = origin + along * (length / 2)
        timber, splits = post(mid, along, .18, .28, design, seam_family, wood, footing, height=2.28)
        parts += timber
        cuts += splits
        # Angled splintered break across the top of the stump.
        cuts.append(beam(mid - along * .35 + up * 2.38, mid + along * .35 + up * 2.02, across, .42, .22, wood[1], chamfer=.01))
    return parts, cuts


def _iron_collar(center, along, across, hw, hd, hh, iron):
    """A chunky forged iron strap collar with bolt heads around a timber joint."""
    up = np.array([0.0, 1.0, 0.0])
    parts = [beam(center - up * hh, center + up * hh, across, hd, hw, iron, chamfer=.015)]
    for side in (1, -1):
        for off in (-hw * .5, hw * .5):
            bolt_base = center + along * off + across * (side * (hd - .01))
            parts.append(beam(bolt_base, bolt_base + across * (side * .045), up, .038, .038, iron, chamfer=.01))
    return parts


def timber_shoring(r, origin, along, lo, hi, length, mode, design, seam_family, wood, footing, iron):
    """Heavy mine support struts, X-braces, timber lagging and iron collars anchored into the rock wall."""
    across = np.array([along[2], 0.0, -along[0]])
    up = np.array([0.0, 1.0, 0.0])
    parts, cuts = [], []
    mid_s = length / 2

    if length < 2.5:
        # Half wall: header, sill and one bold diagonal strut across the bay.
        parts.append(beam(origin + along * .12 + up * 3.45, origin + along * (length - .12) + up * 3.45,
                          across, .34, .14, wood[0], chamfer=.03))
        parts.append(beam(origin + along * .12 + up * .38, origin + along * (length - .12) + up * .38,
                          across, .34, .13, wood[0], chamfer=.03))
        for side in (1, -1):
            z = side * .35
            parts.append(beam(origin + along * .22 + up * .42 + across * z,
                              origin + along * (length - .22) + up * 3.40 + across * z,
                              across, .10, .12, wood[0], chamfer=.025))
        return parts, cuts

    if mode == "raker":
        # Central vertical king-post on a stone footing, braced by chunky A-frame diagonal struts.
        mid = origin + along * mid_s
        timber, splits = post(mid, along, .18, .32, design, seam_family, wood, footing, height=3.88)
        parts += timber
        cuts += splits
        parts += _iron_collar(mid + up * 2.90, along, across, .21, .35, .10, iron)
        parts += _iron_collar(mid + up * 1.45, along, across, .21, .35, .09, iron)
        # Diagonal raker struts fanning down from upper king-post to heavy stone footings on both sides.
        for side in (1, -1):
            z_top = side * .26
            z_bot = side * .38
            for dir_s in (-1, 1):
                foot_s = mid_s + dir_s * 1.15
                p_top = origin + along * (mid_s + dir_s * .10) + up * 2.95 + across * z_top
                p_bot = origin + along * foot_s + up * .18 + across * z_bot
                parts.append(beam(p_top, p_bot, across, .10, .12, wood[0], chamfer=.025))
                # Stone & iron sole block anchoring the raker strut at the floor.
                foot = origin + along * foot_s + across * (side * .36)
                parts.append(beam(foot, foot + up * .32, across, .12, .20, footing, chamfer=.04))
                parts.append(beam(foot + up * .24 + across * (side * .04), foot + up * .38 + across * (side * .04),
                                  across, .10, .16, iron, chamfer=.015))
        # Overhead tie cap linking the king-post to the end posts.
        parts.append(beam(origin + along * .10 + up * 3.55, origin + along * (length - .10) + up * 3.55,
                          across, .32, .14, wood[0], chamfer=.03))

    elif mode == "xbrace":
        # Heavy header + sill beams and bold crossed X-brace struts with a bolted iron center gusset.
        parts.append(beam(origin + along * .10 + up * 3.45, origin + along * (length - .10) + up * 3.45,
                          across, .35, .15, wood[0], chamfer=.03))
        parts.append(beam(origin + along * .10 + up * .38, origin + along * (length - .10) + up * .38,
                          across, .35, .14, wood[0], chamfer=.03))
        for side in (1, -1):
            z = side * .35
            parts.append(beam(origin + along * .24 + up * .42 + across * z,
                              origin + along * (length - .24) + up * 3.40 + across * z,
                              across, .10, .13, wood[0], chamfer=.025))
            parts.append(beam(origin + along * (length - .24) + up * .42 + across * z,
                              origin + along * .24 + up * 3.40 + across * z,
                              across, .10, .13, wood[0], chamfer=.025))
            # Chunky forged iron X-gusset plate with 4 protruding bolt heads at the center crossing.
            hub_pt = origin + along * mid_s + up * 1.91 + across * (side * .41)
            parts.append(beam(hub_pt - up * .24, hub_pt + up * .24, across, .06, .24, iron, chamfer=.02))
            for ds in (-.14, .14):
                for dy in (-.14, .14):
                    b0 = hub_pt + along * ds + up * dy + across * (side * .03)
                    parts.append(beam(b0, b0 + across * (side * .045), up, .035, .035, iron, chamfer=.01))

    elif mode == "lagging":
        # Horizontal rough-hewn timber lagging boards held back by twin vertical stull posts and knee braces.
        for y_board in (.58, 1.04, 1.50, 1.96, 2.42):
            for side in (1, -1):
                z = side * (.27 + r.uniform(-.015, .015))
                parts.append(beam(origin + along * .16 + up * y_board + across * z,
                                  origin + along * (length - .16) + up * y_board + across * z,
                                  across, .07, .17, wood[0], chamfer=.025))
        parts.append(beam(origin + along * .10 + up * 3.48, origin + along * (length - .10) + up * 3.48,
                          across, .36, .16, wood[0], chamfer=.03))
        for s_post in (1.18, length - 1.18):
            base = origin + along * s_post
            timber, splits = post(base, along, .16, .37, design, seam_family, wood, footing, height=3.55)
            parts += timber
            cuts += splits
            parts += _iron_collar(base + up * 2.55, along, across, .19, .40, .09, iron)
            parts += _iron_collar(base + up * 1.15, along, across, .19, .40, .09, iron)
            # Diagonal knee braces angling from each stull post up to the header/end post.
            dir_out = -1 if s_post < mid_s else 1
            for side in (1, -1):
                z = side * .35
                parts.append(beam(origin + along * s_post + up * 2.55 + across * z,
                                  origin + along * (s_post + dir_out * .88) + up * 3.44 + across * z,
                                  across, .10, .11, wood[0], chamfer=.02))
                parts.append(beam(origin + along * s_post + up * 2.55 + across * z,
                                  origin + along * (s_post - dir_out * .70) + up * 3.44 + across * z,
                                  across, .10, .11, wood[0], chamfer=.02))

    else:  # "bulkhead"
        # Heavy twin-post mine bulkhead with top lintel, mid cross-tie and diagonal wing struts.
        parts.append(beam(origin + along * .10 + up * 3.48, origin + along * (length - .10) + up * 3.48,
                          across, .36, .16, wood[0], chamfer=.03))
        parts.append(beam(origin + along * 1.05 + up * 1.92, origin + along * (length - 1.05) + up * 1.92,
                          across, .36, .14, wood[0], chamfer=.03))
        for s_post, dir_out in ((1.10, -1), (length - 1.10, 1)):
            base = origin + along * s_post
            timber, splits = post(base, along, .17, .36, design, seam_family, wood, footing, height=3.86)
            parts += timber
            cuts += splits
            parts += _iron_collar(base + up * 1.92, along, across, .20, .39, .10, iron)
            parts += _iron_collar(base + up * 3.30, along, across, .20, .39, .10, iron)
            # Outer diagonal wing struts bracing the bulkhead posts down to the end-post footings.
            for side in (1, -1):
                z = side * .36
                parts.append(beam(origin + along * s_post + up * 2.45 + across * z,
                                  origin + along * (s_post + dir_out * .85) + up * .34 + across * z,
                                  across, .10, .12, wood[0], chamfer=.025))
    return parts, cuts


# An ore nest's nuggets around its heart: (along, up, size), in the nest's own size. One big nugget with unequal
# neighbors crowding it on some sides and strays drifting off: ore pools in cracks, it never lines up.
NEST = ((0, 0, 1.0), (.95, .38, .62), (-.72, .66, .5), (.42, -.86, .55), (-.98, -.34, .4), (.3, 1.05, .36), (1.5, -.42, .3), (-1.62, .5, .24))


def ore_seams(r, origin, along, lo, hi, length, mode, tones, ore_slot, iron, wood):
    """Gold nuggets pooled in fractured dark pockets of the rock, with an iron mining wedge left in the big one."""
    front = np.array([-along[2], 0.0, along[0]])
    up = np.array([0.0, 1.0, 0.0])
    span = hi - lo
    parts, cuts = [], []

    def nest(s_frac, y, size, side, count=8, turn=0.0):
        """One pocket at `s_frac` of the bay: the first `count` nuggets of `NEST`, turned and jittered."""
        heart = lo + span * s_frac
        cuts.append(boulder(r, origin + along * heart + up * y + front * (side * .33), (size * 1.75, size * 1.45, .15), along, tones[2]))
        cos, sin = np.cos(turn), np.sin(turn)
        for ds, dy, scale in NEST[:count]:
            x, h = ds * cos - dy * sin, ds * sin + dy * cos
            radius = size * scale * r.uniform(.88, 1.1)
            at = np.clip(heart + (x + r.uniform(-.1, .1)) * size, lo + radius, hi - radius)
            center = origin + along * at + up * (y + (h + r.uniform(-.1, .1)) * size) + front * (side * (.27 + .03 * r.uniform(-1, 1)))
            parts.append(boulder(r, center, (radius, radius * r.uniform(.78, .98), .1 + radius * .3), along, ore_slot))

    def wedge(s_frac, y, side, tilt):
        base = origin + along * (lo + span * s_frac) + up * y + front * (side * .12)
        parts.append(beam(base, base + front * (side * .34) + along * tilt + up * .07, up, .055, .04, iron, chamfer=.012))

    if span < 2.2:
        nest(.46, 1.75, .3, 1, 6, .5)
        nest(.55, 2.05, .26, -1, 5, 2.4)
        return parts, cuts

    if mode == "mother":
        # One rich pocket low on the bay and a few crumbs of it high on the other side.
        nest(.36, 1.62, .4, 1, 8, .3)
        nest(.84, 2.75, .17, 1, 3, 1.9)
        nest(.62, 1.9, .34, -1, 7, 2.8)
        wedge(.55, 2.02, 1, .06)
    else:  # "pocket"
        nest(.68, 2.2, .35, 1, 7, 3.6)
        nest(.3, 1.12, .2, 1, 4, .9)
        nest(.4, 1.55, .32, -1, 6, 1.2)
        # Short timber header stub braced by a diagonal knee shore on the left, framing the ore pocket.
        parts.append(beam(origin + along * .10 + up * 3.45, origin + along * 1.45 + up * 3.45,
                          -front, .34, .14, wood[0], chamfer=.03))
        for side in (1, -1):
            z = side * .35
            parts.append(beam(origin + along * .22 + up * 2.15 + front * z,
                              origin + along * 1.25 + up * 3.40 + front * z,
                              -front, .10, .11, wood[0], chamfer=.025))
            wedge(.5, 2.62, side, 0)
    return parts, cuts


def cave(design, piece, variant, family):
    """Core, posts on the open ends (and the hub), rubble fill, big boulders and optional mine variations."""
    r = rng(family, variant, piece, "cave")
    seam_family = design.get("seam_family", family)
    tones = list(design.get("tones", ["rock", "rock_light", "rock_dark"]))
    wood = list(design.get("wood_tones", ["wood", "wood_cut"]))
    footing, iron = design.get("footing_tone", "footing"), design.get("iron_tone", "iron")
    core = design.get("core", .24)
    width, depth = design.get("post", [.2, .3])
    spec = PIECES[piece]
    if spec.get("leaf"):
        return union(gate_leaf(wood, iron))
    if spec.get("pillar"):
        radius = spec["pillar"]
        parts = pillar(r, radius, design, family, tones, wood, iron)
        bounds = [beam(np.zeros(3), [0, HEIGHT, 0], [1.0, 0, 0], radius, radius, tones[0], chamfer=0.0)]
        return union(parts, within=bounds)
    variant_index = ord(variant) - ord("A")
    crumbled_modes = design.get("crumbled")
    crystal_modes = design.get("crystals")
    timbered_modes = design.get("timbered")
    ore_modes = design.get("ore")
    featured = bool(crumbled_modes or crystal_modes or timbered_modes or ore_modes)
    crumbled_mode = crumbled_modes[variant_index % len(crumbled_modes)] if crumbled_modes else None
    crystal_mode = crystal_modes[variant_index % len(crystal_modes)] if crystal_modes else None
    timbered_mode = timbered_modes[variant_index % len(timbered_modes)] if timbered_modes else None
    ore_mode = ore_modes[variant_index % len(ore_modes)] if ore_modes else None

    parts, cuts, after, bounds, mounts = [], [], [], [], []
    if hub(piece):
        timber, splits = post(np.zeros(3), np.array([1.0, 0, 0]), depth, depth, design, seam_family, wood, footing)
        parts += timber
        cuts += splits
    for (ox, oz), (ux, uz), length, start_open, end_open in spec["arms"]:
        along, origin = np.array([ux, 0.0, uz]), np.array([ox, 0.0, oz])
        across = np.array([uz, 0.0, -ux])
        taper = spec.get("taper")
        closed_start, closed_end = not start_open, not end_open and not taper
        bounds.append(slab(origin, along, -HALF_THICK if closed_start else 0.0, length + (HALF_THICK if closed_end else 0.0),
                           HALF_THICK, HEIGHT, wood[0]))
        if crumbled_mode:
            top = crumbled_profile(crumbled_mode, length)
        elif taper:
            top = lambda s, length=length: 3.6 - 3.0 * np.clip((s - .5) / (length - .5), 0, 1)  # noqa: E731
        else:
            top = lambda s: 3.6  # noqa: E731
        a, b = -core if closed_start else 0.0, length + (core if closed_end else 0.0)
        opening = spec.get("opening")
        # The core is open below the lintel, so the passage needs no cut that would take the gate bars too.
        spans = [(a, b, 0.0)] if not opening else [(a, opening[0], 0.0), (opening[1], b, 0.0), (opening[0], opening[1], opening[2] + .3)]
        for c0, c1, floor in spans:
            if crumbled_mode:
                segs = np.linspace(c0, c1, max(4, int(round((c1 - c0) / .45)) + 1))
                for s0_, s1_ in zip(segs[:-1], segs[1:]):
                    parts.append(kit.hull(np.array([origin + along * s_ + side * across * core + [0, y, 0]
                                                    for s_ in (s0_, s1_) for side in (1, -1) for y in (floor, top(s_))]), tones[2]))
            else:
                parts.append(kit.hull(np.array([origin + along * s_ + side * across * core + [0, y, 0]
                                                for s_ in (c0, c1) for side in (1, -1) for y in (floor, top(s_))]), tones[2]))
        for open_, s_end in ((start_open, 0.0), (end_open, length)):
            if open_:
                timber, splits = post(origin + along * s_end, along, width, depth, design, seam_family, wood, footing)
                parts += timber
                cuts += splits
        lo = width + .05 if start_open else depth + .05
        hi = length - (width + .05 if end_open else (0.05 if taper else depth + .05))
        if opening:
            frame, passage = doorframe(origin, along, opening, design, seam_family, wood, footing, iron if spec.get("bars") else None)
            parts += frame
            cuts += passage
            clear = (opening[0] - 2 * width - .1, opening[1] + 2 * width + .1, opening[2] + .3)
        else:
            clear = None
            if not featured:
                # Wall decor hangs between the posts; feature/accent walls and doorways leave it none.
                mounts.append([round(float(v), 4) for v in (*(origin + along * lo)[[0, 2]], *(origin + along * hi)[[0, 2]])])

        def skip(s, y, half=0.0):
            if y > top(s) + .1:
                return True
            return clear is not None and s + half > clear[0] and s - half < clear[1] and y < clear[2]

        lumps, cracks = fill(r, origin, along, lo, hi, core, tones[2], skip)
        parts += lumps
        cuts += cracks
        # Chunky plinth and crown boulders stand near +/-0.47, while the middle hanging band (y = 0.5..3.2)
        # pulls into KayKit's +/-0.33 mounting face so wall lamps, ore veins and tool racks seat flush.
        default_rows = [
            [.20, .24, .34, (.11, .15), .03],
            [.92, .46, .24, (.05, .07), .05],
            [1.82, .50, .245, (.05, .07), .05],
            [2.72, .44, .24, (.05, .07), .05],
            [3.52, .26, .34, (.12, .16), .03],
        ]
        for row in design.get("rows", default_rows):
            y, size = row[0], row[1]
            depth_r = row[2] if len(row) > 2 else .24
            out_band = tuple(row[3]) if len(row) > 3 else (.05, .07)
            y_jit = row[4] if len(row) > 4 else .05
            for side in (1, -1):
                s, room = lo + r.uniform(0, .2), hi - lo
                while room > .3:
                    rs = min(size * r.uniform(.9, 1.3), room / 2)
                    center_s = s + rs
                    scale = min(1.0, max(.35, (top(center_s) - y + size) / (2 * size))) if (taper or crumbled_mode) else 1.0
                    if not skip(center_s, y, rs) and y - size * scale < top(center_s):
                        center = (origin + along * center_s
                                  + [0, min(y, top(center_s)) + r.uniform(-y_jit, y_jit), 0]
                                  + across * side * r.uniform(*out_band))
                        parts.append(boulder(r, center, (rs, size * scale * r.uniform(.9, 1.05), depth_r * max(scale, .7)), along,
                                             tones[r.integers(2)]))
                    step = rs * r.uniform(1.4, 1.7)
                    s, room = s + step, room - step
        if taper:
            # Rubble spills past the slumped end onto the floor.
            for _ in range(r.integers(5, 9)):
                s_ = r.uniform(length * .55, length - .15)
                rs = r.uniform(.18, .32)
                center = origin + along * s_ + [0, rs * .25, 0] + across * r.uniform(-.14, .14)
                parts.append(boulder(r, center, (rs, rs * .8, rs), along, tones[r.integers(2)]))
        if crumbled_mode:
            extra_parts, extra_cuts = crumbled_extras(r, origin, along, lo, hi, length, crumbled_mode, top, design, seam_family,
                                                      tones, wood, footing)
            parts += extra_parts
            cuts += extra_cuts
        if crystal_mode:
            crystal_slots = list(design.get("crystal_tones", ["crystal", "crystal_blue"]))
            c_parts, c_cuts = crystal_clusters(r, origin, along, lo, hi, crystal_mode, crystal_slots, tones[2])
            after += c_parts
            cuts += c_cuts
        if timbered_mode:
            t_parts, t_cuts = timber_shoring(r, origin, along, lo, hi, length, timbered_mode, design, seam_family,
                                             wood, footing, iron)
            parts += t_parts
            cuts += t_cuts
        if ore_mode:
            ore_slot = design.get("ore_tone", "ore_gold")
            o_parts, o_cuts = ore_seams(r, origin, along, lo, hi, length, ore_mode, tones, ore_slot, iron, wood)
            after += o_parts
            cuts += o_cuts
    # Cutting to the footprint trims everything to the wall's half-unit depth and halves the end posts.
    built = union(parts, cuts=cuts, within=bounds, after=after)
    # Segments [x0, z0, x1, z1] on the wall line where decor may hang; exported with the model for the game to read.
    built.extras = {"mount_spans": mounts}
    return built


def slab(origin, along, s0, s1, half, top, slot):
    across = np.array([along[2], 0.0, -along[0]]) * half
    a, b = origin + along * s0, origin + along * s1
    points = np.array([p + [0, y, 0] for p in (a + across, a - across, b + across, b - across) for y in (0.0, top)])
    return kit.hull(points, slot)


STYLES = {"cave": cave}
