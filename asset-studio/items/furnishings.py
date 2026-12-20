"""Room furnishings: altars, statues, vessels, racks and wall decor for generated rooms.

Built from the chunky vocabulary in `furnishing_kit`: chunky chamfered boards with
grooves and chipped corners, stacked stone blocks, square posts, oversized rivets, candles
and heads. Units are Godot metres at the dungeon pack's scale (4-unit tiles, 1-unit table
tops). Floor props stand on y = 0 centered on the origin with their front toward +Z, so
back-to-wall props keep a flat back on their -Z side. Wall props hang with a flat back on
z = 0 at their final height above the floor (their room Prop mounts at height 0).

Candle-bearing designs with `flames` build only their flame tips, a separate emissive model
the game's lit scene shows (and hides on dark floors) together with its light. Fire bowls
and hearths hold dead coals; their lit scenes add the fire. Recipes export with
`color_mode: "world"`, so every prop wears the dungeon pack's own texture and material.
"""

from pathlib import Path

import numpy as np
import manifold3d as mf
from core import kit
from items import cathedral, foliage, graveyard, mining, webs
from items.solid import Assembly, lathe, loop, welded
from items.furnishing_kit import (block, cushion, post, rod, ball, bend, framed, board, planks, square_post, stones,
                                  rivet, candle, lit, outline, rect, star, disc, facade, floor_plan, jag, painted, bands, strut,
                                  turned, moved, grounded, ring, chain, torus, log, random, bone, skull)

# Colors come from the dungeon texture (`world_surface.SWATCHES`); slots only choose how hard their edges shade:
# boards, stone and metal keep crisp facets, cast pots, bowls and soft goods shade smooth.
CREASE = {
    **{slot: 35 for slot in ('wood', 'wood_dark', 'wood_light', 'endgrain', 'bark', 'stone', 'stone_dark', 'marble',
                             'marble_dark', 'rock', 'rock_dark', 'ore_gold', 'ore_crystal')},
    **{slot: 40 for slot in ('iron', 'iron_dark', 'band', 'bolt', 'pipe_bolt', 'steel', 'gold', 'silver', 'trim', 'web')},
    **{slot: 75 for slot in ('pot', 'pot_inner', 'stone_light')},
    **{slot: 60 for slot in ('flame', 'liquid', 'lantern_glow')},
}


def around(count, phase=np.pi / 2):
    """Unit directions spread around the Y axis, the first toward +Z."""
    return [np.array([np.cos(phase + k * 2 * np.pi / count), 0, np.sin(phase + k * 2 * np.pi / count)]) for k in range(count)]


# ---------------------------------------------------------------------------- chapel

def altar():
    a, rng = Assembly(), random('altar')
    stones(a, rng, -1.46, 1.46, 0, .2, 1.56, 0, 1, 'stone_dark', span=(.7, 1.1))
    stones(a, rng, -1.2, 1.2, .2, 1.04, 1.2, 0, 2, 'stone', span=(.55, .9))
    for x in (-.74, .74):
        board(a, rng, (1.49, .24, 1.62), (x, 1.15, 0), 'stone', chips=2, wobble=0, chip_slot='stone_dark')
    a.cut(block((1.36, .52, .3), (0, .62, .68), .03), 'stone_dark')
    a.add(facade(star(8, .27, .15, (0, .62)), .09, .5), 'gold')
    a.add(facade(disc(.12, (0, .62), 12), .12, .5), 'gold')
    # The runner lies in a shallow channel, flush with the top, so candles on the slab stand level with it.
    a.cut(block((.96, .1, 1.8), (0, 1.27, 0), .01), 'stone_dark')
    a.add(block((.92, .07, 1.7), (0, 1.235, 0), .02), 'cloth_red')
    a.add(block((.92, .78, .07), (0, .88, .84), .025), 'cloth_red')
    a.add(block((.98, .12, .1), (0, .5, .84), .03), 'trim')
    for x in (-.3, 0, .3):
        a.add(lathe([(.04, .28), (.08, .34), (.06, .46), (.045, .5)], 6).translate((x, 0, .84)), 'trim')
    return a.build()


def candelabra(flames=False):
    """A stubby wrought-iron floor candelabra: claw tripod, knobbed stem, three fat candles."""
    a, tips = Assembly(), []
    for d in around(3):
        a.add(bend([(0, .5, 0), tuple(d * .26 + (0, .4, 0)), tuple(d * .44 + (0, .18, 0)), tuple(d * .5 + (0, .08, 0))],
                   [.12, .11, .1, .09], 6), 'iron')
        a.add(ball(tuple(d * .54 + (0, .08, 0)), (.16, .09, .16), 8), 'iron_dark')
    a.add(lathe([(.24, .34), (.3, .44), (.27, .58), (.12, .7)], 10), 'iron')
    a.add(post(.1, .6, 1.72, sides=8), 'iron')
    for y in (.95, 1.32):
        a.add(lathe([(.1, y - .11), (.22, y - .03), (.22, y + .03), (.1, y + .11)], 8), 'gold')
    for s in (-1, 1):
        a.add(bend([(0, 1.44, 0), (s * .26, 1.44, 0), (s * .46, 1.52, 0), (s * .52, 1.64, 0)], [.085] * 4, 6), 'iron')
    cups = [(-.52, 1.64), (.52, 1.64), (0, 1.76)]
    for x, y in cups:
        a.add(lathe([(.07, y - .09), (.25, y), (.28, y + .06), (.16, y + .08)], 10).translate((x, 0, 0)), 'gold')
    for i, (x, y) in enumerate(cups):
        candle(a, tips, x, 0, y + .06, .32 + .1 * (i == 2), .14, 2, i)
    return lit(a, tips, flames)


def _candle_cluster(spots, y=0.0, a=None, flames=False):
    a = Assembly() if a is None else a
    tips = [] if flames else None
    for i, spot in enumerate(spots):
        x, z, h, r = spot[:4]
        drips = spot[4] if len(spot) > 4 else 2
        candle(a, tips, x, z, y, h, r, drips, i)
    return lit(a, tips, flames, loose=True)


def candle_cluster(flames=False):
    """Three fat candles standing together, for tables and altars."""
    return _candle_cluster([(-.1, -.06, .62, .16), (.17, .04, .44, .13), (-.03, .2, .3, .12)], flames=flames)


def candle_pile(flames=False):
    """A shrine heap of candles of every height standing directly on the floor."""
    return _candle_cluster([(0, -.06, .95, .18), (-.36, -.12, .68, .15), (.34, -.16, .78, .15), (-.24, .26, .48, .14),
                           (.27, .24, .4, .13), (.58, .06, .3, .12), (-.6, .06, .34, .12), (.02, .4, .26, .12)], flames=flames)


def candle_corner(flames=False):
    """An L-shaped cluster of candles designed to sit in a room corner or wall intersection."""
    return _candle_cluster([(-.16, -.16, .82, .17), (.16, -.14, .56, .14), (.42, -.12, .32, .12),
                           (-.14, .16, .52, .14), (-.12, .42, .28, .12), (.10, .10, .20, .10)], flames=flames)


def candle_ring(flames=False):
    """A ceremonial circular ring of 7 candles surrounding an open center."""
    angles = np.linspace(0, 2 * np.pi, 7, endpoint=False)
    heights = [.74, .42, .60, .35, .68, .45, .54]
    radii = [.15, .12, .14, .11, .14, .12, .13]
    spots = [(.46 * np.cos(ang), .46 * np.sin(ang), h, r) for ang, h, r in zip(angles, heights, radii)]
    return _candle_cluster(spots, flames=flames)


def candle_arc(flames=False):
    """An elegant curved crescent cascade of 5 candles stepping down from a tall church pillar to a stub."""
    return _candle_cluster([(-.48, -.08, .88, .17), (-.24, .07, .68, .15), (.00, .14, .48, .14),
                           (.24, .08, .32, .12), (.46, -.04, .18, .11)], flames=flames)


def candle_stubs(flames=False):
    """An ancient, dying cluster of heavily melted, slumped candle stubs."""
    return _candle_cluster([(.08, -.10, .42, .16, 3), (-.26, -.12, .24, .15, 3), (-.14, .24, .19, .14, 1),
                           (.28, .18, .14, .13, 1), (-.42, .06, .12, .12, 1), (.38, -.18, .09, .11, 1)], flames=flames)


def candle_plate(flames=False):
    """A forged iron floor tray with rolled rim and stud feet holding 5 candles."""
    a = Assembly()
    if not flames:
        for ang in np.linspace(np.pi / 4, 2 * np.pi + np.pi / 4, 4, endpoint=False):
            fx, fz = .32 * np.cos(ang), .32 * np.sin(ang)
            a.add(rivet((fx, .03, fz), radius=.07, facing=(0, 1, 0)), 'iron_dark')
        dish_profile = [(.44, .02), (.46, .035), (.48, .07), (.47, .09), (.44, .09), (.42, .07), (.38, .04), (.01, .03)]
        a.add(lathe(dish_profile, 16), 'iron')

    spots = [(.00, .00, .72, .16), (.00, .22, .44, .13), (.00, -.22, .52, .14),
             (-.22, .00, .46, .13), (.22, .00, .38, .13)]
    return _candle_cluster(spots, y=.035, a=a, flames=flames)


def lectern():
    """A chunky church lectern (2.2 m): a cross-footed base, a fat turned pedestal and a thick slanted book rest with a
    raised lip, holding a big open book with a red ribbon."""
    a, rng = Assembly(), random('lectern')
    for turn in (0, 90):
        foot = ((0, turn, 0), (0, 0, 0))
        board(a, rng, (1.5, .24, .34), (0, .2, 0), 'wood_dark', foot, chips=2)
        for x in (-.62, .62):
            board(a, rng, (.34, .14, .5), (x, .07, 0), 'wood_dark', foot, chips=1, wobble=0)
    a.add(lathe([(.38, .3), (.3, .44), (.22, .6), (.27, .86), (.33, 1.0), (.25, 1.14), (.2, 1.36), (.28, 1.52),
                 (.33, 1.6)], 10), 'wood')
    a.cut(ring(.25, .4, .92, .96, 10), 'wood_dark')
    board(a, rng, (.62, .2, .52), (0, 1.68, 0), 'wood_dark')
    desk = ((24, 0, 0), (0, 1.86, 0))
    planks(a, rng, 1.4, 1.0, .16, desk, count=4)
    board(a, rng, (1.52, .16, .12), (0, .12, .52), 'wood_dark', desk)
    a.add(framed(block((1.12, .07, .78), (0, .11, -.02), .02), desk), 'leather')
    for s in (-1, 1):
        a.add(framed(cushion((.54, .14, .72), (0, 0, 0), .35).rotate((0, 0, s * 5)).translate((s * .28, .19, -.02)), desk),
              'parchment')
        for z in (-.24, -.1, .04, .18):
            a.cut(framed(block((.34, .06, .03), (s * .29, .26, z), .006), desk), 'ink')
    a.add(framed(block((.1, .05, .62), (.22, .24, .26), .01), desk), 'cloth_red')
    return a.build()


def plinth(a, rng):
    """Stepped stone statue base; its top is at y = .87."""
    stones(a, rng, -.78, .78, 0, .2, 1.56, 0, 1, 'stone_dark', span=(.7, 1.0))
    stones(a, rng, -.62, .62, .2, .7, 1.24, 0, 1, 'stone', span=(.55, .7))
    for x in (-.36, .36):
        board(a, rng, (.74, .18, 1.46), (x, .78, 0), 'stone', chips=2, chip_slot='stone_dark')


# Capture idle poses with items/pose_kaykit.py. The Gargoyle also needs items/cast_gargoyle.py to seal its joints.
STATUES = {
    'gargoyle': ('gargoyle_idle', ('GargoyleBody',)),
    'knight': ('knight_idle', ('Knight_Body', 'Knight_Head', 'Knight_Helmet', 'Knight_Cape', 'Knight_ArmLeft', 'Knight_ArmRight',
                               'Knight_LegLeft', 'Knight_LegRight')),
    'mage': ('mage_idle', ('Mage_Body', 'Mage_Head', 'Mage_Hat', 'Mage_Cape', 'Mage_ArmLeft', 'Mage_ArmRight', 'Mage_LegLeft',
                           'Mage_LegRight')),
}
PLINTH_TOP = .87


def standing(character, scale=1.0):
    """A character in stone, standing on the plinth top, facing +Z."""
    name, parts = STATUES[character]
    body = figure(name, parts).scale((scale,) * 3)
    lo, hi = np.asarray(body.bounding_box()[:3]), np.asarray(body.bounding_box()[3:])
    return body.translate((-(lo[0] + hi[0]) / 2, PLINTH_TOP - .02 - lo[1], -(lo[2] + hi[2]) / 2))


def statue(character):
    a = Assembly()
    plinth(a, random('plinth'))
    a.add(standing(character), 'stone')
    # The figure's eyes sit on its face as small bodies of their own, as the pack models them.
    return a.build(loose=True)


def statue_broken():
    """The knight statue snapped at the knees: its stump stands on the plinth, the rest lies beside it."""
    break_at = PLINTH_TOP + .65
    stump = Assembly()
    plinth(stump, random('plinth'))
    stump.add(standing('knight'), 'stone')
    stump.cut(jag(break_at, 1.6, 1.6, above=True).rotate((0, 30, 0)), 'stone_dark')
    upper = Assembly()
    upper.add(standing('knight'), 'stone')
    upper.cut(jag(break_at, 1.6, 1.6, above=False).rotate((0, 30, 0)), 'stone_dark')
    fallen = turned(turned(upper.build(loose=True), -86, 'z'), -12, 'y')
    fallen = moved(fallen, (.86 - fallen.verts[:, 0].min(), -fallen.verts[:, 1].min(), .1 - fallen.verts[:, 2].mean()))
    return kit.Piece.merge(stump.build(loose=True), fallen)


def brazier():
    """A big cast-iron fire brazier (2.4 m across, 1.6 m tall): a deep bowl with a rolled rim and a band of rivets, heaped
    with dead coals, on three thick legs that curl out at the top and end in clawed feet, tied by a ring brace; the lit
    scene adds the fire."""
    a, rng = Assembly(), random('brazier')
    a.add(lathe([(.3, .8), (.7, .88), (.92, 1.1), (1.0, 1.35), (.98, 1.5), (.001, 1.5)], 20), 'pot')
    a.add(torus(.98, .09, 1.5, 24, 10), 'pot')
    a.cut(lathe([(.95, 1.8), (.9, 1.48), (.72, 1.12), (.4, 1.0), (.001, .98)], 20), 'pot_inner')
    for d in around(12, 0):
        a.add(rivet(tuple(d * .985 + (0, 1.28, 0)), .06, tuple(d)), 'bolt')
    for d in around(3):
        a.add(bend([tuple(d * .7 + (0, .95, 0)), tuple(d * 1.02 + (0, .82, 0)), tuple(d * 1.08 + (0, .5, 0)),
                    tuple(d * 1.0 + (0, .25, 0)), tuple(d * 1.12 + (0, .08, 0))], [.16, .15, .14, .14, .13], 6), 'iron')
        yaw = np.degrees(np.arctan2(-d[2], d[0]))
        a.add(torus(.15, .065, 0, 12, 6).rotate((90, 0, 0)).rotate((0, yaw, 0)).translate(tuple(d * 1.1 + (0, .98, 0))), 'iron')
        a.add(ball(tuple(d * 1.14 + (0, .08, 0)), (.26, .12, .26), 8), 'iron_dark')
        for toe in (-30, 0, 30):
            t = np.radians(toe)
            out = np.array([d[0] * np.cos(t) - d[2] * np.sin(t), 0, d[0] * np.sin(t) + d[2] * np.cos(t)])
            a.add(ball(tuple(d * 1.14 + out * .24 + (0, .05, 0)), (.09, .07, .09), 6), 'iron_dark')
    a.add(torus(1.08, .07, .5, 24, 6), 'band')
    a.add(lathe([(.001, .96), (.8, 1.2), (.55, 1.38), (.001, 1.45)], 14), 'coal')
    for i in range(10):
        t, r = rng.uniform(0, 2 * np.pi), rng.uniform(0, .6)
        size = rng.uniform(.24, .34)
        a.add(cushion((size, size * .55, size * .85), (np.cos(t) * r, 1.44 - .3 * (r / .6) ** 2, np.sin(t) * r), .6)
              .rotate((0, rng.uniform(0, 180), 0)), 'coal')
    return a.build()


# ---------------------------------------------------------------------------- hall

def vase_tall():
    a = Assembly()
    a.add(lathe([(.3, 0), (.33, .04), (.31, .1), (.24, .12)], 12), 'glaze')
    body = lathe([(.24, .1), (.36, .3), (.46, .56), (.47, .66), (.44, .86), (.3, 1.04), (.22, 1.16), (.21, 1.24)], 12)
    a.add(bands(body, 'clay', [(.56, .86, 'glaze')]))
    a.add(lathe([(.23, 1.2), (.33, 1.27), (.34, 1.37), (.27, 1.42)], 12), 'glaze')
    a.cut(post(.17, 1.28, 1.6), 'clay_dark')
    for s in (-1, 1):
        a.add(bend([(s * .38, .92, 0), (s * .54, 1.08, 0), (s * .48, 1.26, 0), (s * .24, 1.28, 0)], [.075] * 4, 6), 'clay')
    return a.build()


URN = [(.36, .08), (.54, .28), (.62, .52), (.58, .76), (.44, .92), (.38, .98)]


def urn_wide():
    a = Assembly()
    a.add(lathe([(.38, 0), (.41, .05), (.36, .1)], 14), 'glaze_light')
    a.add(bands(lathe(URN, 14), 'glaze', [(.28, .52, 'glaze_light')]))
    a.add(lathe([(.38, .94), (.47, .99), (.47, 1.07), (.4, 1.1)], 14), 'glaze_light')
    a.add(lathe([(.44, 1.06), (.46, 1.12), (.32, 1.22), (.12, 1.26), (.01, 1.27)], 14), 'glaze')
    a.add(lathe([(.08, 1.24), (.14, 1.32), (.11, 1.4), (.01, 1.42)], 8), 'glaze_light')
    for s in (-1, 1):
        a.add(loop((0, 0, 0), (.13, .11), .06, 10).rotate((0, 90, 0)).translate((s * .62, .7, 0)), 'glaze')
    return a.build()


def vase_broken():
    """The lower half of the wide urn with a jagged rim, and shards of its shell around it."""
    shell = lathe(URN, 14) - lathe([(.3, .16), (.48, .3), (.54, .52), (.5, .76), (.36, .9), (.3, 1.2)], 14)
    paint = lambda shape: bands(shape, 'glaze', [(.28, .52, 'glaze_light')])
    a = Assembly()
    a.add(lathe([(.38, 0), (.41, .05), (.36, .1)], 14), 'glaze_light')
    a.add(paint(shell))
    a.cut(jag(.6, 1.6, 1.6, above=True, amplitude=.09, teeth=4).rotate((0, 20, 0)), 'clay')
    pieces = [a.build()]
    for i, (t, y, x, z, turn) in enumerate([(.6, .72, .86, .42, 30), (2.5, .8, -.8, .5, -50), (4.2, .68, .14, .92, 80)]):
        shard = Assembly()
        shard.add(paint(shell ^ block((.4, .3, .4), (np.cos(t) * .56, y, np.sin(t) * .56), .01)))
        piece = turned(turned(moved(shard.build(), -np.array([np.cos(t) * .56, y, np.sin(t) * .56])), 70 + 15 * i, 'x'), turn, 'y')
        pieces.append(grounded(piece, x, z))
    return kit.Piece.merge(*pieces)


def bust():
    a, rng = Assembly(), random('bust')
    stones(a, rng, -.5, .5, 0, .18, 1.0, 0, 1, 'stone_dark', span=(.5, .6))
    square_post(a, rng, .56, .18, 1.25, slot='stone')
    board(a, rng, (.86, .16, .86), (0, 1.3, 0), 'stone', chips=2, chip_slot='stone_dark')
    a.add(cushion((1.0, .44, .58), (0, 1.56, 0), .5), 'marble')
    a.add(post(.15, 1.7, 1.86, sides=10), 'marble')
    a.add(ball((0, 2.08, .02), (.32, .34, .32), 12), 'marble')
    a.add(block((.1, .14, .12), (0, 2.04, .33), .03), 'marble')
    a.add(ball((0, 2.16, -.04), (.33, .3, .32), 12), 'marble')
    a.add(loop((0, 0, 0), (.34, .36), .07, 16).rotate((90, 0, 0)).translate((0, 2.2, -.02)), 'gold')
    for s in (-1, 1):
        a.add(ball((s * .3, 2.22, .1), (.08, .05, .1), 6), 'gold')
    return a.build()


def armor_stand():
    a, rng = Assembly(), random('armor_stand')
    board(a, rng, (1.1, .16, .3), (0, .08, 0), 'wood_dark', chips=2)
    board(a, rng, (.3, .16, .8), (0, .09, 0), 'wood_dark', chips=2)
    square_post(a, rng, .18, .16, 2.05)
    board(a, rng, (1.0, .14, .16), (0, 1.82, 0))
    a.add(lathe([(.36, 1.12), (.42, 1.3), (.45, 1.55), (.47, 1.76), (.38, 1.9), (.18, 1.97)], 12).scale((1, 1, .74)), 'steel')
    a.add(ring(.3, .44, 1.13, 1.25, 12).scale((1, 1, .78)), 'leather')
    a.add(block((.18, .15, .06), (0, 1.19, .34), .02), 'gold')
    for y0 in (.92, 1.02):
        a.add(ring(.28, .44, y0, y0 + .12, 12).scale((1, 1, .78)), 'steel')
    for s in (-1, 1):
        a.add(ball((s * .48, 1.86, 0), (.25, .17, .25), 10), 'steel')
        for k in (-1, 0, 1):
            a.add(ball((s * (.48 + .1 * k * s * 0), 2.02, k * .12), (.04, .04, .04), 6), 'iron_dark')
    a.add(lathe([(.24, 2.0), (.27, 2.14), (.26, 2.34), (.18, 2.46), (.02, 2.5)], 12), 'steel')
    a.cut(block((.34, .05, .2), (0, 2.24, .25), .015), 'iron_dark')
    a.add(cushion((.12, .3, .5), (0, 2.56, -.04), .4), 'cloth_red')
    return a.build()


# ---------------------------------------------------------------------------- library and alchemist

def globe():
    a, rng = Assembly(), random('globe')
    board(a, rng, (1.0, .14, .24), (0, .07, 0), 'wood_dark', chips=2)
    board(a, rng, (.24, .14, 1.0), (0, .08, 0), 'wood_dark', chips=2)
    a.add(lathe([(.2, .14), (.14, .24), (.11, .4), (.16, .55), (.1, .7), (.12, .82), (.2, .9)], 10), 'wood')
    center = np.array([0, 1.34, 0])

    def land(c, n):
        d = c - center
        d /= np.linalg.norm(d, axis=1, keepdims=True)
        field = (np.sin(d[:, 0] * 4.1 + 1.3) * np.cos(d[:, 2] * 3.3) + .7 * np.sin(d[:, 1] * 5.2 + d[:, 0] * 2.1)
                 + .5 * np.cos(d[:, 2] * 6.7 - d[:, 1] * 3.1))
        return [(field > .55, 'land')]
    a.add(painted(mf.Manifold.sphere(.44, 24).translate(tuple(center)), 'ocean', land))
    a.add(loop((0, 0, 0), (.54, .54), .08, 24).translate(tuple(center)), 'gold')
    a.add(lathe([(.07, 1.84), (.1, 1.9), (.06, 1.97), (.01, 1.99)], 8), 'gold')
    return a.build()


def cauldron():
    """A smooth round-bellied pot with a rolled rim, side handles on lugs and stubby copper legs, brimming with brew."""
    a, rng = Assembly(), random('cauldron')
    a.add(lathe([(.3, .22), (.46, .26), (.6, .36), (.68, .52), (.69, .68), (.64, .84), (.56, .94), (.52, .98), (.01, .98)], 20), 'pot')
    a.add(torus(.54, .085, .98, 24, 10), 'pot')
    a.cut(lathe([(.48, 1.4), (.47, .96), (.4, .8), (.01, .74)], 20), 'pot_inner')
    a.add(post(.5, .78, .86, sides=20), 'liquid')
    for _ in range(4):
        t, r = rng.uniform(0, 2 * np.pi), rng.uniform(.06, .32)
        size = rng.uniform(.06, .1)
        a.add(ball((np.cos(t) * r, .86, np.sin(t) * r), (size, size * .7, size), 8), 'liquid')
    for s in (-1, 1):
        a.add(block((.12, .14, .16), (s * .68, .82, 0), .03), 'pot')
        a.add(loop((0, 0, 0), (.16, .13), .055, 12).rotate((0, 90, 0)).translate((s * .76, .74, 0)), 'pot')
    for d in around(3):
        a.add(bend([tuple(d * .26 + (0, .3, 0)), tuple(d * .38 + (0, .12, 0)), tuple(d * .44 + (0, .02, 0))],
                   [.1, .09, .08], 8), 'copper')
    return a.build()


def mortar():
    """A stone mortar with a pour notch and its club pestle leaning inside, for alchemist tables."""
    a = Assembly()
    a.add(lathe([(.26, 0), (.31, .04), (.39, .18), (.4, .3), (.37, .34), (.01, .34)], 18), 'stone_light')
    a.add(torus(.37, .045, .34, 20, 8), 'stone_light')
    a.cut(lathe([(.31, .6), (.3, .32), (.2, .16), (.01, .14)], 18), 'stone_dark')
    a.cut(block((.14, .14, .2), (0, .38, .38), .03), 'stone_dark')
    pestle = lathe([(.06, 0), (.11, .06), (.1, .16), (.075, .36), (.06, .5), (.07, .56), (.01, .58)], 10)
    a.add(pestle.rotate((0, 0, -38)).translate((-.06, .16, -.04)), 'stone_light')
    a.add(ball((-.06, .2, -.04), (.11, .1, .11), 10), 'stone_light')
    return a.build()


def scroll_rack():
    """A plank cubby case stuffed with scroll rolls, back to the wall."""
    a, rng = Assembly(), random('scroll_rack')
    width, height, depth = 2.1, 2.3, .66
    for s in (-1, 1):
        board(a, rng, (.13, height, depth), (s * (width / 2 - .065), height / 2, 0), chips=2)
    board(a, rng, (width + .1, .14, depth + .06), (0, height + .03, 0), 'wood_dark', chips=3)
    board(a, rng, (width, .16, depth), (0, .08, 0), 'wood_dark', chips=2)
    floors = [.16, .67, 1.19, 1.71]
    for y in floors[1:]:
        board(a, rng, (width - .2, .1, depth - .04), (0, y - .05, .01), chips=2)
    for x in (-.35, .35):
        board(a, rng, (.1, height - .2, depth - .06), (x, height / 2 + .02, .01), chips=1)
    edges = np.linspace(-width / 2 + .06, width / 2 - .06, 5)
    for x0, x1 in zip(edges[:-1], edges[1:]):
        board(a, rng, (x1 - x0 + .006, height - .1, .07), ((x0 + x1) / 2, height / 2, -depth / 2 + .045), 'wood_dark', chips=0)
    for x in (-.64, 0, .64):
        for y in floors:
            count = int(rng.integers(2, 6))
            for sx, level in [(-.11, 0), (.11, 0), (0, 1), (-.22, 0), (.22, 0)][:count]:
                r = .1
                if abs(x + sx) > .9:
                    continue
                cy = y + r - .01 + level * .15
                front = .3 + rng.uniform(-.05, .03)
                paper = 'parchment' if rng.random() < .7 else 'linen'
                roll = a.label(rod((x + sx, cy, -.26), (x + sx, cy, front), r, 9), paper)
                a.join(roll - a.label(rod((x + sx, cy, front - .05), (x + sx, cy, front + .05), r * .42, 7), 'parchment_dark'))
                if rng.random() < .45:
                    a.add(rod((x + sx, cy, .02), (x + sx, cy, .1), r * 1.14, 9), 'cloth_blue' if rng.random() < .6 else 'cloth_red')
    return a.build()


def herb_rack():
    a, rng = Assembly(), random('herb_rack')
    board(a, rng, (1.9, .22, .12), (0, 2.52, .06), chips=3, wobble=.3)
    herbs = ['herb', 'lavender', 'straw_dark', 'herb', 'lavender']
    for i, x in enumerate(np.linspace(-.7, .7, 5)):
        a.add(rod((x, 2.5, .1), (x, 2.53, .32), .05), 'wood_dark')
        a.add(rod((x, 2.52, .27), (x, 2.22, .27), .02, 5), 'rope')
        top = 2.26 - .05 * (i % 2)
        a.add(lathe([(.06, top - .5), (.2, top - .42), (.17, top - .18), (.08, top)], 8).translate((x, 0, .27)), herbs[i])
        a.add(ring(.06, .11, top - .1, top - .02, 8).translate((x, 0, .27)), 'rope')
    return a.build()


# ---------------------------------------------------------------------------- kitchen

def hearth_log(a, rng, center, length, radius, yaw, tilt=0.0):
    """A chunky log lying along its yaw, for fireplaces."""
    log(a, rng, length, radius, [((0, 0, 0), (0, -length / 2, 0)), ((0, 0, 90 + tilt), (0, 0, 0)), ((0, yaw, 0), tuple(center))])


def hearth():
    """A stone fireplace with a timber mantel, logs and a hanging pot, back to the wall; the lit scene adds the fire."""
    a, rng = Assembly(), random('hearth')
    stones(a, rng, -1.7, 1.7, 0, .22, 1.6, -.02, 1, 'stone_dark', span=(.7, 1.1))
    for s in (-1, 1):
        stones(a, rng, s * 1.18 - .34, s * 1.18 + .34, .22, 2.1, 1.3, -.15, 4, 'stone', span=(.68, .7))
    stones(a, rng, -1.62, 1.62, 2.1, 2.48, 1.44, -.08, 1, 'stone', span=(.6, .9))
    board(a, rng, (3.5, .16, .5), (0, 2.56, .55), 'wood_dark', chips=3)
    for i, (width, depth) in enumerate([(3.0, 1.2), (2.6, 1.0), (2.2, .85), (1.8, .72)]):
        y0 = 2.48 + .3 * i
        stones(a, rng, -width / 2, width / 2, y0, y0 + .3, depth, -.8 + depth / 2, 1, 'stone', span=(.5, .8))
    a.add(block((1.8, 1.9, .25), (0, 1.15, -.68)), 'stone_dark')
    for s in (-1, 1):
        a.add(block((.1, .34, .56), (s * .55, .38, -.22), .03), 'iron_dark')
    hearth_log(a, rng, (0, .44, -.2), 1.4, .18, 12)
    hearth_log(a, rng, (.02, .46, -.38), 1.36, .17, -14)
    hearth_log(a, rng, (0, .74, -.28), .9, .16, 4)
    for _ in range(9):
        a.add(ball((rng.uniform(-.75, .75), .27, rng.uniform(-.55, .15)), (.16, .08, .16), 7), 'coal')
    end = chain(a, 0, 2.02, 4, -.34)
    a.add(loop((0, 0, 0), (.32, .14), .045, 12).translate((0, end - .2, -.34)), 'iron')
    a.add(lathe([(.26, .9), (.36, .98), (.4, 1.14), (.36, 1.28), (.38, 1.34)], 12).translate((0, 0, -.34)), 'iron')
    return a.build()


def chopping_block():
    """A chunky log stump with ringed end grain in a rim of chunky bark and an old axe cut in its top.
    The game scene sinks a real axe into it."""
    a, rng = Assembly(), random('chopping_block')
    log(a, rng, .82, .5, stub=True)
    for x, turn in ((-.18, 32), (.16, -20)):
        a.cut(block((.06, .1, .46), (0, 0, 0), .01).rotate((0, turn, 0)).translate((x, .84, .06)), 'wood_light')
    return a.build()


def pot_rack():
    a = Assembly()
    for s in (-1, 1):
        a.add(block((.14, .16, .5), (s * .86, 2.64, .25)), 'iron_dark')
        a.add(rivet((s * .86, 2.73, .12), .05, (0, 1, 0)), 'bolt')
    a.add(rod((-1.0, 2.64, .42), (1.0, 2.64, .42), .06), 'iron')
    for x in (-.55, 0, .55):
        a.add(rod((x, 2.66, .42), (x, 2.38, .42), .03, 6), 'iron')
    a.add(block((.1, .5, .06), (-.55, 2.16, .42), .02), 'iron')
    a.add(lathe([(.32, 0), (.34, .08), (.3, .1), (.01, .05)], 14).rotate((90, 0, 0)).translate((-.55, 1.62, .42)), 'iron')
    a.add(loop((0, 0, 0), (.17, .15), .04, 12).translate((0, 2.26, .42)), 'iron')
    a.add(lathe([(.18, 1.8), (.27, 1.88), (.29, 2.04), (.25, 2.14), (.28, 2.18)], 12).translate((0, 0, .42)), 'iron')
    a.add(rod((.55, 2.4, .42), (.55, 1.86, .42), .04, 6), 'wood')
    a.add(ball((.55, 1.8, .44), (.14, .09, .14), 8), 'wood')
    return a.build()


def cheese_wheel():
    a = Assembly()
    a.add(lathe([(.42, 0), (.45, .04), (.45, .26), (.42, .3), (.01, .31)], 16), 'rind')
    a.cut(floor_plan(outline([(0, 0), (.6, -.27), (.6, .27)]), .5, -.1), 'cheese')
    for x, y, z in [(.25, .16, -.08), (.34, .08, .1), (.16, .22, .05)]:
        a.cut(ball((x, y, z), (.05, .05, .05), 8), 'rind')
    return a.build()


def ham():
    """A chunky roast leg: a fat glazed drumstick with a two-knobbed bone."""
    a = Assembly()
    a.add(lathe([(.1, 0), (.22, .1), (.34, .32), (.34, .5), (.22, .66), (.05, .7)], 12).rotate((0, 0, -90)).scale((1, .86, .9))
          .translate((-.24, .3, 0)), 'crust')
    a.add(rod((-.18, .3, 0), (-.56, .33, 0), .07), 'bone')
    for dz in (-.07, .07):
        a.add(ball((-.6, .34, dz), (.1, .1, .1), 8), 'bone')
    return a.build()


def bread():
    a = Assembly()
    for x, z, sx in [(-.14, -.06, .36), (.22, .14, .3)]:
        a.add(ball((x, .17, z), (sx, .17, .2), 12), 'crust')
    for x in (-.32, -.14, .04):
        a.cut(block((.05, .08, .3), (0, 0, 0), .015).rotate((0, 30, 0)).translate((x, .34, -.06)), 'crumb')
    a.add(ball((-.04, .12, .26), (.16, .12, .16), 10), 'crust')
    return a.build()


# ---------------------------------------------------------------------------- barracks and guardroom

def weapon_rack():
    a, rng = Assembly(), random('weapon_rack')
    board(a, rng, (2.3, .18, .76), (0, .09, 0), 'wood_dark', chips=2)
    for s in (-1, 1):
        square_post(a, rng, .2, .18, 2.3, s * 1.03, -.24, cap=.08)
    board(a, rng, (2.3, .16, .2), (0, 2.2, -.24), chips=2)
    board(a, rng, (2.1, .14, .36), (0, 1.08, -.14), chips=2)
    for x in (-.68, .68):
        a.add(post(.06, .18, 2.25, x, -.12, 8), 'wood_dark')
        a.add(ring(.04, .09, 2.18, 2.28, 8).translate((x, 0, -.12)), 'band')
        a.add(lathe([(.08, 2.24), (.11, 2.32), (.17, 2.44), (.13, 2.62), (.01, 2.8)], 4).scale((1, 1, .45)).translate((x, 0, -.12)), 'steel')
    for x in (-.28, .28):
        a.add(block((.18, 1.06, .06), (x, .7, -.12), .025), 'steel')
        a.add(block((.5, .1, .12), (x, 1.24, -.12), .035), 'iron')
        a.add(post(.06, 1.28, 1.52, x, -.12, 8), 'leather')
        a.add(ball((x, 1.56, -.12), (.1, .1, .1), 8), 'iron')
    a.add(post(.055, .18, 1.94, 0, -.12, 8), 'wood_dark')
    a.add(facade(outline([(0, 1.5), (.36, 1.4), (.46, 1.66), (.36, 1.92), (0, 1.82)]), .07, -.155), 'steel')
    a.add(facade(outline([(0, 1.58), (-.18, 1.66), (0, 1.76)]), .06, -.15), 'iron')
    return a.build()


def training_dummy():
    a, rng = Assembly(), random('training_dummy')
    board(a, rng, (1.1, .14, .26), (0, .07, 0), 'wood_dark', chips=2)
    board(a, rng, (.26, .14, 1.1), (0, .08, 0), 'wood_dark', chips=2)
    square_post(a, rng, .2, .14, 2.0)
    a.add(lathe([(.3, .86), (.4, 1.0), (.42, 1.5), (.34, 1.74), (.16, 1.84)], 10), 'straw')
    for y in (1.06, 1.42):
        a.add(ring(.36, .46, y, y + .09, 10), 'rope')
    board(a, rng, (1.5, .16, .16), (0, 1.6, 0), chips=2)
    for s in (-1, 1):
        a.add(rod((s * .5, 1.6, 0), (s * .72, 1.6, 0), .15, 8), 'straw')
        a.add(rod((s * .58, 1.6, 0), (s * .64, 1.6, 0), .17, 8), 'rope')
    a.add(ball((0, 2.12, 0), (.3, .32, .29), 10), 'linen')
    a.add(ring(.1, .2, 1.82, 1.92, 8), 'rope')
    for s in (-1, 1):
        for turn in (45, -45):
            a.cut(block((.14, .035, .1), (0, 0, 0), .01).rotate((0, 0, turn)).translate((s * .12, 2.16, .27)), 'wick')
    a.cut(block((.22, .03, .1), (0, 1.98, .27), .01), 'wick')
    return a.build()


def bunk_bed():
    """Two stacked chunky bunk frames along Z: capped posts, slatted plank platforms (tops at .55 and 1.55),
    headboards at -Z against the wall, a ladder on the side. The game scene lays the dungeon pack's own bedding on both decks."""
    a, rng = Assembly(), random('bunk_bed')
    for x in (-.76, .76):
        for z in (-1.48, 1.48):
            square_post(a, rng, .26, 0, 2.3, x, z, cap=.1)
    for y in (.42, 1.42):
        for x in (-.76, .76):
            board(a, rng, (.16, .26, 2.9), (x, y, 0), 'wood_dark', chips=2)
        for z in (-1.48, 1.48):
            board(a, rng, (1.36, .26, .14), (0, y, z), 'wood_dark', chips=1)
        planks(a, rng, 1.36, 2.8, .1, ((0, 0, 0), (0, y + .08, 0)), count=7)
        board(a, rng, (1.36, .3, .12), (0, y + .36, -1.48), chips=2)
    for z in (.78, 1.3):
        board(a, rng, (.12, 2.1, .12), (.87, 1.05, z), chips=1)
    for y in (.55, .95, 1.35, 1.75):
        board(a, rng, (.1, .1, .62), (.88, y, 1.04), chips=0)
    return a.build()


def curl_profile(half, radius, turns=1.2, thickness=.035, sag=.012, samples=40):
    """Side view of a sheet lying on the floor whose ends roll up and back over themselves: one closed outline,
    the paper's centre line offset by half its thickness either way, each curl tightening as it winds inward
    and tucking its free end inside the roll."""
    path = [(x, thickness / 2 + sag * (1 - (x / half) ** 2)) for x in np.linspace(-half, half, 9)]
    for side in (1, -1):
        curl = []
        for t in np.linspace(0, turns * 2 * np.pi, samples)[1:]:
            r = radius * (1 - .3 * t / (2 * np.pi))
            # Rolls start at the sheet's end and wind up and back over the sheet toward its middle.
            curl.append((side * (half + r * np.sin(t)), thickness / 2 + radius - r * np.cos(t)))
        path = path + curl if side > 0 else curl[::-1] + path
    path = np.array(path)
    tangent = np.gradient(path, axis=0)
    normal = np.column_stack([-tangent[:, 1], tangent[:, 0]]) / np.linalg.norm(tangent, axis=1, keepdims=True)
    return outline(np.vstack([path + normal * thickness / 2, (path - normal * thickness / 2)[::-1]]))


def war_map():
    """A map spread: one parchment sheet curling into loose, slightly conical rolls at both ends, an inked
    coast and island, a red route to an X, and a blue wax seal."""
    half, width, radius, thickness = .5, .92, .14, .035
    sheet = mf.Manifold.extrude(curl_profile(half, radius, thickness=thickness), width, 12).translate((0, 0, -width / 2))

    def taper(points):
        # Each roll narrows toward one side, the two in opposite directions, like paper rolled by hand. A whole roll
        # scales about its own axis, blending to nothing at the floor so it still meets the flat sheet smoothly.
        p = np.array(points)
        side = np.where(p[:, 0] > 0, 1.0, -1.0)
        roll = (np.abs(p[:, 0]) > half) | (p[:, 1] > thickness + .02)
        factor = 1 - .22 * np.where(side > 0, p[:, 2] / width + .5, .5 - p[:, 2] / width)
        weight = np.clip(p[:, 1] / (.7 * radius), 0, 1) * roll
        cx, cy = side * half, thickness / 2 + radius
        p[:, 0] += ((cx + (p[:, 0] - cx) * factor) - p[:, 0]) * weight
        p[:, 1] += ((cy + (p[:, 1] - cy) * factor) - p[:, 1]) * weight
        # Old paper never lies flat: a soft wave across the sheet.
        p[:, 1] += .008 * np.sin(p[:, 2] * 7 + p[:, 0] * 3) * (p[:, 1] < .06)
        return p
    a = Assembly()
    a.add(sheet.warp_batch(taper), 'parchment')
    coast = outline([(-.36, -.3), (-.16, -.24), (-.05, -.09), (.12, -.16), (.28, -.02), (.22, .22), (.03, .28), (-.09, .15), (-.28, .2), (-.38, .05)])
    for shape in (coast, disc(.07, (.34, .28), 9)):
        a.cut(floor_plan(shape - shape.offset(-.032, mf.JoinType.Round), .04, .022), 'ink')
    for x, z in [(-.27, .0), (-.18, .04), (-.09, .07), (0, .05), (.09, .01)]:
        a.cut(floor_plan(disc(.024, (x, z), 6), .04, .022), 'cloth_red')
    a.cut(floor_plan(rect(.15, .035, (0, 0)) + rect(.035, .15, (0, 0)), .04, .022).rotate((0, 45, 0)).translate((.19, 0, -.05)), 'cloth_red')
    a.cut(floor_plan(star(4, .09, .025, (-.3, -.33)), .04, .022), 'ink')
    # Age: two fold creases and small tears along the flat sheet's free edges, clear of the rolls.
    a.cut(block((.014, .03, width + .1), (-.02, .05, 0), .004), 'parchment_dark')
    a.cut(block((2 * half - .2, .03, .014), (0, .05, .04), .004), 'parchment_dark')
    rng = random('war_map')
    for z in (-width / 2, width / 2):
        for x in rng.uniform(-half * .7, half * .7, 3):
            n = rng.uniform(.035, .06)
            a.cut(block((n, .2, n), (0, 0, 0), .005).rotate((0, 45, 0)).translate((x, .05, z)), 'parchment_dark')
    a.add(cushion((.15, .06, .14), (.32, .05, -.27), .6), 'cloth_blue')
    for turn in (-25, 20):
        a.add(block((.045, .015, .15), (0, 0, 0), .005).rotate((0, turn, 0)).translate((.33 + turn / 400, .045, -.17)), 'cloth_blue')
    return a.build()


# ---------------------------------------------------------------------------- prison and ruins

def shackles():
    a = Assembly()
    a.add(block((1.4, .34, .1), (0, 2.5, .05)), 'iron_dark')
    for x in (-.6, -.2, .2, .6):
        a.add(rivet((x, 2.5, .1), .055), 'bolt')
    for x, links in ((-.4, 5), (.4, 4)):
        a.add(rod((x, 2.4, .06), (x, 2.4, .2), .045), 'iron')
        end = chain(a, x, 2.34, links, .16)
        a.add(loop((0, 0, 0), (.15, .15), .06, 12).rotate((0, 90 * (links % 2), 0)).translate((x, end - .22, .16)), 'iron')
    return a.build()


def _hay_bale(a, rng, turn=0.0, origin=(0, 0, 0)):
    """One bale as the pack draws it: a soft-edged block of straw with lumpy ends, bound by two inset bands of twine."""
    bale = Assembly()
    bale.slots = a.slots
    length, height, depth = 1.3, .66, .8
    bale.add(cushion((length, height, depth), (0, height / 2, 0), .25), 'hay')
    for s in (-1, 1):
        # Straw ends bulge unevenly past the cut face in a few soft lumps.
        for y, z in ((.2, -.18), (.44, .14), (.24, .22)):
            size = (.16, rng.uniform(.22, .3), rng.uniform(.26, .34))
            center = (s * (length / 2 - .06 + rng.uniform(.0, .03)), y + rng.uniform(-.04, .04), z + rng.uniform(-.04, .04))
            bale.add(cushion(size, center, .45), 'hay')
    for x in (-.3, .3):
        band = block((.09, height + .2, depth + .2), (x, height / 2, 0), 0)
        # Twine, drawn in the rock's dark swatch.
        bale.cut(band - cushion((length - .1, height - .08, depth - .08), (0, height / 2, 0), .25), 'rock@rope')
    a.join(bale.build_solid().rotate((0, turn, 0)).translate(tuple(origin)))


def hay_bale():
    """A single bale of hay, as the pack draws it: no loose stalks."""
    a = Assembly()
    _hay_bale(a, random('hay_bale'))
    return a.build()


def hay_bales():
    """Two bales side by side with a third laid across them."""
    a, rng = Assembly(), random('hay_bales')
    _hay_bale(a, rng, 2, (0, 0, -.42))
    _hay_bale(a, rng, -3, (.04, 0, .42))
    _hay_bale(a, rng, 84, (-.02, .64, .02))
    return a.build()


def bucket():
    a = Assembly()
    a.add(lathe([(.3, 0), (.31, .05), (.37, .62), (.38, .68)], 14), 'wood')
    for d in around(10, .2):
        angle = np.degrees(np.arctan2(d[0], d[2]))
        a.cut(block((.025, .8, .12), (0, 0, 0), .005).rotate((0, angle, 0)).translate(tuple(d * .37 + (0, .4, 0))), 'wood_dark')
    a.cut(post(.3, .12, .9, sides=14), 'wood_dark')
    for y0 in (.1, .48):
        r = .31 + .06 * y0 / .62
        a.add(ring(r - .02, r + .05, y0, y0 + .09, 14), 'band')
    a.add(bend([(np.cos(t) * .4, .62 + np.sin(t) * .34, 0) for t in np.linspace(0, np.pi, 9)], [.03] * 9, 5), 'iron')
    for s in (-1, 1):
        a.add(block((.06, .14, .1), (s * .39, .62, 0), .02), 'iron')
    return a.build()


def bone_pile():
    a, rng = Assembly(), random('bone_pile')
    skull(a, -.2, .12, 20)
    skull(a, .3, -.12, -35, .02)
    for _ in range(8):
        t = rng.uniform(0, np.pi)
        length = rng.uniform(.5, .72)
        cx, cz = rng.uniform(-.42, .42), rng.uniform(-.34, .34)
        d = np.array([np.cos(t), 0, np.sin(t)]) * length / 2
        y = rng.uniform(.07, .18)
        bone(a, (cx - d[0], y, cz - d[2]), (cx + d[0], y + rng.uniform(-.04, .06), cz + d[2]))
    return a.build(loose=True)


def torture_rack():
    """A stretching rack (~3 m long, ~1.4 m deep, ~1.5 m to the windlass top): a heavy timber bed on four capped legs, a
    roller between the legs at each end, the head one turned by a spoked windlass, the foot one held by a ratchet, and
    ropes from both rollers running out along the bed to wrist and ankle cuffs."""
    a, rng = Assembly(), random('torture_rack')
    top, roll = .9, 1.12  # bed top and roller axle height
    for x in (-1.32, 1.32):
        for z in (-.56, .56):
            square_post(a, rng, .26, 0, roll + .2, x, z, cap=.06)
        # A low stretcher ties each pair of legs, the roller turns between them above the bed.
        board(a, rng, (.2, .18, 1.2), (x, .24, 0), 'wood_dark', chips=1)
    for z in (-.56, .56):
        board(a, rng, (3.0, .3, .2), (0, top - .12, z), 'wood_dark', chips=2)
        board(a, rng, (2.5, .16, .16), (0, .3, z), 'wood_dark', chips=1)
    planks(a, rng, 1.0, 2.3, .1, ((0, 90, 0), (0, 0, 0)), count=6, y=top - .04)
    for x in (-1.32, 1.32):
        # Iron straps bind each rail to its leg.
        for z in (-.56, .56):
            a.add(block((.34, .36, .05), (x, top - .12, z + np.sign(z) * .13), .015), 'iron_dark')
            a.add(rivet((x, top - .06, z + np.sign(z) * .16), .05, (0, 0, np.sign(z))), 'bolt')
        # Roller: a turned drum with iron bands, its axle through both legs and out the front.
        a.add(rod((x, roll, -.46), (x, roll, .46), .16, 10), 'wood_light')
        a.add(rod((x, roll, -.74), (x, roll, .84), .06, 8), 'iron')
        for z in (-.38, .38):
            a.add(ring(.14, .19, -.04, .04, 10).rotate((90, 0, 0)).translate((x, roll, z)), 'band')
        # Rope wound on the roller, each strand running out to a cuff on the bed.
        inward = -np.sign(x)
        for z in (-.22, .22):
            a.add(ring(.15, .21, -.07, .07, 10).rotate((90, 0, 0)).translate((x, roll, z)), 'rope')
            cuff_x = x + inward * (.62 if x < 0 else .82)
            a.add(rod((x + inward * .1, roll - .12, z), (cuff_x, top + .09, z * 1.1), .065, 6), 'rope')
            a.add(loop((0, 0, 0), (.14, .14), .055, 10, .07).rotate((90, 0, 0)).translate((cuff_x + inward * .12, top + .06, z * 1.1)), 'iron')
    # Head windlass: four spokes through a hub on the front axle end, each tipped with an iron knob.
    hub = (-1.32, roll, .84)
    a.add(rod((hub[0], hub[1], hub[2] - .1), (hub[0], hub[1], hub[2] + .1), .12, 8), 'iron_dark')
    for turn in (22.5, 67.5, 112.5, 157.5):
        t = np.radians(turn)
        d = np.array([np.cos(t), np.sin(t), 0]) * .5
        a.add(rod(tuple(np.add(hub, -d)), tuple(np.add(hub, d)), .05, 6), 'wood_dark')
        for s in (-1, 1):
            a.add(ball(tuple(np.add(hub, s * d)), (.075, .075, .075), 6), 'iron')
    # Foot ratchet: a toothed iron wheel on the axle and a pawl pinned to the leg below it, its tip in the teeth.
    teeth = 10
    angles = np.arange(teeth * 2) * np.pi / teeth
    wheel = outline(np.column_stack([np.cos(angles), np.sin(angles)]) * np.where(np.arange(teeth * 2) % 2, .24, .31)[:, None])
    a.add(facade(wheel, .08, .72).translate((1.32, roll, 0)), 'iron_dark')
    a.add(block((.3, .08, .08), (0, 0, 0), .015).rotate((0, 0, 52)).translate((1.37, roll - .36, .72)), 'iron')
    a.add(rivet((1.32, roll - .42, .76), .05), 'bolt')
    return a.build()


def stocks():
    """A pillory (~2.5 m tall, ~1.9 m wide) on a low plank platform: two capped posts holding a split yoke with a head
    hole and two wrist holes, an iron hinge on one end and a hasp with an oversized padlock on the other."""
    a, rng = Assembly(), random('stocks')
    for x in (-.78, .78):
        board(a, rng, (.2, .12, 1.4), (x, .06, 0), 'wood_dark', chips=1)
    planks(a, rng, 1.9, 1.4, .14, ((0, 0, 0), (0, 0, 0)), count=5, slot='wood_dark', y=.17)
    seam, post_x = 1.52, .74
    for x in (-post_x, post_x):
        square_post(a, rng, .24, .24, 2.32, x, 0, cap=.07)
        # Knee braces from the platform to each post.
        for z in (-1, 1):
            a.add(mf.Manifold.batch_hull([block((.14, .1, .14), (x, .28, z * .5), .02),
                                          block((.14, .1, .12), (x, .92, z * .14), .02)]), 'wood')
    board(a, rng, (1.84, .22, .3), (0, 2.38, 0), chips=2)
    # Yoke: two thick boards meeting at the seam, holes cut through both.
    board(a, rng, (1.3, .28, .18), (0, seam - .14, 0), 'wood', chips=1, wobble=0)
    board(a, rng, (1.3, .28, .18), (0, seam + .14, 0), 'wood', chips=1, wobble=0)
    for x, radius in ((0, .17), (-.4, .09), (.4, .09)):
        a.cut(rod((x, seam, -.2), (x, seam, .2), radius, 12), 'wood_light')
    # Iron hinge straps across the seam on the left and a hasp with a padlock on the right.
    for y in (seam - .14, seam + .14):
        a.add(block((.2, .1, .04), (-.56, y, .1), .012), 'iron_dark')
    a.add(rod((-.66, seam - .2, .12), (-.66, seam + .2, .12), .035, 8), 'iron')
    a.add(block((.12, .34, .04), (.56, seam + .04, .1), .012), 'iron_dark')
    a.add(loop((0, 0, 0), (.07, .08), .03, 10).rotate((0, 90, 0)).translate((.56, seam - .12, .17)), 'iron')
    a.add(block((.2, .2, .09), (.56, seam - .28, .17), .03), 'iron_dark')
    a.cut(block((.04, .07, .06), (.56, seam - .3, .22), .01), 'socket')
    for x in (-.5, .5):
        a.add(rivet((x, 2.38, .15), .05), 'bolt')
    return a.build()


def hanging_cage(bones=False):
    """An iron gibbet cage (~1.6 m across, ~2.4 m tall, big enough for the hero) hanging on a chain from a forged wall
    bracket, its floor ~0.4 m up: banded bars, a strapped dome and a padlocked door on the front. `bones` leaves a
    prisoner's skull and bones."""
    a = Assembly()
    cz, r = .94, .72  # cage axis distance from the wall and bar radius
    # Wall plate, arm and brace (flat back on z = 0).
    a.add(facade(outline([(-.32, 3.1), (.32, 3.1), (.36, 3.68), (0, 3.94), (-.36, 3.68)]), .14, 0), 'iron_dark')
    for y in (3.3, 3.7):
        a.add(rivet((0, y, .14), .08), 'bolt')
    a.add(block((.17, .18, cz + .14), (0, 3.62, (cz + .14) / 2), .03), 'iron')
    a.add(bend([(0, 3.2, .1), (0, 3.36, .38), (0, 3.5, .62), (0, 3.58, cz - .16)], [.055] * 4, 6), 'iron_dark')
    end = chain(a, 0, 3.5, 3, cz, 1.45)
    # Crown ring caught in the last link, the dome's straps meeting under it.
    apex = end - .13 * 1.45 - .07
    a.add(loop((0, 0, 0), (.14, .14), .055, 10).rotate((0, 90, 0)).translate((0, apex + .1, cz)), 'iron')
    a.add(ball((0, apex, cz), (.13, .1, .13), 8), 'iron_dark')
    y1 = apex - .46
    y0 = y1 - 1.9
    for turn in (0, 45, 90, 135):
        t = np.radians(turn)
        path = [(np.cos(t) * r * np.cos(s), y1 + .46 * np.sin(s), cz + np.sin(t) * r * np.cos(s)) for s in np.linspace(0, np.pi, 9)]
        a.add(bend(path, [.06] * 9, 5), 'iron')
    # Floor plate, hoops and bars.
    a.add(lathe([(r + .08, y0 - .1), (r + .08, y0 + .05)], 16).translate((0, 0, cz)), 'iron_dark')
    for y, slot in ((y0 + .07, 'iron'), ((y0 + y1) / 2, 'iron'), (y1, 'iron_dark')):
        a.add(ring(r - .06, r + .07, y - .07, y + .07, 16).translate((0, 0, cz)), slot)
    for k in range(14):
        t = (k + .5) * 2 * np.pi / 14
        a.add(rod((np.cos(t) * r, y0, cz + np.sin(t) * r), (np.cos(t) * r, y1, cz + np.sin(t) * r), .06, 6), 'iron')
    # Door on the front: a heavier frame, hinge knuckles on one side and a padlocked hasp on the other.
    front = cz + r
    for x in (-.32, .32):
        a.add(block((.12, y1 - y0, .07), (x, (y0 + y1) / 2, front - .08), .02), 'iron_dark')
    for y in (y0 + .45, y1 - .45):
        a.add(rod((-.37, y - .08, front - .04), (-.37, y + .08, front - .04), .065, 8), 'iron')
    lock_y = (y0 + y1) / 2 - .16
    a.add(loop((0, 0, 0), (.09, .1), .04, 10).rotate((0, 90, 0)).translate((.32, lock_y + .18, front)), 'iron')
    a.add(block((.26, .26, .11), (.32, lock_y, front + .06), .04), 'iron_dark')
    a.cut(block((.05, .09, .07), (.32, lock_y - .03, front + .12), .012), 'socket')
    if bones:
        skull(a, -.2, cz - .1, 35, y0 + .01)
        bone(a, (.1, y0 + .12, cz - .44), (.39, y0 + .14, cz + .31), .065)
        bone(a, (-.47, y0 + .12, cz + .13), (.13, y0 + .12, cz + .44), .065)
        bone(a, (.31, y0 + .16, cz - .26), (.49, y0 + .62, cz + .03), .06)
    return a.build()


# The iron maiden's front silhouette, right half from the foot up: a narrow foot, broad shoulders and a rounded head.
MAIDEN_HALF = [(.46, .14), (.58, .9), (.64, 1.58), (.6, 1.84), (.42, 2.0), (.41, 2.3), (.35, 2.56), (.2, 2.76), (0, 2.84)]
# Both convex halves of it: the torso up to the neck, and the head from there.
MAIDEN_PARTS = (MAIDEN_HALF[:5], MAIDEN_HALF[4:])


def _mirrored(half):
    return outline(half + [(-x, y) for x, y in reversed(half) if x > 0])


def _maiden_outline():
    return _mirrored(MAIDEN_HALF)


def _maiden_body(depth, bevel, parts=MAIDEN_PARTS, grow=0.0):
    """The iron maiden's convex parts as blocks `depth` deep with chamfered edges, grown by `grow` all round. The torso's
    and head's chamfers meet in a groove at the neck."""
    front = depth / 2 + grow
    blocks = []
    for half in parts:
        section = _mirrored(half).offset(grow, mf.JoinType.Miter)
        blocks.append(mf.Manifold.batch_hull([facade(section, 2 * (front - bevel), bevel - front),
                                              facade(section.offset(-bevel, mf.JoinType.Miter), 2 * front, -front)]))
    return mf.Manifold.batch_boolean(blocks, mf.OpType.Add)


def _maiden_edge(y):
    """Half-width of the iron maiden's body at height y, along its torso."""
    return float(np.interp(y, [y for _, y in MAIDEN_HALF[:4]], [x for x, _ in MAIDEN_HALF[:4]]))


def iron_maiden(open=False):
    """An iron maiden (~2.9 m tall, ~1.3 m across the shoulders, a head taller than the hero) on a low plinth, its back
    to the wall: a cast-iron body with rounded edges and lighter raised bands, an eye slit and a mouth slit in the head,
    and two doors down its front, each hung on two hinges. With `open` the right door stands wide, showing the spikes
    inside it and in the hollow body."""
    a = Assembly()
    depth, seam, door_top = .8, .08, 2.0  # body depth, door plane (z) and door height
    front = depth / 2
    axis, hinges = .68, (.82, 1.45)  # hinge axis distance from the middle and hinge heights, between the bands
    bevel, bands = .08, (.5, 1.15, 1.76)
    a.add(block((1.6, .16, 1.2), (0, .08, -.02), .04), 'stone_dark')
    # The body: a chamfered torso and head, then raised lighter bands around the torso.
    body = a.label(_maiden_body(depth, bevel), 'iron_dark')
    for y in bands:
        body = body + a.label(_maiden_body(depth, bevel, MAIDEN_PARTS[:1], grow=.03) ^ block((4, .14, 4), (0, y, 0), 0), 'band')

    def leaf(side, y, door):
        """One hinge leaf from the body's edge out to the hinge axis: behind the door plane on the body, in front on the door."""
        edge = _maiden_edge(y) - .06
        z = seam + .03 if door else seam - .03
        return a.label(block((axis - edge, .16, .06), (side * (edge + axis) / 2, y, z), .012), 'band')
    for side in (-1, 1):
        for y in hinges:
            body = body + leaf(side, y, door=False)
            a.add(rod((side * axis, y - .13, seam), (side * axis, y + .13, seam), .06, 8), 'band')
    door = None
    if open:
        # Hollow the torso behind the doors (dark inside) and cut the right door free.
        cavity = facade(_maiden_outline().offset(-.14, mf.JoinType.Round), seam + .38, -.34) ^ block((4, door_top - .3, 4), (0, (door_top + .3) / 2, 0), 0)
        door_box = a.label(block((1.6, door_top - .2, depth), (.8, (door_top + .2) / 2, seam + depth / 2), 0), 'iron_dark')
        door = body ^ door_box
        body = body - a.label(cavity, 'socket') - door_box
    for y in hinges:
        body = body + leaf(-1, y, door=True)
        if door is None:
            body = body + leaf(1, y, door=True)
        else:
            door = door + leaf(1, y, door=True)
    a.join(body)
    if open:
        for x in (-.3, -.1, .1, .3):
            for y in (.62, 1.02, 1.42, 1.82):
                a.add(lathe([(.06, 0), (.006, .24)], 6).rotate((90, 0, 0)).translate((x, y, -.36)), 'steel')
        spikes = [lathe([(.06, 0), (.006, .22)], 6).rotate((-90, 0, 0)).translate((x, y, seam + .02))
                  for x in (.16, .34, .5) for y in (.62, 1.02, 1.42, 1.82)]
        door = mf.Manifold.batch_boolean([door, *[a.label(spike, 'steel') for spike in spikes]], mf.OpType.Add)
        # The right door swings wide on its hinges' axis, turning its spiked inside toward the room.
        a.join(door.translate((-axis, 0, -seam)).rotate((0, 150, 0)).translate((axis, 0, seam)))
    else:
        a.cut(block((.045, door_top - .3, .1), (0, (door_top + .3) / 2, front), .01), 'socket')
        # A hasp and padlock across the seam.
        a.add(block((.3, .1, .05), (0, 1.0, front + .02), .015), 'band')
        a.add(loop((0, 0, 0), (.08, .09), .035, 10).rotate((0, 90, 0)).translate((0, .88, front + .06)), 'iron')
        a.add(block((.24, .24, .1), (0, .76, front + .08), .035), 'iron_dark')
        a.cut(block((.045, .08, .06), (0, .73, front + .13), .01), 'socket')
    # Rivets along the bands' front, and only slits in the head: a long one for the eyes, a short one for the mouth.
    for y in bands:
        for x in (-.4, .4):
            if not (open and x > 0):
                a.add(rivet((x, y, front + .03), .05), 'bolt')
    a.cut(block((.5, .09, .32), (0, 2.42, front), .025), 'socket')
    a.cut(block((.2, .065, .32), (0, 2.17, front), .02), 'socket')
    return a.build()


def desk():
    """A chunky warden's writing desk (2.5 x 1.3 m, 1.1 m high): a thick plank top overhanging two plank pedestals with
    drawers and iron ring pulls around a kneehole, an open ledger, rolled and loose papers, an inkwell and quill, a
    candle stub and a big ring of keys on it."""
    a, rng = Assembly(), random('desk')
    width, depth, height = 2.4, 1.16, 1.1
    for s in (-1, 1):
        x = s * (width / 2 - .37)
        board(a, rng, (.72, height - .12, depth - .08), (x, (height - .12) / 2, 0), 'wood', chips=1)
        for dx in (-.12, .12):
            a.cut(block((.03, height - .3, .06), (x + dx, .5, depth / 2 - .04), .005), 'wood_dark')
        for y in (.3, .7):
            board(a, rng, (.6, .34, .1), (x, y, depth / 2 - .03), 'wood_dark', chips=1, wobble=.4)
            a.add(block((.1, .08, .08), (x, y + .06, depth / 2 + .03), .02), 'iron_dark')
            a.add(torus(.1, .028, 0, 10, 5).rotate((90, 0, 0)).translate((x, y - .02, depth / 2 + .06)), 'band')
    board(a, rng, (width - 1.4, .6, .1), (0, height - .42, -depth / 2 + .12), 'wood', chips=1)
    planks(a, rng, width + .12, depth + .14, .18, ((0, 0, 0), (0, height - .09, 0)), count=4)
    top = height

    def on_top(shape, x, z, turn, slot):
        a.add(shape.rotate((0, turn, 0)).translate((x, top, z)), slot)

    # An open ledger: a leather cover with two pages bowed up from the spine.
    on_top(block((.96, .06, .66), (0, .025, 0), .02), -.32, .1, 8, 'leather')
    for s in (-1, 1):
        on_top(cushion((.44, .09, .58), (s * .235, .08, 0), .4), -.32, .1, 8, 'parchment')
        for z in (-.15, -.03, .09):
            a.cut(block((.26, .04, .035), (s * .24, .125, z), .005).rotate((0, 8, 0)).translate((-.32, top, .1)), 'ink')
    on_top(block((.03, .11, .6), (0, .07, 0), .006), -.32, .1, 8, 'ink')
    for k, turn in enumerate((-14, 5, 21)):
        on_top(block((.4, .024, .52), (0, .012 + k * .024, 0), .005), .58, -.18, turn, 'parchment')
    on_top(rod((-.25, .07, 0), (.25, .07, 0), .07, 8), .55, .32, -20, 'parchment')
    on_top(lathe([(.1, 0), (.12, .05), (.11, .13), (.05, .17), (.06, .21)], 8), .2, -.36, 0, 'pot')
    on_top(bend([(0, .18, 0), (.08, .38, .04), (.17, .56, .09)], [.02, .04, .015], 5), .2, -.36, 0, 'linen')
    candle(a, None, -.95, -.38, top, .26, .1, 2, 3)
    on_top(torus(.14, .024, .015, 12, 5), .95, .36, 0, 'band')
    for turn in (20, 75, 140):
        on_top(block((.26, .03, .05), (.22, .016, 0), .01).rotate((0, turn, 0)), .95, .36, 0, 'band')
    return a.build()


def gallows():
    """An execution scaffold towering over the walls (3.4 m deck, 6.6 m tall): a head-high plank deck on thick braced
    legs with iron corner plates, chunky steps up its front, a massive upright braced at its foot and under its crossbeam,
    and a fat noose wound round the beam end over a strapped trapdoor, with the drop lever beside it."""
    a, rng = Assembly(), random('gallows')
    half, deck, leg = 1.7, 1.8, .44
    corner = half - leg / 2
    for x in (-corner, corner):
        for z in (-corner, corner):
            square_post(a, rng, leg, 0, deck - .1, x, z)
            board(a, rng, (leg + .16, .14, leg + .16), (x, .07, z), 'wood', chips=1, wobble=0)
            # Iron plates bolted over the corner joint, one on each outer face.
            for axis, side in ((0, np.sign(x)), (2, np.sign(z))):
                center = np.array([x, deck - .34, z])
                center[axis] = side * (half + .015)
                size = np.array([.4, .4, .4])
                size[axis] = .05
                a.add(block(tuple(size), tuple(center), .015), 'band')
                for dy in (-.1, .1):
                    bolt = center + np.array([0, dy, 0])
                    bolt[axis] += side * .03
                    bolt[2 - axis] += .1 * np.sign(dy) * (1 if axis == 0 else -1)
                    a.add(rivet(tuple(bolt), .05, np.eye(3)[axis]), 'iron_dark')
    for z in (-corner, corner):
        board(a, rng, (2 * half, .3, .26), (0, deck - .3, z), 'wood', chips=1)
    for x in (-corner, corner):
        board(a, rng, (.26, .3, 2 * half), (x, deck - .3, 0), 'wood', chips=1)
    # Cross braces leg to leg on the back and both sides.
    low, high = .35, deck - .5
    for z0, z1 in ((-corner, corner), (corner, -corner)):
        for x in (-corner, corner):
            strut(a, rng, (x, low, z0), (x, high, z1), .2)
    for x0, x1 in ((-corner, corner), (corner, -corner)):
        strut(a, rng, (x0, low, -corner), (x1, high, -corner), .2)
    board(a, rng, (2 * half - .3, .2, .2), (0, .4, corner), 'wood', chips=1)
    planks(a, rng, 2 * half + .12, 2 * half + .12, .2, ((0, 0, 0), (0, deck - .1, 0)), count=9)
    # Steps up the front left, on two stringers.
    stair_x, steps, tread = -.75, 5, .42
    for k in range(steps):
        y = (k + 1) * deck / (steps + 1)
        board(a, rng, (1.5, .16, tread + .04), (stair_x, y - .08, half + .2 + (steps - 1 - k + .5) * tread), 'wood',
              chips=1, wobble=.8)
    for x in (stair_x - .62, stair_x + .62):
        strut(a, rng, (x, .1, half + .2 + steps * tread), (x, deck - .1, half), .2)
    # The upright on the left, braced at its foot, its crossbeam reaching right over the trap.
    post_x, post_z, top = -corner + .1, -.35, deck + 4.8
    square_post(a, rng, .56, deck - .15, top, post_x, post_z)
    for dx, dz in ((1, 0), (0, 1), (0, -1)):
        # Short, thick foot braces from the deck into the post's lower face.
        strut(a, rng, (post_x + dx * .7, deck + .05, post_z + dz * .7), (post_x + dx * .2, deck + .7, post_z + dz * .2), .28)
    beam_y, beam_end = top - .52, 1.4
    board(a, rng, (beam_end - post_x + .6, .46, .46), ((beam_end + post_x - .6) / 2, beam_y, post_z), 'wood', chips=2)
    strut(a, rng, (post_x + .27, beam_y - 1.25, post_z), (post_x + 1.4, beam_y - .2, post_z), .26)
    for z in (-1, 1):
        # A bolted iron plate over each face of the beam joint, and iron at the post's foot.
        a.add(block((.62, .66, .07), (post_x, beam_y, post_z + z * .29), .015), 'band')
        a.add(block((.62, .44, .07), (post_x, deck + .24, post_z + z * .29), .015), 'band')
        for dx in (-.18, .18):
            for dy in (-.2, .2):
                a.add(rivet((post_x + dx, beam_y + dy, post_z + z * .33), .05, (0, 0, 1)), 'iron_dark')
            a.add(rivet((post_x + dx, deck + .28, post_z + z * .33), .05, (0, 0, 1)), 'iron_dark')
    # The rope: wound round the beam end, down to a fat coiled knot and the noose over the trap.
    noose = beam_end - .55
    for k, dx in enumerate((-.13, 0, .13)):
        a.add(torus(.3, .07, 0, 10, 6).rotate((0, 0, 90)).rotate((rng.uniform(-6, 6), 0, 0))
              .translate((noose + dx, beam_y, post_z)), 'rope')
    knot = deck + 2.8
    a.add(rod((noose, beam_y - .2, post_z), (noose, knot - .5, post_z), .07, 8), 'rope')
    for k in range(5):
        a.add(torus(.12, .065, knot - .08 - k * .11, 10, 6).translate((noose, 0, post_z)), 'rope')
    a.add(torus(.34, .075, 0, 14, 7).rotate((90, 0, 0)).translate((noose, knot - .58 - .34 + .06, post_z)), 'rope')
    # The trapdoor under it: a seam round it and two iron strap hinges with their knuckles along its back edge.
    trap = np.array([noose, deck - .04, post_z + .25])
    a.cut(block((1.36, .12, 1.36), tuple(trap), 0) - block((1.26, .3, 1.26), tuple(trap), 0), 'wood_dark')
    for dx in (-.32, .32):
        a.add(block((.16, .05, 1.0), (trap[0] + dx, deck + .02, trap[2] - .1), .015), 'band')
        a.add(rod((trap[0] + dx - .12, deck + .06, trap[2] - .62), (trap[0] + dx + .12, deck + .06, trap[2] - .62), .06, 8), 'iron_dark')
        for dz in (-.55, -.2, .15):
            a.add(rivet((trap[0] + dx, deck + .05, trap[2] + dz), .04, (0, 1, 0)), 'iron_dark')
    # The drop lever on its plate.
    lever = np.array([1.05, deck, 1.2])
    a.add(block((.5, .07, .32), tuple(lever), .02), 'iron')
    a.add(block((.16, .2, .2), tuple(lever + (0, .12, 0)), .03), 'iron_dark')
    a.add(rod(tuple(lever + (0, .15, 0)), tuple(lever + (-.18, 1.0, -.2)), .055, 6), 'iron')
    a.add(rod(tuple(lever + (-.17, .9, -.19)), tuple(lever + (-.21, 1.2, -.23)), .085, 6), 'wood_dark')
    return a.build()


RING_RADIUS = 3.0
RING_GATES = (0.0, 180.0)


def fighting_ring():
    """An orc fighting ring (6.3 m across): a palisade of sharpened stakes, lashed rails round it, standing in the edge
    of a heaped sand floor, open at two gates; an iron chain post in the middle and old bones in the sand."""
    a, rng = Assembly(), random('fighting_ring')
    r = RING_RADIUS
    a.add(ball((0, 0, 0), (r + .2, .16, r + .2), 20).trim_by_plane((0, 1, 0), 0), 'sand')
    stakes = [t for t in np.arange(0, 360, 10.0) if all(abs((t - g + 180) % 360 - 180) > 16 for g in RING_GATES)]
    for t in stakes:
        height = rng.uniform(1.05, 1.3)
        stake = lathe([(.12, -.05), (.13, height - .25), (.02, height)], 5).rotate((0, rng.uniform(0, 72), 0))
        stake = stake.rotate((rng.uniform(4, 9), 0, 0)).rotate((0, t, 0)).translate((np.sin(np.radians(t)) * r, 0, np.cos(np.radians(t)) * r))
        a.add(stake, 'wood' if rng.random() < .7 else 'wood_dark')
    # Rails between the gates, bound to the stakes.
    for lo, hi in ((16, 164), (196, 344)):
        for y in (.45, .85):
            arc = [(np.sin(np.radians(t)) * (r - .06), y + rng.uniform(-.03, .03), np.cos(np.radians(t)) * (r - .06))
                   for t in np.linspace(lo, hi, 15)]
            a.add(bend(arc, [.055] * len(arc), 6), 'wood_dark')
    square_post(a, rng, .28, 0, 1.5, 0, 0, cap=.05)
    a.add(torus(.13, .035, 0, 10, 6).rotate((90, 0, 0)).translate((0, 1.05, .2)), 'iron')
    chain(a, 0, 1.0, 5, .2)
    for start, end in [((.9, .14, .6), (1.4, .1, .3)), ((-1.2, .14, -.4), (-.8, .15, -.9)), ((.3, .15, -1.5), (.8, .12, -1.2))]:
        bone(a, start, end, .06)
    skull(a, -1.1, 1.0, 40, .05, size=.6)
    a.cut(block((8, 1, 8), (0, -.5, 0), 0), 'sand')
    return a.build()


def rat_king_heap():
    """The rat king's heap (2.7 m across, 1.4 m tall): a mound of muck piled with broken boards, rags and bones, crowned
    by a tarnished gold crown."""
    a, rng = Assembly(), random('rat_king_heap')
    a.add(ball((0, 0, 0), (1.3, .75, 1.2), 10).trim_by_plane((0, 1, 0), 0), 'soil')
    for _ in range(3):
        center = (rng.uniform(-.6, .6), 0, rng.uniform(-.6, .6))
        a.add(ball(center, (rng.uniform(.45, .7), rng.uniform(.4, .6), rng.uniform(.45, .7)), 8).trim_by_plane((0, 1, 0), 0), 'soil')
    for k in range(7):
        t = rng.uniform(0, 2 * np.pi)
        r = rng.uniform(.4, 1.0)
        y = .75 * np.sqrt(max(0, 1 - (r / 1.25) ** 2)) - .08
        frame = ((rng.uniform(-35, 35), np.degrees(t) + rng.uniform(-40, 40), rng.uniform(-30, 30)), (np.cos(t) * r, y, np.sin(t) * r))
        board(a, rng, (rng.uniform(.7, 1.1), .08, .2), (0, 0, 0), 'wood' if k % 2 else 'wood_dark', frame, chips=1)
    for k, (x, z) in enumerate(((.7, .5), (-.8, .2), (.2, -.85), (-.3, .8))):
        a.add(cushion((.5, .12, .4), (0, 0, 0), .5).rotate((rng.uniform(-20, 20), rng.uniform(0, 180), 0))
              .translate((x, .45 * np.sqrt(max(0, 1 - (np.hypot(x, z) / 1.3) ** 2)) + .05, z)), 'cloth_red' if k % 2 else 'linen')
    for start, end in [((.9, .2, -.3), (1.3, .08, .1)), ((-1.1, .12, -.5), (-.7, .3, -.8)), ((.3, .55, .5), (.7, .3, .9))]:
        bone(a, start, end, .07)
    skull(a, -.5, .55, 30, .38, size=.7)
    # The crown on top: a gold band with points.
    top = .7
    a.add(lathe([(.26, top - .04), (.26, top + .12), (.22, top + .12), (.22, top - .04)], 10), 'gold')
    for k in range(5):
        t = 2 * np.pi * k / 5
        a.add(lathe([(.07, 0), (.001, .16)], 4).translate((np.cos(t) * .24, top + .1, np.sin(t) * .24)), 'gold')
        a.add(ball((np.cos(t) * .24, top + .27, np.sin(t) * .24), (.035, .035, .035), 5), 'cloth_red')
    return a.build()


def archery_target():
    """A fat straw archery butt on a three-legged easel, taller than a man (2.4 m): a cushion-thick round of straw bound
    with rope bands, red and cream rings sunk into its face, leaning back on a rest bar, three arrows stuck in it."""
    a, rng = Assembly(), random('archery_target')
    for x in (-.72, .72):
        strut(a, rng, (x, .04, .3), (x * .42, 2.25, -.3), .16)
    strut(a, rng, (0, .04, -1.0), (0, 2.1, -.3), .16)
    board(a, rng, (.86, .14, .14), (0, 2.2, -.3), 'wood_dark', chips=1)
    board(a, rng, (1.6, .14, .2), (0, .62, .2), 'wood_dark', chips=1)
    strut(a, rng, (0, .45, -.86), (0, .6, .2), .12)
    # The butt, built face up along +Y, then stood on edge facing +Z and leant back.
    butt = Assembly()
    butt.slots = a.slots
    r, d = .86, .44
    butt.add(lathe([(.001, -d / 2), (r - .12, -d / 2), (r, -d / 2 + .1), (r, d / 2 - .1), (r - .12, d / 2), (.001, d / 2)], 18), 'hay')
    for y in (-.11, .11):
        butt.add(torus(r - .005, .045, y, 18, 6), 'rope')
    for k, (inner, outer) in enumerate(((0, .14), (.14, .3), (.3, .46), (.46, .6), (.6, .72))):
        cutter = post(outer, d / 2 - .03, d / 2 + .1, sides=18)
        if inner:
            cutter = cutter - post(inner, d / 2 - .05, d / 2 + .12, sides=18)
        butt.cut(cutter, 'cloth_red' if k % 2 == 0 else 'parchment')
    for x, z, lean in ((.1, -.12, 8), (-.34, .2, -12), (.36, .3, 14)):
        arrow = rod((0, d / 2 - .25, 0), (0, d / 2 + .8, 0), .03, 5)
        arrow = arrow.rotate((lean, 0, -lean * .7)).translate((x, 0, z))
        butt.add(arrow, 'wood_light')
        for fin in (0, 120, 240):
            vane = block((.012, .2, .1), (0, d / 2 + .66, .05), .004).rotate((0, fin, 0))
            butt.add(vane.rotate((lean, 0, -lean * .7)).translate((x, 0, z)), 'linen')
    a.join(butt.build_solid().rotate((90, 0, 0)).rotate((-10, 0, 0)).translate((0, .7 + r, .12)))
    return a.build()


def fallen_beam():
    """A collapsed ceiling beam, one end propped on fallen stones, the other splintered."""
    a, rng = Assembly(), random('fallen_beam')
    board(a, rng, (4.0, .64, .64), (0, 0, 0), chips=4, wobble=0)
    a.add(block((.22, .72, .72), (1.1, 0, 0), .04), 'iron_dark')
    for y in (-.2, .2):
        a.add(rivet((1.1, y, .36), .065), 'bolt')
    tip = [(1.55 + .22 * (i % 2) + .1 * (i % 3), -.36 + .72 * i / 6) for i in range(7)]
    a.cut(facade(outline(tip + [(2.4, .36), (2.4, -.36)]), .9, -.45), 'endgrain')
    beam = turned(a.build(), 9, 'z')
    beam = moved(beam, (0, -beam.verts[:, 1].min(), 0))
    rubble = Assembly()
    for x, y, z, size in [(1.35, .2, .02, (.7, .4, .6)), (1.82, .16, -.3, (.5, .32, .44)), (1.0, .14, .42, (.46, .28, .4))]:
        board(rubble, rng, size, (x, y, z), 'stone', chips=2, wobble=12, chip_slot='stone_dark')
    return kit.Piece.merge(beam, grounded(rubble.build(loose=True)))


# ---------------------------------------------------------------------------- rubble

def _rubble_rock(center, size, rng, facets=6, top_scale=0.32, bot_scale=0.42, tilt_deg=0, tilt_axis=(1, 0, 0), slot='rock'):
    """Faceted boulder matching KayKit facet statistics."""
    sx, sy, sz = size
    angles = np.sort(rng.uniform(0, 2 * np.pi, facets))
    radii_x = sx * 0.5 * rng.uniform(0.82, 1.08, facets)
    radii_z = sz * 0.5 * rng.uniform(0.82, 1.08, facets)
    ring_y = sy * rng.uniform(-0.10, 0.10, facets)
    ring = np.column_stack([np.cos(angles) * radii_x, ring_y, np.sin(angles) * radii_z])
    top_y = sy * 0.5 * rng.uniform(0.88, 1.05)
    top_n = max(3, facets - 2)
    top_angles = np.sort(rng.uniform(0, 2 * np.pi, top_n))
    top_ring = np.column_stack([
        np.cos(top_angles) * sx * top_scale * rng.uniform(0.75, 1.05),
        np.full(top_n, top_y),
        np.sin(top_angles) * sz * top_scale * rng.uniform(0.75, 1.05)
    ])
    bot_y = -sy * 0.5 * rng.uniform(0.88, 1.05)
    bot_n = max(3, facets - 2)
    bot_angles = np.sort(rng.uniform(0, 2 * np.pi, bot_n))
    bot_ring = np.column_stack([
        np.cos(bot_angles) * sx * bot_scale * rng.uniform(0.75, 1.05),
        np.full(bot_n, bot_y),
        np.sin(bot_angles) * sz * bot_scale * rng.uniform(0.75, 1.05)
    ])
    pts = np.vstack([ring, top_ring, bot_ring])
    if tilt_deg != 0:
        pts = pts @ kit.rotation(tilt_axis, tilt_deg).T
    return kit.hull(pts + np.asarray(center, float), slot)


def _rubble_slab(center, size, rng, tilt_deg=15, yaw_deg=0, bevel=0.15, slot='rock'):
    """Beveled weathered masonry slab."""
    sx, sy, sz = size
    b = bevel * min(sx, sy, sz)
    h = np.array([sx, sy, sz]) / 2
    pts = []
    for sx_i in (-1, 1):
        for sy_i in (-1, 1):
            for sz_i in (-1, 1):
                s = np.array([sx_i, sy_i, sz_i], float)
                for axis in range(3):
                    p = s * h
                    for other in range(3):
                        if other != axis:
                            p[other] -= s[other] * b
                    pts.append(p)
    P = np.array(pts) + rng.normal(0, b * 0.25, (len(pts), 3))
    if tilt_deg != 0:
        P = P @ kit.rotation([1, 0, 0], tilt_deg).T
    if yaw_deg != 0:
        P = P @ kit.rotation([0, 1, 0], yaw_deg).T
    return kit.hull(P + np.asarray(center, float), slot)


def _rubble_chip(center, size, rng, slot='rock'):
    """Small flat pebble or stone flake."""
    sx, sy, sz = size
    n = rng.integers(5, 8)
    angles = np.sort(rng.uniform(0, 2 * np.pi, n))
    rx = sx * 0.5 * rng.uniform(0.75, 1.08, n)
    rz = sz * 0.5 * rng.uniform(0.75, 1.08, n)
    ring = np.column_stack([np.cos(angles) * rx, rng.uniform(-0.015, 0.015, n), np.sin(angles) * rz])
    top = np.array([[rng.uniform(-0.02, 0.02), sy * 0.5, rng.uniform(-0.02, 0.02)]])
    bot = np.array([[0, -sy * 0.5, 0]])
    return kit.hull(np.vstack([ring, top, bot]) + np.asarray(center, float), slot)


def rubble_scatter():
    """Flat scattered stone chips and small pebbles; easily passed through by actors."""
    rng = random('rubble_scatter')
    chips = []
    locs = [
        (-0.28, 0.18, (0.22, 0.06, 0.18)),
        (-0.15, 0.28, (0.16, 0.05, 0.14)),
        (0.18, 0.24, (0.20, 0.06, 0.16)),
        (0.32, 0.14, (0.15, 0.04, 0.12)),
        (-0.10, -0.25, (0.28, 0.08, 0.24)),
        (0.12, -0.22, (0.22, 0.06, 0.18)),
        (0.28, -0.10, (0.17, 0.05, 0.14)),
        (-0.35, -0.08, (0.16, 0.05, 0.13)),
        (-0.22, -0.12, (0.20, 0.06, 0.16)),
        (0.04, 0.02, (0.26, 0.08, 0.22)),
        (-0.06, 0.10, (0.18, 0.05, 0.15)),
        (0.38, -0.20, (0.13, 0.04, 0.11)),
        (-0.32, 0.32, (0.14, 0.04, 0.12)),
        (0.08, 0.38, (0.15, 0.05, 0.13)),
        (-0.42, 0.10, (0.13, 0.04, 0.11)),
    ]
    for x, z, size in locs:
        jx = x + rng.uniform(-0.02, 0.02)
        jz = z + rng.uniform(-0.02, 0.02)
        chips.append(_rubble_chip((jx, size[1] / 2, jz), size, rng))
    return grounded(kit.Piece.merge(*chips))


def rubble_small():
    """Small loose cluster of stone chunks and chips; easily passed through by actors."""
    rng = random('rubble_small')
    parts = [
        _rubble_rock((-0.10, 0.11, -0.06), (0.45, 0.24, 0.38), rng, facets=6, tilt_deg=8),
        _rubble_rock((0.18, 0.09, 0.06), (0.38, 0.20, 0.34), rng, facets=5, tilt_deg=-10),
        _rubble_rock((-0.02, 0.08, 0.24), (0.34, 0.18, 0.30), rng, facets=5, tilt_deg=12),
        _rubble_rock((-0.24, 0.07, 0.12), (0.28, 0.15, 0.26), rng, facets=5, tilt_deg=-6),
        _rubble_chip((-0.42, 0.03, 0.15), (0.18, 0.06, 0.14), rng),
        _rubble_chip((0.36, 0.03, -0.12), (0.16, 0.05, 0.14), rng),
        _rubble_chip((-0.18, 0.03, -0.30), (0.20, 0.06, 0.16), rng),
        _rubble_chip((0.14, 0.03, 0.38), (0.15, 0.05, 0.13), rng),
        _rubble_chip((0.32, 0.03, 0.25), (0.16, 0.05, 0.13), rng),
        _rubble_chip((-0.30, 0.03, -0.22), (0.15, 0.05, 0.12), rng),
    ]
    return grounded(kit.Piece.merge(*parts))


def rubble_medium():
    """Medium rubble pile with weathered masonry slab and tumbled stone chunks."""
    rng = random('rubble_medium')
    parts = [
        _rubble_slab((-0.12, 0.16, -0.08), (0.65, 0.30, 0.52), rng, tilt_deg=14, yaw_deg=22, bevel=0.15),
        _rubble_rock((0.20, 0.18, 0.08), (0.54, 0.38, 0.48), rng, facets=6, tilt_deg=-14, tilt_axis=(0, 0, 1)),
        _rubble_rock((-0.06, 0.13, 0.30), (0.46, 0.28, 0.42), rng, facets=5, tilt_deg=10),
        _rubble_rock((-0.45, 0.10, 0.08), (0.36, 0.20, 0.32), rng, facets=5),
        _rubble_rock((0.46, 0.09, -0.16), (0.34, 0.18, 0.30), rng, facets=5),
        _rubble_rock((0.08, 0.08, -0.38), (0.32, 0.17, 0.28), rng, facets=5),
        _rubble_chip((0.38, 0.03, 0.35), (0.22, 0.06, 0.18), rng),
        _rubble_chip((-0.35, 0.03, -0.36), (0.20, 0.06, 0.16), rng),
        _rubble_chip((-0.44, 0.03, 0.30), (0.18, 0.05, 0.14), rng),
        _rubble_chip((0.52, 0.03, 0.10), (0.16, 0.05, 0.13), rng),
    ]
    return grounded(kit.Piece.merge(*parts))


def rubble_large():
    """Large boulder cluster with a prominent faceted boulder and supporting tumbled rocks."""
    rng = random('rubble_large')
    parts = [
        _rubble_rock((-0.06, 0.45, -0.05), (0.95, 0.90, 0.92), rng, facets=6, tilt_deg=7, tilt_axis=(0, 1, 1), top_scale=0.36),
        _rubble_slab((0.44, 0.22, -0.08), (0.72, 0.36, 0.58), rng, tilt_deg=-16, yaw_deg=-28, bevel=0.14),
        _rubble_rock((-0.44, 0.22, 0.30), (0.62, 0.44, 0.54), rng, facets=6, tilt_deg=12),
        _rubble_rock((0.26, 0.17, 0.38), (0.48, 0.34, 0.44), rng, facets=5, tilt_deg=-10),
        _rubble_rock((-0.52, 0.16, -0.30), (0.50, 0.32, 0.45), rng, facets=5),
        _rubble_rock((0.30, 0.15, -0.46), (0.44, 0.30, 0.40), rng, facets=5),
        _rubble_chip((0.20, 0.42, 0.10), (0.24, 0.10, 0.20), rng),
        _rubble_chip((-0.70, 0.04, 0.14), (0.26, 0.08, 0.20), rng),
        _rubble_chip((0.66, 0.04, 0.20), (0.24, 0.07, 0.18), rng),
        _rubble_chip((0.05, 0.04, 0.65), (0.28, 0.08, 0.22), rng),
        _rubble_chip((-0.26, 0.04, -0.62), (0.22, 0.06, 0.18), rng),
        _rubble_chip((0.55, 0.04, -0.38), (0.20, 0.06, 0.16), rng),
    ]
    return grounded(kit.Piece.merge(*parts))


def rubble_boulders():
    """Dramatic multi-boulder rockfall formation with stacked faceted boulders and tumbled stone."""
    rng = random('rubble_boulders')
    parts = [
        _rubble_rock((-0.24, 0.52, -0.12), (1.18, 1.05, 1.10), rng, facets=7, tilt_deg=6, top_scale=0.38),
        _rubble_rock((0.50, 0.44, 0.06), (0.95, 0.88, 0.90), rng, facets=6, tilt_deg=-12, tilt_axis=(1, 0, 1)),
        _rubble_rock((-0.06, 1.10, -0.06), (0.86, 0.68, 0.82), rng, facets=6, tilt_deg=14, tilt_axis=(1, 0, 0), top_scale=0.34),
        _rubble_chip((-0.02, 1.48, -0.02), (0.34, 0.12, 0.28), rng),
        _rubble_slab((0.14, 0.26, 0.54), (0.78, 0.38, 0.62), rng, tilt_deg=20, yaw_deg=-18, bevel=0.15),
        _rubble_rock((-0.76, 0.26, 0.20), (0.66, 0.50, 0.58), rng, facets=5, tilt_deg=10),
        _rubble_rock((0.84, 0.22, -0.24), (0.60, 0.42, 0.52), rng, facets=5, tilt_deg=-14),
        _rubble_rock((-0.16, 0.30, -0.74), (0.72, 0.46, 0.56), rng, facets=5),
        _rubble_rock((-0.46, 0.13, 0.68), (0.44, 0.26, 0.38), rng, facets=5),
        _rubble_rock((0.56, 0.13, 0.60), (0.40, 0.24, 0.36), rng, facets=5),
        _rubble_chip((-0.90, 0.04, -0.14), (0.28, 0.08, 0.22), rng),
        _rubble_chip((0.94, 0.04, 0.24), (0.25, 0.07, 0.20), rng),
        _rubble_chip((-0.12, 0.04, 0.94), (0.30, 0.08, 0.24), rng),
        _rubble_chip((-0.68, 0.04, -0.56), (0.24, 0.07, 0.18), rng),
        _rubble_chip((0.68, 0.04, -0.52), (0.22, 0.06, 0.18), rng),
    ]
    return grounded(kit.Piece.merge(*parts))


# ---------------------------------------------------------------------------- crypt

# The chest runs along X with its front to +Z, a little bigger than the pack's bed (1.5 x 3) so the stone
# reads heavier than a bed beside it. The lid seats on its top band.
CHEST = {'length': 2.9, 'width': 1.5, 'top': .9}


def sarcophagus_chest(a, rng, hollow=False):
    """A stone chest on a broad plinth: three sunk panels on each long face, one on each end, a carved skull in the
    middle front panel and a band under the lid. With `hollow` it is cut out down to a floor at y = .32."""
    length, width, top = CHEST['length'], CHEST['width'], CHEST['top']
    board(a, rng, (length + .36, .2, width + .36), (0, .1, 0), 'stone_dark', chips=3, wobble=0, chip_slot='stone_dark')
    # The chest sinks into the plinth so the two stay one solid when it is hollowed out.
    board(a, rng, (length, top - .26, width), (0, (top + .06) / 2, 0), 'stone', chips=2, wobble=0, chip_slot='stone_dark')
    board(a, rng, (length + .14, .14, width + .14), (0, top - .07, 0), 'stone', chips=2, wobble=0, chip_slot='stone_dark')
    panel = (top - .12 + .2) / 2
    for z in (-1, 1):
        for x in (-length / 3, 0, length / 3):
            a.cut(block((length / 3 - .24, top - .54, .14), (x, panel, z * width / 2), .03), 'stone_dark')
    for x in (-1, 1):
        a.cut(block((.14, top - .54, width - .3), (x * length / 2, panel, 0), .03), 'stone_dark')
    skull(a, 0, width / 2 - .17, 0, panel - .14, 'marble', 'stone_dark', size=.58)
    if hollow:
        a.cut(block((length - .36, 2, width - .36), (0, 1.32, 0), .04), 'stone_dark')


def sarcophagus_lid(a, rng, y):
    """The heavy two-step lid seated at height y; its top is at y + .34."""
    length, width = CHEST['length'], CHEST['width']
    board(a, rng, (length + .3, .2, width + .3), (0, y + .1, 0), 'stone', chips=3, wobble=0, chip_slot='stone_dark')
    board(a, rng, (length + .02, .16, width - .08), (0, y + .26, 0), 'stone', chips=2, wobble=0, chip_slot='stone_dark')


FIGURES = Path(__file__).resolve().parent / 'meshes'
KNIGHT = ('Knight_Body', 'Knight_Head', 'Knight_Helmet', 'Knight_ArmLeft', 'Knight_ArmRight', 'Knight_LegLeft', 'Knight_LegRight')


def figure(name, parts):
    """A posed character as one solid: its closed parts unioned. Small features such as
    the eyes sit on the face as bodies of their own; slivers with no volume are dropped."""
    data = np.load(FIGURES / f'{name}.npz')
    solids = []
    for part in parts:
        p, f = welded(data[part + '__v'], data[part + '__f'])
        solids.append(mf.Manifold(mf.Mesh(np.asarray(p, np.float32), np.asarray(f, np.uint32))))
    union = mf.Manifold.batch_boolean(solids, mf.OpType.Add)
    return mf.Manifold.compose([body for body in union.decompose() if abs(body.volume()) > 1e-5])


def effigy(a, y):
    """The pack's knight carved in the lid's own stone, lying in state on a lid top at y with its head toward -X:
    laid on its back with only its back sunk into the lid, so its whole front stands clear."""
    knight = figure('knight_idle', KNIGHT).rotate((-90, 0, 0)).rotate((0, 90, 0)).scale((.9, .9, .9)).simplify(.004)
    lo, hi = np.asarray(knight.bounding_box()[:3]), np.asarray(knight.bounding_box()[3:])
    cut = lo[1] + .2 * (hi[1] - lo[1])
    knight = knight.trim_by_plane((0, 1, 0), cut)
    a.add(knight.translate((-(lo[0] + hi[0]) / 2, y - .02 - cut, -(lo[2] + hi[2]) / 2)), 'stone')


def sarcophagus():
    """A stone sarcophagus with a knight's effigy on its lid, for crypts and shrines."""
    a, rng = Assembly(), random('sarcophagus')
    sarcophagus_chest(a, rng)
    sarcophagus_lid(a, rng, CHEST['top'] - .01)
    effigy(a, CHEST['top'] + .33)
    # The knight's eyes sit on its face as small bodies of their own, as the pack models them.
    return a.build(loose=True)


def sarcophagus_open():
    """The same chest robbed: its lid shoved aside on the chest and cracked, the broken corner on the floor,
    a skull and bones in the open end."""
    a, rng = Assembly(), random('sarcophagus_open')
    sarcophagus_chest(a, rng, hollow=True)
    skull(a, -.95, .05, 15, .3 + .25, tilt=-90)
    for start, end in [((-.7, .39, -.3), (-.1, .41, -.12)), ((-.55, .39, .32), (.05, .4, .2)), ((-1.1, .39, -.45), (-.6, .4, -.5))]:
        bone(a, start, end, .06)
    chest = a.build()
    cover, rng = Assembly(), random('sarcophagus_lid')
    sarcophagus_lid(cover, rng, 0)
    corner = np.array([CHEST['length'] / 2 + .15, 0, CHEST['width'] / 2 + .15])
    out = np.array([1, 0, 1]) / np.sqrt(2)
    crack = jag(0, 4, 1, amplitude=.06, teeth=7).rotate((90, 0, 0)).rotate((0, 45, 0)).translate(tuple(corner - out * .62 + (0, .17, 0)))
    cover.cut(crack, 'stone_dark')
    lid = moved(turned(cover.build(), 20, 'y'), (1.05, CHEST['top'] + .005, .3))
    # The broken-off corner is the lid's own corner beyond the crack, fallen flat beside the chest.
    chunk, rng = Assembly(), random('sarcophagus_lid')
    sarcophagus_lid(chunk, rng, 0)
    chunk.cut(jag(0, 8, 1, above=False, amplitude=.06, teeth=7).rotate((90, 0, 0)).rotate((0, 45, 0))
              .translate(tuple(corner - out * .62 + (0, .17, 0))), 'stone_dark')
    broken = chunk.build()
    broken = moved(broken, -broken.verts.mean(0))
    broken = moved(grounded(turned(turned(broken, 160, 'y'), 8, 'z')), (2.3, 0, 1.25))
    return kit.Piece.merge(chest, lid, broken)


# ---------------------------------------------------------------------------- sewer
# Pipes match the drain pipe run through the slimy sewer wall: a 0.4 radius body, flanges 0.48, bolted.

PIPE = .4
# Back-to-wall props stand with their back (z = -0.55 here) on the wall's plinth, whose front is 0.17 before the wall
# face above it. Pipes entering the wall end at WALL_END, the game prop's WallReach (0.35) behind that back, which
# measuring leaves out; flanges and brackets meet the plain wall's face at WALL_FACE.
WALL_FACE, WALL_END = -.72, -.9


def flange(a, center, axis, radius=PIPE + .08, depth=.12, bolts=6):
    """A bolted collar around a pipe on an axis-aligned `axis`, oversized bolt heads on its outer face."""
    center, axis = np.asarray(center, float), np.asarray(axis, float)
    a.add(rod(tuple(center - axis * depth / 2), tuple(center + axis * depth / 2), radius, 14), 'pipe')
    t1 = np.cross(axis, (0, 1, 0) if abs(axis[1]) < .9 else (1, 0, 0))
    t2 = np.cross(axis, t1)
    for k in range(bolts):
        angle = 2 * np.pi * (k + .5) / bolts
        point = center + axis * depth / 2 + (np.cos(angle) * t1 + np.sin(angle) * t2) * (radius - .09)
        a.add(rivet(tuple(point), .05, tuple(axis)), 'pipe_bolt')


def elbow(a, start, corner, end, radius=PIPE, steps=7):
    """A pipe turning from `start` through a rounded bend at `corner` to `end` (both legs straight)."""
    start, corner, end = (np.asarray(p, float) for p in (start, corner, end))
    bend_radius = radius * 1.4
    d0 = (corner - start) / np.linalg.norm(corner - start)
    d1 = (end - corner) / np.linalg.norm(end - corner)
    p0, p1 = corner - d0 * bend_radius, corner + d1 * bend_radius
    t = np.linspace(0, 1, steps)[:, None]
    arc = (1 - t) ** 2 * p0 + 2 * (1 - t) * t * corner + t ** 2 * p1
    path = np.vstack([start, arc, end])
    a.add(bend(path, [radius] * len(path), 12), 'pipe')


def wheel(a, center, radius=.42, spokes=5, flat=False):
    """A cast hand wheel facing +Z (or lying `flat`, facing up): rolled rim, spokes, a fat hub nut."""
    center = np.asarray(center, float)
    turn = (0, 0, 0) if flat else (90, 0, 0)
    a.add(torus(radius, .065, 0, 18, 8).rotate(turn).translate(tuple(center)), 'iron')
    for k in range(spokes):
        angle = 2 * np.pi * k / spokes + np.pi / 2
        spoke = (np.cos(angle) * radius, 0, np.sin(angle) * radius) if flat else (np.cos(angle) * radius, np.sin(angle) * radius, 0)
        a.add(rod(tuple(center), tuple(center + spoke), .045, 6), 'iron')
    a.add(lathe([(.13, -.08), (.14, .04), (.08, .1)], 6).rotate(turn).translate(tuple(center)), 'iron_dark')


def valve():
    """A valve on a pipe rising out of the floor and bending back into the wall, its hand wheel to the front."""
    a, rng = Assembly(), random('valve')
    z = .1
    flange(a, (0, .04, z), (0, 1, 0), PIPE + .14, .08, 8)
    a.add(rod((0, 0, z), (0, 1.05, z), PIPE, 12), 'pipe')
    elbow(a, (0, 1.0, z), (0, 1.62, z), (0, 1.62, WALL_END))
    flange(a, (0, 1.62, WALL_FACE + .04), (0, 0, 1), PIPE + .14, .1, 8)
    a.add(lathe([(.44, .5), (.52, .58), (.54, .8), (.44, .9)], 12).translate((0, 0, z)), 'pipe')
    for y in (.5, .92):
        flange(a, (0, y, z), (0, 1, 0))
    a.add(block((.3, .28, .3), (0, .72, z + .5), .05), 'pipe')
    a.add(rod((0, .72, z + .5), (0, .72, z + .78), .07, 8), 'iron')
    wheel(a, (0, .72, z + .78))
    return a.build()


def pipe_outlet():
    """A big outfall pipe out of the wall on a stone saddle, barred across its mouth, sewage spilling to a puddle."""
    a, rng = Assembly(), random('pipe_outlet')
    y, mouth = .66, .55
    stones(a, rng, -.6, .6, 0, .32, .9, -.05, 1, 'stone', span=(.55, .65))
    a.add(rod((0, y, WALL_END), (0, y, mouth), .52, 14), 'pipe')
    flange(a, (0, y, -.47), (0, 0, 1), .66, .14, 8)
    flange(a, (0, y, mouth - .06), (0, 0, 1), .62, .14, 8)
    a.cut(rod((0, y, -.3), (0, y, mouth + .1), .4, 14), 'socket')
    # Sludge lies in the bottom of the bore, held back by a riveted weir plate across the mouth.
    a.add(block((.6, .14, .8), (0, y - .34, .1), .02) ^ rod((0, y, -.3), (0, y, mouth - .14), .41, 14), 'slime')
    a.add(rod((0, y, mouth - .16), (0, y, mouth - .08), .43, 14) ^ block((1, .26, .3), (0, y - .33, mouth - .12), 0), 'band')
    for x in (-.22, 0, .22):
        a.add(rivet((x, y - .3, mouth - .08), .04), 'bolt')
    for x in (-.2, 0, .2):
        a.add(rod((x, y - .5, mouth - .2), (x, y + .5, mouth - .2), .045, 6), 'iron')
    return a.build()


def pipe_run():
    """Pipes along a wall: one rises out of the floor, runs level on wall brackets past a joint and turns into the wall."""
    a, rng = Assembly(), random('pipe_run')
    y, z, r = .9, -.05, .3
    flange(a, (-1.3, .04, z), (0, 1, 0), r + .14, .08, 6)
    elbow(a, (-1.3, 0, z), (-1.3, y, z), (.9, y, z), r)
    elbow(a, (.6, y, z), (1.3, y, z), (1.3, y, WALL_END), r)
    flange(a, (1.3, y, WALL_FACE + .04), (0, 0, 1), r + .14, .1, 6)
    flange(a, (-.1, y, z), (1, 0, 0), r + .08, .12, 6)
    bracket = WALL_FACE - .04  # the brackets' back, a little into the wall face
    for x in (-.75, .55):
        a.add(block((.16, .16, -.25 - bracket), (x, y, (bracket - .25) / 2), .03), 'iron_dark')
        a.add(torus(r + .03, .045, 0, 14, 6).rotate((0, 0, 90)).translate((x, y, z)), 'band')
        a.add(rivet((x, y + .1, -.25), .045, (0, 0, 1)), 'bolt')
    a.add(torus(r + .03, .045, 0, 14, 6).translate((-1.3, .45, z)), 'band')
    return a.build()


def sluice_gate():
    """A culvert sluice against the wall: stone jambs and lintel, a plank gate raised a little in iron runners
    over the dark culvert, its lifting stem rising through the lintel to a hand wheel lying on a housing on top."""
    a, rng = Assembly(), random('sluice_gate')
    for s in (-1, 1):
        stones(a, rng, s * 1.12 - .28, s * 1.12 + .28, 0, 2.4, .72, -.04, 4, 'stone', span=(.56, .56))
    board(a, rng, (2.9, .36, .82), (0, 2.56, -.04), 'stone', chips=3, wobble=0, chip_slot='stone_dark')
    a.add(block((1.72, 2.4, .12), (0, 1.2, -.36), .02), 'socket')
    for s in (-1, 1):
        a.add(block((.12, 2.4, .22), (s * .86, 1.2, -.12), .03), 'iron_dark')
    edges = np.linspace(-.84, .84, 5)
    for x0, x1 in zip(edges[:-1], edges[1:]):
        board(a, rng, (x1 - x0 + .006, 1.72, .14), ((x0 + x1) / 2, 1.3, -.12), 'wood_dark', chips=1, wobble=.4)
    for y in (.72, 1.9):
        a.add(block((1.76, .16, .06), (0, y, -.03), .02), 'band')
        for x in (-.6, -.2, .2, .6):
            a.add(rivet((x, y, 0), .045), 'bolt')
    a.add(rod((0, 2.1, -.12), (0, 2.5, -.12), .08, 8), 'iron')
    a.add(block((.62, .3, .62), (0, 2.86, -.04), .05), 'iron_dark')
    for x in (-.22, .22):
        a.add(rivet((x, 2.86, .27), .045), 'bolt')
    a.add(rod((0, 2.9, -.04), (0, 3.3, -.04), .07, 8), 'iron')
    wheel(a, (0, 3.24, -.04), .46, 6, flat=True)
    return a.build()


def goo_barrel():
    """An open barrel brimming with sewer goo: bulging staves, steel hoops, bubbles swelling on the surface and
    one fat drip running over the rim."""
    a, rng = Assembly(), random('goo_barrel')
    profile = [(.42, 0), (.47, .1), (.52, .35), (.54, .55), (.52, .78), (.47, 1.0), (.45, 1.06)]
    a.add(lathe(profile, 16), 'wood')
    for k in range(12):
        angle = 360 * k / 12 + 15
        a.cut(block((.03, 1.3, .12), (0, .53, 0), .005).translate((0, 0, .54)).rotate((0, angle, 0)), 'wood_dark')
    a.cut(post(.39, .84, 1.4, sides=16), 'wood_dark')
    for y0 in (.12, .86):
        radius = np.interp(y0 + .04, [y for _, y in profile], [r for r, _ in profile])
        a.add(ring(radius - .03, radius + .035, y0, y0 + .09, 16), 'band')
    a.add(post(.4, .82, .94, sides=16), 'slime')
    for x, z, r in [(.12, -.1, .09), (-.16, .08, .07), (.02, .2, .05)]:
        a.add(ball((x, .93, z), (r, r * .8, r), 8), 'slime')
    rim = np.array([0, 1.02, .44])
    drip = [rim + (0, .04, -.06), rim + (0, .02, .05), (0, .86, .51), (0, .66, .55), (0, .5, .56)]
    a.add(bend(np.array(drip, float), [.07, .08, .075, .065, .06], 7), 'slime')
    a.add(ball((0, .46, .56), (.09, .11, .08), 8), 'slime')
    return a.build()


def goo_puddle(width=1.6, depth=1.1, lobes=4, height=.16, seed='goo_puddle'):
    """A slick of thick sewer goo heaped on the floor: overlapping soft lobes melted into one, domed up to `height`
    (goo stands proud where water would run flat), flat underneath, a few bubbles swelling on top."""
    rng = random(seed)
    blobs = [(0.0, 0.0, width * .3, depth * .34, height)]
    for _ in range(lobes):
        blobs.append((rng.uniform(-.3, .3) * width, rng.uniform(-.24, .24) * depth, rng.uniform(.16, .26) * width,
                      rng.uniform(.18, .28) * depth, height * rng.uniform(.55, .9)))

    def field(x, y, z):
        # A smooth union of flattened ellipsoids: positive inside, as the level set expects.
        total = 0.0
        for cx, cz, rx, rz, h in blobs:
            total += np.exp(-6 * (((x - cx) / rx) ** 2 + (y / h) ** 2 + ((z - cz) / rz) ** 2))
        # Zero where a lone lobe's ellipsoid surface would be; neighbours swell into one another.
        return float(np.log(max(total, 1e-12)) / 6 + 1)
    reach = width * .62, height * 1.3, depth * .62
    goo = mf.Manifold.level_set(field, [-reach[0], -.05, -reach[2], reach[0], reach[1], reach[2]], .05)
    goo = goo.trim_by_plane((0, 1, 0), 0.0).simplify(.004)
    a = Assembly()
    a.add(goo, 'slime')
    for _ in range(3):
        x, z = rng.uniform(-.2, .2) * width, rng.uniform(-.15, .15) * depth
        top = max(y for y in np.linspace(0, reach[1], 40) if field(x, y, z) > 0)
        r = rng.uniform(.05, .09)
        a.add(ball((x, top - r * .2, z), (r, r * .8, r), 8), 'slime')
    return a.build()


# ---------------------------------------------------------------------------- wall decor

def tapestry(field, border, emblem, motif):
    a = Assembly()
    shape = outline([(-.8, 3.5), (.8, 3.5), (.8, 1.3), (0, .95), (-.8, 1.3)])
    inner = shape.offset(-.14, mf.JoinType.Miter)
    if motif == 'sun':
        mark = star(12, .44, .31, (0, 2.45)) - star(12, .25, .2, (0, 2.45), 0)
    elif motif == 'cross':
        mark = rect(.22, 1.1, (0, 2.4)) + rect(.7, .22, (0, 2.6))
    else:
        mark = outline([(0, 2.95), (.42, 2.55), (0, 2.15), (-.42, 2.55)]) - outline([(0, 2.72), (.18, 2.55), (0, 2.38), (-.18, 2.55)])
    weave = lambda section, slot: a.add(facade(section.offset(.003, mf.JoinType.Miter), .08, .1), slot)
    weave(shape - inner, border)
    weave(inner - mark, field)
    weave(mark, emblem)
    a.add(rod((-.98, 3.52, .14), (.98, 3.52, .14), .07), 'wood_dark')
    for s in (-1, 1):
        a.add(ball((s * 1.02, 3.52, .14), (.1, .1, .1), 8), 'gold')
        a.add(block((.12, .12, .2), (s * .88, 3.52, .1), .03), 'iron_dark')
    for x, y in [(0, .95), (-.8, 1.3), (.8, 1.3)]:
        a.add(lathe([(.04, y - .26), (.1, y - .2), (.07, y - .04), (.04, y + .03)], 8).translate((x, 0, .14)), border)
    return a.build()


def heraldic_shield(division, first, second):
    a = Assembly()
    angles = np.linspace(0, np.pi, 9)
    points = [(-.55, 3.3), (.55, 3.3), (.55, 2.75)] + [(.55 * np.cos(t), 2.75 - .68 * np.sin(t)) for t in angles[1:-1]] + [(-.55, 2.75)]
    shape = outline(points)
    inner = shape.offset(-.1, mf.JoinType.Miter)
    if division == 'quartered':
        split = rect(1.2, 1.2, (-.6, 3.3)) + rect(1.2, 1.2, (.6, 1.9))
    elif division == 'chevron':
        split = outline([(-.7, 2.1), (0, 2.9), (.7, 2.1), (.7, 2.42), (0, 3.22), (-.7, 2.42)])
    else:
        split = outline([(-.7, 3.42), (-.26, 3.42), (.7, 2.32), (.7, 1.88)])
    a.add(facade((shape - inner).offset(.003, mf.JoinType.Miter), .16, .02), 'steel')
    # The second tincture stands a hair proud of the first, so the two never share a face.
    a.add(facade(inner - split, .12, .04), first)
    a.add(facade((inner ^ split).offset(.004, mf.JoinType.Miter), .13, .045), second)
    a.add(block((.34, .34, .05), (0, 2.9, .025), .01), 'iron_dark')
    for x, y in [(-.48, 3.24), (.48, 3.24), (-.48, 2.8), (.48, 2.8), (0, 2.12), (-.3, 2.3), (.3, 2.3)]:
        a.add(rivet((x, y, .18), .04), 'iron_dark')
    if division != 'quartered':
        a.add(ball((0, 2.82, .16), (.15, .15, .09), 10), 'steel')
    return a.build()


def sconce(flames=False):
    """A chunky wall sconce, as big as the pack's mounted torch: a pointed iron back plate (1 m) with big rivets, a fat
    curled arm out to a wide drip pan and one fat candle with wax runs; the back is flat on z = 0."""
    a, tips = Assembly(), []
    a.add(facade(outline([(-.26, 2.62), (0, 2.78), (.26, 2.62), (.26, 1.92), (0, 1.76), (-.26, 1.92)]), .1, 0), 'iron_dark')
    for x, y in ((-.16, 2.5), (.16, 2.5), (-.16, 2.05), (.16, 2.05), (0, 2.66), (0, 1.88)):
        a.add(rivet((x, y, .1), .055), 'bolt')
    a.add(bend([(0, 2.0, .08), (0, 1.95, .28), (0, 2.02, .5), (0, 2.16, .6)], [.07, .07, .065, .06], 8), 'iron')
    a.add(torus(.1, .04, 0, 10, 5).rotate((0, 0, 90)).translate((0, 1.86, .3)), 'band')
    a.add(lathe([(.06, 2.12), (.3, 2.18), (.33, 2.25), (.24, 2.24), (.08, 2.2)], 12).translate((0, 0, .62)), 'iron')
    candle(a, tips, 0, .62, 2.2, .42, .15, 3, 1)
    return lit(a, tips, flames)


# ---------------------------------------------------------------------------- traps

# A pressure plate stands a hand's width proud of the floor and reaches below the floor plane, so it rises out of any
# floor tile without fitting to one. The game sinks the plate .1 into its frame while it is pressed.
PLATE_TOP, PLATE_BOTTOM = .16, -.12
PLATE_FRAME_TOP = .09


def pressure_plate(part='plate'):
    """A trap's pressure plate: a plain square slab of the floor tiles' pale stone with bevelled top edges, inside a
    thin iron frame with domed corner posts. The plate (`part` 'plate') and its frame ('frame') are separate models,
    since only the plate moves."""
    a = Assembly()
    if part == 'plate':
        # Square in plan: only the top edges bevel, so the corners stay sharp and the bevels meet in mitres.
        bevel = .08
        body = PLATE_TOP - bevel - PLATE_BOTTOM
        plate = a.label(mf.Manifold.batch_hull([block((1.6, body, 1.6), (0, PLATE_BOTTOM + body / 2, 0), 0),
                                                block((1.6 - 2 * bevel, .001, 1.6 - 2 * bevel), (0, PLATE_TOP - .0005, 0), 0)]),
                        'stone_light')
        a.join(plate)
        return a.build()
    half, bar, middle = .85, .09, (PLATE_FRAME_TOP + PLATE_BOTTOM) / 2
    for sign in (-1, 1):
        a.add(block((2 * half, PLATE_FRAME_TOP - PLATE_BOTTOM, bar), (0, middle, sign * half)), 'iron')
        a.add(block((bar, PLATE_FRAME_TOP - PLATE_BOTTOM, 2 * half), (sign * half, middle, 0)), 'iron')
    for x in (-half, half):
        for z in (-half, half):
            a.add(post(.13, PLATE_BOTTOM, .13, x, z, 10), 'iron')
            a.add(rivet((x, .13, z), .1, (0, 1, 0)), 'stone_light')
    return a.build()


# Wall mounts keep the bounds of the trap scenes' first placeholders, which room assembly measures to fit and hang them
# (a mount's back goes on the wall), so the points the scenes fire from stay where they were: the dart slit's muzzle at
# 1.1 m, the gargoyle's mouth glow at 1.01 m and 0.63 m out from the wall.
SLIT_Y = 1.1
MOUTH_Y = 1.01


def slab(width, height, depth, bevel, y):
    """A wall plate with a flat back on z = 0: square corners, only its front edges bevelled."""
    return mf.Manifold.batch_hull([block((width, height, depth - bevel), (0, y, (depth - bevel) / 2), 0),
                                   block((width - 2 * bevel, height - 2 * bevel, .001), (0, y, depth - .0005), 0)])


def dart_slit():
    """A dart trap's wall plate: a plain slab of the floor tiles' pale stone, a deep slit cut across it with three dart
    points showing in its dark, and an oversized bolt in each corner."""
    a = Assembly()
    depth = .1
    a.add(slab(.9, .62, depth, .04, SLIT_Y), 'stone_light')
    a.cut(block((.56, .12, .2), (0, SLIT_Y, .12), 0), 'socket')
    for x in (-.33, .33):
        for y in (SLIT_Y - .19, SLIT_Y + .19):
            a.add(rivet((x, y, .105), .062), 'bolt')
    # Square points on stubby shafts rising from the slit's back wall, their tips just past the plate's face.
    for x in (-.17, 0, .17):
        point = lathe([(.018, 0), (.018, .045), (.045, .05), (.002, .115)], 4).rotate((90, 0, 0))
        a.add(point.translate((x, SLIT_Y, .015)), 'steel')
    return a.build()


def gargoyle_head():
    """A fire trap's gargoyle: a blocky horned head bursting from a thick square plaque, both in the floor tiles' pale
    stone, its wide mouth a real dark hole around the point the fireball leaves from."""
    a = Assembly()
    a.add(slab(.7, .8, .2, .05, 1.15), 'stone_light')
    a.add(ball((0, 1.24, .34), (.25, .23, .22), 12), 'stone_light')                  # cranium
    a.add(ball((0, .98, .3), (.16, .13, .18), 10), 'stone_light')                    # jowls into the plaque
    a.add(block((.32, .34, .22), (0, 1.035, .52), .05), 'stone_light')               # jaws
    a.add(block((.22, .09, .1), (0, 1.14, .61), .03), 'stone_light')                 # snout
    for s in (-1, 1):
        brow = block((.2, .075, .11), (0, 0, 0), .025).rotate((0, 0, 15 * s)).translate((s * .1, 1.33, .52))
        a.add(brow, 'stone_light')
        ear = mf.Manifold.extrude(outline([(0, 0), (.15, .07), (.02, .13)]), .045).translate((0, 0, -.0225)).rotate((0, 15, 0))
        a.add((ear if s > 0 else ear.mirror((1, 0, 0))).translate((s * .19, 1.22, .28)), 'stone_light')
        a.add(bend([(s * .12, 1.4, .4), (s * .2, 1.48, .42), (s * .27, 1.505, .35), (s * .31, 1.49, .24)],
                   [.06, .05, .035, .015], 8), 'stone_light')
    a.cut(block((.24, .13, .3), (0, MOUTH_Y + .0025, .66), .03), 'socket')
    a.cut(ball((0, MOUTH_Y, .48), (.1, .055, .1), 8), 'socket')
    for s in (-1, 1):
        a.cut(ball((s * .05, 1.14, .66), (.026, .022, .04), 6), 'socket')              # nostrils
        a.cut(ball((s * .105, 1.25, .55), (.052, .045, .05), 8), 'socket')            # eye sockets
    for s in (-1, 1):
        a.add(ball((s * .105, 1.25, .515), (.042, .037, .045), 8), 'stone_light')     # eyes
        fang = lathe([(.024, 0), (.002, .08)], 4)
        a.add(fang.rotate((180, 0, 0)).translate((s * .085, MOUTH_Y + .085, .6)), 'stone_light')
        a.add(fang.translate((s * .095, MOUTH_Y - .075, .6)), 'stone_light')
    return a.build()


# A pendulum hangs from its pivot 11 m up; both models are drawn at rest, y the height above the floor, x the swing.
# The crescent is the placeholder's: an outer circle with a higher circle cut from it, tips sweeping up past the collar.
BLADE_OUTER, BLADE_INNER = ((0, 1.2), .92), ((0, 1.55), .8)
ROD_BOTTOM, ROD_TOP = .8, 10.6


def crescent(outer, inner, steps=28):
    """The outline between two circles' lower arcs, from tip to tip."""
    (c1, r1), (c2, r2) = outer, inner
    d = c2[1] - c1[1]
    # Tip height where the circles cross, then each arc's angle to it.
    y = (r1 ** 2 - r2 ** 2 + d ** 2) / (2 * d)
    x = np.sqrt(r1 ** 2 - y ** 2)
    a1, a2 = np.arctan2(y, x), np.arctan2(c1[1] + y - c2[1], x)
    t1 = np.linspace(np.pi - a1, 2 * np.pi + a1, steps)
    t2 = np.linspace(2 * np.pi + a2, np.pi - a2, steps)[1:-1]
    return outline([(c1[0] + r1 * np.cos(t), c1[1] + r1 * np.sin(t)) for t in t1]
                   + [(c2[0] + r2 * np.cos(t), c2[1] + r2 * np.sin(t)) for t in t2])


def revolved(profile, center, sides=48):
    """A (radius, z) profile revolved about the z axis through `center` (x, y)."""
    section = mf.CrossSection([np.asarray(profile, float)])
    return mf.Manifold.revolve(section, sides).translate((center[0], center[1], 0))


def pendulum_blade(part='blade'):
    """A pendulum's crescent scythe blade of pale steel, bevelled to its lower edge, with an iron spine along its inner
    arc, clamped in a T collar (`part` 'blade'); or the square iron shaft the collar holds ('rod'), a separate model
    because the game fades it out toward the pivot."""
    a = Assembly()
    if part == 'rod':
        a.add(block((.16, ROD_TOP - ROD_BOTTOM, .16), (0, (ROD_TOP + ROD_BOTTOM) / 2, 0), .035), 'iron')
        for y in (2.3, 3.8):
            a.add(block((.21, .14, .21), (0, y, 0), .035), 'band')
        return a.build()
    (c1, r1), (c2, r2) = BLADE_OUTER, BLADE_INNER
    body = revolved([(0, -.065), (r1 - .19, -.065), (r1, -.012), (r1, .012), (r1 - .19, .065), (0, .065)], c1)
    a.add(body ^ mf.Manifold.extrude(crescent(BLADE_OUTER, BLADE_INNER), .4).translate((0, 0, -.2)), 'steel')
    spine = revolved([(r2 - .005, -.085), (r2 + .07, -.085), (r2 + .1, -.055), (r2 + .1, .055), (r2 + .07, .085),
                      (r2 - .005, .085)], c2)
    a.add(spine ^ revolved([(0, -.1), (r1 - .03, -.1), (r1 - .03, .1), (0, .1)], c1), 'iron')
    a.add(block((.2, .5, .2), (0, .87, 0)), 'band')                                    # strap down over the blade
    a.add(block((.5, .14, .26), (0, 1.17, 0)), 'iron')                                 # the T's bar round the shaft
    for z in (-1, 1):
        for y in (.72, .97):
            a.add(rivet((0, y, z * .1), .045, (0, 0, z)), 'bolt')
        for x in (-.17, .17):
            a.add(rivet((x, 1.17, z * .13), .04, (0, 0, z)), 'bolt')
    return a.build()


# ---------------------------------------------------------------------------- dispatch

KINDS = {
    'altar': altar, 'candelabra': candelabra, 'candle_cluster': candle_cluster, 'candle_pile': candle_pile,
    'candle_corner': candle_corner, 'candle_ring': candle_ring, 'candle_arc': candle_arc,
    'candle_stubs': candle_stubs, 'candle_plate': candle_plate,
    'lectern': lectern, 'statue': statue, 'statue_broken': statue_broken, 'brazier': brazier,
    'vase_tall': vase_tall, 'urn_wide': urn_wide, 'vase_broken': vase_broken, 'bust': bust, 'armor_stand': armor_stand,
    'globe': globe, 'cauldron': cauldron, 'scroll_rack': scroll_rack, 'herb_rack': herb_rack,
    'hearth': hearth, 'chopping_block': chopping_block, 'mortar': mortar, 'pot_rack': pot_rack, 'cheese_wheel': cheese_wheel,
    'ham': ham, 'bread': bread, 'weapon_rack': weapon_rack, 'training_dummy': training_dummy, 'bunk_bed': bunk_bed,
    'war_map': war_map, 'shackles': shackles, 'hay_bale': hay_bale, 'hay_bales': hay_bales, 'bucket': bucket, 'bone_pile': bone_pile,
    'torture_rack': torture_rack, 'stocks': stocks, 'hanging_cage': hanging_cage, 'iron_maiden': iron_maiden,
    'desk': desk, 'gallows': gallows, 'fighting_ring': fighting_ring, 'rat_king_heap': rat_king_heap,
    'archery_target': archery_target,
    'fallen_beam': fallen_beam, 'tapestry': tapestry, 'heraldic_shield': heraldic_shield, 'sconce': sconce,
    'rubble_scatter': rubble_scatter, 'rubble_small': rubble_small, 'rubble_medium': rubble_medium,
    'rubble_large': rubble_large, 'rubble_boulders': rubble_boulders,
    'sarcophagus': sarcophagus, 'sarcophagus_open': sarcophagus_open, 'valve': valve, 'pipe_outlet': pipe_outlet,
    'pipe_run': pipe_run, 'sluice_gate': sluice_gate, 'goo_barrel': goo_barrel, 'goo_puddle': goo_puddle,
    'pressure_plate': pressure_plate, 'dart_slit': dart_slit, 'gargoyle_head': gargoyle_head,
    'pendulum_blade': pendulum_blade, **foliage.KINDS,
    **cathedral.KINDS, **graveyard.KINDS, **mining.KINDS, **webs.KINDS,
}


def furnishing(design):
    """Build one explicit furnishing; unknown kinds fail instead of falling back. Other design keys are arguments."""
    kind = design.get('kind')
    if kind not in KINDS:
        raise ValueError(f'Unknown furnishing design {kind}')
    return KINDS[kind](**{key: value for key, value in design.items() if key != 'kind'})
