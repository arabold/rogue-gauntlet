"""Gothic cathedral walls on the KayKit wall footprints: blind pointed arcades under an iron-crested cap.

Pieces are the arms of `caves.PIECES`, so the family fills every structural role: straight, half, short, corner, T-split,
crossing, doorway and wall end. The body is exactly KayKit's: a panel at +-0.25 whose relief (pilasters, arches, stones)
stops at the +-0.33 mounting face, so wall decor and furniture stand flush against it; only the plinth and the cap reach
the +-0.5 trim. Every open end splits one pilaster down its middle and a string course runs on at the capitals' height,
so arcaded and flat pieces join in any order. Straight walls take their relief from `RELIEFS` by variant: twin bays, one
broad arch, or flat ashlar; every other piece is flat. The crest, and the pinnacles over junctions and buttresses, rise above the cap (`CREST`).

`design.feature` gives each wall variant one: `lancets` or `rose` (glowing windows cut right through), `candles` (lit
niches in the front face), or `buttress` (a pier out to the trim). Those take no wall decor.
"""

import numpy as np

from core import kit
from tiles import caves
from tiles.geometry import rng, union
from tiles.walls import HALF_THICK, HEIGHT

PANEL, FACE = .25, .33
PLINTH, CAP = .5, 3.2
# How far the crest and pinnacles may stand above the cap's 4 units.
CREST = 1.4
RELIEFS = ["stones", "tracery", "ashlar", "medallion", "broad"]
PILASTER = .16
SPRING = 1.8
# The portal springs lower than the arcade, so its arch comes to a point within KayKit's 2 x 2.8 opening.
DOOR_SPRING = 1.4


class Frame:
    """One arm's own axes: `s` along it, `y` up, `d` across it (both faces symmetric about 0)."""

    def __init__(self, origin, along):
        self.o = np.array([origin[0], 0.0, origin[1]])
        self.u = np.array([along[0], 0.0, along[1]])
        self.v = np.array([-along[1], 0.0, along[0]])

    def at(self, points):
        p = np.asarray(points, float)
        return self.o + p[:, [0]] * self.u + p[:, [1]] * [0.0, 1.0, 0.0] + p[:, [2]] * self.v

    def prism(self, outline, d0, d1, slot, bevel=0.0):
        """A convex (s, y) outline extruded across the arm, its d1 edge drawn in by `bevel`."""
        q = np.asarray(outline, float)
        top = q
        if bevel:
            center = (q.min(0) + q.max(0)) / 2
            half = np.maximum((q.max(0) - q.min(0)) / 2, 1e-6)
            top = center + (q - center) * np.maximum(1 - bevel / half, .2)
            step = np.sign(d1 - d0) * bevel
            rings = [(q, d0), (q, d1 - step), (top, d1)]
        else:
            rings = [(q, d0), (q, d1)]
        return kit.hull(self.at(np.vstack([np.column_stack([r, np.full(len(r), d)]) for r, d in rings])), slot)

    def box(self, s0, s1, y0, y1, d0, d1, slot, bevel=0.0):
        return self.prism([(s0, y0), (s1, y0), (s1, y1), (s0, y1)], d0, d1, slot, bevel)

    def slab(self, w, y0, y1, slot, top=None):
        """A square block reaching `w` to every side of the origin, or `top` at its upper edge."""
        return kit.hull(self.at([(a * q, y, b * q) for q, y in ((w, y0), (top or w, y1)) for a in (1, -1) for b in (1, -1)]), slot)


def arms(spec, crest, slot):
    """Every arm of a `caves.PIECES` entry as (frame, length, start, end, bounds): how it joins at either end ("seam",
    "hub" or "finish") and the box it has to stay in, `crest` above the cap."""
    for origin, along, length, start_open, end_open in spec["arms"]:
        frame = Frame(origin, along)
        start = "seam" if start_open else "hub"
        end = "seam" if end_open else "finish" if spec.get("taper") else "hub"
        yield frame, length, start, end, frame.box(0.0 if start_open else -HALF_THICK, length + (HALF_THICK if end == "hub" else 0.0),
                                                   0.0, HEIGHT + crest, -HALF_THICK, HALF_THICK, slot)


def mount_span(frame, length, start, end):
    """Where the game may hang decor on a plain arm: the ends of its flush face as [x0, z0, x1, z1]."""
    ends = {"seam": 0.0, "hub": FACE}[start], length - {"seam": 0.0, "hub": FACE, "finish": .67}[end]
    return [round(float(v), 4) for s in ends for v in (frame.o + frame.u * s)[[0, 2]]]


def arch(center, half, spring, rise, steps=4):
    """Points of a pointed (two-centred) arch from its left springing over the apex to the right one."""
    radius = (half * half + rise * rise) / (2 * half)
    end = np.arctan2(rise, half - radius)
    angles = np.linspace(np.pi, end, steps + 1)
    left = np.column_stack([center - half + radius + radius * np.cos(angles), spring + radius * np.sin(angles)])
    return np.vstack([left, (left[:-1] * [-1, 1] + [2 * center, 0])[::-1]])


def circle(center, y, radius, steps):
    a = np.linspace(0, 2 * np.pi, steps, endpoint=False) + np.pi / steps
    return np.column_stack([center + radius * np.cos(a), y + radius * np.sin(a)])


def band(frame, inner, outer, d0, d1, slot, closed=False):
    """Convex voussoirs between two matching curves."""
    n = len(inner)
    return [frame.prism([inner[i], outer[i], outer[(i + 1) % n], inner[(i + 1) % n]], d0, d1, slot)
            for i in range(n if closed else n - 1)]


def moulding(frame, length, start, end, rows, slot):
    """One band of the cross-section, `rows` of (y, half depth) from bottom to top, around a whole arm. An arm that
    meets a hub runs on by its own depth, so the bands of two arms mitre; a finished end draws in the same way."""
    def limits(d):
        lo = {"seam": 0.0, "hub": -d}[start]
        hi = {"seam": length, "hub": length + d, "finish": length - (HALF_THICK - d)}[end]
        return lo, hi

    points = [(s, y, side * d) for y, d in rows for s in limits(d) for side in (1, -1)]
    return kit.hull(frame.at(points), slot)


def bay(frame, side, s0, s1, slots, broad=False):
    """A blind pointed arch between two pilasters on one face; returns its blocks and its inner outline. A `broad` one
    spans a whole module, so it springs lower to stay pointed."""
    a, b = s0 + PILASTER, s1 - PILASTER
    center, half = (a + b) / 2, (b - a) / 2
    spring, rise = (1.05, 1.98) if broad else (SPRING, min(1.4 * half, 1.22))
    outer, inner = arch(center, half, spring, rise), arch(center, half - .12, spring, rise - .15)
    parts = band(frame, inner, outer, side * .1, side * .325, slots["rib"])
    # The spandrels fill the bay from the arch to the cap.
    parts += [frame.prism([p, q, (q[0], CAP + .1), (p[0], CAP + .1)], side * .1, side * .285, slots["stone"])
              for p, q in zip(outer[:-1], outer[1:])]
    # Slim shafts and their capitals carry the arch down to the plinth.
    for lo, hi in ((a, a + .12), (b - .12, b)):
        parts.append(frame.box(lo, hi, PLINTH - .1, spring, side * .1, side * .325, slots["rib"]))
    for lo, hi in ((a - .03, a + .16), (b - .16, b + .03)):
        parts.append(frame.box(lo, hi, spring - .1, spring + .07, side * .1, side * .328, slots["cap"]))
    return parts, (center, half - .12, rise - .15)


def stones(frame, side, center, half, r, count, slot):
    """A few large dressed blocks standing out of a bay's panel, one per course."""
    parts, courses = [], [.62, .98, 1.34, 1.70]
    for k in sorted(r.choice(len(courses), min(count, len(courses)), replace=False)):
        width = r.uniform(.45, .7)
        s = center + r.uniform(-1, 1) * max(half - .08 - width / 2, 0)
        parts.append(frame.box(s - width / 2, s + width / 2, courses[k], courses[k] + .29, side * .1, side * .3, slot, .03))
    return parts


def ashlar(frame, side, s0, s1, r, slots, medallion=False):
    """A flat dressed face: a few blocks stand out of it, and a string course ties it to the capitals beside it."""
    parts = [frame.box(s0, s1, PLINTH - .1, CAP + .1, side * .1, side * .285, slots["stone"])]
    center, half = (s0 + s1) / 2, (s1 - s0) / 2
    gap = .4 if medallion else 0
    for lo, hi in ((s0, center - gap), (center + gap, s1)) if medallion else ((s0, s1),):
        parts.append(frame.box(lo, hi, SPRING - .06, SPRING + .05, side * .1, side * .325, slots["rib"]))
    rows = [.62, .98, 1.34, 1.95, 2.3, 2.65]
    spots = [(y, s) for k, y in enumerate(rows) for s in np.arange(s0 + (.45 if k % 2 else .75), s1 - .3, .95)
             if not medallion or abs(s - center) > .9]
    for y, s in (spots[i] for i in r.permutation(len(spots))[:max(2, round(2.2 * half))]):
        width = r.uniform(.26, .4)
        lo, hi = max(s - width, s0 + .06), min(s + width, s1 - .06)
        parts.append(frame.box(lo, hi, y, y + .29, side * .1, side * .305, slots["accent"], .02))
    return parts + (roundel(frame, side, center, slots) if medallion else [])


def tracery(frame, side, center, half, rise, slot):
    """Twin blind lancets under a roundel."""
    quarter = half / 2
    parts = [frame.box(center - .05, center + .05, PLINTH - .1, SPRING, side * .1, side * .31, slot)]
    for c in (center - quarter, center + quarter):
        parts += band(frame, arch(c, quarter - .05, SPRING - .2, .5, 3), arch(c, quarter + .03, SPRING - .2, .6, 3),
                      side * .1, side * .31, slot)
    y = SPRING + rise * .42
    return parts + band(frame, circle(center, y, .13, 8), circle(center, y, .22, 8), side * .1, side * .31, slot, True)


def roundel(frame, side, center, slots):
    """A carved boss of four petals in a ring."""
    y = 1.75
    parts = band(frame, circle(center, y, .36, 12), circle(center, y, .47, 12), side * .1, side * .325, slots["rib"], True)
    parts += [frame.prism(circle(center + dx, y + dy, .15, 8), side * .1, side * .3, slots["accent"], .03)
              for dx, dy in ((.16, 0), (-.16, 0), (0, .16), (0, -.16))]
    return parts


def crest(frame, length, start, end, slot, clear=0.0):
    """Wrought-iron cresting: spears every half unit through a rail that runs on over every seam; `clear` leaves room for a gable
    around the middle."""
    parts = [frame.box(-.2 if start == "hub" else 0.0, length + {"seam": 0, "hub": .2, "finish": -.3}[end], 3.98, 4.04,
                       -.03, .03, slot)]
    for s in np.arange(.25, length, .5):
        if (start == "hub" and s < .4) or (end != "seam" and s > length - .4) or abs(s - length / 2) < clear:
            continue
        rings = [(.03, 3.9), (.03, 4.12), (.075, 4.2), (.004, 4.42)]
        parts.append(kit.hull(frame.at([(s + dx * w, y, dd * w * .8) for w, y in rings[:2]
                                        for dx, dd in ((1, 0), (-1, 0), (0, 1), (0, -1))]), slot))
        parts.append(kit.hull(frame.at([(s + dx * w, y, dd * w * .8) for w, y in [(.02, 4.06), *rings[2:]]
                                        for dx, dd in ((1, 0), (-1, 0), (0, 1), (0, -1))]), slot))
    return parts


def pinnacle(frame, s, slots, base=.44):
    """A stubby spire with a collar over a junction or a buttress."""
    def ring(w, y):
        return [(s + a * w, y, b * w) for a in (1, -1) for b in (1, -1)]

    return [kit.hull(frame.at(ring(base, 3.85) + ring(base, 4.1) + ring(base - .06, 4.16)), slots["cap"]),
            kit.hull(frame.at(ring(base - .1, 4.1) + ring(.02, 5.3)), slots["rib"]),
            kit.hull(frame.at(ring(.13, 4.88) + ring(.17, 4.95) + ring(.13, 5.02)), slots["iron"])]


def panes(frame, s0, s1, y0, y1, columns, rows, slots):
    """Leaded glass over a rectangle; whatever lies outside the opening is buried in the wall around it."""
    ss, ys = np.linspace(s0, s1, columns + 1), np.linspace(y0, y1, rows + 1)
    tones = slots["glass"]
    parts = [frame.box(ss[i], ss[i + 1], ys[j], ys[j + 1], -.05, .05, tones[(i + 2 * j) % len(tones)])
             for i in range(columns) for j in range(rows)]
    parts += [frame.box(s - .018, s + .018, y0, y1, -.075, .075, slots["iron"]) for s in ss[1:-1]]
    return parts + [frame.box(s0, s1, y - .018, y + .018, -.075, .075, slots["iron"]) for y in ys[1:-1]]


def lancet(frame, center, half, rise, slots):
    """A window cut through a bay: (cutter, glass and leading)."""
    sill = 1.0
    outline = np.vstack([arch(center, half, SPRING, rise), [(center + half, sill), (center - half, sill)]])
    cutter = frame.prism(outline, -.7, .7, slots["accent"])
    glass = panes(frame, center - half - .04, center + half + .04, sill - .04, SPRING + rise + .02, 4, 6, slots)
    glass.append(frame.box(center - .05, center + .05, sill - .04, SPRING + rise, -.16, .16, slots["rib"]))
    glass += [frame.box(center - half - .1, center + half + .1, sill - .14, sill + .02, side * .1, side * .33, slots["rib"], .02)
              for side in (1, -1)]
    return cutter, glass


def rose(frame, center, slots):
    """A rose window: (cutter, frame blocks, glass and tracery)."""
    y, radius, petals = 2.02, .92, 8
    cutter = frame.prism(circle(center, y, radius, 16), -.7, .7, slots["accent"])
    ring = [b for side in (1, -1) for b in band(frame, circle(center, y, radius - .02, 16), circle(center, y, radius + .16, 16),
                                               side * .1, side * .33, slots["rib"], True)]
    tones, inside = slots["glass"], []
    angles = np.linspace(0, 2 * np.pi, petals * 2 + 1)
    at = lambda a, r: (center + r * np.cos(a), y + r * np.sin(a))  # noqa: E731
    for i in range(petals * 2):
        for k, (r0, r1) in enumerate(((.2, .56), (.56, radius + .06))):
            wedge = [at(angles[i], r0), at(angles[i], r1), at(angles[i + 1], r1), at(angles[i + 1], r0)]
            inside.append(frame.prism(wedge, -.05, .05, tones[(i // 2 + k) % len(tones)]))
    inside.append(frame.prism(circle(center, y, .24, 8), -.05, .05, tones[-1]))
    for a in angles[:-1:2]:
        normal = np.array([-np.sin(a), np.cos(a)]) * .035
        p, q = np.array(at(a, .22)), np.array(at(a, radius + .05))
        inside.append(frame.prism([p + normal, p - normal, q - normal, q + normal], -.14, .14, slots["rib"]))
    for r0, r1 in ((.2, .29), (.53, .6)):
        inside += band(frame, circle(center, y, r0, 16), circle(center, y, r1, 16), -.14, .14, slots["rib"], True)
    return cutter, ring, inside


def candle_niche(frame, center, half, rise, r, slots):
    """A niche in the front face with a stone shelf of lit candles: (cutter, contents)."""
    sill = 1.0
    outline = np.vstack([arch(center, half, SPRING, rise), [(center + half, sill), (center - half, sill)]])
    cutter = frame.prism(outline, -.02, .7, slots["panel"])
    inside = [frame.box(center - half - .06, center + half + .06, sill - .14, sill + .03, .0, .33, slots["rib"], .02)]
    for k, s in enumerate(np.linspace(center - half + .16, center + half - .16, 4)):
        height, radius = r.uniform(.25, .75), r.uniform(.07, .1)
        d = .15 + (.05 if k % 2 else -.02)
        ring = lambda w, y, s=s, d=d: [(s + w * np.cos(a), y, d + w * np.sin(a))  # noqa: E731
                                       for a in np.linspace(0, 2 * np.pi, 7)[:-1]]
        top = sill + height
        inside.append(kit.hull(frame.at(ring(radius, sill) + ring(radius * .9, top)), slots["wax"]))
        inside.append(kit.hull(frame.at(ring(.02, top - .02) + ring(.045, top + .07) + ring(.004, top + .2)), slots["flame"]))
    return cutter, inside


def doorway(frame, opening, slots):
    """A pointed portal around KayKit's door opening: (cutter, frame blocks). `gable` crowns the ones that hold a door."""
    s0, s1, height = opening
    center, half, rise = (s0 + s1) / 2, (s1 - s0) / 2, height - DOOR_SPRING
    inner, outer = arch(center, half - .01, DOOR_SPRING, rise - .01, 5), arch(center, half + .27, DOOR_SPRING, rise + .27, 5)
    outline = np.vstack([arch(center, half, DOOR_SPRING, rise, 5), [(s1, -.5), (s0, -.5)]])
    parts = band(frame, inner, outer, -.42, .42, slots["rib"])
    for a, b in ((s0 - .27, s0 + .01), (s1 - .01, s1 + .27)):
        parts.append(frame.box(a, b, 0.0, DOOR_SPRING, -.42, .42, slots["rib"]))
        parts.append(frame.box(a - .05, b + .05, DOOR_SPRING - .12, DOOR_SPRING + .06, -.47, .47, slots["cap"]))
        parts.append(frame.box(a - .05, b + .05, 0.0, .4, -.5, .5, slots["plinth"]))
    return frame.prism(outline, -.8, .8, slots["rib"]), parts


def gable(frame, center, slots):
    """A steep gable with a pierced trefoil over a door, between two pinnacles, so doors show above the walls."""
    parts = [frame.prism([(center - 1.15, 3.7), (center + 1.15, 3.7), (center, 5.25)], -.34, .34, slots["stone"])]
    parts += [frame.prism([(center + a * 1.3, 3.72), (center + a * 1.02, 3.72), (center, 5.05), (center, 5.38)], -.46, .46, slots["cap"])
              for a in (1, -1)]
    for side in (1, -1):
        parts += [frame.prism(circle(center + dx, 4.2 + dy, .17, 8), side * .2, side * .4, slots["wood"][0])
                  for dx, dy in ((-.17, 0), (.17, 0), (0, .27))]
    return parts + pinnacle(frame, center - 1.6, slots, .34) + pinnacle(frame, center + 1.6, slots, .34)


def pillar(slots):
    """A free-standing compound pier: four shafts around an octagonal core, on the walls' own plinth and cap."""
    frame = Frame((0.0, 0.0), (1.0, 0.0))

    def ring(radius, y0, y1, slot, s=0.0, d=0.0, top=None):
        a = np.arange(8) * np.pi / 4 + np.pi / 8
        return kit.hull(frame.at([(s + q * np.cos(b), y, d + q * np.sin(b)) for q, y in ((radius, y0), (top or radius, y1)) for b in a]), slot)

    parts = [frame.slab(.75, 0, .26, slots["plinth"]), frame.slab(.75, .25, .36, slots["plinth"], .62), ring(.4, .2, 3.5, slots["stone"])]
    for s, d in ((.4, 0), (-.4, 0), (0, .4), (0, -.4)):
        parts += [ring(.17, .2, 3.4, slots["rib"], s, d), ring(.24, .3, .55, slots["rib"], s, d, .17),
                  ring(.21, SPRING - .1, SPRING + .07, slots["cap"], s, d)]
    return [*parts, frame.slab(.5, CAP - .05, 3.5, slots["rib"], .75), frame.slab(.75, 3.49, HEIGHT - .08, slots["cap"]),
            frame.slab(.75, HEIGHT - .09, HEIGHT, slots["cap"], .68)]


def leaf_boards(frame, head, count, depths, wood):
    """A door leaf's upright boards, cut off along the points of its `head`; every other one stands a little proud."""
    parts, edges = [], np.linspace(*caves.LEAF_SPAN, count + 1)
    for i, (a, b) in enumerate(zip(edges[:-1], edges[1:])):
        top = [(x, np.interp(x, *head.T)) for x in np.linspace(a, b, 3)[::-1]]
        parts.append(frame.prism([(a, .05), (b, .05), *top], -depths[i % 2], depths[i % 2], wood[i % 2]))
    return parts


def gate_leaf(slots):
    """A door leaf in its own frame, hinged like KayKit's (`caves.LEAF_PIVOT`): boards under a pointed head and iron straps."""
    frame = Frame((0.0, 0.0), (1.0, 0.0))
    x0, x1 = caves.LEAF_SPAN
    head = arch((x0 + x1) / 2, (x1 - x0) / 2, DOOR_SPRING - .06, caves.LEAF_HEIGHT - DOOR_SPRING + .06, 6)
    parts = leaf_boards(frame, head, 6, (.045, .055), slots["wood"])
    for y in (.45, 1.6):
        parts.append(frame.box(x0, x1 - .3, y, y + .16, -.075, .075, slots["iron"]))
    parts.append(frame.prism(circle(x1 - .22, 1.2, .1, 8), -.075, .075, slots["iron"]))
    return parts


def gothic(design, piece, variant, family):
    """Assemble one piece: body, plinth, arcades, cap and crest, with its variant's feature."""
    slots = {"panel": "stone_panel", "stone": "stone", "accent": "stone_accent", "rib": "stone_rib", "cap": "stone_cap",
             "plinth": "stone_plinth", "iron": "iron", "glass": ["glass", "glass_deep", "glass", "glass_hot"],
             "wax": "wax", "flame": "flame", "wood": ["wood", "wood_dark"]}
    spec = caves.PIECES[piece]
    if spec.get("leaf"):
        return union(gate_leaf(slots))
    if spec.get("pillar"):
        return union(pillar(slots))
    r = rng(family, variant, piece, "gothic")
    index = ord(variant) - ord("A")
    features = design.get("feature")
    feature = features[index % len(features)] if features else None
    relief = "ashlar" if piece != "wall" or feature == "buttress" else "stones" if feature else RELIEFS[index % len(RELIEFS)]
    flat = relief in ("ashlar", "medallion")

    parts, cuts, after, bounds, mounts = [], [], [], [], []
    for number, (frame, length, start, end, limits) in enumerate(arms(spec, CREST, slots["panel"])):
        bounds.append(limits)
        around = lambda rows, slot: moulding(frame, length, start, end, rows, slot)  # noqa: B023, E731
        parts += [around([(0, PANEL), (3.5, PANEL)], slots["panel"]),
                  around([(0, .5), (.26, .5), (.33, .43)], slots["plinth"]), around([(.2, FACE), (PLINTH, FACE)], slots["rib"]),
                  around([(CAP, .3), (3.44, .5)], slots["rib"]),
                  around([(3.43, .5), (3.86, .5), (3.92, .44)], slots["cap"])]
        opening = spec.get("opening")
        after += crest(frame, length, start, end, slots["iron"], 1.9 if opening and variant == "B" else 0.0)
        columns = [0.0, length] if opening or feature == "rose" or length < 4 or flat or relief == "broad" else [0.0, length / 2, length]
        for s in columns:
            hub = (s == 0 and start == "hub") or (s == length and end == "hub")
            half = FACE if hub else PILASTER
            shift = -FACE if s == length and end == "finish" else 0.0
            if end == "finish" and s == length:
                half = FACE - (HALF_THICK - FACE) / 2
                shift = -(HALF_THICK - FACE) - half
            parts.append(frame.box(s + shift - half, s + shift + half, .1, CAP + .1, -FACE, FACE, slots["stone"]))
        if (end == "hub" or start == "hub") and number == 0:
            after += pinnacle(frame, length if end == "hub" else 0.0, slots)
        if opening:
            cutter, portal = doorway(frame, opening, slots)
            cuts.append(cutter)
            parts += portal
            if variant == "B":
                after += gable(frame, sum(opening[:2]) / 2, slots)
            continue
        if feature == "rose":
            cutter, ring, inside = rose(frame, length / 2, slots)
            cuts.append(cutter)
            parts += ring
            after += inside
            continue
        for s0, s1 in zip(columns[:-1], columns[1:]):
            a = s0 + (FACE - PILASTER if s0 == 0 and start == "hub" else 0)
            b = s1 - (FACE - PILASTER if s1 == length and end == "hub" else .52 if s1 == length and end == "finish" else 0)
            for side in (1, -1):
                if flat:
                    parts += ashlar(frame, side, a, b, r, slots, relief == "medallion")
                    continue
                blocks, (center, half, rise) = bay(frame, side, a, b, slots, relief == "broad")
                parts += blocks
                if feature in ("lancets",) or (feature == "candles" and side == 1):
                    continue
                if relief == "tracery" and half > .5:
                    parts += tracery(frame, side, center, half, rise, slots["rib"])
                else:
                    parts += stones(frame, side, center, half, r, 4 if relief == "broad" else 3, slots["accent"])
            if feature == "lancets":
                cutter, glass = lancet(frame, center, half, rise, slots)
                cuts.append(cutter)
                after += glass
            elif feature == "candles":
                cutter, inside = candle_niche(frame, center, half, rise, r, slots)
                cuts.append(cutter)
                after += inside
        if feature == "buttress":
            middle = length / 2
            parts += [frame.box(middle - .3, middle + .3, 0, 2.5, -.5, .5, slots["stone"], .04),
                      kit.hull(frame.at([(middle + a * .3, y, d * w) for a in (1, -1) for d in (1, -1)
                                         for y, w in ((2.4, .5), (2.8, .38), (3.5, .38))]), slots["stone"])]
            after += pinnacle(frame, middle, slots)
        if feature is None:
            mounts.append(mount_span(frame, length, start, end))
    built = union(parts, cuts=cuts, within=bounds, after=after)
    # Where the game may hang decor: the whole flush face of plain pieces, none on features and portals.
    built.extras = {"mount_spans": mounts}
    return built


STYLES = {"gothic": gothic}
