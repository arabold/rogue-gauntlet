"""Mesh construction for the shaped plates, hems, and joinery of the helmet recipes."""

from math import cos, exp, pi, sin, tau

from mathutils import Vector

from blender.wearable import outline

ZONE = "Headgear"


def _compact(vertices, faces):
    """Remove unused grid points at openings before building the Blender mesh."""
    used = sorted({index for face in faces for index in face})
    remap = {old: new for new, old in enumerate(used)}
    vertices = [vertices[i] for i in used]
    faces = [tuple(remap[i] for i in face) for face in faces]
    return vertices, faces


def cap(
    wearable,
    name,
    sections,
    surface,
    lining="shadow",
    *,
    square=0.84,
    sides=24,
    edge=None,
    color=None,
    dents=(),
    opening=(),
):
    """Close a lined shell around its open bottom. Sections define both depth lobes and pitched hems."""
    rows = []
    for height, width, front, back, pitch, rear_drop in sections:
        row = []
        for i, (x, y) in enumerate(outline(1, 1, sides, square)):
            angle = tau * i / sides
            back_weight = max(0, y)
            z = height + pitch * y - rear_drop * back_weight**2
            press = sum(
                depth * exp(-((sin((angle - at) / 2) * 2 / arc) ** 2) - ((z - level) / rise) ** 2)
                for at, level, depth, arc, rise in dents
            )
            row.append((x * (width - press), y * ((front if y < 0 else back) - press), z))
        rows.append(row)
    outer = [point for row in rows for point in row]
    n = len(outer)
    vertices = outer + [(x * 0.940, y * 0.94, z - 0.024) for x, y, z in outer]
    faces, slots = [], []

    # Each opening value counts omitted panels on either side of the front seam.
    # Return exposed edges to the lining, including the steps between different widths.
    def missing(row, column):
        return 0 <= row < len(opening) and min(column % sides, (-column - 1) % sides) < opening[row]

    for row in range(len(rows) - 1):
        for column in range(sides):
            if missing(row, column):
                continue
            a = row * sides + column
            b = row * sides + (column + 1) % sides
            quad = (a, b, b + sides, a + sides)
            faces.extend((quad, tuple(v + n for v in reversed(quad))))
            s = color(row, column, sides) if color else surface
            slots.extend((s, lining))
            if opening:
                adjacent = ((row - 1, column), (row, column + 1), (row + 1, column), (row, column - 1))
                for i, neighbor in enumerate(adjacent):
                    if missing(*neighbor):
                        u, v = quad[i], quad[(i + 1) % 4]
                        faces.append((v, u, u + n, v + n))
                        slots.append(lining)
    for a in range(sides):
        if missing(0, a):
            continue
        b = (a + 1) % sides
        faces.append((b, a, a + n, b + n))
        slots.append(edge or lining)
    crown = tuple(range(n - sides, n))
    faces.extend((crown, tuple(v + n for v in reversed(crown))))
    slots.extend((surface, lining))
    if opening:
        vertices, faces = _compact(vertices, faces)
    wearable.mesh(name, ZONE, vertices, faces, slots, crease=44)
    return rows


def cuff(wearable, name, sections, slots, *, square=0.86, sides=24, nick=0, gap=0):
    """Make an open brim, rim, or reinforcing collar from closed radial sections."""
    vertices = []
    for z, rx, ry, pitch in sections:
        for x, y in outline(rx, ry, sides, square):
            wear = nick * exp(-(((x - 0.50) / 0.18) ** 2) - ((y + 0.38) / 0.19) ** 2)
            vertices.append((x, y, z + pitch * y - wear))
    faces, colors = [], []
    for row, slot in enumerate(slots):
        following = (row + 1) % len(sections)
        for a in range(gap, sides - gap):
            b = (a + 1) % sides
            faces.append((row * sides + a, row * sides + b, following * sides + b, following * sides + a))
            colors.append(slot)
    if gap:
        for end in (gap, sides - gap):
            faces.append(tuple(row * sides + end for row in range(len(sections))))
            colors.append(slots[0])
        vertices, faces = _compact(vertices, faces)
    wearable.mesh(name, ZONE, vertices, faces, colors, crease=33)


def panel(
    wearable, name, outline_points, face, rim, *, axis=(0, -1, 0), thickness=0.058, inset=0.10, bulge=0.018
):
    """Bevel a deep plate toward its external normal and keep its large facets readable."""
    points = [Vector(point) for point in outline_points]
    direction = Vector(axis).normalized()
    center = sum(points, Vector()) / len(points)
    inner = [point.lerp(center, inset) + direction * bulge for point in points]
    back = [point - direction * thickness for point in points]
    return wearable.bands(name, ZONE, [back, points, inner], [rim, rim, face], crease=33)


def wrap(wearable, name, rows, surface, rim, *, arc=1.40, center=0, sides=14):
    """Make a shaped metal lame or cloth fold, open at the ends."""
    angles = [center + arc * (2 * i / sides - 1) for i in range(sides + 1)]
    front = [
        [
            (rx * sin(a), -ry * cos(a), z + rise * (abs(i - sides / 2) / (sides / 2)) ** 1.65)
            for i, a in enumerate(angles)
        ]
        for z, rx, ry, rise in rows
    ]
    wearable.lined_cloth(
        name, front, [rim] + [surface] * (len(rows) - 2), None, rim, thickness=0.063, zone=ZONE
    )


def cord(wearable, name, points, surface, radius, *, sides=5):
    """Follow a plate edge or cloth seam with a narrow, closed strip."""
    centers = [Vector(point) for point in points]
    rows = []
    for i, center in enumerate(centers):
        before = centers[max(0, i - 1)]
        after = centers[min(len(centers) - 1, i + 1)]
        tangent = (after - before).normalized()
        outward = Vector((center.x, center.y, 0.22)).normalized()
        across = tangent.cross(outward).normalized()
        lift = across.cross(tangent).normalized()
        rows.append(
            [
                center + radius * (sin(tau * j / sides) * across + cos(tau * j / sides) * lift)
                for j in range(sides)
            ]
        )
    wearable.bands(name, ZONE, rows, [surface] * len(rows), crease=38)


def rivet(wearable, name, at, radius, surface="steel", *, normal=(0, -1, 0)):
    """Seat a low domed pin along its plate's local normal."""
    n = Vector(normal).normalized()
    u = n.cross(Vector((0, 0, 1))).normalized()
    v = n.cross(u).normalized()
    center = Vector(at)
    rows = [
        [center + n * h + radius * r * (u * cos(tau * i / 8) + v * sin(tau * i / 8)) for i in range(8)]
        for h, r in ((-0.014, 1), (0.005, 1), (0.026, 0.58))
    ]
    wearable.bands(name, ZONE, rows, ["dark steel", surface, surface], crease=37)


def window(wearable, name, outer, inner, surface, rim, thickness=0.041):
    """Build a continuous visor around an opening using corresponding outer and inner outlines."""
    n = len(outer)
    corners = outer + inner
    vertices = corners + [(x, y + thickness, z) for x, y, z in corners]
    loops = (0, n, 3 * n, 2 * n)
    faces, materials = [], []
    for index, low in enumerate(loops):
        high = loops[(index + 1) % 4]
        for a in range(n):
            b = (a + 1) % n
            faces.append((low + a, low + b, high + b, high + a))
            materials.append(surface if index == 0 else rim)
    wearable.mesh(name, ZONE, vertices, faces, materials, crease=33)


def hood(wearable, name, sections, cloth, facing, lining="shadow"):
    """Loft from the face opening back to a closed nape with a returned lining."""
    count = len(sections[0])
    outer = [point for row in sections for point in row]
    half = len(outer)
    center = sum((Vector(point) for point in sections[0]), Vector()) / count
    inner = [(x * 0.932, y * 0.985 + 0.018, center.z + (z - center.z) * 0.931) for x, y, z in outer]
    vertices = outer + inner
    faces, slots = [], []
    for row in range(len(sections) - 1):
        for i in range(count):
            a = row * count + i
            b = row * count + (i + 1) % count
            face = (a, b, b + count, a + count)
            faces.extend((face, tuple(v + half for v in reversed(face))))
            slots.extend((facing if row == 0 else cloth, lining))
    for a in range(count):
        b = (a + 1) % count
        faces.append((a, a + half, b + half, b))
        slots.append(facing)
    nape = tuple(range(half - count, half))
    faces.extend((nape, tuple(v + half for v in reversed(nape))))
    slots.extend((cloth, lining))
    wearable.mesh(name, ZONE, vertices, faces, slots, crease=44)


def plate(w, name, rows, colors, depth=0.035, edge="slate", crease=36):
    """Close a contoured grid with a rear skin and a returned perimeter."""
    width = len(rows[0])
    points = [p for row in rows for p in row]
    n = len(points)
    faces, slots = [], []
    for i, color in enumerate(colors):
        for j in range(width - 1):
            a = i * width + j
            face = (a, a + 1, a + 1 + width, a + width)
            faces.extend((face, tuple(k + n for k in reversed(face))))
            slots.extend((color, edge))
    border = [
        *range(width - 1),
        *range(width - 1, n - 1, width),
        *range(n - 1, n - width, -1),
        *range(n - width, 0, -width),
    ]
    for a, b in zip(border, border[1:] + border[:1]):
        faces.append((a, b, b + n, a + n))
        slots.append(edge)
    w.mesh(name, ZONE, points + [(x, y + depth, z) for x, y, z in points], faces, slots, crease=crease)
