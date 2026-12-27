"""Ordinary headgear from the picked concepts: pelts, hoods, helmets and hats, each with an outline of its own.

Every piece is modeled whole around the head bone: x to the hero's left, front at -y, the crown near z .95 and the shoulders
at 0. Horns, antlers and wings grow from a socket, a skull or a headband, never from bare cloth."""

import json
from math import cos, degrees, pi, radians, sin, sqrt
from pathlib import Path
import sys

import bpy
from mathutils import Vector


sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

from blender.robes import MOON, around, lathe_hat
from blender.wearable import Wearable, export, load_rig, outline
from costumes.armor_grades import Palette

ZONE = "Helm"
UP = Vector((0, 0, 1))


class Swatches(dict):
    """The colors a piece draws, looked up by name on first use; `palette` notes what each cell is made of."""

    def __init__(self):
        super().__init__()
        self.palette = Palette()

    def __missing__(self, name):
        across, row, light, dark = self.palette.swatch(name)
        self[name] = row, across * 8 - .48, light, dark
        return self[name]


class Headgear(Wearable):
    """Shapes that several pieces share."""

    def cowl(self, name, rim, gap, color, edge, lining="black", trim=.05, jut=(.05, .04, .015), jag=None, crease=20, lip=.014, peak=None, seam=None):
        """A hood or helmet bowl that follows the skull at a distance of `gap`. Its lower edge follows `rim`, the height at
        each side from the front to the back, and stands forward by `jut` over the face. `color` can be a function of a row
        and side. `peak` draws the crown out along `(y, z, radius)` steps instead of closing it over the skull, and `seam`
        runs a raised seam of a color over it from the brow."""
        sides, top = 2 * (len(rim) - 1), .76
        rings = []
        for hem, share, out in ((1, 0, -.045), (0, 0, -.020), (0, 0, lip), (1, 0, lip), (1.08, 0, 0), (1.08, .35, 0), (1.08, .70, 0), (0, 1, 0)):
            ring = []
            for side in range(sides):
                step = min(side, sides - side)
                low = rim[step] - (jag(side) if jag else 0)
                start = low + min(trim, (top - low) * .45) * hem
                height = start + (top - start) * share
                forward = (jut[step] if step < len(jut) else 0) * (1 - share)
                ring.append(tuple(around(360 * side / sides, fit(height, gap) + out + forward, height)))
            rings.append(ring)
        if peak:
            path = [Vector((0, 0, top))] + [Vector((0, y, z)) for y, z, _ in peak]
            for i, (_, _, radius) in enumerate(peak, 1):
                along = (path[min(i + 1, len(path) - 1)] - path[i - 1]).normalized()
                front = Vector((0, -along.z, along.y))
                ring = []
                for side in range(sides):
                    turn = 2 * pi * side / sides
                    point = path[i] + Vector((sin(turn), 0, 0)) * radius + front * radius * cos(turn)
                    # Never cut through the head behind the peak.
                    flat = Vector((point.x, point.y, 0))
                    if 0 < flat.length < fit(point.z, gap):
                        flat = flat.normalized() * fit(point.z, gap)
                    ring.append((flat.x, flat.y, point.z))
                rings.append(ring)
        else:
            rings += [[tuple(around(360 * side / sides, max(radius, .012), height)) for side in range(sides)] for height, radius in shell(gap) if height > top + .03]
        if seam:
            self.strip(name + "Seam", [(ring[0][1], ring[0][2]) for ring in rings[4:12]], .045, .014, seam)
        paint = color if callable(color) else lambda row, side: color
        slots = [lining, edge, edge, edge] + [[paint(row, side) for side in range(sides)] for row in range(len(rings) - 4)]
        return self.bands(name, ZONE, rings, slots, crease=crease)

    def loft(self, name, sections, color, sockets=None, sides=12, square=.86, crease=None):
        """An animal's head from the nape forward: `(forward, height, half width, half height)`. `color` is a function of the
        section and side, counted from below over the hero's left."""
        rings = [[(x, -forward, z + up) for x, up in outline(wide, high, sides, square)] for forward, z, wide, high in sections]
        slots = [[color(row, side) for side in range(sides)] for row in range(len(rings))]
        return self.bands(name, ZONE, rings, slots, crease=crease, sockets=sockets)

    def beast(self, name, hems, muzzle, color, gap, lining="black", sockets=None, crease=24):
        """An animal's hide pulled over the head as one surface, from the nape over the crown to the snout. `hems` lists
        `(share, height)`: a slice across the head, 1 at the back and -1 in front, and how low its edge hangs. `muzzle` goes
        on with slices of the face as `(y, [(x, z), ...])`, six points from the edge up to the ridge. `color` is a function of
        the slice and the row, counted from the edge. Returns the surface and its slices."""
        rings = []
        for share, hem in hems:
            top = next(z for z in (1.06 - i * .002 for i in range(440)) if fit(z, gap) >= abs(share) * fit(.50, gap) or z < .51)
            side = max(.50, hem + .04)
            half = []
            wide = lambda z: sqrt(max(0, fit(z, gap) ** 2 - (share * fit(min(z, .50), gap)) ** 2))
            # Evenly spaced around the head, and a little out, so the flat faces between them clear it.
            roof = [min((side + (top - side) * i / 200 for i in range(201)), key=lambda z: abs((z - side) * cos(turn) - wide(z) * sin(turn))) for turn in (radians(32), radians(62))]
            for z in (hem, hem + (side - hem) * .5, side, *roof, top):
                out = 1.025 if z in roof else 1
                half.append((wide(z) * out if z < top else 0, share * fit(min(z, .50), gap), side + (z - side) * out if z in roof else z))
            rings.append(half)
        rings += [[(x, y, z) for x, z in points] for y, points in muzzle]
        closed = []
        for half in rings:
            (x, y, z), roof = half[0], half[-1][2]
            # Under the snout the inside runs straight across; over the hero's face it is hidden in the head.
            inner = z + .01 if y < -.50 or half is rings[0] else max(z + .01, roof - .10)
            closed.append([*half, *[(-px, py, pz) for px, py, pz in reversed(half[:-1])], (-x * .82, y, z + .01), (0, y, inner), (x * .82, y, z + .01)])
        slots = [[color(row, min(side, 9 - side)) if side < 10 else lining for side in range(14)] for row in range(len(closed))]
        holes = {}
        for (row, side), hole in (sockets or {}).items():
            holes[row, side] = holes[row, 9 - side] = hole
        return self.bands(name, ZONE, closed, slots, crease=crease, sockets=holes), rings

    def carve(self, obj, name, rings, slot):
        """Cut a hollow out of a solid part. `rings` run from outside the surface to the floor; its walls take `slot`."""
        cutter = self.bands(name, ZONE, rings, [slot] * len(rings), crease=30)
        self.parts[ZONE].remove(cutter)
        cut = obj.modifiers.new(name, "BOOLEAN")
        cut.object, cut.operation, cut.solver = cutter, "DIFFERENCE", "EXACT"
        bpy.context.view_layer.update()
        carved = bpy.data.meshes.new_from_object(obj.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        obj.modifiers.remove(cut)
        obj.data = carved
        bpy.data.objects.remove(cutter)

    def eyes(self, face, inner, outer, size=.045, slot="black", brow=None, lift=.045):
        """A pair of eyes set into the surface `face` from near the nose to the temple, each under a heavy brow."""
        for sign, side in sides():
            (a, up), (b, _) = (snap(face, (sign * p[0], *p[1:])) for p in (inner, outer))
            middle, normal = snap(face, tuple((a + b) / 2))
            across = (b - a).normalized()
            high = normal.cross(across) * sign
            high = -high if high.z < 0 else high
            rim = [a, a.lerp(b, .3) + high * size * .7, a.lerp(b, .7) + high * size * .7, b, a.lerp(b, .7) - high * size * .7, a.lerp(b, .3) - high * size * .7]
            n = len(rim)
            points = [p - normal * .03 for p in rim] + [p + normal * .008 for p in rim] + [middle + normal * .030]
            faces = [tuple(range(n))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)] + [(n + i, n + (i + 1) % n, 2 * n) for i in range(n)]
            self.mesh(side + "Eye", ZONE, [tuple(p) for p in points], faces, [slot] * len(faces))
            if brow:
                path = [a - across * .05 + high * (lift * .55), a.lerp(b, .45) + high * lift, b + across * .07 + high * (lift * 1.25)]
                self.horn(side + "Brow", ZONE, [snap(face, tuple(p))[0] for p in path], [.018, .036, .010], [brow] * 3, sides=6, crease=None)

    def shingles(self, name, count, start, top, end, wide, slot, blunt=False, low=-.24):
        """A row of leaves, scales or petals lying on the shoulders between two shares of `lay`."""
        items = []
        for k in range(count):
            angle = start + (360 - 2 * start) * k / (count - 1)
            base, tip = lay(angle, top, low), lay(angle, end, low)
            out = (tip - base).cross(around(angle + 90, 1, 0)).normalized()
            out = -out if out.dot(around(angle, 1, .6)) < 0 else out
            items.append((base + out * .012, tip + out * .035, out, wide))
        return self.leaves(name, items, slot, blunt)

    def leaves(self, name, items, slot, blunt=False, thick=.022):
        """Leaves or petals with a raised middle: `(base, tip, outward, width)`."""
        shape = ((.0, .16), (.28, .42), (.62, .50), (.88, .34), (1, .10)) if blunt else ((.0, .10), (.25, .38), (.52, .46), (.80, .24), (1, .01))
        vertices, faces = [], []
        for base, tip, out, wide in items:
            base, tip = Vector(base), Vector(tip)
            along, out = tip - base, Vector(out).normalized()
            across = along.cross(out).normalized()
            start = len(vertices)
            for share, half in shape:
                spine = base + along * share + out * (.10 * wide * sin(pi * share) + (.12 * wide * share ** 2 if blunt else 0))
                vertices += [tuple(p) for p in (spine - across * half * wide, spine + out * .16 * wide * (1 - share), spine + across * half * wide, spine - out * thick)]
            for row in range(len(shape) - 1):
                for i in range(4):
                    a, b = start + row * 4 + i, start + row * 4 + (i + 1) % 4
                    faces.append((a, b, b + 4, a + 4))
            faces += [(start, start + 3, start + 2, start + 1), tuple(start + 4 * (len(shape) - 1) + i for i in range(4))]
        return self.mesh(name, ZONE, vertices, faces, [slot] * len(faces), crease=30)

    def tufts(self, name, items, slot):
        """Locks of fur, spikes or rivets: `(base, direction, width, thickness)`, each ending in a point."""
        vertices, faces = [], []
        for base, along, width, thick in items:
            base, along = Vector(base), Vector(along)
            across = along.cross(UP if abs(along.normalized().z) < .92 else Vector((0, 1, 0))).normalized()
            other = along.cross(across).normalized()
            root = base - along * .12
            n = len(vertices)
            vertices += [tuple(p) for p in (root + across * width / 2, root + other * thick / 2, root - across * width / 2,
                                            root - other * thick / 2, base + along)]
            faces += [(n, n + 1, n + 2, n + 3), *((n + i, n + (i + 1) % 4, n + 4) for i in range(4))]
        return self.mesh(name, ZONE, vertices, faces, [slot] * len(faces))

    def fur_row(self, name, slot, angles, radius, height, length, out=.45, width=.17, wave=.03, back=0):
        """One row of locks around the head, hanging down and standing off it by `out`."""
        items = []
        for index, angle in enumerate(angles):
            base = around(angle, radius, height + wave * (1 if index % 2 else -1)) + Vector((0, back, 0))
            away = around(angle, 1, 0)
            items.append((base, (away * out - UP * (1 - out * .4)) * length * (1.15 if index % 3 else .85), width, .09))
        return self.tufts(name, items, slot)

    def plate(self, name, points, depth, slot, edge=None, crease=None):
        """A solid plate with the outline `points`, `depth` thick."""
        depth, n = Vector(depth), len(points)
        vertices = [tuple(Vector(p)) for p in points] + [tuple(Vector(p) + depth) for p in points]
        faces = [tuple(range(n)), tuple(reversed(range(n, 2 * n))), *((i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n))]
        return self.mesh(name, ZONE, vertices, faces, [slot] * 2 + [edge or slot] * n, crease=crease)

    def ear(self, name, points, hollow, slot, inner):
        """An ear with a rim around a dented inside and a bulging back. `hollow` points from its opening to its back."""
        hollow, n = Vector(hollow), len(points)
        rim = [Vector(p) for p in points]
        middle = sum(rim, Vector()) / n
        vertices = [tuple(p) for p in rim] + [tuple(p.lerp(middle, .30) + hollow * .45) for p in rim] + [tuple(middle.lerp(rim[0].lerp(rim[-1], .5), .35) + hollow)]
        faces, slots = [tuple(range(n, 2 * n))], [inner]
        for i in range(n):
            j = (i + 1) % n
            faces += [(i, j, n + j, n + i), (i, j, 2 * n)]
            slots += [slot, slot]
        return self.mesh(name, ZONE, vertices, faces, slots)

    def ring(self, name, height, radius, thick, slots, tilt=(0, 0), back=0, sides=20, section=6, tall=1, squash=1, crease=40):
        """A roll or band around the head; `slots` repeat around it and `tilt` raises its front and its left side."""
        vertices = []
        for i in range(sides):
            angle = 2 * pi * i / sides
            for k in range(section):
                turn = 2 * pi * (k + .5) / section
                r = radius + thick * cos(turn)
                x, y = r * sin(angle), -r * cos(angle) * squash
                vertices.append((x, y + back, height + thick * tall * sin(turn) - y * tilt[0] + x * tilt[1]))
        faces, colors = [], []
        for i in range(sides):
            for k in range(section):
                a, b, c, d = i * section + k, i * section + (k + 1) % section, ((i + 1) % sides) * section + (k + 1) % section, ((i + 1) % sides) * section + k
                faces.append((a, b, c, d))
                colors.append(slots[i % len(slots)])
        return self.mesh(name, ZONE, vertices, faces, colors, crease=crease)

    def arc(self, name, start, end, low, high, radius, thick, slot, steps=6, radius_high=None):
        """A curved bar or strap on the head between two angles and heights; `slot` can be a list that repeats along it."""
        rings = []
        for i in range(steps + 1):
            angle = start + (end - start) * i / steps
            r = radius, radius_high or radius
            rings.append([tuple(around(angle, r[0] - thick, low)), tuple(around(angle, r[0] + thick, low)),
                          tuple(around(angle, r[1] + thick, high)), tuple(around(angle, r[1] - thick, high))])
        slots = [slot] if isinstance(slot, str) else slot
        return self.bands(name, ZONE, rings, [slots[i % len(slots)] for i in range(len(rings))], crease=30)

    def strip(self, name, path, width, thick, slot):
        """A raised strap over the crown along `path`, `(y, z)` from front to back."""
        points = [Vector((0, *p)) for p in path]
        rings = []
        for i, point in enumerate(points):
            along = (points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]).normalized()
            out = along.cross(Vector((-1, 0, 0)))
            out = out if out.z > 0 or (abs(out.z) < .3 and out.y * point.y > 0) else -out
            rings.append([tuple(point + Vector((s * width / 2, 0, 0)) + out * o) for s, o in ((-1, -.03), (-1, thick), (1, thick), (1, -.03))])
        return self.bands(name, ZONE, rings, [slot] * len(rings), crease=30)

    def rivets(self, name, spots, slot, size=.055):
        """Studs on the head at `(angle, radius, height)`."""
        self.tufts(name, [(around(a, r, z), around(a, 1, .25) * .016, size, size) for a, r, z in spots], slot)

    def drape(self, name, color, tip, low, wide=0, rag=0, start=54, columns=26, lining=None, tears=(1, -.5, .7, -1, .3, -.8), top=.10):
        """Cloth or hide that closes around the neck and lies on the shoulders (`lay`), open in front by `start` degrees to
        each side. `rag` is how far `tears` cut its edge up and down."""
        angles = [start + (360 - 2 * start) * i / columns for i in range(columns + 1)]
        cloth = [[tuple(around(a, fit(top, .050), top)) for a in angles]]
        for share in (0, .30, .62, .88, 1):
            cloth.append([tuple(lay(a, share, low, wide) + Vector((0, 0, rag * tears[i % len(tears)] * share ** 3))) for i, a in enumerate(angles)])
        self.lined_cloth(name, cloth, [color] * (len(cloth) - 2) + [tip], None, lining or tip, thickness=.05, zone=ZONE)


# The heroes' bare heads as (height, radius), measured on all four; hair and ears are hidden under these pieces.
# It closes in to the neck below the jaw.
SKULL = ((-.10, .300), (-.04, .295), (.00, .305), (.05, .350), (.10, .390), (.20, .432), (.30, .452), (.45, .462), (.60, .455), (.70, .450), (.78, .422), (.85, .358),
         (.90, .262), (.937, .118), (.948, 0))
# Rim heights from the front to the back.
HOOD_RIM = [.68, .64, .42, .12, -.02, -.04, -.04, -.04, -.04]


def lay(angle, share, low=-.24, wide=0):
    """A place on the shoulders, from the neck (0) to the edge of a cape (1). It lies over the arms at the sides and hangs
    down to `low` in front and behind; `wide` lets it out."""
    side = abs(sin(radians(angle))) ** 1.5
    steps = ((0, .355, .02), (.45, .425, -.065), (1, .455, low)), ((0, .365, .035), (.45, .470, .010), (1, .565, max(low, -.10)))
    place = []
    for path in steps:
        a, b = (path[0], path[1]) if share < .45 else (path[1], path[2])
        along = (share - a[0]) / (b[0] - a[0])
        place.append((a[1] + (b[1] - a[1]) * along, a[2] + (b[2] - a[2]) * along))
    (near, down), (far, up) = place
    # Some armors have a thick collar behind.
    near += .040 * max(0, -cos(radians(angle))) * min(1, share / .45)
    return around(angle, near + (far - near) * side + wide * share, down + (up - down) * side)


def shell(gap):
    """The skull's profile moved out by `gap`."""
    points = [Vector(point) for point in SKULL]
    result = []
    for i, point in enumerate(points):
        along = points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]
        away = Vector((-along.y, along.x)).normalized()
        result.append((point.x + away.x * gap * (1 if away.x > 0 else 0), max(0, point.y + away.y * gap) if i < len(points) - 1 else 0))
    return result


def fit(height, gap):
    """The radius around the head at a height, `gap` off the skull."""
    profile = shell(gap)
    for (low, near), (high, far) in zip(profile, profile[1:]):
        if height <= high:
            return near + (far - near) * max(0, height - low) / (high - low)
    return 0


def snap(obj, point):
    """The closest place on a surface and its direction outward."""
    _, place, normal, _ = obj.closest_point_on_mesh(Vector(point))
    return place, normal


def smooth_rim(sides):
    """`HOOD_RIM` for a hood with more sides."""
    half = sides // 2
    rim = []
    for i in range(half + 1):
        at = i * (len(HOOD_RIM) - 1) / half
        low = min(int(at), len(HOOD_RIM) - 2)
        rim.append(HOOD_RIM[low] + (HOOD_RIM[low + 1] - HOOD_RIM[low]) * (at - low))
    return rim


def over(gap, low=.60):
    """The line from front to back over the head, for a seam or ridge."""
    half = [(radius, height) for height, radius in shell(gap) if height > .69]
    half = [(fit(low, gap), low)] + half
    return [(-radius, height) for radius, height in half] + [(radius, height) for radius, height in reversed(half[:-1])]


def mirrored(points, sign):
    return [(sign * x, y, z) for x, y, z in points]


def sides():
    return (1, "Left"), (-1, "Right")


# --- Pelts -----------------------------------------------------------------------------------------------------------

PELT = .058
# How low the hide hangs over each slice of the head: down to the neck behind, clear of the face in front.
PELT_HEMS = [(.985, -.04), (.90, -.04), (.70, -.04), (.42, -.04), (.14, -.04), (-.08, -.04), (-.26, .05), (-.46, .26)]


def hide(w, fur, tip, rows, legs=True):
    """The rest of a hide: a nape over the shoulders, rows of locks as `(height, locks, start angle, length)`, and the
    forelegs that hang in front."""
    w.drape("Nape", fur, tip, -.25, rag=.035, start=66, top=.20)
    for i, (height, count, start, length) in enumerate(rows):
        w.fur_row(f"Locks{i}", tip if i % 2 else fur, [start + (360 - 2 * start) * k / (count - 1) for k in range(count)],
                  fit(height, PELT) if height > .06 else .400, height, length, out=.34 if height > .06 else .62, width=.24)
    if legs:
        for sign, side in sides():
            w.horn(side + "Leg", ZONE, mirrored([(.41, -.20, .20), (.36, -.30, .02), (.34, -.40, -.12), (.31, -.44, -.24)], sign),
                   [.06, .085, .075, .03], [fur, fur, tip, tip], sides=6)


def wolf_pelt(w):
    head, _ = w.beast("Wolf", PELT_HEMS, [
        (-.46, [(.37, .59), (.40, .66), (.37, .755), (.255, .845), (.125, .885), (0, .875)]),
        (-.555, [(.22, .585), (.255, .635), (.235, .70), (.155, .750), (.070, .785), (0, .785)]),
        (-.72, [(.135, .570), (.165, .610), (.155, .670), (.100, .710), (.045, .730), (0, .732)]),
        (-.89, [(.085, .575), (.105, .600), (.100, .645), (.065, .675), (.030, .688), (0, .690)]),
        (-.93, [(.050, .590), (.065, .605), (.062, .640), (.042, .662), (.020, .670), (0, .672)])],
        lambda row, k: "wolf_pale" if row > 7 and k < 3 else "wolf_dark" if k > 3 and row < 9 else "wolf_fur", PELT)
    w.eyes(head, (.135, -.555, .745), (.290, -.475, .800), .062, brow="wolf_pale")
    w.loft("Nose", [(.875, .672, .055, .034), (.935, .668, .066, .046), (.972, .660, .036, .028)], lambda row, side: "black", sides=8)
    hide(w, "wolf_fur", "wolf_dark", ((.56, 9, 78, .20), (.38, 9, 70, .20), (.20, 10, 66, .19), (.04, 9, 66, .16)))
    for sign, side in sides():
        w.ear(side + "Ear", mirrored([(.13, -.13, .92), (.19, -.10, 1.21), (.31, -.06, 1.47), (.43, -.08, 1.16), (.44, -.12, .76)], sign), (0, .25, -.02), "wolf_fur", "black")
        w.tufts(side + "Cheek", [(around(sign * a, .50, z), around(sign * (a + 38), .15, -.10), .20, .10) for a, z in ((52, .56), (59, .42), (66, .28))], "wolf_pale")
        w.tufts(side + "Fang", [((sign * .085, -.84, .585), (0, -.01, -.09), .045, .045), ((sign * .12, -.72, .585), (0, 0, -.06), .04, .04)], "tooth")


def boar_pelt(w):
    head, _ = w.beast("Boar", PELT_HEMS, [
        (-.46, [(.37, .59), (.405, .66), (.38, .765), (.270, .855), (.130, .900), (0, .905)]),
        (-.58, [(.24, .575), (.275, .630), (.260, .710), (.180, .780), (.085, .820), (0, .830)]),
        (-.76, [(.145, .560), (.175, .605), (.165, .680), (.110, .730), (.050, .755), (0, .760)]),
        (-.885, [(.105, .570), (.130, .605), (.125, .665), (.085, .705), (.040, .722), (0, .725)]),
        (-.890, [(.115, .550), (.165, .600), (.160, .690), (.110, .740), (.050, .762), (0, .766)]),
        (-.945, [(.110, .555), (.155, .602), (.150, .685), (.103, .732), (.047, .753), (0, .757)])],
        lambda row, k: "snout" if row > 10 else "boar_dark" if k > 3 and row < 9 else "boar_fur", PELT)
    w.eyes(head, (.165, -.575, .765), (.290, -.490, .815), .056, brow="boar_dark")
    w.tufts("Nostrils", [((sign * .060, -.943, .660), (0, -.010, 0), .058, .085) for sign in (1, -1)], "snout_dark")
    hide(w, "boar_fur", "boar_dark", ((.56, 9, 80, .19), (.38, 9, 70, .19), (.20, 10, 66, .18), (.04, 9, 66, .15)))
    for sign, side in sides():
        w.horn(side + "Tusk", ZONE, mirrored([(.10, -.72, .60), (.205, -.77, .600), (.265, -.82, .71), (.245, -.86, .86)], sign), [.050, .060, .044, .005], ["tooth"] * 4, sides=6)
        w.ear(side + "Ear", mirrored([(.22, -.10, .88), (.34, -.12, 1.09), (.55, -.12, 1.17), (.54, -.10, .95), (.45, -.06, .74)], sign), (0, .13, .02), "boar_fur", "boar_dark")
    path = [Vector((0, y, z)) for y, z in over(PELT, .30) if y > -.42]
    bristles = []
    for i, (a, b) in enumerate(zip(path, path[1:])):
        out = Vector((0, -(b - a).z, (b - a).y)).normalized() * (1 if (b - a).y > 0 else -1)
        out = out if out.dot(a - Vector((0, 0, .5))) > 0 else -out
        for t in ((.25, .75) if (b - a).length > .16 else (.5,)):
            bristles.append((a.lerp(b, t) - out * .02, out * .17 + (b - a).normalized() * .13, .13, .20))
    w.tufts("Bristles", bristles, "boar_dark")


def scarred_bear(w):
    # A leather patch is let into the brow on the side of the torn ear.
    head, slices = w.beast("Bear", PELT_HEMS, [
        (-.46, [(.38, .58), (.425, .66), (.405, .775), (.300, .870), (.150, .925), (0, .930)]),
        (-.55, [(.25, .575), (.290, .635), (.270, .715), (.190, .775), (.090, .810), (0, .815)]),
        (-.71, [(.165, .555), (.200, .605), (.190, .685), (.135, .735), (.062, .755), (0, .757)]),
        (-.80, [(.115, .565), (.145, .605), (.140, .670), (.100, .710), (.045, .728), (0, .730)])],
        lambda row, k: "bear_muzzle" if row > 8 else "brown_fur", PELT)
    w.eyes(head, (.155, -.545, .775), (.300, -.480, .835), .056, brow="boar_fur")
    w.loft("Nose", [(.75, .715, .080, .042), (.835, .705, .092, .058), (.868, .695, .054, .036)], lambda row, side: "black", sides=8)
    hide(w, "brown_fur", "boar_fur", ((.52, 9, 80, .17), (.34, 9, 70, .17), (.17, 10, 66, .17), (.02, 9, 66, .15)))
    w.ear("LeftEar", [(.22, .00, .88), (.24, -.03, 1.05), (.32, -.04, 1.15), (.43, -.04, 1.13), (.50, -.03, 1.00), (.47, .00, .72)], (0, .13, 0), "brown_fur", "boar_dark")
    w.ear("TornEar", [(-.22, .00, .88), (-.24, -.03, 1.06), (-.31, -.04, 1.13), (-.345, -.04, .97), (-.41, -.04, 1.05), (-.48, -.03, .97), (-.47, .00, .72)], (0, .11, 0), "brown_fur", "boar_dark")
    # One long healed cut runs from the torn ear over the brow, closed with leather thread.
    cut = [snap(head, p) for p in ((-.30, -.16, .95), (-.24, -.27, .95), (-.19, -.37, .92), (-.15, -.46, .90))]
    w.horn("Scar", ZONE, [p - n * .006 for p, n in cut], [.008, .024, .024, .008], ["bear_muzzle"] * 4, sides=6, crease=None)
    for i in range(3):
        (a, n), (b, _) = cut[i], cut[i + 1]
        middle, along = a.lerp(b, .5), (b - a).normalized()
        across = n.cross(along).normalized() * .055
        w.horn(f"Stitch{i}", ZONE, [middle - across - n * .008, middle + n * .022, middle + across - n * .008], [.010, .014, .010], ["dark_hide"] * 3, sides=5)
    for sign, side in sides():
        w.tufts(side + "Fang", [((sign * .11, -.76, .570), (0, 0, -.08), .05, .05)], "tooth")
        w.tufts(side + "Claws", [((sign * (.265 + .045 * k), -.455, -.205), (0, -.03, -.08), .035, .035) for k in range(3)], "horn_dark")


def ram_skull(w):
    w.cowl("Pelt", HOOD_RIM, PELT, "brown_fur", "boar_fur", jut=(0, 0, 0))
    hide(w, "brown_fur", "boar_fur", ((.74, 7, 104, .18), (.54, 9, 78, .18), (.34, 9, 68, .18), (.16, 9, 66, .17), (.02, 9, 66, .15)), legs=False)
    # The skull lies on the pelt like a mask, its eye sockets open to the sides.
    skull, _ = w.beast("Skull", [(.34, .90), (.18, .87), (.02, .83), (-.14, .79), (-.30, .74), (-.50, .66)], [
        (-.46, [(.325, .580), (.385, .640), (.365, .790), (.250, .900), (.120, .945), (0, .950)]),
        (-.64, [(.200, .560), (.250, .605), (.240, .740), (.165, .815), (.080, .845), (0, .850)]),
        (-.82, [(.110, .520), (.145, .550), (.140, .635), (.100, .690), (.048, .712), (0, .716)]),
        (-1.00, [(.070, .480), (.092, .500), (.088, .555), (.062, .588), (.030, .600), (0, .602)]),
        (-1.04, [(.045, .490), (.062, .503), (.060, .540), (.042, .565), (.020, .574), (0, .575)])],
        lambda row, k: "old_bone" if k in (0, 4) else "bone_mid", PELT + .065)
    for sign, side in sides():
        # Eye sockets sunk into the sides of the skull under the horns, each in a raised ring of bone.
        middle, out = snap(skull, (sign * .40, -.52, .725))
        ahead = (Vector((0, -1, -.25)) - out * out.dot(Vector((0, -1, -.25)))).normalized()
        high = ahead.cross(out).normalized()
        high = -high if high.z < 0 else high
        hexagon = lambda size, depth: [tuple(middle + out * depth + ahead * (size * 1.08 * cos(turn)) + high * (size * sin(turn))) for turn in (radians(60 * k + 30) for k in range(6))]
        w.carve(skull, side + "Hollow", [hexagon(.128, .08), hexagon(.116, .0), hexagon(.090, -.085), hexagon(.055, -.115)], "socket")
        orbit = [snap(skull, p) for p in hexagon(.140, 0)]
        rim = [[tuple(p + n * a + (p - middle).normalized() * b) for a, b in ((-.03, .030), (.022, .012), (.026, -.012), (-.03, -.020))] for p, n in orbit]
        n = len(rim)
        w.mesh(side + "Orbit", ZONE, [p for ring in rim for p in ring], [(k * 4 + c, k * 4 + (c + 1) % 4, (k + 1) % n * 4 + (c + 1) % 4, (k + 1) % n * 4 + c) for k in range(n) for c in range(4)], ["bone_mid"] * 4 * n, crease=40)
        # The nose opens in two long hollows beside its ridge.
        nose = [(.030, -1.02, .625), (.078, -1.03, .60), (.080, -.90, .69), (.030, -.80, .755)]
        w.carve(skull, side + "Nostril", [mirrored(nose, sign), mirrored([(x * .98 + .001, y + .01, z - .10) for x, y, z in nose], sign)], "socket")
        # A horn grows sideways out of a stump on the brow, curls down behind the socket and forward again.
        curl = [Vector(p) for p in ((.17, -.16, .84), (.33, -.15, .93), (.49, -.11, .99), (.65, -.03, .98), (.77, .07, .88), (.83, .14, .72), (.83, .14, .55), (.80, .05, .42), (.79, -.09, .37), (.81, -.21, .42), (.86, -.28, .53))]
        path, radii, slots = [], [], []
        for k in range(len(curl) - 1):
            a, b, c, d = curl[max(k - 1, 0)], curl[k], curl[k + 1], curl[min(k + 2, len(curl) - 1)]
            for s in (0, .46, .54):
                share = (k + s) / (len(curl) - 1)
                path.append((b * 2 + (c - a) * s + (a * 2 - b * 5 + c * 4 - d) * s ** 2 + (b * 3 - a - c * 3 + d) * s ** 3) / 2)
                radii.append((.150 - .118 * share ** 1.25) * (.93 if s == .46 else 1))
                slots.append("horn_dark" if s == .46 and k else "horn")
        w.horn(side + "RamHorn", ZONE, mirrored([*path, curl[-1]], sign), [*radii, .008], [*slots, "horn"], sides=8, crease=None)
        w.horn(side + "Stump", ZONE, mirrored([(.12, -.16, .82), (.27, -.155, .895), (.36, -.145, .945), (.40, -.135, .960)], sign), [.215, .200, .178, .150], ["bone_mid"] * 4, sides=8, crease=None)
        w.tufts(side + "Teeth", [((sign * (.15 - .025 * k), -.72 - .07 * k, .530 - .022 * k), (0, 0, -.05), .055, .045) for k in range(3)], "bone")


# --- Hoods -----------------------------------------------------------------------------------------------------------

CLOTH = .045


def shoulder_cape(w, name, color, edge, low, wide=0, rag=0, start=14, columns=26, lining="black"):
    """The part of a hood that lies on the shoulders and closes under the chin."""
    w.drape(name, color, edge, low, wide, rag, start, columns, lining)


def antler_hood(w):
    w.cowl("Hood", HOOD_RIM, CLOTH, "forest", "pine_edge", peak=((.05, .88, .425), (.11, .99, .32), (.21, 1.08, .175), (.31, 1.14, .02)))
    shoulder_cape(w, "Collar", "forest", "pine_edge", -.24)
    stitch = ["dark_hide", "dark_hide", "rope", "dark_hide"]
    w.arc("Headband", 0, 360, .665, .765, fit(.665, CLOTH) + .018, .022, stitch, steps=36, radius_high=fit(.765, CLOTH) + .018)
    for sign, side in sides():
        w.horn(side + "Mount", ZONE, mirrored([(.38, -.10, .74), (.50, -.12, .775), (.545, -.125, .79)], sign), [.110, .100, .070], ["dark_hide"] * 3, sides=8)
        beam = [(.47, -.115, .77), (.63, -.09, .87), (.74, .00, 1.04), (.755, .08, 1.24), (.69, .12, 1.46), (.64, .12, 1.58)]
        w.horn(side + "Beam", ZONE, mirrored(beam, sign), [.070, .064, .057, .050, .032, .008], ["antler"] * 5 + ["tooth"], sides=6)
        for k, (path, thick) in enumerate((([(.61, -.10, .855), (.67, -.27, .92), (.67, -.37, 1.08)], .048), ([(.74, .01, 1.06), (.90, -.04, 1.18), (.95, -.06, 1.36)], .046),
                                           ([(.745, .08, 1.25), (.85, .17, 1.37), (.87, .21, 1.50)], .038))):
            w.horn(f"{side}Tine{k}", ZONE, mirrored(path, sign), [thick, thick * .8, .008], ["antler", "antler", "tooth"], sides=5)


def ragged_hood(w):
    # Long tatters hang from the edge around the face.
    n = 28
    tears = {0: .15, 1: .02, 2: .13, 3: .00, 4: .15, 5: .02, 6: .12, 7: .00, 8: .08, 9: .01, 10: .07, 11: .00, 12: .05, 13: .01, 14: .06}
    uneven = {n - 1: .10, n - 2: .00, n - 3: .16, n - 4: .03, n - 5: .10, n - 6: .00}
    rim = [z + .07 * max(0, 1 - i / 6) for i, z in enumerate(smooth_rim(n))]
    stain = {(1, 4), (2, 4), (2, 5), (1, 17), (2, 17), (2, 18), (3, 9), (1, 23), (2, 23), (3, 13)}
    w.cowl("Hood", rim, CLOTH, lambda row, side: "stain" if (row, side) in stain else "rag", "stain", lining="stain",
           jag=lambda side: uneven.get(side, tears[min(side, n - side)]), trim=.02, lip=.006, jut=(.05, .05, .045, .035, .025, .015),
           peak=((.04, .88, .425), (.10, .99, .33), (.22, 1.06, .20), (.35, 1.05, .12), (.44, .97, .075), (.46, .87, .012)))
    strips = ((-60, .30, .20), (-47, .50, .16), (-35, .62, .22), (-22, .70, .13), (-9, .74, .20), (5, .74, .11), (17, .72, .19), (31, .65, .13), (43, .54, .22), (57, .34, .17))
    w.tufts("Tatters", [(around(a, fit(z, CLOTH) + .015, z), Vector((.02 if i % 2 else -.02, -.02, -long)), .15, .035) for i, (a, z, long) in enumerate(strips)], "rag")
    shoulder_cape(w, "LowerRags", "stain", "stain", -.30, .02, rag=.075, start=30, columns=30)
    shoulder_cape(w, "UpperRags", "rag", "rag", -.17, .015, rag=.055, start=16, columns=22)


def liripipe_hood(w):
    # The crown runs on into the long tail that gives the hood its name.
    w.cowl("Hood", HOOD_RIM, CLOTH, "russet", "russet_edge", trim=.06, seam="russet_edge",
           peak=((.04, .88, .43), (.10, 1.00, .36), (.22, 1.08, .26), (.37, 1.08, .19), (.51, .98, .155), (.595, .80, .130), (.63, .58, .110), (.63, .36, .088), (.64, .16, .062), (.67, .02, .010)))
    shoulder_cape(w, "ShoulderCape", "russet", "russet_edge", -.27, .01, rag=.022, start=12)


def winter_hood(w):
    # The cap's own edge runs down into the flaps over the ears, trimmed all around with the same fur.
    w.cowl("Cap", [.68, .67, .63, .52, .26, -.02, -.10, -.06, .12, .17, .17, .17, .17], CLOTH, "hide", "cream_fur", lining="cream_fur", trim=.085, lip=.030, jut=(.02, .02, .01))
    w.strip("Seam", over(CLOTH, .30)[2:], .06, .016, "dark_hide")
    for sign, side in sides():
        w.arc(side + "Seam", sign * 72, sign * 112, .30, .335, fit(.32, CLOTH) + .004, .012, "dark_hide", steps=4)
    path = [around(a, r, z) for a, r, z in ((-34, .405, -.04), (-47, .460, .08), (-55, .490, .24), (-53, .505, .42), (-40, .515, .57), (-21, .525, .66), (0, .530, .69),
                                          (21, .525, .66), (40, .515, .57), (53, .505, .42), (55, .490, .24), (47, .460, .08), (34, .405, -.04))]
    n = len(path)
    w.horn("FurRim", ZONE, path, [.05] + [.085 if i % 2 else .102 for i in range(n - 2)] + [.05], ["cream_fur"] * n, sides=7, crease=None)
    locks = []
    for i in range(n - 1):
        for k, at in enumerate((.1, .6)):
            p = path[i].lerp(path[i + 1], at)
            away = Vector((p.x, 0, p.z - .30)).normalized()
            for forward in (-.30,):
                turn = (away + Vector((0, forward, 0))).normalized()
                locks.append((p + turn * .035, turn * (.12 if k else .08) + Vector((0, 0, -.04)), .27, .17))
    w.tufts("RimLocks", locks, "cream_fur")


def ash_wrap(w):
    """A traveler's hood with a folded kerchief pulled up over the nose, its point on the chest and its knot behind."""
    w.cowl("Hood", HOOD_RIM, CLOTH, "worn_brown", "worn_brown", trim=.04, jut=(.05, .04, .015), peak=((.03, .86, .44), (.08, .95, .37), (.16, 1.00, .24), (.25, .99, .10), (.29, .96, .02)))
    n = 24
    angles = [-180 + 360 * i / n for i in range(n + 1)]
    point = lambda a, power: max(0, 1 - abs(a) / 112) ** power
    for name, slot, edge, rows in (
            ("Mask", "wool", "wool", ((.27, .512, .00, 1), (.16, .485, .02, 1), (.05, .435, .05, 1), (-.02, .400, .08, 1))),
            ("Fold", "taupe", "taupe", ((.09, .475, .08, 1), (.03, .485, .12, 1.2), (-.06, .475, .20, 1.4), (-.13, .470, .27, 1.6)))):
        cloth = [[tuple(around(a, r + .045 * point(a, 1), z - drop * point(a, power))) for a in angles] for z, r, drop, power in rows]
        w.lined_cloth(name, cloth, [slot, slot, edge], None, "worn_brown", thickness=.045, zone=ZONE)
    w.horn("Knot", ZONE, [(-.09, .47, .01), (0, .535, .00), (.09, .47, .01)], [.045, .085, .045], ["taupe"] * 3, sides=7)
    for sign, side in sides():
        w.leaves(side + "End", [((sign * .03, .52, .00), (sign * .17, .56, -.27 + .05 * sign), (0, 1, .2), .24)], "taupe", blunt=True)


def leaf_hood(w):
    """A hood of great leaves that wrap over one another and part around the face, their tips standing over the brow."""
    w.cowl("Hood", HOOD_RIM, CLOTH, "forest", "forest", jut=(.03, .03, .01))
    # Each leaf follows the head up from the shoulder, then leaves the crown for its own tip.
    lay = ((180, .66, "moss_leaf", (0, -.02, 1.32), .000), (128, .60, "forest", (.17, -.26, 1.30), .035), (232, .60, "forest", (-.17, -.26, 1.30), .035),
           (82, .56, "moss_leaf", (.33, -.46, 1.20), .070), (278, .56, "moss_leaf", (-.33, -.46, 1.20), .070))
    for i, (turn, wide, slot, tip, layer) in enumerate(lay):
        rows = []
        spread = lambda t, r, half, z: around(turn + degrees(half * t / r), r + .035 * (1 - abs(t)), z)
        for z, share in ((-.06, .66), (.10, .84), (.30, .96), (.52, 1), (.72, .95)):
            radius = fit(z, CLOTH) + .030 + layer
            rows.append([tuple(spread(t, radius, wide * share / 2, z)) for t in (-1, -.5, 0, .5, 1)])
        shoulder, aim = [Vector(p) for p in rows[-1]], Vector(tip)
        for along, narrow in ((.30, .86), (.58, .62), (.82, .32), (1, .02)):
            middle = shoulder[2].lerp(aim, along)
            rows.append([tuple(middle + (p - shoulder[2]) * narrow) for p in shoulder])
        w.lined_cloth(f"Leaf{i}", list(reversed(rows)), [slot] * (len(rows) - 1), None, "pine", thickness=.05, zone=ZONE)
    # A fringe of small leaves hangs over the brow and a collar of them lies on the shoulders.
    w.leaves("Fringe", [(around(a, .47, .80), around(a * 1.1, .56, .60 - .05 * (i % 2)), around(a, 1, .3), .20) for i, a in enumerate((-46, -23, 0, 23, 46))], "pine")
    shoulder_cape(w, "Collar", "pine", "pine", -.18, start=24)
    for row, (count, start, top, end, slot) in enumerate(((13, 28, .42, 1.12, "pine"), (11, 34, .02, .66, "forest"))):
        w.shingles(f"Collar{row}", count, start, top, end, .24, slot)


def face_cloth(w, name, color, tip, start, top, rag=0, columns=18):
    """Cloth hung over the nose and mouth, `start` degrees to each side, down onto the chest."""
    angles = [-start + 2 * start * i / columns for i in range(columns + 1)]
    ahead = lambda a: cos(radians(a)) ** 2
    rows = [[tuple(around(a, r + bulge * ahead(a), z - drop * ahead(a) - (rag * (.2, 1, .45, .8)[i % 4] if z < -.1 else 0))) for i, a in enumerate(angles)]
            for z, r, bulge, drop in ((top, .500, .055, .0), (top - .12, .475, .075, .01), (.05, .425, .120, .02), (-.05, .385, .160, .03), (-.14, .400, .125, .06))]
    w.lined_cloth(name, rows, [color, color, color, tip], None, "black", thickness=.045, zone=ZONE)


def serpent_hood(w):
    """The hide of a sea serpent worn as a hood: scales down the back, its spines swept back over the crown and its teeth
    left along the brow."""
    w.cowl("Hide", HOOD_RIM, CLOTH, lambda row, side: "serpent_deep" if side in (0, 1, 15) else "serpent", "serpent_deep", trim=.05, jut=(.09, .07, .03, .01),
           peak=((.03, .88, .43), (.09, .98, .33), (.18, 1.02, .20), (.27, 1.01, .02)))
    shoulder_cape(w, "Mantle", "serpent_deep", "serpent_deep", -.24, start=20)
    for row, (count, start, top, end) in enumerate(((11, 30, .50, 1.14), (9, 40, .10, .74))):
        w.shingles(f"Shoulders{row}", count, start, top, end, .32, "serpent" if row else "serpent_deep")
    for row, (z, count, start) in enumerate(((.16, 8, 78), (.34, 7, 84), (.52, 8, 78), (.70, 7, 84))):
        angles = [start + (360 - 2 * start) * k / (count - 1) for k in range(count)]
        w.leaves(f"Scales{row}", [(around(a, fit(z, CLOTH) - .012, z), around(a, fit(z - .22, CLOTH) + .040, z - .23), around(a, 1, .2), .27) for a in angles], "serpent_deep" if row % 2 else "serpent")
    for i, (y, z, long, rise) in enumerate(((-.34, .84, .20, .75), (-.18, .95, .30, .70), (.00, 1.00, .38, .60), (.18, 1.01, .40, .42), (.34, .90, .36, .22), (.46, .70, .30, .02), (.49, .48, .22, -.15))):
        back = Vector((0, 1, rise)).normalized()
        base = Vector((0, y, z)) - back * .08
        w.horn(f"Spine{i}", ZONE, [base, base + back * (long * .5) + Vector((0, 0, .015)), base + back * long + Vector((0, 0, -.01)), base + back * (long * 1.25) + Vector((0, 0, -.05))],
               [.052, .042, .024, .004], ["old_bone", "horn", "bone_mid", "bone_mid"], sides=5)
    for sign, side in sides():
        for k, (z, long) in enumerate(((.60, .30), (.44, .24))):
            root = around(sign * 84, fit(z, CLOTH) - .03, z)
            w.horn(f"{side}Barb{k}", ZONE, [root, root + Vector((sign * .10, long * .40, .02)), root + Vector((sign * .13, long, -.01)), root + Vector((sign * .11, long * 1.35, -.06))],
                   [.045, .038, .022, .004], ["old_bone", "horn", "bone_mid", "bone_mid"], sides=5)
    teeth = []
    for a, z, long in ((-42, .565, .15), (-28, .63, .20), (-13, .655, .13), (13, .655, .13), (28, .63, .20), (42, .565, .15)):
        teeth.append((around(a, fit(z, CLOTH) + (.085 if abs(a) < 20 else .055), z), Vector((0, .02, -long)), .080, .07))
    w.tufts("Teeth", teeth, "tooth")
    face_cloth(w, "Veil", "coal_cloth", "coal_cloth", 70, .30, rag=.07)


def thorn_cowl(w):
    """A blood-dark cowl over an iron half-mask, bound in black briar."""
    w.cowl("Cowl", HOOD_RIM, CLOTH, "blood_cloth", "black", trim=.04, jut=(.13, .10, .05, .02), seam="black",
           peak=((.05, .87, .43), (.15, .97, .35), (.29, 1.03, .24), (.45, 1.02, .13), (.60, .95, .012)))
    shoulder_cape(w, "Mantle", "blood_cloth", "black", -.29, .01, rag=.05, start=16, columns=30)
    # The mask is one keeled sheet with breathing slits cut into it.
    angles = [-66, -43, -34, -25, -16, -7, 7, 16, 25, 34, 43, 66]
    rings = []
    for z, r, keel in ((.385, .485, .055), (.29, .490, .085), (.10, .470, .080), (-.03, .420, .090), (-.11, .370, .080)):
        out = [around(a, r + keel * max(0, 1 - abs(a) / 48), z + (.05 * (abs(a) / 66) ** 2 if z > .3 else 0)) for a in angles]
        rings.append([tuple(p) for p in out] + [tuple(p + around(a, -.045, 0)) for p, a in reversed(list(zip(out, angles)))])
    w.bands("Mask", ZONE, rings, ["iron"] * len(rings), crease=24, sockets={(1, side): ("black", .035, .16) for side in (2, 4, 6, 8)})
    w.tufts("Rivets", [(around(a, .500, z), around(a, .022, 0), .05, .05) for a in (-57, 57) for z in (.34, .16)], "dull")
    stem = lambda turns, z0, z1, out, steps=18: [around(turns[0] + (turns[1] - turns[0]) * k / steps, fit(z0 + (z1 - z0) * (k / steps) ** 1.2, CLOTH) + out + .012 * (k % 2), z0 + (z1 - z0) * (k / steps) ** 1.2) for k in range(steps + 1)]
    for index, path in enumerate((stem((62, 262), .10, .66, .030), stem((298, 112), .16, .78, .045), [lay(a, .62 + .10 * (k % 2), -.28) + Vector((0, 0, .045)) for k, a in enumerate(range(24, 340, 17))])):
        n = len(path)
        w.horn(f"Briar{index}", ZONE, path, [.014] + [.034 if k % 3 else .042 for k in range(n - 2)] + [.006], ["briar"] * n, sides=6, crease=None)
        thorns = []
        for k in range(1, n - 1):
            along = (path[k + 1] - path[k - 1]).normalized()
            away = Vector((path[k].x, path[k].y, .15 if k % 2 else -.10)).normalized()
            thorns.append((path[k] + away * .015, away * (.15 if k % 3 == 1 else .10) + along * .07, .055, .055))
        w.tufts(f"Thorns{index}", thorns, "briar_tip")


def eclipse_hood(w):
    """A deep black hood before a high standing collar lined in dark red."""
    rim = smooth_rim(16)
    rim[0], rim[1] = .60, .64
    w.cowl("Hood", rim, CLOTH, "black", "gold", trim=.035, jut=(.15, .11, .05, .02), peak=((.04, .88, .43), (.09, .99, .33), (.17, 1.07, .18), (.24, 1.12, .02)))
    w.arc("Coif", -38, 38, .60, .69, .475, .02, "wine", steps=10, radius_high=.455)
    shoulder_cape(w, "Mantle", "black", "gold", -.25, start=3)
    n = 24
    angles = [68 + (360 - 136) * i / n for i in range(n + 1)]
    points = lambda i: .20 * (1 - abs(i % 6 - 3) / 3)
    rows = []
    for z, r, share in ((-.01, .39, 0), (.16, .52, 0), (.40, .65, .30), (.54, .72, .85), (.58, .74, 1)):
        rows.append([tuple(around(a, r + .03 * share, z + share * (points(i) if 3 <= i <= n - 3 else 0))) for i, a in enumerate(angles)])
    w.lined_cloth("Collar", list(reversed(rows)), ["gold", "coal_cloth", "coal_cloth", "coal_cloth"], None, "wine", thickness=.05, zone=ZONE)
    moon = [(x * .17, -.430, -.045 + y * .17) for x, y in MOON]
    w.plate("Clasp", moon, (0, -.035, 0), "gold")


# --- Helmets ---------------------------------------------------------------------------------------------------------

STEEL = .058


def rusty_kettle(w):
    w.cowl("Coif", [.60, .56, .30, .04, -.04, -.05, -.05, -.05, -.05], .035, "tan_quilt", "taupe", jut=(0, 0, 0))
    shoulder_cape(w, "Aventail", "tan_quilt", "taupe", -.18)
    n = 14
    wobble = ((.02, -.01), (.00, .01), (-.02, .02), (.03, -.04), (.02, -.03), (0, .02), (.02, .00), (-.01, .02), (.02, -.02), (-.05, .04), (.0, .02), (.02, -.02), (0, 0), (-.02, .02))
    brim = lambda side: wobble[side]
    dents = {4: (-.045, -.02), 5: (-.055, -.02), 11: (-.03, 0)}
    dent = lambda side: dents.get(side, (0, 0))
    rust = lambda *at: ["rust_iron" if side in at else "worn_iron" for side in range(n)]
    r = fit(.70, STEEL)
    lathe_hat(w, "Kettle", ZONE, [(.640, r - .05), (.535, .775, brim), (.558, .790, brim), (.635, .590), (.668, r + .012), (.675, r + .028), (.755, r + .024), (.762, r), (.88, .465, dent),
                                  (.985, .375, dent), (1.06, .225), (1.09, .04)],
              ["black", "worn_iron", rust(2, 3, 9, 10), rust(3, 9), "worn_iron", "rust_iron", "rust_iron", rust(4, 11, 12), rust(4, 5, 12), rust(5), "worn_iron", "worn_iron"], sides=n)
    w.strip("Ridge", [(-r, .755), (-.468, .88), (-.378, .985), (-.228, 1.06), (0, 1.092), (.228, 1.06), (.378, .985), (.468, .88), (r, .755)], .13, .026, "rust_iron")
    w.rivets("Rivets", [(a, r + .024, .715) for a in range(20, 360, 40)], "bright", .055)


def crowned_helm(w):
    n, rings = 12, []
    # Twelve flat sides that meet in a keel at the front.
    for z, r in ((.02, .40), (-.03, .455), (-.02, .485), (.20, .530), (.365, .543), (.465, .548), (.62, .545), (.90, .490), (.975, .470), (.985, .430)):
        rings.append([tuple(around(360 * i / n, r + (.055 if i == 0 else 0), z)) for i in range(n)])
    slits = {(4, side): ("black", .07, .10) for side in (0, 1, 10, 11)} | {(3, side): ("black", .05, .34) for side in (0, 1, 10, 11)}
    w.bands("Barrel", ZONE, rings, ["black", "steel"] + ["dull"] * 8, crease=20, sockets=slits)
    front = lambda z: -(fit_rows(z, ((-.02, .540), (.20, .585), (.465, .603), (.62, .600), (.90, .545))) + .004)
    line = (.02, .20, .465, .62, .84)
    bar = ((.02, .085), (.09, .05), (.20, .05), (.465, .05), (.62, .05), (.77, .05), (.84, .085))
    w.plate("CrossBar", [(-half, front(z), z) for z, half in bar] + [(half, front(z), z) for z, half in reversed(bar)], (0, -.034, 0), "bronze")
    for name, low, high in (("BrowBar", .468, .540), ("CheekBar", .285, .355)):
        for sign, side in sides():
            corners = [around(a * sign, r, 0) for a, r in ((0, .606), (30, .556), (56, .546))]
            w.bands(side + name, ZONE, [[tuple(p * k + UP * z) for k, z in ((.99, low), (1.055, low), (1.055, high), (.99, high))] for p in corners], ["bronze"] * 3, crease=20)
    for sign, side in sides():
        w.plate(side + "FleurPost", [tuple(around(sign * a, .548, z)) for a, z in ((52, .262), (59, .262), (60, .355), (69, .412), (60, .470), (59, .562), (52, .562))], around(sign * 56, .030, 0), "bronze")
    w.ring("CrownBand", .925, .497, .022, ["bronze"], sides=12, section=6, tall=2.0)
    for i in range(8):
        a = 45 * i + 22.5
        w.plate(f"CrownPoint{i}", [tuple(around(a + da, r, z)) for da, r, z in ((-11, .500, .95), (11, .500, .95), (10, .505, 1.03), (4, .508, 1.045), (0, .512, 1.10), (-4, .508, 1.045), (-10, .505, 1.03))],
                around(a, -.034, 0), "bronze")
    w.rivets("Rivets", [(a, r, z) for a in (75, 105, 255, 285) for z, r in ((.10, .505), (.30, .533), (.54, .542), (.74, .518))], "bright", .045)


def fit_rows(at, rows):
    """The value at a height between rising `(height, value)` rows."""
    for (low, near), (high, far) in zip(rows, rows[1:]):
        if at <= high:
            return near + (far - near) * max(0, at - low) / (high - low)
    return rows[-1][1]


def pointed_visor(w):
    w.cowl("Bowl", [.58, .58, .56, .42, .02, -.05, -.06, -.07, -.07], STEEL, "steel", "dull", jut=(0, 0, 0),
           peak=((.01, .89, .405), (.02, .99, .29), (.05, 1.06, .14), (.07, 1.085, .02)))
    # The visor hangs from pivots at the temples: a brow lip, the sight right under it, then a snout drawn out to a point.
    # Each ring runs from the ridge down the hero's right, under the chin and back up.
    def ring(top, brow, side, jaw, chin):
        half = [top, brow, side, jaw, chin]
        return [(-x, y, z) for x, y, z in half] + [(x, y, z) for x, y, z in reversed(half[1:-1])]

    rings = [
        ring((0, -.500, .615), (.340, -.385, .600), (.520, -.060, .500), (.485, -.060, .060), (0, -.330, -.060)),
        ring((0, -.590, .600), (.375, -.435, .580), (.545, -.100, .480), (.500, -.110, .040), (0, -.400, -.080)),
        ring((0, -.605, .565), (.385, -.440, .548), (.546, -.120, .460), (.502, -.130, .036), (0, -.415, -.082)),
        ring((0, -.625, .490), (.375, -.452, .470), (.535, -.160, .400), (.490, -.170, .030), (0, -.450, -.085)),
        ring((0, -.730, .405), (.265, -.590, .360), (.390, -.400, .270), (.350, -.390, .020), (0, -.560, -.075)),
        ring((0, -.850, .300), (.140, -.760, .245), (.205, -.650, .165), (.180, -.640, .040), (0, -.710, -.030)),
        ring((0, -.985, .150), (.016, -.980, .142), (.020, -.975, .130), (.016, -.975, .118), (0, -.980, .110)),
    ]
    holes = {(2, 0): ("black", .06, .10), (2, 7): ("black", .06, .10)}
    for row in (3, 4):
        for side in (0, 7, 1, 6):
            holes[row, side] = ("black", .035, .66)
    w.bands("Visor", ZONE, rings, ["dull", "dull", "steel", "steel", "steel", "steel", "steel"], crease=14, sockets=holes)
    w.arc("BrowBand", -88, 88, .590, .675, fit(.590, STEEL) + .012, .022, "dull", steps=8, radius_high=fit(.675, STEEL) + .012)
    for sign, side in sides():
        w.horn(side + "Pivot", ZONE, mirrored([(.50, -.055, .525), (.572, -.055, .525), (.590, -.055, .525)], sign), [.075, .070, .040], ["bright"] * 3, sides=6)
    w.arc("NeckStrap", 100, 260, -.02, .06, fit(.0, STEEL) + .016, .018, "red_hide", steps=8, radius_high=fit(.06, STEEL) + .016)
    w.horn("PlumeSocket", ZONE, [(0, .06, 1.02), (0, .115, 1.15)], [.070, .052], ["silver", "silver"], sides=6)
    # One broad brush of feathers that parts toward its end.
    for i, x in enumerate((-.09, 0, .09)):
        w.horn(f"Feather{i}", ZONE, [(x * .15, .10, 1.12), (x * .7, .175, 1.29), (x * 1.2, .32, 1.40), (x * 1.6, .50, 1.38 - abs(x) * .4), (x * 2.0, .66, 1.24 - abs(x))],
               [.040, .075, .095, .085, .010], ["plume_red"] * 5, sides=6, crease=None)


def open_face(w, metal, trim, nasal):
    """A bowl with cheek guards that leave the eyes and a gap down the middle open, and a bar over the nose."""
    w.cowl("Bowl", [.545, .545, .545, .50, -.03, -.06, -.07, -.07, -.07], STEEL, metal, trim, jut=(0, 0, 0), trim=.06)
    r = lambda z: fit(z, STEEL)
    for sign, side in sides():
        # Cheek guards curve in from the ears under the eyes.
        rings = []
        for angle, low, high in ((92, -.03, .56), (70, -.05, .44), (48, -.07, .345), (30, -.06, .335), (21, -.03, .325)):
            at = around(sign * angle, 1, 0)
            out = .03 + (.03 if angle < 50 else 0)
            rings.append([tuple(at * (r(low) + d + out - .02) + UP * low) for d in (-.02, .018)] + [tuple(at * (r(high) + d + out - .02) + UP * high) for d in (.018, -.02)])
        w.bands(side + "Cheek", ZONE, rings, [metal, metal, metal, trim, trim], crease=20)
        w.arc(side + "CheekRim", sign * 68, sign * 21, .305, .355, r(.33) + .045, .022, trim, steps=4)
        w.arc(side + "FrontRim", sign * 27, sign * 20, -.035, .355, r(.0) + .062, .020, trim, steps=1, radius_high=r(.33) + .046)
    w.plate("Nasal", [(-.055, -r(.60) - .010, .60), (-.050, -.560, .42), (-.030, -.580, .255), (.030, -.580, .255), (.050, -.560, .42), (.055, -r(.60) - .010, .60)], (0, -.034, 0), nasal)


def horned_helm(w):
    open_face(w, "iron", "dull", "dull")
    r = lambda z: fit(z, STEEL)
    w.arc("BrowBand", 0, 360, .535, .635, r(.535) + .014, .022, "dull", steps=24, radius_high=r(.635) + .014)
    w.strip("Ridge", over(STEEL, .60), .12, .026, "dull")
    w.tufts("RidgeStuds", [((0, y, z), Vector((0, y * .12, .022)), .085, .085) for y, z in ((-.41, .895), (-.27, .975), (.0, 1.025), (.27, .975), (.41, .895))], "bright")
    w.rivets("Rivets", [(a, r(.585) + .036, .585) for a in (18, 48, 130, 155, 205, 230, 312, 342)], "bright", .055)
    for sign, side in sides():
        w.horn(side + "Socket", ZONE, mirrored([(.36, .00, .70), (.52, .00, .735), (.605, .00, .755), (.612, .00, .757), (.655, .00, .767)], sign), [.150, .143, .136, .162, .154], ["dull"] * 5, sides=8)
        w.tufts(side + "SocketStuds", [((sign * .632, .155 * cos(a), .762 + .155 * sin(a)), (0, .022 * cos(a), .022 * sin(a)), .05, .05) for a in (.6, 1.6, 2.6, 4.7)], "bright")
        w.horn(side + "Horn", ZONE, mirrored([(.60, .00, .755), (.775, -.01, .790), (.905, -.05, .895), (.960, -.10, 1.055), (.915, -.15, 1.235), (.830, -.17, 1.36)], sign),
               [.130, .126, .108, .082, .048, .006], ["horn_dark", "horn_dark", "horn_dark", "horn", "horn", "horn"], sides=8, crease=None)


def winged_helm(w):
    open_face(w, "steel", "bronze", "bronze")
    base = over(STEEL, .56)
    w.arc("BrowRim", -72, 72, .530, .585, fit(.53, STEEL) + .012, .022, "bronze", steps=8, radius_high=fit(.585, STEEL) + .012)
    # A comb rises over the crown, higher at the back.
    crest = []
    for i, (y, z) in enumerate(base):
        share = i / (len(base) - 1)
        up = Vector((y, z - .50)).normalized() * (.03 + .11 * sin(pi * min(1, share * 1.05)) ** .8)
        crest.append((y + up.x, z + up.y))
    w.plate("CrestBlade", [(-.028, y, z) for y, z in crest] + [(-.028, y * .97, z - .02) for y, z in reversed(base)], (.056, 0, 0), "steel")
    w.strip("CrestEdge", crest, .085, .022, "silver")
    for sign, side in sides():
        w.horn(side + "Boss", ZONE, mirrored([(.46, -.11, .56), (.565, -.11, .56), (.590, -.11, .56)], sign), [.095, .088, .05], ["bronze"] * 3, sides=6)
        for k in range(5):
            # The feathers fan from the boss, the longest nearly upright, each lying over the next one down.
            turn = radians(66 - 15 * k)
            length = 1.02 - .14 * k
            along, across = Vector((.26, cos(turn), sin(turn))).normalized(), Vector((0, -sin(turn), cos(turn)))
            root = Vector((.550 - .010 * k, -.11, .56))
            blade = [root - across * .055, root + along * length * .55 - across * .090, root + along * length * .86 - across * .070, root + along * length + across * .030,
                     root + along * length * .80 + across * .098, root + along * length * .4 + across * .085, root + across * .055]
            w.plate(f"{side}Feather{k}", mirrored([tuple(p) for p in blade], sign), (sign * -.034, 0, 0), "silver" if k % 2 == 0 else "steel")


# --- Hats ------------------------------------------------------------------------------------------------------------

def patched_hat(w):
    brim = lambda side: ((.02, .02), (-.03, -.03), (.04, -.05), (-.13, .00), (.04, -.03), (.02, .03), (-.02, -.02), (.04, -.07), (-.15, .01), (.04, -.04), (.00, .03), (.04, .02), (-.03, -.04), (.02, 0))[side]
    crumple = lambda side: (-.045, -.03) if side in (4, 5) else (.03, .01) if side in (9, 10) else (0, 0)
    spots = lambda *at: ["patch_olive" if side in at else "worn_brown" for side in range(14)]
    lathe_hat(w, "Hat", ZONE, [(.700, .455), (.615, .800, brim), (.645, .812, brim), (.705, .640), (.735, .505), (.83, .485), (.92, .465, crumple), (1.08, .385, crumple), (1.10, .370, crumple),
                               (1.27, .270, (-.01, .05)), (1.42, .185, (-.02, .13)), (1.45, .140, (-.03, .28)), (1.35, .098, (-.04, .45)), (1.22, .010, (-.06, .60))],
              ["black", "dark_hide", spots(6, 10), spots(10), "worn_brown", "worn_brown", spots(2, 3, 9), "worn_brown", spots(5, 11), "worn_brown", "worn_brown", "worn_brown", "worn_brown", "worn_brown"], sides=14)
    for k, z in enumerate((.775, .838)):
        w.ring(f"Rope{k}", z, .500 - .012 * k, .036, ["rope", "rope", "rope_dark"], sides=36, section=5, tilt=(.02 * (-1) ** k, 0))
    for x in (-1, 1):
        w.horn("RopeEnd", ZONE, [(.02, -.515, .81), (x * .07, -.59, .77), (x * .10, -.65, .69), (x * .13, -.72, .65)], [.032, .037, .033, .042], ["rope", "rope", "rope", "rope_dark"], sides=6)
    w.horn("Knot", ZONE, [(-.07, -.54, .81), (0, -.565, .82), (.07, -.54, .81)], [.036, .060, .036], ["rope_dark"] * 3, sides=6)


def crescent_hat(w):
    wave = lambda side: (0, (.02, -.02, -.05, -.02, .02, .04, .03, .00)[min(side, 14 - side)])
    weave = [("gold" if side % 2 else "midnight") for side in range(14)]
    lathe_hat(w, "Hat", ZONE, [(.700, .455), (.640, .700, wave), (.632, .765, wave), (.655, .768, wave), (.668, .720, wave), (.735, .505), (.742, .518), (.758, .518), (.825, .502), (.842, .502), (.845, .470),
                               (1.02, .375), (1.26, .258, (0, .03)), (1.50, .165, (0, .10)), (1.66, .112, (0, .22)), (1.70, .080, (0, .36)), (1.62, .050, (0, .47)), (1.52, .008, (0, .52))],
              ["black", "midnight", "gold", "gold", "royal_calm", "midnight", "gold", weave, "gold", *["royal_calm"] * 9], sides=14)
    c, s = cos(radians(20)), sin(radians(20))
    moon = []
    for x, y in MOON:
        x, y = (x * .8 - y * .6) * .38, (x * .6 + y * .8) * .38
        moon.append((x, -.520 + (y + .1) * s, .93 + y * c))
    w.plate("Crescent", moon, (0, .050, .02), "gold")
    stars = [(75, .425, .98, .13), (140, .335, 1.13, .12), (215, .375, 1.05, .13), (285, .310, 1.18, .11), (180, .215, 1.40, .10)]
    w.tufts("Stars", [(around(a, r, z) + Vector((0, max(0, z - 1.02) * .22, 0)), around(a, .025, .01), size, size) for a, r, z, size in stars], "gold")


def fire_turban(w):
    w.cowl("Cap", [.66, .63, .54, .40, .32, .30, .30, .30, .30], .035, "ember_dark", "ember_dark", jut=(0, 0, 0), peak=((.02, .87, .40), (.02, .97, .30), (.03, 1.02, .02)))
    for k, (z, r, thick, tilt, back, slot) in enumerate((
            (.56, .470, .070, (.20, .05), .01, "ember_red"), (.65, .465, .085, (.08, -.24), .015, "ember_dark"), (.75, .460, .100, (.02, .24), .015, "ember_red"),
            (.86, .400, .105, (-.05, -.24), .02, "ember_dark"), (.95, .290, .095, (-.02, .26), .03, "ember_red"), (1.02, .175, .085, (.05, -.24), .04, "ember_dark"))):
        w.ring(f"Wrap{k}", z, r, thick, [slot], tilt=tilt, back=back, sides=16, section=6, crease=30)
    w.loft("Knob", [(-.15, 1.05, .05, .03), (-.09, 1.06, .115, .075), (.02, 1.07, .115, .075), (.07, 1.05, .05, .03)], lambda row, side: "ember_red", sides=8, crease=30)
    # The brow plate is one bent sheet with a raised middle.
    r = .585
    rings = []
    for angle, low, high, out in ((-52, .63, .73, -.025), (-28, .59, .78, 0), (-9, .555, .84, .02), (0, .525, .885, .035), (9, .555, .84, .02), (28, .59, .78, 0), (52, .63, .73, -.025)):
        rings.append([tuple(around(angle, r + out - .06, low)), tuple(around(angle, r + out, low)), tuple(around(angle, r + out, high)), tuple(around(angle, r + out - .06, high))])
    w.bands("BrowPlate", ZONE, rings, ["bronze"] * 7, crease=14)
    w.tufts("BrowGem", [((0, -r - .030, .705), (0, -.045, .01), .13, .16)], "flame")
    w.rivets("Rivets", [(a, r - .012, .682) for a in (-42, 42)], "gold", .05)
    for sign, side in sides():
        for k, (x, y, low) in enumerate(((.425, .18, .02), (.29, .36, -.10))):
            w.lined_cloth(f"{side}Tail{k}", [[(sign * (x + dx * .12 * flare), y - dx * .10 + sway, z) for dx in (-.5, 0, .5)]
                                            for z, flare, sway in ((.56, .7, 0), (.36, 1, .05), (.16, 1.25, .06), (low, 1.5, .10))],
                          ["ember_dark", "ember_red", "ember_red"], None, "ember_dark", thickness=.10, zone=ZONE)


PIECES = {function.__name__: function for function in (
    wolf_pelt, ram_skull, boar_pelt, scarred_bear, antler_hood, ragged_hood, liripipe_hood, winter_hood,
    ash_wrap, leaf_hood, serpent_hood, thorn_cowl, eclipse_hood,
    rusty_kettle, crowned_helm, pointed_visor, horned_helm, winged_helm, patched_hat, crescent_hat, fire_turban)}


def stage(output, names):
    """Model each piece and write it with the material of every palette cell it draws."""
    for name in names:
        swatches = Swatches()
        piece = Headgear(load_rig("barbarian"), swatches, [ZONE])
        PIECES[name](piece)
        parts = piece.parts[ZONE]
        print("HEAD", name, sum(len(p.vertices) - 2 for part in parts for p in part.data.polygons), "triangles")
        export(parts, output / (name + ".glb"), name)
        export(parts, output / (name + "_display.glb"), name + "Display", ground=True)
        (output / (name + ".json")).write_text(json.dumps(swatches.palette.kinds))


if __name__ == "__main__":
    job = json.loads(Path(sys.argv[-1]).read_text())
    stage(Path(job["output"]), job["names"])
