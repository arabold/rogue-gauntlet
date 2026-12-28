"""Depth 25 World-Anchor centerpiece: a colossal, multi-story (~10.8 m tall) forged-iron vertical capstan
standing over a gaping molten pit.

Floor-centered origin (y = 0) facing +Z. Separate parts (`Magma`, `CapstanHead`, `CrystalCore`) export as child
nodes so gameplay can hide the shattered crystal keystone, spin the multi-story capstan free, and cool the pit.
"""

import numpy as np
import manifold3d as mf
from core import kit
from items import crystals, fountains
from items.solid import Assembly, box, lathe, tube


def _stone_pit_and_gear(a):
    """Recessed 4.3 m stone collar, +Z causeway bridge, central anchor shaft, lower gear bed, and front clamp."""
    # Wide pit floor bowl and 16 heavy chamfered collar monoliths around the rim.
    a.add(lathe([(2.18, 0.0), (2.18, 0.14)], 20), 'stone_dark')
    fountains.ring(a, 2.08, 0.56, 0.08, 0.44, 16)

    # Fortified +Z stone causeway deck & front approach step, leading onto the lower clamp housing at hero strike height.
    a.add(box((1.56, 0.12, 1.94), (0.0, 0.06, 1.72), bevel=0.03), 'stone')
    a.add(box((1.62, 0.06, 0.36), (0.0, 0.03, 2.70), bevel=0.02), 'stone_dark')
    for sx in (-0.66, 0.66):
        a.add(box((0.20, 0.10, 1.76), (sx, 0.15, 1.78), bevel=0.025), 'stone_dark')
        a.add(box((0.22, 0.22, 0.22), (sx, 0.22, 2.52), bevel=0.03), 'iron_dark')
        a.add(mf.Manifold.sphere(0.065, 8).translate((sx, 0.36, 2.52)), 'bolt')

    # Massive central forged-iron anchor shaft plunging down into the magma well.
    a.add(lathe([(0.72, 0.04), (0.72, 1.65)], 14), 'iron_dark')

    # Heavy bronze-and-iron lower gear bed (y = 0.56 .. 1.38).
    a.add(lathe([(1.48, 0.56), (1.52, 0.66), (1.52, 1.24), (1.48, 1.34)], 18), 'iron')
    a.add(lathe([(1.60, 0.66), (1.64, 0.74), (1.64, 1.14), (1.60, 1.22)], 18), 'copper')

    # 18 heavy gear teeth + radial structural buttresses + hub rivets.
    tooth_count = 18
    for i in range(tooth_count):
        yaw = i * 360.0 / tooth_count
        rad = np.radians(yaw)
        tx, tz = np.sin(rad) * 1.72, np.cos(rad) * 1.72
        a.add(fountains.stone((0.28, 0.36, 0.34), 0.03).rotate((0, yaw, 0)).translate((tx, 0.94, tz)), 'copper')

    for i in range(6):
        yaw = i * 60.0 + 30.0
        rad = np.radians(yaw)
        rx, rz = np.sin(rad), np.cos(rad)
        a.add(
            fountains.stone((0.24, 0.54, 0.86), 0.035)
            .rotate((0, yaw, 0))
            .translate((rx * 1.05, 1.18, rz * 1.05)),
            'iron_dark',
        )
        a.add(mf.Manifold.sphere(0.08, 8).translate((rx * 1.26, 1.38, rz * 1.26)), 'bolt')

    # +Z Keystone Clamp Housing framing the crystal socket on the front rim at hero weapon strike height.
    for sx in (-0.48, 0.48):
        a.add(box((0.18, 0.48, 0.34), (sx, 0.46, 1.76), bevel=0.03), 'iron_dark')
        a.add(mf.Manifold.sphere(0.06, 8).translate((sx, 0.72, 1.90)), 'bolt')
    a.add(box((1.14, 0.16, 0.42), (0.0, 0.20, 1.88), bevel=0.03), 'band')


def _add_capstan_beams(a, y_height, reach, radius, angle_offset_deg):
    """Four massive radial capstan beams with iron-banded tips."""
    for axis_deg in (angle_offset_deg, angle_offset_deg + 90.0):
        rad = np.radians(axis_deg)
        dx, dz = np.sin(rad) * reach, np.cos(rad) * reach
        p0 = (-dx, y_height, -dz)
        p1 = (dx, y_height, dz)
        a.add(tube(p0, p1, radius, 10), 'iron')
        for sign in (-1.0, 1.0):
            ex, ez = sign * dx, sign * dz
            cx, cz = ex + sign * np.sin(rad) * 0.14, ez + sign * np.cos(rad) * 0.14
            a.add(tube((ex, y_height, ez), (cx, y_height, cz), radius * 1.32, 10), 'band')


def _capstan_head():
    """Towering 10.8 m multi-story rotating iron drum, wound chain ribs, two beam tiers, and upper drive shaft."""
    a = Assembly()

    # Story 1..3 main tiered iron barrel from y = 1.36 up to y = 9.40, topped by thick upper shaft to y = 10.85.
    a.add(lathe([
        (1.38, 1.36), (1.42, 1.62), (1.16, 1.82), (1.10, 3.05),
        (1.24, 3.15), (1.24, 3.58), (1.08, 3.70), (1.02, 5.75),
        (1.16, 5.88), (1.16, 6.52), (0.98, 6.66), (0.92, 7.65),
        (1.20, 7.80), (1.20, 8.55), (0.94, 8.85), (0.82, 9.45),
        (0.62, 9.75), (0.58, 10.85),
    ], 14), 'iron')

    # Heavy iron reinforcing bands & coiled chain ridges around the lower winch drum.
    for band_y, r_inner, r_outer, h in (
        (1.92, 1.11, 1.24, 0.22),
        (2.30, 1.11, 1.24, 0.22),
        (2.68, 1.11, 1.24, 0.22),
        (4.45, 1.03, 1.16, 0.24),
        (5.10, 1.03, 1.16, 0.24),
        (7.15, 0.94, 1.08, 0.24),
        (8.95, 0.84, 0.98, 0.26),
    ):
        a.add(lathe([(r_inner, band_y), (r_outer, band_y + 0.04), (r_outer, band_y + h - 0.04), (r_inner, band_y + h)], 14), 'band')

    # 8 heavy vertical buttress ribs along the mid-tower section (y = 3.8 .. 7.6).
    for i in range(8):
        yaw = i * 45.0
        rad = np.radians(yaw)
        a.add(
            fountains.stone((0.20, 3.65, 0.26), 0.03)
            .rotate((0, yaw, 0))
            .translate((np.sin(rad) * 1.05, 5.70, np.cos(rad) * 1.05)),
            'iron_dark',
        )

    # Tier 1 massive lower capstan bars (y = 3.36 m) and Tier 2 counter-rotated upper bars (y = 6.22 m).
    _add_capstan_beams(a, 3.36, 2.75, 0.16, 0.0)
    _add_capstan_beams(a, 6.22, 2.40, 0.14, 45.0)

    # Crown gear teeth (12 radial cogs at y = 8.18) + rivets around the upper collar.
    for i in range(12):
        yaw = i * 30.0
        rad = np.radians(yaw)
        a.add(
            fountains.stone((0.24, 0.44, 0.30), 0.025)
            .rotate((0, yaw, 0))
            .translate((np.sin(rad) * 1.28, 8.18, np.cos(rad) * 1.28)),
            'copper',
        )
        a.add(mf.Manifold.sphere(0.08, 8).translate((np.sin(rad) * 1.08, 8.58, np.cos(rad) * 1.08)), 'bolt')

    return a.build()


def _magma_pool():
    """Wide recessed molten disc inside the 4.3 m stone pit rim."""
    a = Assembly()
    a.add(lathe([(1.88, 0.14), (1.88, 0.22)], 20), 'flame')
    return a.build()


def _crystal_core():
    """Oversized faceted cyan-teal crystal keystone wedged into the front +Z clamp at hero strike height."""
    gem = crystals._cut_gem('liquid')
    slots = np.where(gem.slots == 'deep', 'ore_crystal', 'liquid').astype(object)
    verts = gem.verts * np.array([1.30, 1.25, 1.30])
    tilt = np.radians(24.0)
    c, s = np.cos(tilt), np.sin(tilt)
    rot_x = np.array([[1.0, 0.0, 0.0], [0.0, c, -s], [0.0, s, c]])
    verts = verts @ rot_x.T + np.array([0.0, 0.58, 1.96])
    return kit.Piece(verts, gem.faces, slots)


def world_anchor(design):
    """Build the multi-story Vertical Capstan World-Anchor (`capstan`) and its toggleable parts."""
    kind = design.get('kind', 'capstan')
    if kind != 'capstan':
        raise ValueError(f'Unknown world_anchor design {kind!r}')

    scale = float(design.get('scale', 1.0))
    base = Assembly()
    _stone_pit_and_gear(base)
    parts = {
        'Magma': _magma_pool(),
        'CapstanHead': _capstan_head(),
        'CrystalCore': _crystal_core(),
    }
    base_piece = base.build()
    if scale != 1.0:
        base_piece = kit.Piece(base_piece.verts * scale, base_piece.faces, base_piece.slots)
        parts = {name: kit.Piece(piece.verts * scale, piece.faces, piece.slots) for name, piece in parts.items()}
    return base_piece, parts
