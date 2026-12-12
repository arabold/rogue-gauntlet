"""Minotaur facial forms in the large rig's rest frame. Front is -Y, up is Z."""
from math import cos, pi, sin


def muzzle():
    """Loft the bridge, nose, frown and chin together. Turn the nostril rims inward into dark cups."""
    # Each row runs from the centerline across the visible face, then into the cheek.
    # The back of the muzzle seats inside the head. The two lip rows dip towards the corners.
    rows = [
        (3.236, .094, .872, .049, .024),
        (3.126, .179, 1.008, .068, .016),
        (3.074, .207, 1.114, .078, .010),
        (3.017, .221, 1.137, .084, .005),
        (2.911, .218, 1.117, .086, .000),
        (2.858, .24, 1.096, .085, .012),
        (2.823, .251, 1.098, .091, .051),
        (2.807, .253, 1.077, .090, .067),
        (2.782, .254, 1.072, .087, .049),
        (2.754, .256, 1.096, .103, .037),
        (2.635, .232, 1.034, .124, .009),
        (2.562, .153, .915, .081, .000),
    ]
    vertices, faces, slots = [], [], []
    indices = {}

    def point(x, depth, z):
        key = (x, -depth, z)
        if key not in indices:
            indices[key] = len(vertices)
            vertices.append(key)
        return indices[key]

    def face(corners, slot="muzzle"):
        faces.append(corners if sign == 1 else corners[::-1])
        slots.append(slot)

    for sign in (1, -1):
        grid = []
        for i, (z, width, depth, curve, dip) in enumerate(rows):
            row = []
            for j, t in enumerate((0, .23, .51, .80, 1)):
                if i == 3 and j == 2:  # inside the nostril
                    row.append(None)
                    continue
                height = z - dip * t**2
                if i == 7 and j == 3:
                    height -= .009
                row.append(point(sign * width * t, depth - curve * t**2, height))
            # Seat the cheek just behind the trim plane, then turn into the skull on a short bevel.
            rise = max(0, 2.707 - z)
            row += [point(sign * width * 1.04, (.78 if i == 0 else .810) + rise * .30, z - dip + rise * .17),
                    point(sign * width * .54, .745 + rise * .34, z - dip * .5 + rise * .60),
                    point(0, .711 + rise * .38, z + rise * .65)]
            grid.append(row)
        for i, (upper, lower) in enumerate(zip(grid, grid[1:])):
            for j in range(len(upper) - 1):
                if i in (2, 3) and j in (1, 2):
                    continue
                slot = "hide" if i == 0 else "dark" if i == 7 and j < 3 else "muzzle"
                face([upper[j], lower[j], lower[j+1], upper[j+1]], slot)
        face(grid[0], "hide")
        face(grid[-1][::-1])

        rim = [grid[i][j] for i, j in ((2, 1), (3, 1), (4, 1), (4, 2), (4, 3), (3, 3), (2, 3), (2, 2))]
        for radius, depth, slot in ((1, 1.110, "muzzle"), (.82, 1.095, "muzzle"), (.62, 1.040, "dark")):
            inner = []
            for k in range(8):
                angle = (3+k) * pi / 4
                x = .116 + radius * (.048 * cos(angle) + .012 * sin(angle))
                inner.append(point(sign*x, depth - .38 * (x-.116) + .008 * sin(angle), 2.998 + radius * .060 * sin(angle)))
            for k in range(8):
                face([rim[k-1], rim[k], inner[k], inner[k-1]], slot)
            rim = inner
        face(rim, "dark")
    return vertices, faces, slots


def ring():
    """A U-shaped path tucks the brass ends into the nostril cups."""
    vertices, faces = [], []
    for i in range(19):
        t = pi * i / 18
        for j in range(8):
            a = 2*pi*j/8
            r = .113 + .025*cos(a)
            vertices.append((r*cos(t), -1.028 - .149*sin(t)**.45 - .025*sin(a), 2.993 - r*1.26*sin(t)))
            if i:
                now = i*8+j
                nxt = i*8+(j+1)%8
                faces.append([now-8, nxt-8, nxt, now])
    faces.extend([list(range(7, -1, -1)), list(range(144, 152))])
    return vertices, faces, ["brass"] * len(faces)
