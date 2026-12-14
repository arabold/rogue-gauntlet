"""Color and trim studies on the original KayKit Rogue_Hooded shell."""

from pathlib import Path

import numpy as np
from mathutils import Vector

from forms import ZONE, cord, panel, plate


def brow_lift(y, z):
    """Lift the front hem over the playable Rogue's eyebrows without widening the cheeks."""
    return (
        0.085
        * min(1, max(0, (-y - 0.32) / 0.13))
        * min(1, max(0, (z - 0.34) / 0.15))
        * min(1, max(0, (0.89 - z) / 0.20))
    )


def rogue_cowl(w, cloth, fold):
    """Keep the donor's exterior intact and close the hidden seam where its face was attached."""
    with np.load(Path(__file__).with_name("rogue_cowl.npz")) as donor:
        # The standalone hero wears a full scalp under the hood. Ease only the upper shell.
        vertices = []
        for x, y, z in donor["vertices"]:
            ease = min(1, max(0, (y - 0.60) / 0.20))
            vertices.append(
                (x * (1 + 0.085 * ease), -z * (1 + 0.05 * ease), y + 0.035 * ease + brow_lift(-z, y))
            )
        faces = donor["faces"].tolist()
    boundary = set()
    for face in faces:
        for a, b in zip(face, face[1:] + face[:1]):
            if (b, a) in boundary:
                boundary.remove((b, a))
            else:
                boundary.add((a, b))
    slots = [cloth] * len(faces)
    center = len(vertices)
    vertices.append((0, 0, 0.32))
    for a, b in sorted(boundary):
        faces.append((b, a, center))
        slots.append("shadow")
    w.mesh("KayKitRogueCowl", ZONE, vertices, faces, slots, crease=48)

    # The lower wrap rolls outward, then turns back under the nose panel.
    # Narrow the return at the temples so the groove dies into the hood.
    rows = []
    for half in [
        [
            (0, -0.435, 0.025),
            (0.125, -0.427, 0.041),
            (0.245, -0.405, 0.069),
            (0.346, -0.363, 0.112),
            (0.414, -0.303, 0.151),
        ],
        [
            (0, -0.512, 0.077),
            (0.125, -0.492, 0.090),
            (0.245, -0.450, 0.124),
            (0.346, -0.396, 0.162),
            (0.414, -0.322, 0.202),
        ],
        [
            (0, -0.554, 0.185),
            (0.125, -0.533, 0.195),
            (0.245, -0.485, 0.222),
            (0.346, -0.411, 0.259),
            (0.414, -0.332, 0.282),
        ],
        [
            (0, -0.513, 0.208),
            (0.125, -0.492, 0.214),
            (0.245, -0.451, 0.235),
            (0.346, -0.401, 0.265),
            (0.414, -0.329, 0.285),
        ],
        [
            (0, -0.556, 0.326),
            (0.125, -0.538, 0.324),
            (0.245, -0.483, 0.318),
            (0.346, -0.413, 0.313),
            (0.414, -0.333, 0.308),
        ],
        [
            (0, -0.531, 0.347),
            (0.125, -0.517, 0.344),
            (0.245, -0.467, 0.337),
            (0.346, -0.403, 0.329),
            (0.414, -0.323, 0.322),
        ],
    ]:
        rows.append([(-x, y, z) for x, y, z in reversed(half[1:])] + half)
    plate(w, "FoldedVeil", rows, [fold, fold, fold, fold, fold], depth=0.072, edge=fold, crease=40)


def brow(side):
    """Trace the rolled edge from the forehead to the temple."""
    return [
        Vector((side * x, y, z + brow_lift(y, z)))
        for x, y, z in [
            (0, -0.589, 0.578),
            (0.100, -0.554, 0.548),
            (0.206, -0.501, 0.509),
            (0.333, -0.439, 0.444),
            (0.406, -0.406, 0.396),
            (0.455, -0.376, 0.266),
            (0.419, -0.367, 0.132),
        ]
    ]


def emberfall(w):
    rogue_cowl(w, "mulberry", "wine")
    for s in (-1, 1):
        path = brow(s)
        cord(w, f"LeatherWelt{s}", path, "leather", 0.014)
        for i, (a, b) in enumerate(zip(path, path[1:])):
            cord(
                w,
                f"Stitch{s}_{i}",
                [a.lerp(b, t) + Vector((0, -0.013, 0)) for t in (0.20, 0.72)],
                "thread",
                0.005,
                sides=4,
            )


def tideveil(w):
    rogue_cowl(w, "lagoon", "pine")
    for s in (-1, 1):
        path = brow(s)
        cord(w, f"GoldPiping{s}", path, "champagne", 0.011)
        for i in range(1, 4):
            a, b = path[i : i + 2]
            center = a.lerp(b, 0.5) + Vector((s * 0.014, -0.010, 0.044))
            axis = (b - a) * 0.45
            across = Vector((s * 0.012, 0, 0.024))
            panel(
                w,
                f"Leaf{s}_{i}",
                [center - axis, center + across, center + axis, center - across],
                "champagne",
                "bronze",
                thickness=0.036,
                inset=0.20,
                bulge=0.009,
            )
    panel(
        w,
        "Setting",
        [(0, -0.618, 0.816), (0.065, -0.586, 0.716), (0, -0.604, 0.624), (-0.065, -0.586, 0.716)],
        "champagne",
        "bronze",
        thickness=0.057,
        inset=0.20,
        bulge=0.015,
    )
    panel(
        w,
        "Quartz",
        [(0, -0.630, 0.779), (0.039, -0.620, 0.717), (0, -0.628, 0.661), (-0.039, -0.620, 0.717)],
        "moonstone",
        "teal",
        inset=0.85,
        bulge=0.028,
        thickness=0.031,
    )


def recolor(parts, base, palette, swatch):
    """Move only the cloth UVs to a new atlas ramp, keeping the authored shading and trim."""
    shell, mask = {"emberfall_hood": ("mulberry", "wine"), "tideveil_hood": ("lagoon", "pine")}[base]
    meshes = {part.name: part.data for part in parts}
    for name, original in (("SM_KayKitRogueCowl", shell), ("SM_FoldedVeil", mask)):
        src_row, src_col, start, end = palette[original]
        row, col, highlight, low = swatch["hood" if original == shell else "mask"]
        for loop in meshes[name].uv_layers.active.data:
            u, v = loop.uv
            if int(u * 8) != src_col or int((1 - v) * 4) != src_row:
                continue
            t = ((1 - v) * 4 - src_row - start) / (end - start)
            shade = highlight + (low - highlight) * t
            loop.uv = ((col + 0.48) / 8, 1 - (row + shade) / 4)
