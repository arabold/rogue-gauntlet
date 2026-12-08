"""Chunky KayKit-style cut-gem spell crystal geometry.

All five spell crystals (the four elements and arcane) share one bold, upright emerald/octagon-cut gem
silhouette (~0.72 m tall, flat-seated base at y = 0) with crisp angular facets
so every crystal shares a unified item-class silhouette while element colors and
Godot shader treatments distinguish them.
"""

import numpy as np
import manifold3d as mf
from items.solid import Assembly


def _cut_gem(top_slot="glow"):
    """Build a single closed, watertight emerald/octagon-cut upright gem (~0.72 m tall)."""
    angles = np.radians([22.0, 68.0, 112.0, 158.0, 202.0, 248.0, 292.0, 338.0])
    # 5 crisp planar stations -> sharp angular diamond/emerald facets (base -> girdle -> crown -> peak).
    rings = [
        (0.082, 0.064, 0.00),
        (0.228, 0.175, 0.26),
        (0.228, 0.175, 0.46),
        (0.132, 0.100, 0.63),
        (0.022, 0.017, 0.72),
    ]
    pts = []
    for rx, rz, y in rings:
        for a in angles:
            pts.append([rx * np.cos(a), y, rz * np.sin(a)])

    a = Assembly()
    a.add(mf.Manifold.hull_points(np.asarray(pts, float)), "body")
    result = a.build()

    tri = result.verts[result.faces]
    centers = tri.mean(axis=1)
    cross = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
    areas = np.linalg.norm(cross, axis=1)
    normals = cross / np.maximum(areas[:, None], 1e-12)

    az = np.degrees(np.arctan2(centers[:, 2], centers[:, 0])) % 90.0
    is_corner_bevel = (az > 25.0) & (az < 65.0) & (np.abs(normals[:, 1]) < 0.75)
    is_deep = (normals[:, 1] < -0.75) | (is_corner_bevel & (centers[:, 1] < 0.26))
    is_top = (normals[:, 1] > 0.72) | (is_corner_bevel & (centers[:, 1] > 0.46)) | (centers[:, 1] > 0.65)

    slots = np.full(len(result.faces), "body", object)
    slots[is_deep] = "deep"
    slots[is_top] = top_slot
    result.slots = slots
    return result


KINDS = {
    "fire": lambda: _cut_gem("glow"),
    "ice": lambda: _cut_gem("glow"),
    "air": lambda: _cut_gem("glow"),
    "earth": lambda: _cut_gem("light"),
    "arcane": lambda: _cut_gem("glow"),
}


def crystal(design):
    """Build one of the five spell crystals (`fire`, `ice`, `air`, `earth`, `arcane`)."""
    kind = design.get("kind")
    if kind not in KINDS:
        raise ValueError(f"Unknown crystal design {kind!r}; expected one of {sorted(KINDS)}")
    return KINDS[kind]()
