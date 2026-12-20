"""Bakes the dungeon surface shader's relief texture: one tiling image that `dungeon_surface.gdshader` reads once per
pixel for both its grain and its damp patches.

    R, G  the grain's surface normal (x, y), from a fractal height field
    B     the damp mask, spread evenly over 0..1 so the shader's damp cover is the share of floor that is damp
    A     the grit: fine mottling a few centimetres across for sand and earth, centred on one half

Both fields are filtered noise in frequency space, so they tile without a seam. Run from the repository root:
    ./.venv/bin/python asset-studio/tiles/surface_relief.py [out.png]
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

SIZE = 512  # texels; the shader spreads one repeat over `relief_size` metres
OUT = Path('scenes/levels/lighting/surface_finishes/surface_relief.png')


def tiling_noise(rng, falloff, low=0.0, high=np.inf):
    """Noise whose spectrum falls with frequency**-falloff between `low` and `high` cycles per repeat; unit variance."""
    fx = np.fft.fftfreq(SIZE) * SIZE
    frequency = np.hypot(*np.meshgrid(fx, fx))
    gain = np.where((frequency > low) & (frequency < high), np.maximum(frequency, 1.0) ** -falloff, 0.0)
    field = np.fft.ifft2(np.fft.fft2(rng.standard_normal((SIZE, SIZE))) * gain).real
    return field / field.std()


def main():
    rng = np.random.default_rng(20261220)
    # Pits and chips a few centimetres wide over shallow undulation about a tile wide.
    height = tiling_noise(rng, 1.0, low=6.0) * 0.55 + tiling_noise(rng, 1.6, low=1.5, high=9.0)
    slope_x = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 0.5
    slope_y = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * 0.5
    scale = 0.33 / max(slope_x.std(), slope_y.std())  # most slopes sit inside the 0..1 range
    normal = np.clip(np.dstack([-slope_x, -slope_y]) * scale, -1, 1) * 0.5 + 0.5
    # Patches a few metres across; ranks make every value equally common.
    damp = tiling_noise(rng, 2.2, low=0.5, high=14.0)
    ranks = np.argsort(np.argsort(damp, axis=None)).reshape(damp.shape) / (damp.size - 1)
    # Clumps of grains, two to eight pixels wide at the game's camera so they neither shimmer nor blur away.
    grit = np.clip(tiling_noise(rng, 0.6, low=25.0, high=140.0) * 0.2 + 0.5, 0, 1)
    pixels = np.dstack([normal, ranks, grit])
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else OUT
    Image.fromarray((pixels * 255 + 0.5).astype(np.uint8), 'RGBA').save(out)
    print(f'wrote {out} ({SIZE}x{SIZE})')


if __name__ == '__main__':
    main()
