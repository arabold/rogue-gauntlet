"""Trace the Sallet's bowl, turned tail, and raised sight from its concept."""

from math import cos, exp, pi, sin, tau

from blender.wearable import outline
from forms import ZONE, cord, rivet
from mathutils import Vector


# Each section gives the height, half-width, and front and rear depths.
# The lower rear bends out into the helmet's continuous turned tail.
BOWL = [
    (0.145, 0.453, 0.444, 0.939),
    (0.175, 0.478, 0.466, 0.946),
    (0.205, 0.482, 0.482, 0.889),
    (0.275, 0.497, 0.524, 0.762),
    (0.380, 0.529, 0.554, 0.665),
    (0.520, 0.554, 0.574, 0.605),
    (0.687, 0.582, 0.584, 0.584),
    (0.824, 0.565, 0.567, 0.548),
    (0.948, 0.501, 0.512, 0.482),
    (1.049, 0.412, 0.429, 0.396),
    (1.124, 0.307, 0.315, 0.295),
    (1.177, 0.187, 0.198, 0.180),
    (1.198, 0.069, 0.075, 0.066),
]
LOWER_EDGE = [0.727, 0.708, 0.649, 0.531, 0.358, 0.281, 0.222, 0.193, 0.171, 0.159, 0.154, 0.150, 0.147]
DENTS = ((1.34, 0.805, 0.023), (-2.16, 0.560, 0.022))


def profile(z):
    for low, high in zip(BOWL, BOWL[1:]):
        if z <= high[0]:
            t = (z - low[0]) / (high[0] - low[0])
            return tuple(a + (b - a) * t for a, b in zip(low[1:], high[1:], strict=True))
    return BOWL[-1][1:]


def rim_height(angle):
    column = min(angle % tau, (-angle) % tau) * 12 / pi
    first = min(int(column), len(LOWER_EDGE) - 2)
    blend = column - first
    return LOWER_EDGE[first] * (1 - blend) + LOWER_EDGE[first + 1] * blend


def bowl(wearable):
    """Fit the swept profile as one continuous sheet, including the curled rim."""
    sides = 24
    angles = [tau * i / sides for i in range(sides)]
    unit = list(outline(1, 1, sides, 0.91))
    rows = []
    for t in (0, 0.027, 0.081, 0.18, 0.31, 0.47, 0.62, 0.75, 0.86, 0.93, 1):
        row = []
        for angle, (x, y) in zip(angles, unit, strict=True):
            lower = rim_height(angle)
            z = lower + t * (BOWL[-1][0] - lower)
            width, front, back = profile(z)
            press = sum(
                depth * exp(-((sin((angle - at) / 2) * 2 / 0.26) ** 2) - ((z - height) / 0.116) ** 2)
                for at, height, depth in DENTS
            )
            turn = 0.022 * max(0, y) * (1 - min(1, t / 0.11)) ** 2
            row.append((x * (width - press + turn), y * ((front if y < 0 else back) - press + turn), z))
        rows.append(row)

    outer = [v for row in rows for v in row]
    count = len(outer)
    inner = [(x * 0.94, y * 0.945, z - 0.022) for x, y, z in outer]
    faces, slots = [], []
    for r in range(len(rows) - 1):
        for i in range(sides):
            a = r * sides + i
            b = r * sides + (i + 1) % sides
            quad = (a, b, b + sides, a + sides)
            faces.extend((quad, tuple(index + count for index in reversed(quad))))
            slots.extend(("pale" if r == 0 else "steel", "shadow"))
    for a in range(sides):
        b = (a + 1) % sides
        faces.append((b, a, a + count, b + count))
        slots.append("slate")
    top = tuple(range(count - sides, count))
    faces.extend((top, tuple(v + count for v in reversed(top))))
    slots.extend(("steel", "shadow"))
    wearable.mesh("ContinuousSweptBowl", ZONE, outer + inner, faces, slots, crease=48)

    # The overlapped crown joint is broad at the brow and tapers before the tail.
    cord(
        wearable,
        "RaisedCrownOverlap",
        [
            (0, -0.593, 0.794),
            (0, -0.564, 0.877),
            (0, -0.498, 0.984),
            (0, -0.392, 1.089),
            (0, -0.258, 1.156),
            (0, -0.129, 1.187),
            (0, 0.015, 1.198),
            (0, 0.144, 1.186),
            (0, 0.278, 1.144),
            (0, 0.398, 1.074),
        ],
        "slate",
        0.045,
        sides=7,
    )
    cord(
        wearable,
        "CrownJointBrightEdge",
        [
            (0.030, -0.606, 0.796),
            (0.032, -0.577, 0.883),
            (0.032, -0.511, 0.997),
            (0.031, -0.400, 1.103),
            (0.028, -0.262, 1.178),
            (0.026, -0.128, 1.212),
            (0.026, 0.016, 1.226),
            (0.024, 0.142, 1.210),
            (0.021, 0.276, 1.158),
            (0.014, 0.390, 1.084),
        ],
        "pale",
        0.013,
        sides=5,
    )


def sight_curve(points):
    """Round the long spans across the face while preserving the hinge and corner landmarks."""
    curve = []
    for i, point in enumerate(points):
        curve.append(point)
        if i in (2, 3, 4, 5, 14, 15, 16, 17):
            a, b, c, d = map(Vector, points[i - 1:i + 3])
            curve.append(tuple((9 * (b + c) - a - d) / 16))
    return curve


def visor(wearable):
    """Keep the traced hinge sweep, shaped chin and raised sight on one visor."""
    # Order follows the upper edge from the left hinge, then around the chin.
    skin = [
        (-0.529, -0.341, 0.746),
        (-0.497, -0.464, 0.717),
        (-0.297, -0.552, 0.737),
        (-0.118, -0.589, 0.792),
        (0, -0.601, 0.851),
        (0.118, -0.589, 0.792),
        (0.297, -0.552, 0.737),
        (0.497, -0.464, 0.717),
        (0.529, -0.341, 0.746),
        (0.551, -0.281, 0.706),
        (0.556, -0.306, 0.612),
        (0.506, -0.401, 0.527),
        (0.490, -0.459, 0.343),
        (0.448, -0.491, 0.259),
        (0.270, -0.605, 0.270),
        (0.106, -0.645, 0.291),
        (0, -0.650, 0.319),
        (-0.106, -0.645, 0.291),
        (-0.270, -0.605, 0.270),
        (-0.448, -0.491, 0.259),
        (-0.490, -0.459, 0.343),
        (-0.506, -0.401, 0.527),
        (-0.556, -0.306, 0.612),
        (-0.551, -0.281, 0.706),
    ]
    # One sight frame is routed over the curved mask. The largest lip is below the slot.
    # Matching columns make the shallow joint between the plate and raised bezel explicit.
    base = [
        (-0.382, -0.564, 0.637),
        (-0.335, -0.598, 0.651),
        (-0.246, -0.636, 0.664),
        (-0.111, -0.671, 0.671),
        (0, -0.683, 0.674),
        (0.111, -0.671, 0.671),
        (0.246, -0.636, 0.664),
        (0.335, -0.598, 0.651),
        (0.382, -0.564, 0.637),
        (0.410, -0.546, 0.613),
        (0.412, -0.548, 0.580),
        (0.412, -0.548, 0.526),
        (0.397, -0.556, 0.479),
        (0.365, -0.580, 0.462),
        (0.249, -0.638, 0.468),
        (0.116, -0.671, 0.492),
        (0, -0.686, 0.504),
        (-0.116, -0.671, 0.492),
        (-0.249, -0.638, 0.468),
        (-0.365, -0.580, 0.462),
        (-0.397, -0.556, 0.479),
        (-0.412, -0.548, 0.526),
        (-0.412, -0.548, 0.580),
        (-0.410, -0.546, 0.613),
    ]
    lip = [(x * 0.971, y - 0.041, z + 0.003) for x, y, z in base]
    slot = [
        (-0.339, -0.615, 0.607),
        (-0.300, -0.646, 0.614),
        (-0.222, -0.680, 0.625),
        (-0.101, -0.713, 0.632),
        (0, -0.726, 0.634),
        (0.101, -0.713, 0.632),
        (0.222, -0.680, 0.625),
        (0.300, -0.646, 0.614),
        (0.339, -0.615, 0.607),
        (0.359, -0.595, 0.593),
        (0.361, -0.597, 0.575),
        (0.359, -0.598, 0.547),
        (0.350, -0.605, 0.526),
        (0.327, -0.627, 0.516),
        (0.224, -0.680, 0.523),
        (0.106, -0.711, 0.540),
        (0, -0.726, 0.550),
        (-0.106, -0.711, 0.540),
        (-0.224, -0.680, 0.523),
        (-0.327, -0.627, 0.516),
        (-0.350, -0.605, 0.526),
        (-0.359, -0.598, 0.547),
        (-0.361, -0.597, 0.575),
        (-0.359, -0.595, 0.593),
    ]
    # Sweep a single closed plate through the raised lip and back under the sight.
    # Bow the cheek span forward so the visor rolls into the frame.
    cheek = [
        (Vector(a) + Vector(b)) / 2 - Vector((0, 0.25 * ((a[0] - b[0]) ** 2 + (a[2] - b[2]) ** 2), 0))
        for a, b in zip(skin, base, strict=True)
    ]
    rings = [
        sight_curve(row) for row in (
            skin, cheek, base, lip, slot,
            [(x, y + 0.075, z) for x, y, z in slot],
            [(x, y + 0.069, z) for x, y, z in skin],
        )
    ]
    n = len(rings[0])
    faces, colors = [], []
    for row, color in enumerate(("steel", "steel", "slate", "pale", "slate", "iron", "iron")):
        front = row * n
        back = (row + 1) % len(rings) * n
        for i in range(n):
            j = (i + 1) % n
            faces.append((front + i, front + j, back + j, back + i))
            colors.append(color)
    wearable.mesh("CurvedForgedVisor", ZONE, [v for ring in rings for v in ring], faces, colors, crease=38)

    # Vertical sections keep the shadow surface behind the slit even at the temples.
    sections = []
    for x, y, top in rings[4][:13]:
        x *= 1.08
        y += 0.052
        top += 0.008
        bottom = 0.54 - 0.12 * abs(x) - 0.009
        sections.append([(x, y, bottom), (x, y, top), (x, y + 0.018, top), (x, y + 0.018, bottom)])
    wearable.bands("DarkSightInterior", ZONE, sections, ["shadow"] * len(sections), crease=39)
    cord(wearable, "RolledVisorTop", skin[:10], "steel", 0.011)
    cord(wearable, "TurnedVisorChin", skin[12:21], "slate", 0.019)
    for side in (-1, 1):
        rivet(
            wearable,
            f"LargeVisorPivot{side}",
            (side * 0.554, -0.350, 0.697),
            0.047,
            "slate",
            normal=(side, -0.57, 0),
        )
        rivet(
            wearable,
            f"LowerVisorPin{side}",
            (side * 0.444, -0.505, 0.307),
            0.027,
            "slate",
            normal=(side * 0.7, -1, 0),
        )
        # Seat the liner pins in the skirt instead of placing them in front of it.
        for i, (angle, z) in enumerate(((1.84, 0.323), (2.10, 0.257), (2.52, 0.224))):
            x, y, normal = skirt_pin(angle, z)
            rivet(
                wearable,
                f"TailLinerRivet{side}_{i}",
                (side * x, y, z),
                0.020,
                "slate",
                normal=(side * normal[0], normal[1], 0),
            )


def skirt_pin(angle, z):
    """Sample the same section and angular facets as the tail under each pin."""
    column = angle * 24 / tau
    index = int(column)
    vertices = list(outline(1, 1, 24, 0.91))
    before, after = vertices[index : index + 2]
    x, y = [a + (b - a) * (column - index) for a, b in zip(before, after, strict=True)]
    width, _, depth = profile(z)
    turn = 0.022 * y * (1 - min(1, (z - rim_height(angle)) / 0.11)) ** 2
    return x * (width + turn) * 0.988, y * (depth + turn) * 0.988, (sin(angle), -cos(angle))


def sallet(wearable):
    """Build the Sallet as a continuous shell with a separately hinged visor."""
    bowl(wearable)
    visor(wearable)
