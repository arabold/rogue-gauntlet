"""Channels: whole 4x4 floor tiles with a narrow run of liquid let into the slabs between two stone kerbs.

Every piece is one gothic tracery tile with a channel cut from its middle toward each of its open sides (`ARMS`), so
pieces join edge to edge in any turn and lie in the floor grid like any slab: the kerb stands barely above the floor
and actors walk straight across. An `end` runs into a round iron drain; a `crossing` carries a grate over the channel
where a path leads across it. The liquid's surface lies `level` under a shaft `depth` deep. The game draws it with its
own shader; the exported material is only a stand-in.
"""

import manifold3d as mf
import numpy as np

from core import kit
from tiles import floors
from tiles.geometry import block, rect, rng

HALF = 2.0
EAST, WEST, SOUTH, NORTH = (1, 0), (-1, 0), (0, 1), (0, -1)
# Open sides of each piece as (x, z) directions.
ARMS = {"straight": [EAST, WEST], "crossing": [EAST, WEST], "end": [EAST], "corner": [EAST, SOUTH],
        "tee": [EAST, WEST, NORTH]}
PIECES = list(ARMS)
# How high the kerb and the ironwork stand: under the clearance that would block a walking actor.
KERB_TOP = .085
DRAIN = .72


def square(x0, z0, x1, z1):
    return mf.CrossSection([rect(x0, z0, x1, z1)], mf.FillRule.NonZero)


def run(arms, half, reach=HALF):
    """The outline of a channel `half` wide to each side: its middle and an arm to every open side."""
    parts = [square(-half, -half, half, half)]
    for x, z in arms:
        parts.append(square(min(0, x * reach) - half * abs(z), min(0, z * reach) - half * abs(x),
                            max(0, x * reach) + half * abs(z), max(0, z * reach) + half * abs(x)))
    return mf.CrossSection.batch_boolean(parts, mf.OpType.Add)


def octagon(radius):
    a = np.arange(8) * np.pi / 4 + np.pi / 8
    return mf.CrossSection([np.column_stack([np.cos(a), np.sin(a)]) * radius / np.cos(np.pi / 8)], mf.FillRule.NonZero)


def kerbstones(arms, half, width, drain, r):
    """Kerb blocks along both sides of every arm, a corner stone at each turn, or a ring of stones around a drain."""
    outer = half + width
    stones = []

    def stone(x0, z0, x1, z1, joints=(True,) * 4):
        stones.append(block(rect(x0, z0, x1, z1), joints, KERB_TOP - r.uniform(0, .008), -.02, "kerb", bevel=.03, gap=.016))

    start = DRAIN if drain else half
    for side in (EAST, WEST, SOUTH, NORTH):
        def place(u0, u1, v0, v1, side=side):
            """A stone from u0 to u1 out along `side` and v0 to v1 across it."""
            (x, z), across = side, (-side[1], side[0])
            a, b = np.array([x, z]) * u0 + np.array(across) * v0, np.array([x, z]) * u1 + np.array(across) * v1
            stone(*np.minimum(a, b), *np.maximum(a, b))
        if side in arms:
            for v0, v1 in ((-outer, -half), (half, outer)):
                marks = [start, (start + HALF) / 2 + r.uniform(-.12, .12), HALF]
                for u0, u1 in zip(marks, marks[1:]):
                    place(u0, u1, v0, v1)
        elif not drain:
            for v0, v1 in ((-half, 0), (0, half)):
                place(half, outer, v0, v1)
    if drain:
        a = np.arange(9) * np.pi / 4 + np.pi / 8
        inner, rim = DRAIN - width, DRAIN + .08
        points = np.column_stack([np.cos(a), np.sin(a)]) / np.cos(np.pi / 8)
        for i in range(8):
            if any(np.dot(points[i] + points[i + 1], side) > 1.8 for side in arms):
                continue
            stones.append(block(np.array([points[i] * inner, points[i] * rim, points[i + 1] * rim, points[i + 1] * inner]),
                                [True] * 4, KERB_TOP, -.02, "kerb", bevel=.03, gap=.016))
    return stones


def bars(section, spacing=.17, width=.055):
    """Iron bars across a shaft's outline and one binder over them."""
    (x0, z0), (x1, z1) = section.bounds()[:2], section.bounds()[2:]
    lines = []
    for x in np.arange(x0 + spacing / 2, x1, spacing):
        lines.append(square(x - width / 2, z0, x + width / 2, z1))
    for z in (z0 * .45, z1 * .45):
        lines.append(square(x0, z - width / 2, x1, z + width / 2))
    grid = mf.CrossSection.batch_boolean(lines, mf.OpType.Add) ^ section
    return floors.carved(grid + (section - section.offset(-.05, mf.JoinType.Miter)), .06, .0, "iron")


def channel(design, piece, variant, family):
    """One tile: slabs and tracery clear of the channel, its shaft between kerbs, the ironwork, and the liquid."""
    arms, drain = ARMS[piece], piece == "end"
    half, width = design.get("half", .4), design.get("kerb", .2)
    level, depth = design.get("level", -.06), design.get("depth", .22)
    r = rng(family, variant, piece, "channel")
    opening = run(arms, half, HALF + .01)
    clear = run(arms, half + width + .03, HALF + .01)
    if drain:
        opening = (opening ^ square(0, -HALF, HALF + .01, HALF)) + octagon(DRAIN - width)
        clear = (clear ^ square(0, -HALF, HALF + .01, HALF)) + octagon(DRAIN + .12)
    cell = square(-HALF, -HALF, HALF, HALF)
    trough = (opening.offset(.12, mf.JoinType.Miter) ^ cell)
    # The shaft's own stone reaches just under the grout's top, never to the liquid's level, whose edge it would share.
    bed = level - depth - .1
    ironwork = []
    if piece == "crossing":
        ironwork.append(bars(square(-.85, -half - .03, .85, half + .03)))
    if drain:
        ironwork.append(bars(octagon(DRAIN - width + .03)))
    floor = floors.tracery(design, "large", variant, family, clear=clear,
                           extra=[*kerbstones(arms, half, width, drain, r), floors.carved(trough, floors.GROUT - .01 - bed, bed, "shaft")],
                           cuts=[floors.carved(opening, 1.0, level - depth, "shaft")], after=ironwork)
    surface = floors.carved(opening.offset(.012, mf.JoinType.Miter) ^ cell, depth, level - depth, "liquid")
    return kit.Piece.merge(floor, surface)


STYLES = {"channel": channel}
