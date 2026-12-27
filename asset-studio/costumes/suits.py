"""Ordinary body armor from the picked concepts: robes, light armor, war harnesses and plate, each with shoulders and a
hem of its own.

Every suit is built on the measured body (`GIRTH`), so cloth lies a few centimeters off it and plate just over the cloth.
Shoulder pieces stay clear of the head and below a hood's cape (`headgear.lay`). x is the hero's left, front -y."""

from contextlib import contextmanager
import json
from math import cos, pi, radians, sin
from pathlib import Path
import sys

from mathutils import Matrix, Vector


sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

from blender.robes import SKIRT_CHAINS, around, border, carried, cuffs, drawn, flat_drawn, rune, stole, woven_coat
from blender.wearable import export, export_display, load_rig, outline, rigid
from core.cloth import Drape
from costumes.armor_grades import Piece
from costumes.grade_styles import BLOT
from costumes.headgear import ZONE, Headgear, Swatches, lay, mirrored, sides

# The bare torso, the same on all four heroes: height, then the radius every 30 degrees from the front to the back.
GIRTH = (
    (.36, (.270, .285, .300, .290, .295, .280, .265)), (.50, (.290, .310, .330, .315, .325, .300, .280)),
    (.60, (.300, .330, .350, .335, .345, .320, .290)), (.80, (.300, .330, .350, .340, .350, .320, .290)),
    (1.00, (.310, .340, .360, .345, .350, .312, .282)), (1.10, (.300, .330, .360, .350, .350, .310, .280)),
    (1.16, (.235, .250, .280, .275, .272, .240, .222)), (1.20, (.192, .202, .222, .222, .220, .200, .182)),
    (1.26, (.175, .180, .185, .185, .185, .180, .175)))
NECK = 1.2414
ARM = 1.1068
HEX = [(sin(pi * k / 3) * .5, cos(pi * k / 3) * .5) for k in range(6)]
SCALE = ((-.5, .5), (.5, .5), (.5, -.10), (0, -.62), (-.5, -.10))
TILE = ((-.5, .5), (.5, .5), (.5, -.5), (-.5, -.5))
# The closed shells under the capes and scales, by how far out they lie; the pickup model is hollow.
SHELLS = ({"Shirt"}, {"Backing", "CoatFront", "Vest", "Jerkin", "Mail", "Hide", "Breastplate"}, {"Gorget"})
TEARS = (1, -.5, .7, -1, .3, -.8)


def girth(angle, height):
    """The radius of the bare torso at an angle and height."""
    turn = abs((angle + 180) % 360 - 180) / 30
    side = min(int(turn), 5)
    height = min(max(height, GIRTH[0][0]), GIRTH[-1][0])
    for (low, near), (high, far) in zip(GIRTH, GIRTH[1:]):
        if height <= high:
            up = (height - low) / (high - low)
            a, b = (row[side] + (row[side + 1] - row[side]) * (turn - side) for row in (near, far))
            return a + (b - a) * up


def at(angle, height, gap):
    """A place `gap` off the torso. Below the hips it keeps their girth, for skirts."""
    return around(angle, girth(angle, max(height, .50)) + gap, height)


def shoulder(angle, share, low=-.24, wide=0, lift=0):
    """`headgear.lay` for a suit's own cape: just below the cape of a hood."""
    return lay(angle, share, low, wide) + Vector((0, 0, NECK - .030 + lift))


def carry(point):
    """The torso's skin: hips, spine and chest by height, and the thighs under a skirt."""
    x, _, z = point
    if z >= .95:
        return rigid("chest")
    if z >= .75:
        return [("spine", (.95 - z) / .20), ("chest", (z - .75) / .20)]
    if z >= .62:
        return rigid("spine")
    if z >= .52:
        return [("hips", (.62 - z) / .10), ("spine", (z - .52) / .10)]
    follow = .25 * min(1, abs(x) / .30) * min(1, (.52 - z) / .20)
    return [("hips", 1 - follow), ("upperleg.l" if x >= 0 else "upperleg.r", follow)]


def arm(point):
    x, side = abs(point[0]), ".l" if point[0] >= 0 else ".r"
    share = min(max((x - .41) / .09, 0), 1)
    return rigid("hand" + side) if x > .77 else [("upperarm" + side, 1 - share), ("lowerarm" + side, share)]


def leg(point):
    side, share = ".l" if point[0] >= 0 else ".r", min(max((.335 - point[2]) / .085, 0), 1)
    return [("upperleg" + side, 1 - share), ("lowerleg" + side, share)]


class Suit(Headgear):
    """Shapes that several suits share. `on` sets the skin and region of the parts made inside it."""

    def __init__(self, rig, swatches):
        super().__init__(rig, swatches, ["Torso", "Limbs"])
        self.skin, self.region, self.skirt_skin = carry, "Torso", None

    @contextmanager
    def on(self, skin, region="Torso"):
        before = self.skin, self.region
        self.skin, self.region = (lambda point: rigid(skin)) if isinstance(skin, str) else skin, region
        yield
        self.skin, self.region = before

    def mesh(self, name, zone, vertices, faces, slots, weights=None, crease=None):
        return super().mesh(name, self.region if zone == ZONE else zone, vertices, faces, slots,
                            weights or [self.skin(vertex) for vertex in vertices], crease)

    # Torso

    def wrap(self, name, rows, slots, count=18, keel=0, crease=34):
        """Closed cloth or plate around the torso along `(height, gap)` rows; `keel` draws its front out to an edge."""
        slots = [slots] * len(rows) if isinstance(slots, str) else slots
        rings = []
        for height, gap in rows:
            ring = []
            for side in range(count):
                angle = 360 * side / count
                front = max(0, 1 - abs((angle + 180) % 360 - 180) / 50)
                ring.append(tuple(at(angle, height, gap + keel * front)))
            rings.append(ring)
        return self.bands(name, ZONE, rings, slots, crease=crease)

    def shirt(self, color, collar=None):
        self.wrap("Shirt", [(.37, .016), (.52, .026), (.75, .032), (1.00, .034), (1.10, .034), (1.16, .036), (1.205, .032), (1.240, .020)],
                  [color] * 6 + [collar or color] * 2)

    def girdle(self, leather, buckle, low=.555, high=.635, gap=.060):
        """A belt with a framed buckle."""
        self.wrap("Belt", [(low - .006, gap - .035), (low, gap), (high, gap), (high + .006, gap - .035)], leather)
        middle, tall = (low + high) / 2, (high - low) / 2 + .016
        y = -girth(0, middle) - gap
        self.relief("Buckle", ZONE, [(-.085, y, middle + tall), (.085, y, middle + tall), (.085, y, middle - tall), (-.085, y, middle - tall)],
                    leather, None, buckle, inset=.36, wall=.028)

    def badge(self, name, angle, height, gap, shape, size, slot, edge=None, thick=.030, inset=.20, tilt=0, tall=1):
        """A small plate on the body with the outline `shape`, in units, facing outward."""
        return self.tiles(name, [(angle, height, gap, size, size * tall)], shape, slot, edge, thick, inset, tilt)

    def tiles(self, name, spots, shape, slot, edge=None, thick=.022, inset=.16, tilt=0, place=at):
        """Separate plates on a surface at `(angle, height, gap, width, tallness)`; `slot` may be a function of the index and
        `tilt` lets their lower ends stand off."""
        vertices, faces, slots, n = [], [], [], len(shape)
        for index, (angle, height, gap, wide, tall) in enumerate(spots):
            middle = place(angle, height, gap)
            out, across = around(angle, 1, 0), around(angle + 90, 1, 0)
            up = (place(angle, height + .03, gap) - place(angle, height - .03, gap)).normalized()
            out = (across.cross(up) * (1 if across.cross(up).dot(out) > 0 else -1)).normalized()
            start = len(vertices)
            for share, away in ((1, -thick), (1, thick * .4), (1 - inset, thick)):
                vertices += [tuple(middle + across * x * wide * share + up * y * tall * share + out * (away + tilt * (.5 - y))) for x, y in shape]
            faces += [tuple(start + i for i in reversed(range(n))), tuple(start + 2 * n + i for i in range(n))]
            faces += [(start + r * n + i, start + r * n + (i + 1) % n, start + (r + 1) * n + (i + 1) % n, start + (r + 1) * n + i) for r in (0, 1) for i in range(n)]
            color = slot(index) if callable(slot) else slot
            slots += [color, color, *[edge or color] * (2 * n)]
        return self.mesh(name, ZONE, vertices, faces, slots, crease=24)

    def studs(self, name, spots, slot, size=.040, long=.022, place=at):
        """Rivets or spikes on the body at `(angle, height, gap)`."""
        self.tufts(name, [(place(a, z, g), around(a, long, 0), size, size) for a, z, g in spots], slot)

    def strap(self, name, path, gap, width, slot, thick=.024):
        """A leather band across the body through `(angle, height)` places."""
        points = [at(a, z, gap) for a, z in path]
        rings = []
        for i, ((angle, _), point) in enumerate(zip(path, points)):
            along = (points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]).normalized()
            out = around(angle, 1, 0)
            across = along.cross(out).normalized() * width / 2
            rings.append([tuple(p) for p in (point - across - out * .02, point - across + out * thick, point + across + out * thick, point + across - out * .02)])
        return self.bands(name, ZONE, rings, [slot] * len(rings), crease=30)

    # Cloth that swings

    def swing(self, bottom, gap):
        """The skin of everything that hangs from the hips, made once."""
        if not self.skirt_skin:
            wide = .335 + gap
            self.skirt_skin = self.hang(Drape("skirt", "hips", SKIRT_CHAINS, [(.530, .385), ((.53 + bottom) / 2, (.385 + wide) / 2), (bottom, wide)], closed=True))
        return self.skirt_skin

    def skirt(self, name, rows, color, edge, start=12, end=None, columns=22, rag=0, lining="black", trim=True, swing=True, thick=.05):
        """Cloth from the waist down along `(height, gap)` rows, open from `end` to `start`. `trim` gives its open edges the
        color of the hem."""
        end = 360 - start if end is None else end
        angles = [start + (end - start) * i / columns for i in range(columns + 1)]
        fold = lambda i, share: .014 * share * (1 if i % 2 else -1)
        points = [[tuple(at(a, z, gap + fold(i, r / (len(rows) - 1))) + Vector((0, 0, rag * TEARS[i % 6] if r == len(rows) - 1 else 0)))
                   for i, a in enumerate(angles)] for r, (z, gap) in enumerate(rows)]
        colors = [[edge if trim and column in (0, columns - 1) or row == len(rows) - 2 and edge != color else color for column in range(columns)]
                  for row in range(len(rows) - 1)]
        self.lined_cloth(name, points, colors, self.swing(rows[-1][0], rows[-1][1]) if swing else None, lining, thickness=thick, zone=ZONE)

    def tabard(self, name, half, top, bottom, gap, color, edge, rag=0, lining="black", angle=0):
        """A strip of cloth in front, or behind at the angle 180."""
        rows = []
        steps = (0, .33, .67, .93, 1)
        for step in steps:
            z = top + (bottom - top) * step
            rows.append([tuple(at(angle + a, z, gap + .10 * step) + Vector((0, 0, rag * TEARS[i] if step == 1 else 0)))
                         for i, a in enumerate((-half, -half * .8, -half * .28, half * .28, half * .8, half))])
        colors = [[edge if c in (0, 4) or r == len(steps) - 2 else color for c in range(5)] for r in range(len(steps) - 1)]
        self.lined_cloth(name, rows, colors, self.swing(bottom, gap + .10), lining, thickness=.07, zone=ZONE)

    def mantle(self, name, color, edge, low=-.24, wide=0, rag=0, start=10, end=None, columns=26, lift=0, lining="black", top=0):
        """A cape that closes at the neck and lies on the shoulders."""
        end = 360 - start if end is None else end
        angles = [start + (end - start) * i / columns for i in range(columns + 1)]
        rows = [[tuple(at(a, NECK - .005, .045)) for a in angles]]
        for share in (0, .30, .62, .90, 1):
            rows.append([tuple(shoulder(a, share, low, wide, lift) - (around(a, .085, 0) if share == 0 else Vector()) + Vector((0, 0, rag * TEARS[i % 6] * share ** 3)))
                         for i, a in enumerate(angles)])
        with self.on("chest"):
            self.lined_cloth(name, rows, [color] * 4 + [edge], None, lining, thickness=.05, zone=ZONE)

    def roll(self, name, color, thick=.052, height=1.195, radius=.285, edge=None):
        """Cloth folded around the neck, low enough for the chin."""
        with self.on("chest"):
            self.ring(name, height, radius, thick, [color], tilt=(.10, 0), back=.012, sides=18, crease=30)
            if edge:
                self.ring(name + "Fold", height - .050, radius + .035, thick * .9, [edge], tilt=(.14, .04), back=.012, sides=18, crease=30)

    def cape(self, name, color, edge, length=.62, start=128, end=232, rag=0, lining="black", flare=.10, columns=10, top=1.17):
        """A cape down the back on cloth bones."""
        bottom = top - length
        radius = lambda z: .375 + (flare + .12) * ((top - z) / length) ** .8
        skin = self.hang(Drape("cape", "chest", [start + (end - start) * i / 4 for i in range(5)], [(1.02, radius(1.02)), ((1.02 + bottom) / 2, radius((1.02 + bottom) / 2)), (bottom, radius(bottom))]))
        angles = [start + (end - start) * i / columns for i in range(columns + 1)]
        rows = []
        for share in (0, .12, .35, .65, .93, 1):
            z = top - length * share
            rows.append([tuple(around(180 + (a - 180) * (1 - .10 * share), radius(z) + .016 * share * (1 if i % 2 else -1), z + (rag * TEARS[i % 6] if share == 1 else 0)))
                         for i, a in enumerate(angles)])
        colors = [[edge if c in (0, columns - 1) or r == 4 else color for c in range(columns)] for r in range(5)]
        self.lined_cloth(name, rows, colors, skin, lining, thickness=.05, zone=ZONE)

    def fur(self, name, rows, slots, start=20, lift=.03, end=None):
        """Locks of fur over the shoulders in rows of `(share, locks, length)`, the lowest first."""
        with self.on("chest"):
            for r, (share, count, long) in enumerate(rows):
                stop = 360 - start if end is None else end
                items = []
                for k in range(count):
                    angle = start + (stop - start) * k / (count - 1)
                    base = shoulder(angle, share, lift=lift)
                    along = (shoulder(angle, min(share + .12, 1), lift=lift) - shoulder(angle, max(share - .12, 0), lift=lift)).normalized()
                    items.append((base, (along + around(angle, .55, .22 if k % 2 else .05)).normalized() * long * (1.12 if k % 3 else .88), .27, .13))
                self.tufts(f"{name}{r}", items, slots[r % len(slots)])

    # Limbs

    def sleeves(self, color, cuff=None, rows=None):
        rows = rows or ((.205, .124), (.30, .150), (.36, .148), (.43, .124), (.50, .121), (.66, .112), (.770, .098))
        self.arms("Sleeve", rows, [color] * (len(rows) - 2) + [cuff or color] * 2)

    def arms(self, name, rows, slots, only=None, tall=1):
        """A closed part along each arm with `(length, radius)` rows."""
        slots = [slots] * len(rows) if isinstance(slots, str) else slots
        for sign, side in sides():
            if only in (None, side):
                with self.on(arm, "Limbs"):
                    self.bands(side + name, ZONE, [[(sign * x, y, ARM + z) for y, z in outline(r, r * tall, 10, .86)] for x, r in rows], slots, crease=36)

    def gloves(self, color, cuff=None):
        self.arms("Glove", ((.745, .092), (.785, .112), (.905, .117), (.952, .084)), [cuff or color, color, color, color])

    def bracers(self, color, edge, studs=None, strap=None, only=None):
        self.arms("Bracer", ((.530, .112), (.536, .142), (.560, .146), (.700, .134), (.722, .134), (.728, .100)), [edge, edge, color, edge, edge, edge], only)
        for sign, side in sides():
            if studs and only in (None, side):
                with self.on(arm, "Limbs"):
                    self.tufts(side + "BracerStuds", [((sign * x, y, ARM + z), (0, y * .16, z * .16), .040, .040) for x in (.585, .680) for y, z in ((0, .138), (-.105, .095), (.105, .095))], studs)

    def legs(self, name, rows, slots, skin=leg, square=.84):
        """A closed part along each leg with `(height, width, depth, shift)` rows."""
        slots = [slots] * len(rows) if isinstance(slots, str) else slots
        for sign, side in sides():
            with self.on(skin if callable(skin) else skin + (".l" if sign > 0 else ".r"), "Limbs"):
                self.bands(side + name, ZONE, [[(sign * .171 + x, y + shift, z) for x, y in outline(wide, deep, 10, square)] for z, wide, deep, shift in rows], slots, crease=36)

    def boots(self, trousers, boot, sole, cuff=None):
        self.legs("Trousers", ((.130, .098, .098, .006), (.234, .113, .111, 0), (.292, .121, .118, -.005), (.337, .121, .119, -.005), (.512, .132, .138, 0)), trousers)
        self.legs("Boot", ((.010, .120, .188, -.074), (.034, .133, .204, -.078), (.080, .129, .194, -.063), (.135, .110, .140, -.015), (.200, .121, .126, .006), (.232, .118, .121, .008)),
                  [sole, boot, boot, boot, cuff or boot, cuff or boot], "foot")

    def greaves(self, metal, edge):
        self.legs("Greave", ((.120, .112, .128, -.012), (.132, .130, .148, -.022), (.225, .131, .150, -.022), (.262, .128, .146, -.020), (.268, .104, .120, -.010)), [edge, metal, edge, edge, edge], "lowerleg")
        for sign, side in sides():
            with self.on(leg, "Limbs"):
                self.relief(side + "Knee", ZONE, mirrored([(.171 + x, -.125, .315 + z) for x, z in ((0, .075), (.085, .03), (.070, -.045), (0, -.075), (-.070, -.045), (-.085, .03))], sign),
                            metal, None, edge, inset=.26, wall=.045)

    def sabatons(self, metal, edge):
        self.legs("Sabaton", ((.012, .124, .194, -.076), (.036, .137, .212, -.080), (.070, .135, .206, -.072), (.074, .127, .190, -.066), (.110, .121, .172, -.045), (.150, .112, .136, -.010)),
                  [edge, metal, edge, metal, metal, metal], "foot")

    # Shoulders

    def pauldron(self, name, side, metal, edge, x=.435, wide=.205, deep=.235, low=1.145, high=.200, square=.80, tilt=.34, count=12, keel=0, paint=None):
        """A domed plate over the shoulder joint; `keel` raises a ridge from front to back."""
        sign = 1 if side == "Left" else -1
        rings, slots = [], [edge, edge, metal, metal, metal, metal]
        for scale, up, shift in ((.92, 0, 0), (1, .012, 0), (1, .050, 0), (.93, high * .52, -.012), (.70, high * .85, -.024), (.34, high, -.032)):
            rings.append([(sign * (x + a + shift), b, low + up - a * tilt + keel * max(0, 1 - abs(a) / (wide * .3)) * up / high)
                          for a, b in outline(wide * scale, deep * scale, count, square)])
        if paint:
            slots = [row if row == edge else [paint(r, k) for k in range(count)] for r, row in enumerate(slots)]
        with self.on("shoulder_cap" + (".l" if sign > 0 else ".r"), "Limbs"):
            return self.bands(side + "Shoulder" + name, ZONE, rings, slots, crease=26)

    def lames(self, side, metal, edge, count=3, size=1, paint=None):
        """Overlapping plates down the shoulder, the top one last."""
        for k in reversed(range(count)):
            self.pauldron(f"Lame{k}", side, metal, edge, x=.420 + .052 * k, wide=(.200 - .026 * k) * size, deep=(.235 - .016 * k) * size, low=1.175 - .062 * k, high=.165 - .018 * k, paint=paint)

    def guard(self, side, metal, edge, high=.10):
        """A plate standing at the inner edge of a pauldron, clear of the head."""
        sign = 1 if side == "Left" else -1
        with self.on("shoulder_cap" + (".l" if sign > 0 else ".r"), "Limbs"):
            rings = []
            for i in range(7):
                a = 63 + 9 * i
                up = sin(pi * (i + .6) / 7.2)
                rings.append([tuple(around(sign * a, r, z)) for r, z in ((.405, 1.22), (.445, 1.22), (.520, 1.300 + high * up), (.485, 1.300 + high * up))])
            self.bands(side + "ShoulderGuard", ZONE, rings, [[metal, metal, edge, metal]] * 7, crease=30)

    def spikes(self, name, side, items, slot, wide=.075):
        """Spikes on a shoulder at `(x, y, z, direction, length)` for the left side."""
        sign = 1 if side == "Left" else -1
        with self.on("shoulder_cap" + (".l" if sign > 0 else ".r"), "Limbs"):
            self.tufts(side + "Shoulder" + name, [((sign * x, y, z), Vector((sign * d[0], *d[1:])).normalized() * long, wide, wide) for x, y, z, d, long in items], slot)

    # Plate

    def cuirass(self, metal, edge, keel=.030, paint=None, collar=None, belly=None):
        """A breastplate, a gorget and two waist lames."""
        color = (lambda count, row: [paint(row, k) for k in range(count)]) if paint else (lambda count, row: metal)
        with self.on("chest"):
            self.wrap("Breastplate", [(.835, .030), (.840, .062), (.865, .070), (1.000, .078), (1.090, .072), (1.150, .072), (1.200, .062), (1.225, .040)],
                      [edge, edge, color(18, 0), color(18, 1), color(18, 2), color(18, 3), edge, edge], keel=keel, crease=26)
            self.wrap("Gorget", [(1.120, .070), (1.128, .098), (1.146, .100), (1.200, .098), (1.236, .098), (1.250, .090), (1.250, .060)],
                      [edge, edge, collar or metal, collar or metal, edge, edge, edge], crease=26)
        self.wrap("WaistPlates", [(.625, .025), (.630, .058), (.716, .044), (.722, .062), (.812, .046), (.850, .046)], [edge, belly or metal, edge, belly or metal, edge, edge], crease=26)

    def tassets(self, metal, edge, count=3, start=28, end=158, low=.300, out=.115, paint=None):
        """Lapped plates over each hip."""
        for sign, side in sides():
            for k in range(count):
                top, foot = .565 - (.565 - low) * k / count, .565 - (.565 - low) * (k + 1) / count - .020
                near, far = .045 + out * k / count, .055 + out * (k + 1) / count
                angles = [sign * (start + (end - start) * i / 8) for i in range(9)]
                rows = [[tuple(at(a, z, g)) for a in angles] for z, g in ((top, near), (foot + .022, far), (foot, far - .004))]
                self.lined_cloth(f"{side}Tasset{k}", rows, [[paint(k, i) for i in range(8)] if paint else metal, edge], None, "iron" if metal != "iron" else edge, thickness=.075, zone=ZONE)

    def stain(self, obj, slot, spots, center=(0, 0)):
        """Cut blots into a surface at `(angle, height, size, turn)`: rust or dirt in the metal itself, not on top of it."""
        piece = Piece(obj, center)
        for angle, height, size, turn in spots:
            piece.spot(self.swatches.palette.swatch(slot), BLOT, angle, height, size, turn)
        piece.finish()

    def move(self, obj, matrix):
        """Move a finished rigid part, such as an animal's head modeled at the origin."""
        obj.data.transform(matrix)
        return obj


def ringed(count, rows, gap, wide, tall, start=0, skip=(), stagger=True):
    """Places for `tiles` in staggered rows around the torso, the lowest row first."""
    spots = []
    for r, z in enumerate(rows):
        for k in range(count):
            if (r, k) not in skip:
                spots.append((start + 360 * (k + (r % 2) / 2 * stagger) / count, z, gap, wide, tall))
    return spots


def rust(w, slot, count=1):
    """Rust on the great plates of a suit: the breastplate, the tassets and the shoulders."""
    for obj in w.parts["Torso"]:
        if "Breastplate" in obj.name:
            w.stain(obj, slot, ((-22, .955, .20, 20), (38, 1.075, .15, -30), (-95, 1.02, .17, 60), (150, .98, .22, 10), (215, 1.07, .16, -40)))
        elif "WaistPlates" in obj.name:
            w.stain(obj, slot, ((25, .76, .13, 10), (-60, .69, .15, 80), (170, .74, .17, 0)))
        elif "Tasset" in obj.name:
            side = 1 if "Left" in obj.name else -1
            w.stain(obj, slot, ((side * 52, .50, .15, 20), (side * 85, .40, .16, -30), (side * 130, .44, .15, 50)))
    for obj in w.parts["Limbs"]:
        if "ShoulderPlate" in obj.name or "ShoulderGreat" in obj.name or "ShoulderLame" in obj.name:
            side = 1 if "Left" in obj.name else -1
            w.stain(obj, slot, ((side * 70, 1.21, .17, 15), (side * 10, 1.24, .13, -35), (side * 150, 1.22, .15, 40)), (side * .46, 0))


# --- Robes -----------------------------------------------------------------------------------------------------------

LONG = [(.612, .040), (.500, .062), (.360, .110), (.225, .160), (.180, .172)]


def hermit_robe(w):
    w.shirt("light_brown")
    w.sleeves("light_brown", "rag", ((.205, .126), (.30, .152), (.36, .152), (.45, .136), (.60, .146), (.655, .160), (.660, .118)))
    w.arms("Wraps", ((.630, .100), (.640, .122), (.690, .116), (.700, .124), (.755, .116), (.765, .090)), ["rag", "rag", "stain", "rag", "rag", "rag"])
    w.gloves("dark_hide")
    w.boots("stain", "dark_hide", "black")
    w.skirt("Robe", LONG[:-1] + [(.185, .170)], "light_brown", "stain", rag=.040, trim=False, lining="stain", start=5)
    w.mantle("Shawl", "rag", "stain", low=-.27, wide=-.01, rag=.045, lining="stain", start=4)
    w.roll("Cowl", "rag", .058, edge="stain")
    w.ring("Rope", .600, .392, .034, ["rope", "rope", "rope_dark"], squash=.90, sides=24)
    with w.on(w.swing(.185, .170)):
        for k, (a, low) in enumerate(((-7, .33), (6, .27))):
            w.horn(f"RopeEnd{k}", ZONE, [at(a * .4, .60, .085), at(a, .50, .105), at(a * 1.2, low + .05, .150), at(a * 1.25, low, .160)], [.026, .024, .024, .038], ["rope", "rope", "rope", "rope_dark"], sides=6)
        for name, a, z, size, slot in (("Front", 38, .36, .14, "wool"), ("Side", -62, .42, .12, "wool"), ("Back", 160, .38, .15, "wool")):
            w.badge(name + "Patch", a, z, .110, ((-.5, -.46), (.5, -.5), (.46, .5), (-.5, .42)), size, slot, thick=.018, inset=.08)
    with w.on("chest"):
        w.horn("Knot", ZONE, [at(-7, .60, .075), at(0, .60, .105), at(7, .60, .075)], [.03, .055, .03], ["rope_dark"] * 3, sides=6)
    carried(w, "Bedroll", (-.37, .455, .86), (.37, .455, .92), .105, "wool", "rope_dark", "chest")


def astrologer_robe(w):
    w.shirt("royal_calm")
    w.sleeves("midnight")
    w.gloves("dark_hide")
    w.boots("midnight", "dark_hide", "black")
    waves = [("gold", drawn(((-.5, 0), (-.25, .30), (0, 0), (.25, -.30), (.5, 0), (.25, .02), (0, .36), (-.25, .64)), 30 + 20 * k, .262, .150)) for k in range(16)]
    skin = woven_coat(w, [(.612, .365), (.500, .402), (.360, .462), (.225, .515), (.175, .525)], "midnight",
                      [("royal", border(.215, 14, 5)), *waves], "black")
    w.skirt_skin = skin
    w.tabard("Panel", 13, .57, .25, .020, "royal_calm", "gold")
    w.girdle("dark_hide", "silver")
    w.mantle("Mantle", "midnight", "royal", low=-.22, start=20)
    # The collar stands behind the head, wide enough for a hood inside it.
    angles = [52 + 256 * i / 16 for i in range(17)]
    rows = []
    for z, radius, rise in ((1.165, .270, 0), (1.215, .400, .01), (1.300, .500, .05), (1.375, .550, .105), (1.390, .556, .115)):
        rows.append([tuple(around(a, radius, z + rise * (1 - cos(radians(a))) * .8)) for a in angles])
    with w.on("chest"):
        w.lined_cloth("Collar", rows, [["royal" if c in (0, 15) else "midnight" for c in range(16)]] * 3 + ["royal"], None, "royal_calm", thickness=.07, zone=ZONE)
        w.studs("Clasps", [(a, 1.085, .125) for a in (-22, 22)], "silver", .085, .035)
        w.strap("ClaspChain", [(-22, 1.085), (-8, 1.045), (8, 1.045), (22, 1.085)], .112, .030, "dark_hide")
    cuffs(w, "midnight", "midnight", "royal", "black", radius=.195)


def scholar_robe(w):
    w.shirt("slate")
    w.sleeves("charcoal")
    w.gloves("dark_hide")
    w.boots("charcoal", "dark_hide", "black")
    w.skirt("Robe", LONG, "charcoal", "slate", start=14, columns=24)
    w.girdle("dark_hide", "dull")
    signs = [(tone, line) for k, z in enumerate((.88, .78, .50, .40, .30)) for tone in ("dark_hide",) for line in flat_drawn_rune(k, z)]
    for sign, side in sides():
        stole(w, side + "Stole", sign * .155, .062, [(1.16, .33), (1.02, .425), (.80, .405), (.62, .415), (.40, .470), (.22, .515)], "parchment",
              [(tone, [(x + sign * .155, z) for x, z in line]) for tone, line in signs], "wool", w.skirt_skin)
    w.mantle("LowerMantle", "charcoal", "slate", low=-.27, wide=.012, start=12)
    w.mantle("UpperMantle", "slate", "wool", low=-.15, wide=-.050, start=14, lift=.022)
    w.roll("Hood", "slate", .050, edge="charcoal")
    with w.on("chest"):
        w.badge("Clasp", 0, 1.10, .150, TILE, .085, "dull", thick=.026, tall=.7)
    with w.on(w.skirt_skin):
        w.tiles("Book", [(-52, .470, .125, .150, .190)], TILE, "dark_hide", "bronze", thick=.045, inset=.10)
    for k, (z, y) in enumerate(((.49, -.02), (.55, .04), (.49, .09))):
        carried(w, f"Scroll{k}", (.455, y - .13, z), (.475, y + .13, z + .04), .036, "parchment", "dark_hide", "hips", straps=(.5,), sides=6)
    cuffs(w, "charcoal", "charcoal", "slate", "black", radius=.175)


def flat_drawn_rune(k, z):
    return [flat_drawn(line, 0, z, .070) for line in rune(k % 3, .20)]


def druid_robe(w):
    w.shirt("forest")
    w.sleeves("worn_brown", "tan_quilt", ((.205, .126), (.30, .152), (.36, .150), (.45, .130), (.60, .140), (.700, .152), (.705, .100)))
    w.gloves("dark_hide")
    w.boots("worn_brown", "dark_hide", "black")
    w.skirt("Under", [(.60, .030), (.45, .055), (.30, .080), (.215, .100)], "worn_brown", "worn_brown", start=2, columns=20, rag=.030)
    w.skirt("Robe", [(.612, .045), (.500, .070), (.360, .120), (.245, .165)], "forest", "forest", start=24, rag=.035, columns=22)
    greens = "leaf", "forest", "leaf_dark"
    with w.on(w.skirt_skin):
        for r, (z, count) in enumerate(((.440, 9), (.555, 8))):
            gap = .095 if r == 0 else .060
            w.leaves(f"SkirtLeaves{r}", [(at(a, z, gap), at(a, z - .165, gap + .075), around(a, 1, .2), .19) for a in (34 + 292 * k / (count - 1) for k in range(count))], greens[1 - r])
    w.mantle("Cape", "forest", "forest", low=-.23, start=14, columns=22)
    with w.on("chest"):
        for r, (count, start, top, end) in enumerate(((15, 20, .60, 1.16), (13, 26, .32, .86), (11, 32, .06, .54))):
            items = []
            for k in range(count):
                a = start + (360 - 2 * start) * (k + (.15 if r % 2 else 0)) / (count - .7)
                base, tip = shoulder(a, top, lift=.012), shoulder(a, end, lift=.012) + around(a, .035, .012)
                items.append((base, tip, around(a, 1, .8), .23))
            w.leaves(f"Leaves{r}", items, greens[r])
    w.roll("Hood", "forest", .046, height=1.205, radius=.275)
    w.ring("BarkBelt", .612, .388, .030, ["tan_quilt", "worn_brown"], squash=.90, sides=20, tilt=(.02, .06))
    w.ring("BarkBeltCross", .580, .390, .026, ["worn_brown", "tan_quilt"], squash=.90, sides=20, tilt=(-.02, -.07))


def regal_vestments(w):
    w.shirt("plum_silk", "gold")
    w.sleeves("plum_silk")
    w.arms("Cuff", ((.560, .112), (.566, .140), (.590, .146), (.700, .160), (.728, .164), (.732, .110)), ["gold", "gold", "plum_silk", "gold", "gold", "black"])
    w.gloves("ivory")
    w.boots("plum_silk", "dark_hide", "black", "gold")
    points = [("gold", drawn(((-.5, -.5), (0, .5), (.5, -.5), (.22, -.5), (0, .02), (-.22, -.5)), 38 + 35.5 * k, .285, .150)) for k in range(9)]
    w.skirt_skin = woven_coat(w, [(.612, .365), (.500, .405), (.360, .468), (.225, .525), (.165, .540)], "plum_silk", [("gold", border(.205, 14, 6)), *points], "black")
    w.tabard("Panel", 13, .57, .22, .020, "plum_silk", "gold")
    w.girdle("dark_hide", "gold")
    w.badge("Buttons", 0, .80, .030, TILE, .070, "gold", tall=.6)
    w.mantle("Ermine", "ermine", "ermine", low=-.23, wide=.02, start=26, columns=24, lining="plum_silk")
    with w.on("chest"):
        spots = [(share, 38 + 284 * (k + .5 * (r % 2)) / n) for r, (share, n) in enumerate(((.40, 7), (.66, 9), (.90, 10))) for k in range(n)]
        w.tufts("Tails", [(shoulder(a, s, -.23, .02) + around(a, .012, .016), (shoulder(a, min(1, s + .1), -.23, .02) - shoulder(a, s, -.23, .02)).normalized() * .060 + around(a, .006, .004), .042, .036) for s, a in spots], "black")
        for sign, side in sides():
            w.tiles(side + "Clasp", [(sign * 27, 1.075, .150, .110, .110)], HEX, "gold", thick=.030)
        links = [at(-24 + 48 * k / 8, 1.06 - .085 * sin(pi * k / 8), .150 - .05 * sin(pi * k / 8)) for k in range(9)]
        w.horn("Chain", ZONE, [p for a, b in zip(links, links[1:]) for p in (a, a.lerp(b, .5))] + [links[-1]], [.014 if k % 2 else .027 for k in range(17)], ["gold"] * 17, sides=6, crease=None)
        w.ring("CollarTrim", 1.225, .232, .030, ["gold"], tilt=(.08, 0), sides=16)


# --- Light armor -----------------------------------------------------------------------------------------------------

def studded_brigandine(w):
    w.shirt("slate_blue")
    w.sleeves("slate_blue")
    w.gloves("dark_hide")
    w.boots("slate_blue", "dark_hide", "black", "hide")
    w.wrap("Backing", [(.60, .022), (.61, .036), (.80, .036), (1.00, .038), (1.10, .040), (1.155, .044), (1.17, .030)], "dark_hide")
    plates = [s for s in ringed(12, (.715, .825, .935, 1.045), .040, .158, .098, 15, stagger=False) if abs((s[0] + 180) % 360 - 180) > 8]
    w.tiles("Plates", plates, TILE, "light_hide", thick=.018, inset=.10)
    w.studs("PlateStuds", [(a + d, z + .024, .058) for a, z, *_ in plates for d in (-6, 6)], "dull", .026, .016)
    w.strap("FrontSeam", [(0, 1.13), (0, 1.00), (0, .85), (0, .66)], .046, .075, "dark_hide")
    for k, z in enumerate((1.03, .91, .79)):
        w.tiles(f"Buckle{k}", [(0, z, .074, .095, .050)], TILE, "dark_hide", "dull", thick=.018, inset=.42)
    w.girdle("dark_hide", "dull")
    for name, start, end in (("Left", 12, 82), ("Right", -82, -12), ("LeftBack", 96, 172), ("RightBack", -172, -96)):
        angles = [start + (end - start) * i / 4 for i in range(5)]
        w.lined_cloth(name + "Flap", [[tuple(at(a, z, g)) for a in angles] for z, g in ((.565, .045), (.450, .080), (.325, .125), (.305, .128))], ["light_hide", "light_hide", "dark_hide"], None, "dark_hide", thickness=.08, zone=ZONE)
        w.studs(name + "FlapStuds", [(start + (end - start) * s, z, g) for z, g in ((.50, .072), (.40, .102)) for s in (.18, .5, .82)], "dull", .032, .018)
    for side in ("Left", "Right"):
        w.lames(side, "light_hide", "dark_hide", count=2, size=.96)
        w.spikes("Studs", side, [(x, y, z, (x - .36, y, .22), .024) for x, y, z in ((.47, -.12, 1.300), (.47, .12, 1.300), (.55, 0, 1.262), (.40, 0, 1.345), (.56, -.15, 1.205), (.56, .15, 1.205))], "dull", .040)
    w.bracers("light_hide", "dark_hide", "dull")


def hunter_coat(w):
    w.shirt("light_hide")
    w.sleeves("light_hide")
    w.arms("Cuff", ((.600, .110), (.606, .142), (.700, .150), (.706, .112)), "dark_hide")
    w.gloves("dark_hide")
    w.boots("dark_hide", "brown_boot", "black", "light_hide")
    w.skirt("Coat", [(.612, .042), (.500, .068), (.360, .118), (.225, .162), (.200, .164)], "light_hide", "dark_hide", start=13)
    w.wrap("CoatFront", [(.60, .030), (.75, .034), (1.00, .036), (1.12, .040), (1.16, .034)], "light_hide")
    w.strap("Placket", [(0, 1.12), (0, .95), (0, .80), (0, .64)], .036, .085, "dark_hide", .018)
    w.studs("Toggles", [(0, z, .062) for z in (1.02, .90, .78)], "bone_mid", .046, .022)
    w.girdle("dark_hide", "dull")
    w.tiles("Pouch", [(-48, .505, .110, .135, .135)], ((-.5, .5), (.5, .5), (.5, -.35), (.3, -.5), (-.3, -.5), (-.5, -.35)), "dark_hide", "light_hide", thick=.050)
    w.mantle("ShortCape", "pine", "pine_edge", low=-.24, start=36, columns=22, lining="forest")
    w.cape("BackCape", "pine", "pine_edge", length=.74, lining="forest", start=118, end=242)
    w.fur("Collar", ((.50, 14, .13), (.28, 12, .13), (.10, 11, .11)), ("fur_tan", "fur_light", "fur_tan"), start=22, lift=.026)
    with w.on("chest"):
        w.studs("Clasps", [(a, 1.065, .130) for a in (-25, 25)], "dull", .085, .036)


def shadow_garb(w):
    w.shirt("soot")
    w.sleeves("soot")
    for k, x in enumerate((.545, .605, .665)):
        w.arms(f"Wrap{k}", ((x - .034, .108), (x - .026, .130), (x + .020, .126), (x + .030, .106)), "soot_dark")
    w.gloves("shade_hide")
    w.boots("soot", "shade_hide", "black", "soot_dark")
    w.skirt("Tails", [(.612, .040), (.480, .070), (.330, .110), (.290, .118)], "soot", "soot_dark", start=24, rag=.018, columns=20)
    w.wrap("Vest", [(.62, .030), (.75, .034), (1.00, .038), (1.11, .044), (1.165, .040)], "soot_dark")
    w.strap("Baldric", [(-46, 1.13), (-24, 1.03), (0, .90), (26, .77), (58, .66)], .040, .072, "dark_hide")
    w.strap("Baldric2", [(-70, .92), (-40, .86), (-8, .79), (24, .73), (60, .70)], .040, .058, "dark_hide")
    w.tiles("BaldricBuckle", [(10, .855, .075, .100, .085)], TILE, "dark_hide", "dull", thick=.020, inset=.40)
    w.girdle("dark_hide", "dull", .545, .620)
    w.strap("LowBelt", [(-100, .60), (-70, .55), (-35, .51), (0, .49), (35, .52), (70, .57), (100, .60)], .078, .050, "dark_hide")
    # The half cape lies over the right shoulder only and is clasped on the left of the chest.
    w.mantle("HalfCape", "soot", "soot_dark", low=-.33, wide=.035, start=170, end=385, columns=20)
    w.cape("BackCape", "soot", "soot_dark", length=.80, start=158, end=262, rag=.025)
    w.roll("Scarf", "soot_dark", .060, edge="soot")
    with w.on("chest"):
        w.badge("Clasp", 28, 1.075, .135, HEX, .115, "dull", "silver", thick=.034)
    w.pauldron("Pad", "Left", "shade_hide", "dull", wide=.165, deep=.190, high=.150, low=1.150)


# --- War harnesses ---------------------------------------------------------------------------------------------------

def rusty_scales(w):
    shade = lambda i: ("rust_light", "worn_dull", "rust_plate", "rust_iron", "rust_plate", "worn_dull", "rust_light")[i * 5 % 7]
    w.shirt("dark_hide")
    w.sleeves("dark_hide")
    w.gloves("dark_hide")
    w.boots("dark_hide", "dark_hide", "black")
    w.wrap("Jerkin", [(.60, .024), (.61, .036), (.80, .036), (1.00, .038), (1.10, .040), (1.155, .046), (1.17, .030)], "dark_hide")
    missing = {(1, 0), (2, 1), (1, 6), (3, 9), (2, 5), (0, 8), (0, 3)}
    w.tiles("Scales", ringed(13, (.700, .795, .890, .985, 1.080), .045, .165, .150, skip=missing), HEX, shade, thick=.020, inset=.16, tilt=.016)
    w.skirt("Leather", [(.60, .030), (.48, .060), (.340, .095), (.315, .098)], "dark_hide", "dark_hide", start=16, swing=False, columns=18, rag=.012)
    w.tiles("SkirtScales", [(a, z, g, .150, .140) for z, g, n, o in ((.400, .092, 12, 0), (.500, .068, 11, 12)) for a in (24 + o + (312 - 2 * o) * k / (n - 1) for k in range(n)) if int(a * 7) % 9], HEX, shade, thick=.020, inset=.16, tilt=.016)
    w.girdle("dark_hide", "dull", gap=.080)
    w.pauldron("Plate", "Left", "worn_dull", "rust_iron", wide=.235, deep=.260, high=.215, low=1.150, x=.450, count=10, square=.7)
    w.guard("Left", "worn_dull", "rust_iron", .12)
    rust(w, "rust_iron")
    w.lames("Right", "dark_hide", "dark_hide", count=1)
    with w.on("shoulder_cap.r", "Limbs"):
        spots = [(-x, y, z) for x, y, z in ((.56, -.13, 1.235), (.58, 0, 1.240), (.56, .13, 1.235), (.47, -.15, 1.290), (.49, 0, 1.315), (.47, .15, 1.290), (.39, -.09, 1.340), (.39, .09, 1.340))]
        w.leaves("RightShoulderScales", [(Vector(p) + Vector((.045, 0, .030)), Vector(p) + Vector((-.075, 0, -.065)), (-.6, p[1] * 1.5, .8), .185) for p in spots], "rust_iron", blunt=True)
    w.bracers("worn_dull", "rust_iron", "dull")
    w.greaves("worn_dull", "rust_iron")
    w.sabatons("worn_dull", "rust_iron")


def war_mail(w):
    w.shirt("iron")
    w.arms("BareArm", ((.205, .118), (.33, .144), (.43, .118), (.50, .116), (.66, .105), (.77, .092)), "skin")
    w.arms("MailSleeve", ((.205, .130), (.30, .158), (.315, .166), (.360, .160), (.375, .168), (.425, .154), (.432, .122)), ["mail", "mail", "dull", "mail", "dull", "dark_hide", "dark_hide"])
    w.gloves("dark_hide")
    w.boots("slate_blue", "brown_boot", "black", "fur_light")
    # Rows of rings: the mail is ribbed, light on the ridges and dark between them.
    rows = [(.60 + .036 * k, .050 if k % 2 else .038) for k in range(16)]
    w.wrap("Mail", rows + [(1.165, .045), (1.20, .035)], ["dull" if k % 2 else "mail" for k in range(18)], crease=16)
    for name, start, end in (("Left", 10, 170), ("Right", -170, -10)):
        angles = [start + (end - start) * i / 9 for i in range(10)]
        hem = [(.60 - .034 * k, .040 + .010 * k + (.010 if k % 2 else 0)) for k in range(8)]
        w.lined_cloth(name + "MailSkirt", [[tuple(at(a, z, g)) for a in angles] for z, g in hem + [(.335, .125)]], ["dull" if k % 2 else "mail" for k in range(7)] + ["dark_hide"], None, "iron", thickness=.06, zone=ZONE)
    w.wrap("WarBelt", [(.535, .040), (.542, .080), (.560, .085), (.690, .080), (.708, .076), (.715, .040)], ["dark_hide", "dark_hide", "hide", "dark_hide", "dark_hide", "dark_hide"])
    w.badge("BeltPlate", 0, .625, .095, HEX, .185, "steel", "dull", thick=.032)
    w.tiles("BeltStuds", [(s * a, .625, .088, .085, .085) for s in (-1, 1) for a in (34, 66, 98, 130, 162)], HEX, "steel", thick=.028)
    w.mantle("Hide", "fur_dark", "fur_dark", low=-.25, start=22, columns=22, wide=.01)
    w.fur("Fur", ((.88, 16, .17), (.62, 15, .17), (.36, 13, .16), (.12, 11, .13)), ("fur_dark", "fur_brown", "fur_dark", "fur_brown"), start=20, lift=.020)
    with w.on("chest"):
        w.badge("Brooch", -30, 1.045, .165, HEX, .125, "steel", "dull", thick=.036)
    w.bracers("hide", "dark_hide", "steel")
    for sign, side in sides():
        with w.on(arm, "Limbs"):
            w.tufts(side + "BracerFur", [((sign * .545, .118 * cos(t), ARM + .118 * sin(t)), (sign * -.075, .055 * cos(t), .055 * sin(t)), .085, .05) for t in (2 * pi * k / 9 for k in range(9))], "fur_light")


def dragon_hide(w):
    w.shirt("dragon_dark")
    w.sleeves("dragon_dark")
    w.gloves("dark_hide")
    w.boots("dragon_dark", "dragon_dark", "black", "dark_hide")
    w.wrap("Hide", [(.60, .024), (.80, .034), (1.00, .038), (1.10, .040), (1.155, .046), (1.19, .040)], "dragon_dark")
    for r, z in enumerate((.705, .800, .895, .990, 1.085)):
        w.tiles(f"Scales{r}", [(360 * (k + (r % 2) / 2) / 12, z, .046, .188, .150) for k in range(12)], SCALE, "dragon" if r % 2 else "dragon_light", thick=.022, inset=.20, tilt=.026)
    w.roll("Collar", "dragon_dark", .040, height=1.195, radius=.265)
    w.girdle("dark_hide", "dull", gap=.080)
    w.skirt("Hem", [(.60, .034), (.48, .066), (.330, .110), (.305, .114)], "dragon_dark", "dark_hide", start=18, swing=False, columns=18)
    for r, (z, gap, count) in enumerate(((.375, .108, 13), (.485, .078, 12))):
        w.tiles(f"SkirtScales{r}", [(26 + 308 * (k + .25 * r) / (count - .5), z, gap, .170, .145) for k in range(count)], SCALE, "dragon" if r % 2 else "dragon_light", thick=.022, inset=.20, tilt=.024)
    for sign, side in sides():
        w.pauldron("Hide", side, "dragon", "dark_hide", wide=.225, deep=.255, high=.195, low=1.160, x=.445, square=.86)
        with w.on("shoulder_cap" + (".l" if sign > 0 else ".r"), "Limbs"):
            w.leaves(side + "ShoulderScales", [(Vector((sign * (x - .06), y, z + .040)), Vector((sign * (x + .075), y * 1.12, z - .062)), (sign * .6, y * 1.6, .9), .200)
                                               for x, y, z in ((.57, -.12, 1.258), (.59, .02, 1.262), (.57, .15, 1.255), (.47, -.13, 1.322), (.48, .01, 1.342), (.47, .15, 1.320))], "dragon_light", blunt=True)
        w.spikes("Spines", side, [(.455, -.05, 1.355, (.35, -.10, 1), .19), (.455, .12, 1.340, (.35, .35, 1), .17), (.560, .02, 1.300, (.8, 0, .8), .15), (.545, -.15, 1.250, (.8, -.4, .6), .11), (.545, .19, 1.245, (.8, .5, .6), .11)], "bone_mid", .085)
    # Spines run down the back.
    w.tufts("BackSpines", [(at(180, z, .070), Vector((0, .8, .55)).normalized() * long, .085, .085) for z, long in ((1.10, .15), (.97, .16), (.84, .14), (.71, .11))], "bone_mid")
    w.bracers("dragon", "dark_hide")
    for sign, side in sides():
        with w.on(arm, "Limbs"):
            w.leaves(side + "ArmScales", [((sign * (x + .05), y, ARM + .150), (sign * (x - .085), y * 1.1, ARM + .165), (0, y, 1), .15) for x, y in ((.665, 0), (.600, -.055), (.600, .055))], "dragon_light", blunt=True)


def chieftain_harness(w):
    w.shirt("hide")
    w.arms("BareArm", ((.205, .118), (.33, .144), (.43, .118), (.50, .116), (.66, .105), (.77, .092)), "skin")
    w.gloves("dark_hide")
    w.boots("dark_hide", "brown_boot", "black", "fur_light")
    w.strap("Baldric", [(-46, 1.12), (-24, 1.02), (0, .90), (26, .79), (58, .70)], .034, .080, "dark_hide")
    w.wrap("WarBelt", [(.535, .040), (.540, .082), (.562, .088), (.690, .084), (.712, .078), (.717, .040)], ["bronze", "bronze", "dark_hide", "bronze", "bronze", "bronze"])
    w.badge("BeltPlate", 0, .625, .095, HEX, .205, "gold", "bronze", thick=.040, inset=.28)
    w.tiles("BeltPlates", [(s * a, .625, .088, .100, .085) for s in (-1, 1) for a in (36, 70, 104, 138, 172)], ((0, .5), (.5, 0), (0, -.5), (-.5, 0)), "gold", "bronze", thick=.030)
    w.skirt("Hide", [(.60, .030), (.46, .070), (.320, .110)], "dark_hide", "dark_hide", start=4, swing=False, columns=18, rag=.02)
    for r, (z, gap, count, long) in enumerate(((.415, .090, 15, .175), (.525, .062, 14, .165))):
        w.tufts(f"FurSkirt{r}", [(at(a, z + (.012 if k % 2 else -.012), gap), (around(a, .42, -1)).normalized() * long * (1.12 if k % 3 else .88), .215, .095)
                                for k, a in enumerate(8 + 344 * (k + .5 * r) / count for k in range(count))], "fur_light" if r else "fur_brown")
    w.tabard("Loincloth", 14, .57, .24, .055, "rust", "rust", rag=.03)
    # The wolf lies across the shoulders, its head on the left one and its forelegs down the chest.
    w.mantle("Hide2", "wolf_dark", "wolf_dark", low=-.26, start=24, columns=22, wide=.01)
    w.fur("Pelt", ((.88, 15, .17), (.62, 14, .17), (.36, 13, .16), (.12, 11, .13)), ("wolf_dark", "wolf_fur", "wolf_dark", "wolf_fur"), start=22, lift=.020)
    with w.on("chest"):
        for sign, side in sides():
            w.horn(side + "Foreleg", ZONE, [shoulder(sign * 32, .30, lift=.06), shoulder(sign * 24, .80, lift=.04), at(sign * 19, .905, .110), at(sign * 17, .820, .105)], [.060, .072, .062, .055], ["wolf_fur", "wolf_fur", "wolf_pale", "wolf_pale"], sides=7)
            w.tufts(side + "Claws", [(at(sign * (12 + 5 * k), .805, .135), (0, -.030, -.055), .032, .032) for k in range(3)], "horn_dark")
        w.tufts("Fangs", [(at(a, 1.005 - .035 * cos(radians(a * 6)), .070), (0, -.018, -.090), .044, .040) for a in (-10, 0, 10)], "bone_mid")
        place = Matrix.Translation((.565, -.12, 1.245)) @ Matrix.Rotation(radians(22), 4, "Z") @ Matrix.Rotation(radians(14), 4, "X") @ Matrix.Scale(1.06, 4)
        head = w.loft("WolfHead", [(-.20, -.02, .12, .10), (-.10, .01, .185, .155), (.04, .015, .195, .160), (.15, -.005, .150, .120), (.20, -.030, .098, .078), (.33, -.050, .076, .060), (.40, -.055, .055, .044)],
                      lambda row, side: "wolf_pale" if side in (0, 1, 11) or row > 4 else "wolf_fur" if side in (2, 3, 9, 10) else "wolf_dark", crease=30)
        w.eyes(head, (.075, -.17, .060), (.150, -.10, .075), .040, brow="wolf_pale", lift=.034)
        parts = [head, *w.parts["Torso"][-4:]]
        parts.append(w.loft("WolfNose", [(.39, -.030, .030, .020), (.425, -.034, .040, .028), (.445, -.040, .022, .018)], lambda row, side: "black", sides=6))
        for sign, side in sides():
            parts.append(w.ear("Wolf" + side + "Ear", mirrored([(.05, .02, .12), (.070, .02, .21), (.120, .04, .275), (.170, .03, .19), (.175, .03, .08)], sign), (0, .11, 0), "wolf_fur", "black"))
        for part in parts:
            w.move(part, place)
    w.bracers("dark_hide", "bronze")
    for sign, side in sides():
        w.pauldron("Pad", side, "dark_hide", "bronze", wide=.185, deep=.215, high=.140, low=1.115, x=.470)
        with w.on(arm, "Limbs"):
            w.tufts(side + "BracerFur", [((sign * .545, .118 * cos(t), ARM + .118 * sin(t)), (sign * -.080, .055 * cos(t), .055 * sin(t)), .085, .05) for t in (2 * pi * k / 9 for k in range(9))], "fur_light")


# --- Plate -----------------------------------------------------------------------------------------------------------

def plate_limbs(w, metal, edge, cloth, glove=None):
    w.sleeves(cloth)
    w.bracers(metal, edge)
    w.gloves(glove or metal, edge)
    w.boots(cloth, cloth, "black")
    w.greaves(metal, edge)
    w.sabatons(metal, edge)


def scavenged_plate(w):
    w.shirt("stain")
    plate_limbs(w, "worn_dull", "rust_iron", "stain", "dark_hide")
    w.cuirass("worn_dull", "rust_iron", belly="rust_iron")
    w.tassets("worn_dull", "rust_iron", count=2, low=.355)
    w.girdle("dark_hide", "dull", gap=.075)
    w.tabard("TornTabard", 24, .56, .19, .055, "rag", "stain", rag=.045, lining="stain")
    w.pauldron("Great", "Right", "worn_dull", "rust_iron", wide=.250, deep=.275, high=.240, low=1.135, x=.460, count=10, square=.72)
    w.guard("Right", "worn_dull", "rust_iron", .13)
    w.lames("Left", "worn_dull", "rust_iron", count=2, size=.86)
    with w.on("shoulder_cap.r", "Limbs"):
        w.tufts("RightShoulderBoss", [((-.365, -.232, 1.235), (.012, -.050, 0), .130, .130)], "dull")
    rust(w, "rust_iron")


def captain_plate(w):
    w.shirt("navy")
    plate_limbs(w, "steel", "dull", "navy")
    w.cuirass("steel", "dull")
    w.tassets("steel", "dull", count=3, low=.300)
    w.girdle("tan_hide", "dull", gap=.075)
    w.skirt("ArmingSkirt", [(.60, .028), (.45, .045), (.30, .062)], "navy", "navy", start=2, swing=False, columns=16)
    w.lames("Right", "steel", "dull", count=4, size=1.10)
    w.guard("Right", "steel", "dull", .10)
    # The cape is gathered over the left shoulder and hangs behind.
    w.mantle("Drape", "royal_calm", "royal", low=-.30, wide=.05, start=-32, end=196, columns=20, lining="navy", lift=.022)
    w.roll("Gather", "royal_calm", .058, edge="royal")
    w.cape("Cape", "royal_calm", "royal", length=.86, start=112, end=236, lining="navy")
    with w.on("chest"):
        w.badge("Clasp", -34, 1.080, .165, HEX, .120, "silver", "dull", thick=.036)


def reaver_plate(w):
    w.shirt("coal_cloth")
    plate_limbs(w, "iron", "dull_dark", "coal_cloth", "dark_hide")
    w.cuirass("iron", "dull_dark")
    w.skirt("TornSkirt", [(.60, .034), (.47, .060), (.330, .095), (.205, .125)], "coal_cloth", "coal_cloth", start=10, rag=.055, columns=24)
    w.tassets("iron", "dull_dark", count=2, low=.365, out=.105)
    w.girdle("dark_hide", "dull", gap=.075)
    for side in ("Left", "Right"):
        w.pauldron("Plate", side, "iron", "dull_dark", wide=.230, deep=.258, high=.210, low=1.145, x=.450, count=10, square=.74)
        w.spikes("Spikes", side, [(.450, -.06, 1.345, (.30, -.12, 1), .22), (.450, .13, 1.325, (.30, .35, 1), .18), (.560, .04, 1.290, (.9, .05, .7), .19), (.570, -.14, 1.225, (.9, -.4, .4), .14), (.565, .19, 1.220, (.9, .45, .4), .14)], "steel", .090)
    for sign, side in sides():
        with w.on(arm, "Limbs"):
            w.tufts(side + "ArmSpikes", [((sign * x, y, ARM + z), Vector((0, y, z + .02)).normalized() * .095, .060, .060) for x in (.575, .680) for y, z in ((0, .136), (-.100, .092), (.100, .092))], "steel")
    w.fur("Collar", ((.56, 13, .15), (.32, 12, .15), (.10, 11, .12)), ("black_fur", "ash_fur", "black_fur"), start=24, lift=.030)
    rust(w, "rust_iron")


def paladin_plate(w):
    w.shirt("navy")
    plate_limbs(w, "white_plate", "gold", "navy")
    w.cuirass("white_plate", "gold", keel=.015)
    w.tassets("white_plate", "gold", count=2, low=.320)
    w.wrap("Waistband", [(.560, .040), (.566, .078), (.622, .078), (.628, .040)], "gold")
    w.skirt("ArmingSkirt", [(.60, .028), (.45, .045), (.30, .062)], "navy", "navy", start=2, swing=False, columns=16)
    w.tabard("Tabard", 21, .57, .15, .075, "ivory", "gold", lining="sand")
    w.tabard("BackTabard", 24, .57, .15, .075, "ivory", "gold", lining="sand", angle=180)
    with w.on("chest"):
        w.badge("Sun", 0, 1.000, .102, HEX, .120, "gold", thick=.032)
        y = -girth(0, 1.0) - .100
        rays = []
        for k in range(8):
            t = 2 * pi * k / 8
            rays.append(((.075 * sin(t), y + .010 * abs(sin(t)) * 2, 1.0 + .075 * cos(t)), (.075 * sin(t), .012 * abs(sin(t)), .075 * cos(t)), .046, .036))
        w.tufts("SunRays", rays, "gold")
    for sign, side in sides():
        w.pauldron("Round", side, "white_plate", "gold", wide=.262, deep=.285, high=.245, low=1.130, x=.465, count=14, square=.94)
        w.guard(side, "white_plate", "gold", .13)
        w.pauldron("Under", side, "white_plate", "gold", wide=.170, deep=.215, high=.120, low=1.055, x=.510)
        with w.on("shoulder_cap" + (".l" if sign > 0 else ".r"), "Limbs"):
            w.horn(side + "ShoulderDisc", ZONE, mirrored([(.350, -.215, 1.205), (.350, -.268, 1.205), (.350, -.292, 1.208), (.350, -.300, 1.208)], sign), [.055, .072, .052, .010], ["gold"] * 4, sides=8)


def black_knight_plate(w):
    w.shirt("crimson_deep")
    plate_limbs(w, "coal", "silver", "crimson_deep")
    w.cuirass("coal", "silver", keel=.045)
    w.skirt("SplitSkirt", [(.60, .036), (.48, .066), (.340, .120), (.170, .190), (.140, .192)], "crimson_deep", "crimson", start=30, columns=22, lining="black")
    w.tassets("coal", "silver", count=3, low=.320, out=.120)
    w.girdle("dark_hide", "silver", gap=.075)
    # A bevor stands before the chin, slit for breath.
    rings = []
    angles = [-62, -40, -24, -10, 10, 24, 40, 62]
    for z, radius in ((1.150, .330), (1.200, .395), (1.275, .432), (1.292, .432)):
        out = [around(a, radius + .035 * max(0, 1 - abs(a) / 45), z - .040 * (abs(a) / 62) ** 2 * (z > 1.21)) for a in angles]
        rings.append([tuple(p) for p in out] + [tuple(p + around(a, -.040, 0)) for p, a in reversed(list(zip(out, angles)))])
    with w.on("chest"):
        w.bands("Bevor", ZONE, rings, ["silver", "coal", "silver", "silver"], crease=24, sockets={(1, k): ("black", .030, .26) for k in (2, 4)})
    for side in ("Left", "Right"):
        w.pauldron("Under", side, "coal", "silver", wide=.180, deep=.225, high=.130, low=1.060, x=.505)
        w.pauldron("Keel", side, "coal", "silver", wide=.245, deep=.272, high=.205, low=1.140, x=.460, count=10, square=.66, keel=.055)
        w.guard(side, "coal", "silver", .13)


SUITS = {function.__name__: function for function in (
    hermit_robe, astrologer_robe, scholar_robe, druid_robe, regal_vestments, studded_brigandine, hunter_coat, shadow_garb,
    rusty_scales, war_mail, dragon_hide, chieftain_harness, scavenged_plate, captain_plate, reaver_plate, paladin_plate, black_knight_plate)}


def stage(output, names):
    """Model each suit and write it with the material of every palette cell it draws."""
    for name in names:
        swatches = Swatches()
        suit = Suit(load_rig("barbarian"), swatches)
        SUITS[name](suit)
        parts = suit.parts["Torso"] + suit.parts["Limbs"]
        print("SUIT", name, *(sum(len(p.vertices) - 2 for part in suit.parts[zone] for p in part.data.polygons) for zone in ("Torso", "Limbs")), "triangles")
        export(parts, output / (name + ".glb"), name, suit.rig)
        export_display(suit.parts["Torso"], suit.parts["Limbs"], output / (name + "_display.glb"), name + "Display", SHELLS)
        (output / (name + ".json")).write_text(json.dumps(swatches.palette.kinds))


if __name__ == "__main__":
    job = json.loads(Path(sys.argv[-1]).read_text())
    stage(Path(job["output"]), job["names"])
