"""Shields made of a suit's own shapes and colors, so they match it.

A shield is modeled around its grip: the hand holds the bar at the origin along x, the board stands before it at -y and
its top is up. x is the shield's left, seen from behind."""

import json
from math import cos, pi, sin
from pathlib import Path
import sys

from mathutils import Vector


sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

from blender.wearable import export
from costumes.headgear import ZONE, Headgear, Swatches, sides
from costumes.suits import SCALE


class Shield(Headgear):
    """A board curved around the arm inside `outline`, the `(x, z)` corners of its left half from the top to the tip."""

    def __init__(self, swatches, outline, depth=.215, bend=.50):
        super().__init__(None, swatches, [ZONE])
        self.depth, self.bend = depth, bend
        self.outline = outline
        self.edge = [*outline, *((-x, z) for x, z in reversed(outline) if x)]

    def face(self, x, z, gap=0):
        """The place of the front at `(x, z)`, `gap` before it. The sides and the tip bend back toward the arm."""
        return Vector((x, -self.depth + self.bend * x * x + .10 * min(0, z + .1) ** 2, z)) + self.out(x, z) * gap

    def out(self, x, z):
        return Vector((2 * self.bend * x, -1, -.20 * min(0, z + .1))).normalized()

    def half(self, z):
        """How far the board reaches to each side at a height."""
        reach = [a[0] + (b[0] - a[0]) * (a[1] - z) / (a[1] - b[1]) for a, b in zip(self.outline, self.outline[1:]) if a[1] >= z >= b[1] and a[1] > b[1]]
        return max(reach, default=0)

    def top(self, x):
        """How high the board reaches at a distance from its middle."""
        return next((a[1] + (b[1] - a[1]) * (abs(x) - a[0]) / (b[0] - a[0]) for a, b in zip(self.outline, self.outline[1:]) if a[0] <= abs(x) <= b[0]), self.outline[0][1])

    def board(self, front, back, thick=.045):
        shares, n = (1, .68, .36), len(self.edge)
        vertices, faces, slots = [], [], []
        for gap in (0, -thick):
            for share in shares:
                vertices += [tuple(self.face(x * share, z * share, gap)) for x, z in self.edge]
            vertices.append(tuple(self.face(0, 0, gap)))
        half = 3 * n + 1
        for side, slot in ((0, front), (half, back)):
            for i in range(n):
                j = (i + 1) % n
                for ring in range(2):
                    a, b = side + ring * n, side + (ring + 1) * n
                    faces.append((a + i, a + j, b + j, b + i))
                faces.append((side + 2 * n + i, side + 2 * n + j, side + half - 1))
                slots += [slot] * 3
        faces += [(i, (i + 1) % n, half + (i + 1) % n, half + i) for i in range(n)]
        self.mesh("Board", ZONE, vertices, faces, slots + [back] * n, crease=30)

    def rim(self, slot, wide=.100, front=.105, back=.060):
        """A thick chamfered rim around the board."""
        n, rings = len(self.edge), []
        points = [self.face(x, z) for x, z in self.edge]
        for i, point in enumerate(points):
            before, after = (point - points[i - 1]).normalized(), (points[(i + 1) % n] - point).normalized()
            out = self.out(*self.edge[i])
            away = (before + after).normalized().cross(out).normalized()
            if away.dot(Vector((point.x, 0, point.z))) < 0:
                away = -away
            wider = min(1.5, 1 / max(.5, before.dot((before + after).normalized())))
            rings += [tuple(point + away * a * wide * wider + out * o) for a, o in
                      ((-.60, -back), (.25, -back), (.42, -back * .4), (.42, front * .4), (.22, front), (-.38, front), (-.60, front * .3))]
        m = 7
        faces = [(i * m + j, i * m + (j + 1) % m, (i + 1) % n * m + (j + 1) % m, (i + 1) % n * m + j) for i in range(n) for j in range(m)]
        self.mesh("Rim", ZONE, rings, faces, [slot] * len(faces), crease=30)

    def scales(self, name, spots, slot, inset=.20, thick=.030, tilt=.034, gap=.018):
        """Pointed scales at `(x, z, width, tallness)`, their lower ends standing off. They end under the rim."""
        vertices, faces, n = [], [], len(SCALE)
        for x, z, wide, tall in spots:
            start, out = len(vertices), self.out(x, z)
            for share, away in ((1, -thick), (1, thick * .4), (1 - inset, thick)):
                for u, v in SCALE:
                    height = z + v * tall * share
                    reach = max(.005 * u, self.half(height) - .03)
                    side = max(-reach, min(reach, x + u * wide * share))
                    height = min(height, self.top(side) - .03)
                    vertices.append(tuple(self.face(side, height, gap) + out * (away + tilt * (.5 - v))))
            faces += [tuple(start + i for i in reversed(range(n))), tuple(start + 2 * n + i for i in range(n))]
            faces += [(start + r * n + i, start + r * n + (i + 1) % n, start + (r + 1) * n + (i + 1) % n, start + (r + 1) * n + i) for r in (0, 1) for i in range(n)]
        self.mesh(name, ZONE, vertices, faces, [slot] * len(faces), crease=24)

    def spine(self, name, x, z, along, long, wide, slot, bend=0, gap=0):
        """A horn out of the board, bent up by `bend` of its length."""
        base, along = self.face(x, z, gap), Vector(along).normalized() * long
        path = [base + along * share + Vector((0, 0, bend * long * share ** 2)) for share in (-.20, .12, .45, .75, 1)]
        self.horn(name, ZONE, path, [wide * r for r in (.50, .50, .38, .21, .02)], [slot] * 5, sides=6, crease=30)

    def grip(self, bar, post):
        """The bar in the hand on two posts, along x through the origin."""
        def ring(center, radius, across, up):
            return [tuple(Vector(center) + Vector(across) * radius * cos(2 * pi * k / 8) + Vector(up) * radius * sin(2 * pi * k / 8)) for k in range(8)]
        self.bands("Grip", ZONE, [ring((x, 0, 0), r, (0, 1, 0), (0, 0, 1)) for x, r in ((-.165, .026), (-.150, .036), (.150, .036), (.165, .026))], [bar] * 4, crease=40)
        for sign, side in sides():
            self.bands(side + "Post", ZONE, [ring((sign * .135, y, 0), r, (1, 0, 0), (0, 0, 1)) for y, r in ((.030, .030), (-.110, .030), (-.150, .052), (-.185, .052))], [post] * 4, crease=40)


def dragon_shield(swatches):
    """The Dragonscale Mail's scales on a broad board, with its bone spines along the shoulders and down the middle."""
    w = Shield(swatches, [(0, .490), (.18, .510), (.365, .570), (.460, .440), (.485, .185), (.440, -.11), (.315, -.405), (.150, -.625), (0, -.750)])
    w.board("dragon_dark", "hide")
    w.rim("dark_hide")
    wide, tall, step = .220, .230, .140
    for row in range(9):
        z = .455 - step * row
        w.scales(f"Scales{row}", [(x, z, wide, tall) for k in range(-3, 4) if abs(x := (k + (row % 2) / 2) * wide * .98) - wide * .42 < w.half(z)], "dragon" if row % 2 else "dragon_light")
    for sign, side in sides():
        for k, (x, z, along, long, thick, bend) in enumerate((
                (.370, .560, (.55, -.35, .85), .300, .145, .10), (.475, .365, (1, -.35, .42), .230, .120, .16),
                (.488, .165, (1, -.35, .22), .190, .105, .16), (.452, -.055, (1, -.35, .06), .155, .090, .16))):
            w.spine(f"{side}Spine{k}", sign * x, z, (sign * along[0], *along[1:]), long, thick, "bone_mid", bend)
    for k, (z, long, thick) in enumerate(((.30, .200, .125), (.06, .175, .112), (-.17, .145, .098), (-.38, .115, .082))):
        w.spine(f"Ridge{k}", 0, z, (0, -1, .55), long, thick, "bone_mid", .12, .045)
    w.grip("dark_hide", "dull")
    return w


SHIELDS = {function.__name__: function for function in (dragon_shield,)}


def stage(output, names):
    """Model each shield and write it with the material of every palette cell it draws."""
    for name in names:
        swatches = Swatches()
        parts = SHIELDS[name](swatches).parts[ZONE]
        print("SHIELD", name, sum(len(p.vertices) - 2 for part in parts for p in part.data.polygons), "triangles")
        export(parts, output / (name + ".glb"), name)
        (output / (name + ".json")).write_text(json.dumps(swatches.palette.kinds))


if __name__ == "__main__":
    job = json.loads(Path(sys.argv[-1]).read_text())
    stage(Path(job["output"]), job["names"])
