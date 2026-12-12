"""Make the chapel statue's closed stone figure from the animated Gargoyle.

From the project root, capture the pose and then cast it with the Studio environment:

    blender -b --factory-startup -P asset-studio/items/pose_kaykit.py -- assets/custom-monsters/gargoyle/gargoyle.glb Idle /tmp/gargoyle.npz
    .venv/bin/python asset-studio/items/cast_gargoyle.py /tmp/gargoyle.npz
    .venv/bin/python asset-studio/studio.py item build furnishings/statue_gargoyle
    .venv/bin/python asset-studio/studio.py item export furnishings/statue_gargoyle
"""
from pathlib import Path
import sys

import fast_simplification
import numpy as np
from scipy import ndimage
from skimage.measure import marching_cubes


def cast(vertices, faces):
    """Seal openings between the animated shells while retaining the thin wing edges."""
    step = .008
    origin = vertices.min(0) - step * 10
    points = (vertices - origin) / step
    field = np.zeros(np.ceil(points.max(0) + 10).astype(int), bool)
    for triangle in points[faces]:
        # Sample each triangle more densely than the grid, including its longest edge.
        edges = triangle - np.roll(triangle, 1, axis=0)
        n = max(1, int(np.ceil(np.linalg.norm(edges, axis=1).max() * 1.6)))
        i, j = np.tril_indices(n + 1)
        a, b, c = triangle
        samples = a + ((i - j)[:, None] * (b - a) + j[:, None] * (c - a)) / n
        field[tuple(np.rint(samples).astype(int).T)] = True

    # Fill the interior on an expanded shell, then shrink just the core back to size.
    core = ndimage.binary_fill_holes(ndimage.maximum_filter(field, 13))
    field |= ndimage.minimum_filter(core, 13)
    field = ndimage.binary_fill_holes(ndimage.gaussian_filter(field.astype('f'), 1.1) > .2)
    labels, _ = ndimage.label(field)
    body = labels == np.bincount(labels.ravel())[1:].argmax() + 1
    surface = ndimage.gaussian_filter(body.astype('f'), 1)
    verts, tris, *_ = marching_cubes(surface, level=.5, gradient_direction='ascent', allow_degenerate=False)
    # Reserve the rest of the statue's triangle budget for the stepped plinth.
    return fast_simplification.simplify(verts.astype(float) * step + origin, tris.copy(), target_count=5900)


if __name__ == '__main__':
    with np.load(sys.argv[1]) as pose:
        v, f = cast(pose['GargoyleBody__v'], pose['GargoyleBody__f'])
    target = Path(__file__).parent / 'meshes/gargoyle_idle.npz'
    np.savez_compressed(target, GargoyleBody__v=v, GargoyleBody__f=f)
