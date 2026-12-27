"""Parts that several mage robes and hats share: coats with art woven into their cloth, capelets, cuffs, belts and hats."""

import json
from math import atan2, cos, degrees, pi, radians, sin
from pathlib import Path
import sys

from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt

from blender.wearable import outline, rigid, run_job
from core.cloth import Drape

# Nine chains around the hips, one before each knee.
SKIRT_CHAINS = (20, 60, 100, 140, 180, 220, 260, 300, 340)


def around(degrees, radius, height):
    """A point at an angle around the body: 0 in front, 90 on its left, 180 behind."""
    angle = radians(degrees)
    return Vector((radius * sin(angle), -radius * cos(angle), height))


def _inside(point, outline):
    x, y = point
    odd = False
    for (ax, ay), (bx, by) in zip(outline, outline[1:] + outline[:1]):
        if (ay > y) != (by > y) and x < ax + (y - ay) * (bx - ax) / (by - ay):
            odd = not odd
    return odd


def tones(cloth, trim, lining, leather=(0, 7, .62, .98), **own):
    """Swatches for a mage outfit: the tunic, sleeves and trousers of `astral_vestments.source` in this outfit's cloth."""
    return {"indigo": cloth, "indigo lining": cloth, "mauve": cloth, "robe": cloth, "trim": trim, "lining": lining, "plum lining": lining,
            "leather": leather, "boot heel": (0, 7, .77, .99), "brass": (2, 5, .45, .95), "brass rim": (2, 5, .25, .75), **own}


def _weave(wearable, name, zone, lines, art, color, lining, place, backing, skin=None):
    """Cut a cloth laid out flat along `lines`, `(points, closed)`, and the outlines of `art`, then `place` each flat point
    on the body and close it with a second layer at `backing(point)`."""
    corners, edges = [], []
    for points, closed in [*lines, *((outline, True) for _, outline in art)]:
        first, count = len(corners), len(points)
        corners.extend(Vector(point) for point in points)
        edges.extend((first + i, first + (i + 1) % count) for i in range(count if closed else count - 1))
    flat, _, faces, *_ = delaunay_2d_cdt(corners, edges, [], 0, 1e-4)
    outer = [tuple(place(*point)) for point in flat]
    count, solid, slots, used = len(outer), [], [], set()
    for face in faces:
        middle = sum((flat[i] for i in face), Vector((0, 0))) / len(face)
        slot = next((tone for tone, outline in reversed(art) if _inside(middle, outline)), color)
        solid += [tuple(face), tuple(i + count for i in reversed(face))]
        slots += [slot, lining]
        used.update(zip(face, face[1:] + face[:1]))
    for a, b in sorted(used):
        if (b, a) not in used:
            solid.append((b, a, a + count, b + count))
            slots.append(lining)
    weights = [skin(point) for point in outer] * 2 if skin else None
    wearable.mesh(name, zone, outer + [backing(point) for point in outer], solid, slots, weights, crease=38)


def _between(profile, at):
    """The second value of falling `profile` rows at a height."""
    for (high, near), (low, far) in zip(profile, profile[1:]):
        if at >= low - 1e-6:
            return near + (far - near) * (high - at) / (high - low)
    return profile[-1][1]


def woven_coat(wearable, profile, color, art, lining, opening=14, columns=20, thickness=.05, fray=None):
    """The skirt of a coat, open in front by `opening` degrees to each side, on swinging cloth. Returns its skin.

    `profile` lists `(height, radius)` from the waist to the hem. `art` lists `(color, outline)`, later ones on top, where an
    outline is a closed line of `(degrees around the body, height)`. The cloth is cut along the outlines, so the art lies in
    the cloth itself and folds with it. `fray` lists how far the hem is torn up at each column's edge, repeated around."""
    top, bottom = profile[0][0], profile[-1][0]
    skin = wearable.hang(Drape("skirt", "hips", SKIRT_CHAINS, [
        (.530, .390), ((.530 + bottom) / 2, (.390 + profile[-1][1]) / 2), profile[-1]]))
    start, end = opening, 360 - opening
    # Degrees are laid out at about their width on the cloth, so the cut finds well-shaped triangles.
    wide = 1 / DEGREES
    flat = lambda points: [(min(max(x, start), end) * wide, min(max(y, bottom), top)) for x, y in points]
    lines = [(flat([(start, height), (end, height)]), False) for height, _ in profile]
    for column in range(columns + 1):
        angle = start + (end - start) * column / columns
        lines.append((flat([(angle, top), (angle, bottom)]), False))

    def torn(angle, z):
        """The height of a point of the cloth, raised toward the hem where it is torn."""
        above = profile[-3][0]
        if not fray or z >= above:
            return z
        at = (angle - start) / (end - start) * columns
        low = min(int(at), columns - 1)
        lift = fray[low % len(fray)] * (low + 1 - at) + fray[(low + 1) % len(fray)] * (at - low)
        return z + lift * (above - z) / (above - bottom)

    def place(x, z):
        height = torn(x / wide, z)
        return around(x / wide, _between(profile, height), height)

    _weave(wearable, "WovenCoat", "Torso", lines, [(tone, flat(outline)) for tone, outline in art], color, lining, place,
           lambda point: (point[0] * (1 - thickness), point[1] * (1 - thickness), point[2] - .012), skin)
    return skin


def stole(wearable, name, middle, half, profile, color, art, edge, skirt, behind=False):
    """A long strip of woven cloth over the belt, before or behind the body. `profile` lists `(height, depth)` from the
    shoulder to its end; `art` is drawn in metres, `(x, height)`, as its viewer sees it."""
    side = -1 if behind else 1
    top, bottom, left, right = profile[0][0], profile[-1][0], middle - half, middle + half
    lines = [([(left, height), (right, height)], False) for height, _ in profile]
    lines += [([(x, top), (x, bottom)], False) for x in (left, middle, right)]
    band = .028
    art = [(edge, [(left, bottom), (right, bottom), (right, top), (right - band, top), (right - band, bottom + band * 1.6),
                   (left + band, bottom + band * 1.6), (left + band, top), (left, top)]), *art]

    def place(x, z):
        depth = _between(profile, z)
        return side * x, -side * depth * (1 - .9 * x * x), z

    def skin(point):
        return rigid("chest") if point[2] > .9 else [("spine", .5), ("chest", .5)] if point[2] > .62 else skirt(point)

    _weave(wearable, name, "Torso", lines, art, color, edge, place, lambda p: (p[0], p[1] + side * .03, p[2] - .004), skin)


def woven_dome(wearable, name, zone, profile, color, art, lining, droop=lambda angle: 0, sides=16, thickness=.05):
    """A domed hat with art woven into its cloth. `profile` lists `(radius, height)` from its rim to its crown; `art` is drawn
    as seen from above, `(left, back)`. The rim sinks by `droop` of the angle in degrees."""
    rim = profile[0][0]
    rings = [([(radius * sin(2 * pi * i / sides), -radius * cos(2 * pi * i / sides)) for i in range(sides)], True)
             for radius, _ in profile if radius > .02]
    spokes = [([(rim * sin(2 * pi * i / sides), -rim * cos(2 * pi * i / sides)), (0, 0)], False) for i in range(sides)]

    def place(x, y):
        radius = min((x * x + y * y) ** .5, rim)
        height = _between(profile, radius)
        return x, y, height - droop(degrees(atan2(x, -y)) % 360) * (radius / rim) ** 3

    _weave(wearable, name, zone, rings + spokes, art, color, lining, place,
           lambda p: (p[0] * (1 - thickness), p[1] * (1 - thickness), p[2] - .035))


# How far around the skirt a metre of its cloth reaches.
DEGREES = 118


def drawn(outline, angle, height, size, turn=0, wide=DEGREES):
    """An outline in units around its middle, drawn on a coat at an angle and height."""
    c, s = cos(radians(turn)), sin(radians(turn))
    return [(angle + (x * c - y * s) * size * wide, height + (x * s + y * c) * size) for x, y in outline]


def flat_drawn(outline, x, height, size, turn=0):
    """An outline in units around its middle, drawn on a stole or dome in metres."""
    return drawn(outline, x, height, size, turn, wide=1)


def stroke(path, widths):
    """The outline of a brush stroke along `path` with a width at each point."""
    path = [Vector(point) for point in path]
    left, right = [], []
    for i, (point, width) in enumerate(zip(path, widths, strict=True)):
        along = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
        across = Vector((-along.y, along.x)) * width / 2
        left.append(tuple(point + across))
        right.append(tuple(point - across))
    return left + right[::-1]


def star(points=4, inner=.32):
    return [(sin(pi * i / points) * r * .5, cos(pi * i / points) * r * .5) for i, r in enumerate([1, inner] * points)]


def disc(sides=9):
    return [(.5 * cos(2 * pi * i / sides), .5 * sin(2 * pi * i / sides)) for i in range(sides)]


MOON = [(.5 * cos(radians(a)), .5 * sin(radians(a))) for a in range(50, 311, 26)] + [
    (.14 + .36 * cos(radians(a)), .36 * sin(radians(a))) for a in range(290, 69, -44)]
# Strokes of the signs in a unit square, from bottom left.
RUNES = (
    (((-.14, -.5), (-.14, .5)), ((-.14, .46), (.26, .14)), ((-.14, .08), (.26, -.24))),
    (((-.26, -.5), (-.26, .5)), ((.26, -.5), (.26, .5)), ((-.26, .26), (.26, -.26))),
    (((0, -.5), (0, .5)), ((-.34, .46), (0, .06)), ((.34, .46), (0, .06))),
)


def rune(sign, thick=.15):
    """The outlines of one sign's strokes."""
    return [stroke(line, (thick, thick)) for line in RUNES[sign]]


def border(height, opening=14, width=5, top=.612, bottom=0):
    """The outline of a hem and front edges in one color, `height` tall at the hem and `width` degrees wide in front."""
    left, right = opening, 360 - opening
    return [(left, bottom), (right, bottom), (right, top), (right - width, top), (right - width, height), (left + width, height),
            (left + width, top), (left, top)]


def capelet(wearable, color, edge, lining, hood=False, cut=None, sides=12, name="Capelet", drop=0, spread=0):
    """A short cape over the shoulders, with its hood down behind the neck if it has one. `cut` lowers the hem by its value at
    each side's index; `drop` and `spread` move the whole hem down and out, for one cape under another."""
    chest, rows = rigid("chest"), [
        (.985, .400, .355, 0, 1), (.972, .455, .405, .012, 1), (1.005, .458, .408, .012, 1), (1.120, .418, .388, .014, 0),
        (1.215, .315, .312, .008, 0), (1.262, .235, .240, 0, 0)]
    rings = []
    for height, width, depth, back, hem in rows:
        low = height - drop * hem
        rings.append([(x, y + back, low - (cut(i) if cut and hem else 0))
                      for i, (x, y) in enumerate(outline(width + spread * hem, depth + spread * hem, sides))])
    wearable.bands(name, "Torso", rings, [lining, edge, color, color, color, lining], [chest] * 6)
    if hood:
        wearable.trunk("LoweredHood", [
            (1.045, .120, .060, .385), (1.075, .225, .125, .365), (1.165, .285, .180, .300), (1.250, .290, .190, .250),
            (1.275, .245, .150, .235),
        ], [color, color, color, color, lining], [chest] * 5)


def cuffs(wearable, color, art, trim, lining, radius=.205):
    """Wide sleeve ends with a trimmed edge, and points of the `art` color climbing from it."""
    for sign, side, suffix in ((1, "Left", ".l"), (-1, "Right", ".r")):
        rings = []
        for length, size, wave in ((.50, .140, 0), (.655, .5 * (.185 + radius), .030), (.752, radius - .004, 0), (.755, radius + .008, 0),
                                   (.800, radius + .012, 0), (.790, radius - .025, 0), (.735, .11, 0)):
            rings.append([(sign * (length + wave * (1 if i % 2 else -1)), size * cos(2 * pi * i / 12), 1.1068 + size * sin(2 * pi * i / 12))
                          for i in range(12)])
        wearable.bands(side + "WideCuff", "Limbs", rings, [color, art, trim, trim, trim, lining, lining],
                       [rigid("lowerarm" + suffix)] * len(rings))


def belt(wearable, leather, buckle):
    hips = rigid("hips")
    wearable.trunk("Belt", [
        (.560, .358, .353, 0), (.566, .386, .381, 0), (.634, .384, .378, 0), (.642, .352, .350, 0),
    ], [leather] * 4, [hips] * 4)
    wearable.relief("Buckle", "Torso", [
        (-.075, -.392, .650), (.075, -.392, .650), (.078, -.394, .552), (-.078, -.394, .552),
    ], leather, "hips", buckle, inset=.34, wall=.03)


def carried(wearable, name, start, end, radius, cloth, strap, bone, straps=(.24, .76), sides=8):
    """A roll of cloth or paper between two points, tied by straps, for a belt or back."""
    start, end = Vector(start), Vector(end)
    at, radii, slots = [0, .03], [radius * .55, radius], [cloth, cloth]
    for tie in straps:
        at += [tie - .05, tie - .045, tie + .045, tie + .05]
        radii += [radius, radius * .90, radius * .90, radius]
        slots += [strap, strap, strap, cloth]
    at, radii, slots = at + [.97, 1], radii + [radius, radius * .55], slots + [cloth, cloth]
    wearable.horn(name, "Torso", [start.lerp(end, t) for t in at], radii, slots, bone, sides)


def deep_hood(wearable, name, color, edge, lining, sides=16):
    """A heavy hood that hangs over the brow and down to the shoulders, with its long tip fallen back."""
    rim = [.690, .660, .330, .110, .060, .090, .120, .080, .050]
    rings = []
    for t, wide in ((.05, .500), (0, .570), (.02, .598), (.08, .594), (.11, .574), (.55, .588), (1, .548)):
        ring = []
        for side in range(sides):
            step = min(side, sides - side)
            jut = .065 * (1 - t) if step < 2 else 0
            ring.append(tuple(around(360 * side / sides, wide + jut, rim[step] + (.830 - rim[step]) * t)))
        rings.append(ring)
    for height, wide, back in ((.965, .440, .04), (1.065, .300, .13), (1.115, .200, .28), (1.080, .130, .47), (.960, .070, .64), (.840, .012, .72)):
        rings.append([(x, y + back, z) for x, y, z in (around(360 * side / sides, wide, height) for side in range(sides))])
    wearable.bands(name, "Hat", rings, [lining, edge, edge, edge, *[color] * 9], crease=24)


def lathe_hat(wearable, name, zone, profile, slots, sides=12):
    """A hat turned around the head from the underside of its brim to its tip. `profile` rows are `(height, radius)`, with a
    shift `(x, y)` or a function of the side's index that returns `(radius, height)` changes as a third entry."""
    rings = []
    for height, radius, *change in profile:
        change = change[0] if change else (0, 0)
        ring = []
        for index in range(sides):
            wider, higher, shift = (*change(index), (0, 0)) if callable(change) else (0, 0, change)
            x, y, z = around(360 * index / sides, radius + wider, height + higher)
            ring.append((x + shift[0], y + shift[1], z))
        rings.append(ring)
    wearable.bands(name, zone, rings, slots, crease=22)


def run_robe(stem, title, hat, swatches, model):
    """Model or export a robe and its hat for the script's job."""
    run_job(json.loads(Path(sys.argv[-1]).read_text()), donor="mage", stem=stem, swatches=swatches,
            budgets={"Torso": 3000, "Limbs": 2400, "Hat": 1200}, helmet="Hat",
            names=(title, title + "Display", hat + "Worn", hat + "Display"), model=model)
