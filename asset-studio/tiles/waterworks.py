"""Sewer waterworks walls on the KayKit wall footprints: broad round arches on square piers, strapped with iron.

The stone, plinth, cap and thickness are the dungeon wall's own (panel at +-0.25, relief up to the +-0.33 mounting
face), so the family reads as its relative and decor stands flush against it. Straight walls take their relief from
`RELIEFS` by variant: one low arch over a bricked recess, flat masonry, or flat masonry over a barred culvert; every
other piece is flat. Damp comes from the realm's wet surfaces, never from painted bands. An iron strap holds the cap
over each middle. Every open end splits one pier down the middle and every hub carries a square cap block, so pieces
join in any order.

`design.feature` gives each wall variant one: `outfall` (a dripping pipe mouth), `drain` (a barred opening right through
the wall) or `pipe` (a riveted main along the face). `design.goo` pours thick bright slime down it: out of the pipe
mouth or the drain, or from under the cap where there is neither. `design.growth` lays the dressed walls' growth over it
(`dressing.overgrowth`). None of them takes wall decor.
"""

import numpy as np

from core import kit
from tiles import caves
from tiles.dressing import overgrowth
from tiles.geometry import rng, union
from tiles.gothic import CAP, FACE, PANEL, PLINTH, Frame, arms, band, circle, leaf_boards, moulding, mount_span
from tiles.walls import HALF_THICK, HEIGHT
from tiles.walls import PIECES as SEGMENTS

# How far cap blocks and straps stand above the cap's 4 units.
CREST = .5
PIER, STRAP, RING = .3, .17, .26
DOOR_SPRING = 1.8
RELIEFS = ["arch", "ashlar", "arch", "culvert"]
# Half walls: the plain pair every run may end on, then dressed ones for long partitions such as a maze's.
HALF_RELIEFS = ["ashlar", "ashlar", "arch", "culvert"]


def rounded(center, radius, spring, steps):
    """A round arch's points from its left springing over the crown to the right one."""
    a = np.linspace(np.pi, 0, steps + 1)
    return np.column_stack([center + radius * np.cos(a), spring + radius * np.sin(a)])


def voussoir(center, inner, outer, spring, count, i):
    """Stone `i` of an arch. The proud ones, every other, bite a little into their neighbors, so no two share an edge."""
    bite = .012 if i % 2 else 0.0
    a = np.pi - np.array([i - bite, i + 1 + bite]) * np.pi / count
    return [(center + q * np.cos(b), spring + q * np.sin(b)) for q, b in ((inner, a[0]), (outer + bite, a[0]), (outer + bite, a[1]), (inner, a[1]))]


def ring_stones(frame, side, center, radius, spring, count, slots):
    """An arch of separate voussoirs, every other one standing back, under a proud keystone."""
    return [frame.prism(voussoir(center, radius - RING, radius, spring, count, i), side * .1,
                        side * (.33 if i == count // 2 else .325 if i % 2 else .3), slots["cap" if i == count // 2 else "rib"])
            for i in range(count)]


def bay(frame, side, s0, s1, r, bricks, slots):
    """One arched recess on one face: voussoirs, jambs, spandrels and bricks."""
    center, radius = (s0 + s1) / 2, (s1 - s0) / 2
    spring = CAP - .15 - radius
    count = 11 if radius > 1 else 7
    outer = rounded(center, radius, spring, count)
    parts = ring_stones(frame, side, center, radius, spring, count, slots)
    parts += [frame.prism([p, q, (q[0], CAP + .1), (p[0], CAP + .1)], side * .1, side * .285, slots["stone"])
              for p, q in zip(outer[:-1], outer[1:])]
    for lo, hi in ((s0, s0 + RING), (s1 - RING, s1)):
        parts.append(frame.box(lo, hi, PLINTH - .1, spring, side * .1, side * .325, slots["rib"]))
        parts.append(frame.box(lo - .02, hi + .02, spring - .09, spring + .07, side * .1, side * .33, slots["cap"]))
    inside = radius - RING
    courses = np.arange(PLINTH + .1, spring + inside - .3, .36)
    width = lambda y: inside if y <= spring else np.sqrt(max(inside ** 2 - (y - spring) ** 2, 0))  # noqa: E731
    spots = [(y, s) for k, y in enumerate(courses) for s in np.arange(center - inside + (.3 if k % 2 else .55), center + inside, .8)]
    for y, s in (spots[i] for i in r.permutation(len(spots))[:bricks]):
        half = r.uniform(.24, .33)
        room = width(y + .28) - half - .05
        if room < 0:
            continue
        s = np.clip(s, center - room, center + room)
        parts.append(frame.box(s - half, s + half, y, y + .28, side * .1, side * .3, slots["brick"], .022))
    return parts


def ashlar(frame, side, s0, s1, r, bricks, slots):
    """A flat masonry face with a few blocks standing out of it."""
    parts = [frame.box(s0, s1, PLINTH - .1, CAP + .1, side * .1, side * .285, slots["stone"])]
    spots = [(y, s) for k, y in enumerate(np.arange(PLINTH + .08, CAP - .3, .37)) for s in np.arange(s0 + (.4 if k % 2 else .7), s1 - .25, .95)]
    for y, s in (spots[i] for i in r.permutation(len(spots))[:bricks]):
        half = r.uniform(.26, .4)
        parts.append(frame.box(max(s - half, s0 + .04), min(s + half, s1 - .04), y, y + .3, side * .1, side * .315,
                               slots["brick"], .022))
    return parts


def culvert(frame, center, slots, radius=.78):
    """A low barred drain arch at the foot of both faces: (cutters, contents)."""
    spring, cuts, parts = .62, [], []
    outline = np.vstack([rounded(center, radius, spring, 9), [(center + radius, .36), (center - radius, .36)]])
    for side in (1, -1):
        cuts.append(frame.prism(outline, side * .06, side * .7, slots["dark"]))
        parts += ring_stones(frame, side, center, radius + RING, spring, 9, slots)
        for a in (1, -1):
            parts.append(frame.box(center + a * (radius + RING / 2) - RING / 2, center + a * (radius + RING / 2) + RING / 2,
                                   .36, spring + .01, side * .1, side * .325, slots["rib"]))
        parts += [frame.box(center + s - .045, center + s + .045, .3, spring + np.sqrt(radius ** 2 - s ** 2) + .05,
                            side * .2, side * .28, slots["iron"]) for s in radius * np.array([-.64, -.22, .22, .64])]
        parts.append(frame.box(center - radius - .04, center + radius + .04, .8, .89, side * .19, side * .29, slots["iron"]))
    return cuts, parts


def hood(frame, center, slots):
    """A stepped stone hood over a door, strapped with iron, so doors show above the walls."""
    parts = [frame.box(center - 1.45, center + 1.45, 3.3, HEIGHT + .2, -HALF_THICK, HALF_THICK, slots["cap"], .04),
             frame.box(center - .8, center + .8, HEIGHT + .1, HEIGHT + .45, -.42, .42, slots["cap"], .05)]
    return parts + [frame.box(center + a * 1.1 - .12, center + a * 1.1 + .12, 3.25, HEIGHT + .26, -HALF_THICK, HALF_THICK, slots["iron"], .02)
                    for a in (1, -1)]


def pillar(slots):
    """A free-standing square pier with the walls' plinth, cap and iron straps."""
    frame = Frame((0.0, 0.0), (1.0, 0.0))
    return [frame.slab(.75, 0, .3, slots["plinth"]), frame.slab(.75, .29, .42, slots["plinth"], .6), frame.slab(.5, .3, 3.5, slots["stone"]),
            frame.slab(.57, 1.95, 2.13, slots["iron"]), frame.slab(.5, CAP - .05, 3.45, slots["rib"], .75),
            frame.slab(.75, 3.44, HEIGHT - .08, slots["cap"]), frame.slab(.75, HEIGHT - .09, HEIGHT, slots["cap"], .68)]


def strap(frame, s, slot):
    """An iron band over the cap with a rivet either side of its middle."""
    parts = [frame.box(s - STRAP, s + STRAP, 3.5, HEIGHT + .05, -HALF_THICK, HALF_THICK, slot, .02)]
    return parts + [frame.box(s + a * .1 - .035, s + a * .1 + .035, HEIGHT, HEIGHT + .09, d - .035, d + .035, slot)
                    for a in (1, -1) for d in (.3, -.3)]


def tube(frame, points_at, radius, slot, sides=10):
    """A straight pipe between two (s, y, d) centers, along `s` or across the wall."""
    a, b = (np.asarray(p, float) for p in points_at)
    angles = np.linspace(0, 2 * np.pi, sides, endpoint=False)
    u, v = (np.array([0, 1.0, 0]), np.array([0, 0, 1.0])) if abs(b[0] - a[0]) > 1e-6 else (np.array([1.0, 0, 0]), np.array([0, 1.0, 0]))
    ring = np.outer(np.cos(angles), u) + np.outer(np.sin(angles), v)
    return kit.hull(frame.at(np.vstack([a + ring * radius, b + ring * radius])), slot)


def lump(frame, s, y, d, radii, slot):
    """A rounded drop of goo, `radii` along the wall, up and out of it."""
    rings = [(np.cos(t), np.sin(t)) for t in np.linspace(-np.pi / 2, np.pi / 2, 6)]
    return kit.hull(frame.at([(s + radii[0] * c * np.cos(a), y + radii[1] * h, d + radii[2] * c * np.sin(a))
                              for c, h in rings for a in np.arange(9) * 2 * np.pi / 9]), slot)


def goo_run(frame, side, s, y0, y1, width, d, slot):
    """One fat run of goo down a face standing at `d`, thinning on its way to a heavy drop."""
    out = min(width * .85, .485 - d)
    column = [(s + a * w, y, side * (d + z)) for y, w in ((y0, width * 1.25), ((y0 + y1) / 2, width * .72), (y1, width * .66))
              for a, z in ((-1, -.12), (1, -.12), (-.8, out * .55), (.8, out * .55), (-.35, out), (.35, out))]
    # Split at its waist: one hull over all three heights would fill the taper in.
    return [kit.hull(frame.at(column[:12]), slot), kit.hull(frame.at(column[6:]), slot),
            lump(frame, s, y1, side * d, (width * 1.05, width * 1.35, out), slot)]


def goo(frame, side, center, top, half, r, slot, floor=.42, d=.31):
    """A spill of thick slime from a source `half` wide at height `top`: a swollen lip, runs of unequal length side by
    side and a puddle slumping over the plinth."""
    parts = [lump(frame, center + x * half, top + r.uniform(-.02, .03), side * d, (half * .42 + .1, .13, .17), slot) for x in (-.72, 0, .72)]
    count = max(3, round(half * 2 / .3))
    reach = r.permutation(np.linspace(0, 1, count))
    for x, share in zip(np.linspace(-.88, .88, count), reach):
        s = center + x * half + r.uniform(-.03, .03)
        end = floor if share > .7 else floor + (top - floor) * (.86 - share * .9)
        parts += goo_run(frame, side, s, top, end, r.uniform(.1, .13) + .05 * share, d, slot)
        if share > .7:
            parts.append(lump(frame, s, .36, side * .34, (r.uniform(.42, .56), .1, .155), slot))
            parts.append(lump(frame, s + r.uniform(-.1, .1), .12, side * .44, (r.uniform(.2, .28), .24, .055), slot))
    return parts


def outfall(frame, center, r, slots):
    """A pipe mouth into the wall with a thick bolted rim, a trickle and its splash: (cutter, contents)."""
    y, radius = 1.95, .5
    parts = [frame.prism(circle(center, y, radius + .1, 12), -.05, .05, slots["dark"])]
    for side in (1, -1):
        parts += band(frame, circle(center, y, radius, 12), circle(center, y, radius + .11, 12), side * .02, side * .5, slots["iron"], True)
        parts += [frame.prism(voussoir(center, radius + .02, radius + .24, y, 6, i), side * .2, side * .36, slots["iron"]) for i in range(12)]
        parts += [frame.box(center + (radius + .175) * np.cos(a) - .035, center + (radius + .175) * np.cos(a) + .035,
                            y + (radius + .175) * np.sin(a) - .035, y + (radius + .175) * np.sin(a) + .035,
                            side * .3, side * .4, slots["iron"]) for a in np.arange(6) * np.pi / 3 + .4]
        s = center + r.uniform(-.1, .1)
        lip = y - radius + .1
        if slots["water"] == slots["goo"]:
            # Goo fills the mouth's foot, bulges over the lip and pours down the face.
            parts.append(lump(frame, center, lip + .06, side * .3, (.4, .2, .19), slots["goo"]))
            parts += goo(frame, side, center, lip - .02, .36, r, slots["goo"], d=.32)
            continue
        # Water lies in the mouth, runs over its lip and down to a splash on the plinth.
        parts.append(kit.hull(frame.at([(s + a * w, h, side * d) for a in (1, -1) for w, h, d in
                                        ((.26, lip, .04), (.2, lip, .5), (.2, lip - .16, .5), (.26, lip - .1, .04))]), slots["water"]))
        parts.append(kit.hull(frame.at([(s + a * w, h, side * d) for a in (1, -1) for w, h, d in
                                        ((.19, lip, .5), (.19, lip, .42), (.12, .3, .5), (.12, .3, .4))]), slots["water"]))
        parts.append(kit.hull(frame.at([(s + .34 * np.cos(a), h, side * (.4 + .1 * np.sin(a))) for a in np.arange(8) * np.pi / 4
                                        for h in (.28, .36)]), slots["water"]))
    return frame.prism(circle(center, y, radius + .04, 12), -.7, .7, slots["dark"]), parts


def drain(frame, center, slots):
    """A round-headed barred opening through the wall: (cutter, contents)."""
    half, sill, spring = .8, .85, 1.55
    head = rounded(center, half, spring, 8)
    cutter = frame.prism(np.vstack([head, [(center + half, sill), (center - half, sill)]]), -.7, .7, slots["dark"])
    parts = []
    for side in (1, -1):
        parts += band(frame, rounded(center, half - .01, spring, 8), rounded(center, half + .2, spring, 8), side * .1, side * .33, slots["cap"])
        parts += [frame.box(center + a * (half + .1) - .1, center + a * (half + .1) + .1, sill - .1, spring + .02, side * .1, side * .322, slots["cap"])
                  for a in (1, -1)]
        parts.append(frame.box(center - half - .22, center + half + .22, sill - .2, sill + .01, side * .1, side * .33, slots["cap"]))
    for s in np.linspace(-.56, .56, 4):
        parts.append(frame.box(center + s - .05, center + s + .05, sill - .05, spring + np.sqrt(half ** 2 - s ** 2) + .05, -.05, .05, slots["iron"]))
    parts.append(frame.box(center - half - .05, center + half + .05, 1.5, 1.6, -.075, .075, slots["iron"]))
    return cutter, parts


def main_pipe(frame, center, slots, reach=1.05):
    """A riveted main along both faces: it leaves the wall through a flange, crosses the bay and goes back in."""
    parts, y, d = [], 1.95, .33
    for side in (1, -1):
        parts.append(tube(frame, [(center - reach - .12, y, side * d), (center + reach + .12, y, side * d)], .12, slots["iron"]))
        parts += [tube(frame, [(center + s - .06, y, side * d), (center + s + .06, y, side * d)], .165, slots["iron"])
                  for s in (-reach * .4, reach * .4)]
        parts += [frame.box(center + a * reach - .2, center + a * reach + .2, y - .24, y + .24, side * .1, side * .47, slots["iron"], .05)
                  for a in (1, -1)]
    return parts


def doorway(frame, opening, slots):
    """A round portal around KayKit's door opening: (cutter, frame blocks)."""
    s0, s1, height = opening
    center, radius = (s0 + s1) / 2, height - DOOR_SPRING
    outline = np.vstack([rounded(center, radius, DOOR_SPRING, 10), [(s1, -.5), (s0, -.5)]])
    parts = [frame.prism(voussoir(center, radius - .01, radius + .3, DOOR_SPRING, 11, i), -d, d, slots["cap" if i == 5 else "rib"])
             for i, d in enumerate([.37, .4, .37, .4, .37, .45, .37, .4, .37, .4, .37])]
    for a, b in ((s0 - .3, s0 + .01), (s1 - .01, s1 + .3)):
        parts.append(frame.box(a, b, 0.0, DOOR_SPRING, -.4, .4, slots["rib"]))
        parts.append(frame.box(a - .04, b + .04, DOOR_SPRING - .1, DOOR_SPRING + .07, -.44, .44, slots["cap"]))
        parts.append(frame.box(a - .05, b + .05, 0.0, .45, -.5, .5, slots["plinth"], .03))
    return frame.prism(outline, -.8, .8, slots["rib"]), parts


def door_leaf(slots):
    """A round-headed plank door in KayKit's warm timber, bound in light iron: a riveted rim and two straps around a
    small barred porthole, with a ring to pull. Hinged like KayKit's (`caves.LEAF_PIVOT`)."""
    frame = Frame((0.0, 0.0), (1.0, 0.0))
    x0, x1 = caves.LEAF_SPAN
    center, half = (x0 + x1) / 2, (x1 - x0) / 2
    spring = caves.LEAF_HEIGHT - half
    head = rounded(center, half, spring, 12)
    parts, rim = leaf_boards(frame, head, 5, (.045, .06), slots["wood"]), .17
    window = (center, 1.78)
    cutter = frame.prism(circle(*window, .26, 12), -.4, .4, slots["wood"][1])
    metal = []
    inner = rounded(center, half - rim, spring, 12)
    for (a, b), (c, d) in zip(zip(head[:-1], head[1:]), zip(inner[:-1], inner[1:])):
        metal.append(frame.prism([a, b, d, c], -.085, .085, slots["band"]))
    metal += [frame.box(x0, x0 + rim, .05, spring + .01, -.085, .085, slots["band"]),
              frame.box(x1 - rim, x1, .05, spring + .01, -.085, .085, slots["band"]),
              frame.box(x0, x1, .05, .27, -.085, .085, slots["band"])]
    metal += [frame.box(x0 + .02, x1 - .02, y, y + .18, -.08, .08, slots["band"]) for y in (1.02,)]
    metal += [frame.box(window[0] + s - .03, window[0] + s + .03, window[1] - .3, window[1] + .3, -.03, .03, slots["iron"]) for s in (-.11, .11)]
    for side in (1, -1):
        metal += band(frame, circle(*window, .25, 12), circle(*window, .36, 12), side * .02, side * .09, slots["band"], True)
        spots = [(x, y) for x in (x0 + rim / 2, x1 - rim / 2) for y in (.16, .65, 1.11, 1.55)] + [(center, 1.11), (center, .16)]
        spots += [tuple(rounded(center, half - rim / 2, spring, 4)[i]) for i in (1, 2, 3)]
        metal += [lump(frame, x, y, side * .085, (.045, .045, .035), slots["iron"]) for x, y in spots]
        metal += band(frame, circle(x1 - .36, .82, .07, 8), circle(x1 - .36, .82, .12, 8), side * .05, side * .1, slots["iron"], True)
    return union(parts, cuts=[cutter], after=metal)


def waterworks(design, piece, variant, family):
    """Assemble one piece: body, plinth, piers, arches, cap and straps, with its variant's feature and growth."""
    slots = {"panel": "stone_panel", "stone": "stone", "brick": "stone_brick", "rib": "stone_rib",
             "cap": "stone_cap", "plinth": "stone_plinth", "iron": "iron", "strap": "iron_strap", "dark": "dark", "water": "slime" if "goo" in design else "trickle",
             "goo": "slime", "band": "iron_band", "wood": ["wood", "wood_dark"]}
    spec = caves.PIECES[piece]
    if spec.get("leaf"):
        return door_leaf(slots)
    if spec.get("pillar"):
        return union(pillar(slots))
    r = rng(family, variant, piece, "waterworks")
    index = ord(variant) - ord("A")
    features = design.get("feature")
    feature = features[index % len(features)] if features else None
    counts = design.get("bricks", [6, 9, 7, 10])
    if piece == "wall":
        relief = "ashlar" if feature == "pipe" else "arch" if feature else RELIEFS[index % len(RELIEFS)]
    else:
        relief = HALF_RELIEFS[index % len(HALF_RELIEFS)] if piece == "wall_half" and not feature and "goo" not in design else "ashlar"

    parts, cuts, after, bounds, mounts = [], [], [], [], []
    for number, (frame, length, start, end, limits) in enumerate(arms(spec, CREST, slots["panel"])):
        bounds.append(limits)
        around = lambda rows, slot: moulding(frame, length, start, end, rows, slot)  # noqa: B023, E731
        parts += [around([(0, PANEL), (3.5, PANEL)], slots["panel"]),
                  around([(0, .5), (.28, .5), (.35, .43)], slots["plinth"]), around([(.2, FACE), (PLINTH, FACE)], slots["stone"]),
                  around([(CAP, .3), (3.42, .46)], slots["stone"]), around([(3.41, .46), (3.94, .46), (HEIGHT, .4)], slots["cap"])]
        for s, joint in ((0.0, start), (length, end)):
            half, shift = {"seam": (PIER, 0.0), "hub": (FACE, 0.0), "finish": (.25, -.42)}[joint]
            parts.append(frame.box(s + shift - half, s + shift + half, .1, CAP + .1, -FACE, FACE, slots["stone"]))
            if joint == "hub" and number == 0:
                parts.append(frame.box(s - HALF_THICK, s + HALF_THICK, 3.36, HEIGHT + .1, -HALF_THICK, HALF_THICK, slots["cap"], .03))
        hooded = spec.get("opening") and variant == "B"
        # Never over a seam: two walls ending at one point would cross their straps there.
        dressed = piece == "wall_half" and (relief != "ashlar" or feature or "goo" in design)
        if (length == 4 or dressed) and not hooded:
            after += strap(frame, length / 2, slots["strap"])
        if opening := spec.get("opening"):
            cutter, portal = doorway(frame, opening, slots)
            cuts.append(cutter)
            parts += portal
            if hooded:
                after += hood(frame, sum(opening[:2]) / 2, slots)
            continue
        s0, s1 = (FACE + .02 if start == "hub" else PIER), length - {"seam": PIER, "hub": FACE + .02, "finish": .67}[end]
        for side in (1, -1):
            face = bay if relief == "arch" else ashlar
            parts += face(frame, side, s0, s1, r, counts[index % len(counts)] if length > 2 else 3, slots)
        center = (s0 + s1) / 2
        if relief == "culvert":
            cutters, contents = culvert(frame, center, slots, .78 if length > 2 else .42)
            cuts += cutters
            after += contents
        if feature in ("outfall", "drain"):
            cutter, contents = outfall(frame, center, r, slots) if feature == "outfall" else drain(frame, center, slots)
            cuts.append(cutter)
            after += contents
            if feature == "drain" and "goo" in design:
                # It lies knee-deep behind the bars and hangs over the sill.
                after.append(lump(frame, center, .95, 0, (.76, .26, .3), slots["goo"]))
                after += [part for side in (1, -1) for part in goo(frame, side, center, .88, .62, r, slots["goo"])]
        elif feature == "pipe":
            after += main_pipe(frame, center, slots, 1.05 if length > 2 else .55)
        elif "goo" in design:
            for side in (1, -1):
                shift = side * r.uniform(.25, .5) if length > 2 else 0.0
                after += goo(frame, side, center + shift, CAP - .02, .62 if length > 2 else .5, r, slots["goo"], d=.29)
        if feature is None and "growth" not in design and "goo" not in design:
            mounts.append(mount_span(frame, length, start, end))
    built = union(parts, cuts=cuts, within=bounds, after=after)
    if "growth" in design:
        grown = overgrowth(rng(family, variant, piece, "overgrowth"), design["growth"], SEGMENTS[piece], built, {"iron": "iron"})
        built = kit.Piece.merge(built, *grown)
    # Where the game may hang decor: the whole flush face of plain pieces, none on features, growth and portals.
    built.extras = {"mount_spans": mounts}
    return built


STYLES = {"waterworks": waterworks}
