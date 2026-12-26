"""Prison set pieces beyond the torture chambers: things that hang from the ceiling, the execution yard's scaffolds,
the warden's strongroom furniture and the warband chief's fighting pit.

Same rules as `torture`: one oversized idea per piece, chunky beside the 2.2 m hero, no lever, crank, hand wheel or
face. Floor props stand on y = 0 facing +Z; back-to-wall props stay behind their own depth, wall props hang with a flat
back on z = 0. Ceiling pieces are modelled at the height they hang; their chain is a model of its own, because the game
fades it out toward the unseen ceiling.
"""

import numpy as np
import manifold3d as mf
from items.solid import Assembly, lathe, loop
from items.furnishing_kit import (CHAIN_FOOT, FACING, around, ball, bend, block, board, bone, candle, chain, cushion, eye,
                                  facade, framed, horn, outline, padlock, part, planks, post, random, ring, rivet, rod, skull,
                                  spike, square_post, strut, sweep, torus, wheel)
from items.sewer import plunder_seat

# Where a hanging piece's chain ends, far above the walls.
CHAIN_TOP = 11.0
CANDLE_RADIUS = 1.12
RIM = 3.75


def ceiling_chain():
    """The fat chain a hanging piece hangs on, from its eye up out of view."""
    a = Assembly()
    size = 2.3
    links = int((CHAIN_TOP - CHAIN_FOOT) / (.15 * size)) + 1
    chain(a, 0, CHAIN_FOOT + .15 * size * (links - 1), links, 0, size)
    return a.build()


def chandelier():
    """A cartwheel chandelier (2.6 m across): a thick timber wheel in iron bands carrying six fat candles in iron pans,
    slung on four bars from a crown."""
    a = Assembly()
    wheel(a, 1.24, .26, ((0, 0, 0), (0, RIM, 0)), spokes=4, tire='band', hub=.24)
    for k, d in enumerate(around(6)):
        at = d * CANDLE_RADIUS
        a.add(lathe([(.1, RIM + .08), (.27, RIM + .16), (.3, RIM + .25), (.2, RIM + .25)], 10).translate((at[0], 0, at[2])), 'iron')
        candle(a, None, at[0], at[2], RIM + .22, .34 + .08 * (k % 3), .15, 2, k)
    crown = CHAIN_FOOT - .42
    for d in around(4, np.pi / 4 + np.pi / 8):
        a.add(rod(tuple(d * 1.12 + (0, RIM + .1, 0)), tuple(d * .16 + (0, crown, 0)), .06, 6), 'iron')
    a.add(lathe([(.14, crown - .16), (.27, crown - .06), (.27, crown + .08), (.12, crown + .2)], 8), 'iron_dark')
    a.add(lathe([(.02, RIM - .52), (.17, RIM - .34), (.17, RIM - .24), (.1, RIM - .1)], 8), 'iron')
    eye(a, CHAIN_FOOT - .1)
    return a.build()


def _candles(spots):
    """(x, z, foot, height, radius) of every candle on a ring of `spots`: (count, reach, foot, phase, radius) each."""
    found = []
    for count, reach, foot, phase, radius in spots:
        for k, d in enumerate(around(count, np.pi / 2 + phase)):
            found.append((d[0] * reach, d[2] * reach, foot, .32 + .08 * (k % 3), radius))
    return found


# The candles of each chandelier; its scene (`scenes/props/hanging/`) sets a flame on every wick.
CHANDELIER_CANDLES = {
    'gothic_chandelier': _candles([(8, 1.22, 3.96, 0, .13), (4, .55, 4.76, np.pi / 4, .11)]),
    'crystal_chandelier': _candles([(6, 1.2, 4.2, 0, .13)]),
    'antler_chandelier': _candles([(5, .72, 4.02, 0, .15)]),
}


def _set_candles(a, kind):
    for k, (x, z, foot, height, radius) in enumerate(CHANDELIER_CANDLES[kind]):
        candle(a, None, x, z, foot, height, radius, 2, k)


def gothic_chandelier():
    """A black wrought-iron corona (2.9 m across): a crown of fleur points and candle pans on a gold-banded ring, a small
    second crown above it, and a spiked pendant below."""
    a, y = Assembly(), 3.72
    a.add(ring(1.1, 1.32, y - .13, y + .13, 16), 'iron_dark')
    a.add(ring(1.08, 1.36, y - .19, y - .1, 16), 'gold')
    for d in around(4, np.pi / 8):
        a.add(rod(tuple(d * 1.16 + (0, y, 0)), tuple(-d * 1.16 + (0, y, 0)), .055, 6), 'iron')
    for d in around(8):
        a.add(lathe([(.08, y + .08), (.23, y + .16), (.25, y + .27), (.16, y + .27)], 8).translate((d[0] * 1.22, 0, d[2] * 1.22)), 'iron')
        spike(d * 1.22 + (0, y - .1, 0), d * 1.24 + (0, y - .46, 0), .09, 'iron', a)
    for d in around(8, np.pi / 2 + np.pi / 8):
        a.add(cushion((.3, .34, .3), tuple(d * 1.24 + (0, y + .24, 0)), .5), 'iron_dark')
        spike(d * 1.24 + (0, y + .3, 0), d * 1.3 + (0, y + .78, 0), .13, 'iron_dark', a)
        a.add(ball(tuple(d * 1.4 + (0, y + .02, 0)), (.1, .1, .1), 8), 'gold')
    top = 4.55
    a.add(ring(.45, .64, top - .1, top + .1, 12), 'iron_dark')
    a.add(ring(.43, .67, top - .15, top - .07, 12), 'gold')
    for d in around(4, np.pi / 2 + np.pi / 4):
        a.add(lathe([(.07, top + .05), (.18, top + .12), (.19, top + .22), (.12, top + .22)], 8).translate((d[0] * .55, 0, d[2] * .55)), 'iron')
    crown = CHAIN_FOOT - .4
    for d in around(4):
        a.add(bend([tuple(d * r + (0, h, 0)) for r, h in ((1.2, y + .05), (.98, y + .5), (.62, top), (.3, top + .32), (.12, crown))], [.06] * 5, 6), 'iron')
        spike(d * .6 + (0, top + .05, 0), d * .66 + (0, top + .42, 0), .09, 'iron_dark', a)
    a.add(lathe([(.1, crown - .16), (.24, crown - .05), (.24, crown + .07), (.1, crown + .2)], 8), 'gold')
    a.add(lathe([(.02, y - .74), (.13, y - .42), (.26, y - .22), (.26, y + .02), (.12, y + .2)], 8), 'iron_dark')
    a.add(ring(.2, .3, y - .16, y - .06, 8), 'gold')
    _set_candles(a, 'gothic_chandelier')
    eye(a, CHAIN_FOOT - .1)
    return a.build()


RUBY = 'cloth_red@crystal'


def crystal_chandelier():
    """A gilded ballroom chandelier (2.8 m across): six swan-neck arms from a fat baluster, ruby drops under every pan,
    and swags of ruby beads from arm to arm."""
    a = Assembly()
    crown = CHAIN_FOOT - .42
    a.add(lathe([(.03, 3.18), (.16, 3.3), (.2, 3.44), (.12, 3.56), (.3, 3.72), (.38, 3.9), (.3, 4.08), (.13, 4.22), (.12, 4.4),
                 (.25, 4.56), (.27, 4.68), (.12, 4.84), (.1, crown), (.22, crown + .08), (.2, crown + .2), (.08, crown + .28)], 12), 'gold')
    a.add(lathe([(.02, 2.72), (.12, 2.88), (.15, 3.0), (.06, 3.22)], 8), RUBY)
    arms = around(6)
    for d in arms:
        path = [(.28, 3.86), (.52, 3.62), (.84, 3.6), (1.1, 3.78), (1.2, 4.08)]
        a.add(bend([tuple(d * r + (0, h, 0)) for r, h in path], [.1, .09, .085, .08, .075], 7), 'gold')
        a.add(lathe([(.08, 4.0), (.25, 4.1), (.28, 4.22), (.18, 4.22)], 10).translate((d[0] * 1.2, 0, d[2] * 1.2)), 'gold')
        a.add(rod(tuple(d * .98 + (0, 3.66, 0)), tuple(d * .98 + (0, 3.42, 0)), .03, 5), 'gold')
        a.add(lathe([(.01, 3.12), (.1, 3.24), (.11, 3.32), (.03, 3.48)], 7).translate((d[0] * .98, 0, d[2] * .98)), RUBY)
        a.add(bend([tuple(d * r + (0, h, 0)) for r, h in ((.2, 4.6), (.42, 4.72), (.56, 4.56), (.5, 4.42))], [.06, .055, .05, .045], 6), 'gold')
        a.add(ball(tuple(d * .5 + (0, 4.36, 0)), (.08, .11, .08), 7), RUBY)
    for d, e in zip(arms, np.roll(arms, -1, axis=0)):
        swag = [tuple((d * (1 - s) + e * s) * 1.18 + (0, 4.1 - .36 * (1 - (2 * s - 1) ** 2), 0)) for s in np.linspace(0, 1, 7)]
        a.add(bend(swag, [.03] * 7, 5), 'gold')
        for at in swag[1:-1]:
            a.add(ball(at, (.085, .085, .085), 7), RUBY)
    _set_candles(a, 'crystal_chandelier')
    eye(a, CHAIN_FOOT - .1)
    return a.build()


def antler_chandelier():
    """An orc chandelier (2.9 m across): five great antlers lashed around a timber hoop, candles stuck on the
    hoop between them."""
    a, y = Assembly(), 3.86
    a.add(framed(ring(.56, .88, -.15, .15, 10), ((0, 0, 0), (0, y, 0))), 'wood')
    for d in around(2, 0):
        a.add(rod(tuple(d * .7 + (0, y, 0)), tuple(-d * .7 + (0, y, 0)), .09, 6), 'wood_dark')
    for d in around(5, np.pi / 2 + np.pi / 5):
        side = np.array((-d[2], 0, d[0]))
        beam = [d * r + side * s + (0, h, 0) for r, s, h in ((.5, -.1, y - .06), (.86, 0, y - .22), (1.2, .12, y - .1), (1.4, .16, y + .28), (1.38, .1, y + .72))]
        a.add(sweep([tuple(p) for p in beam], [.13, .13, .115, .09, .03], 12, 8), 'bone')
        for root, reach, turn in ((1, .42, -.5), (2, .46, -.42), (3, .34, .4)):
            tip = beam[root] + d * .16 + side * turn + (0, reach, 0)
            mid = (beam[root] + tip) / 2 + side * turn * .25 - (0, .05, 0)
            a.add(sweep([tuple(beam[root]), tuple(mid), tuple(tip)], [.1, .08, .02], 7, 7), 'bone')
        a.add(torus(.2, .055, 0, 10, 6).rotate((0, 0, 90)).rotate((0, float(-np.degrees(np.arctan2(d[2], d[0]))), 0))
              .translate((d[0] * .74, y - .02, d[2] * .74)), 'rope')
    crown = CHAIN_FOOT - .4
    for d in around(4, np.pi / 4):
        a.add(rod(tuple(d * .72 + (0, y + .06, 0)), tuple(d * .08 + (0, crown, 0)), .05, 6), 'rope')
    a.add(lathe([(.1, crown - .14), (.2, crown - .05), (.2, crown + .07), (.1, crown + .2)], 8), 'iron_dark')
    for c in CHANDELIER_CANDLES['antler_chandelier']:
        a.add(post(.2, y + .1, c[2] + .03, c[0], c[1], 8), 'iron_dark')
    _set_candles(a, 'antler_chandelier')
    eye(a, CHAIN_FOOT - .1)
    return a.build()


def ceiling_cage():
    """A great domed iron cage (2.2 m across) hanging a metre off the ground, a skeleton on its floor."""
    a = Assembly()
    y0, y1, r = 1.05, 3.55, 1.0
    apex = CHAIN_FOOT - .55
    for turn in (0, 60, 120):
        t = np.radians(turn)
        path = [(np.cos(t) * r * np.cos(s), y1 + (apex - y1) * np.sin(s), np.sin(t) * r * np.cos(s)) for s in np.linspace(0, np.pi, 11)]
        a.add(bend(path, [.085] * 11, 6), 'iron')
    a.add(lathe([(.1, apex - .16), (.3, apex - .06), (.26, apex + .1), (.12, apex + .28)], 10), 'iron_dark')
    eye(a, CHAIN_FOOT - .1)
    a.add(lathe([(r - .1, y0 - .26), (r + .12, y0 - .12), (r + .12, y0 + .06)], 16), 'iron_dark')
    for y, slot in ((y0 + .1, 'band'), ((y0 + y1) / 2, 'band'), (y1, 'band')):
        a.add(ring(r - .09, r + .1, y - .11, y + .11, 16), slot)
    for d in around(12, np.pi / 12):
        a.add(rod(tuple(d * r + (0, y0, 0)), tuple(d * r + (0, y1, 0)), .08, 6), 'iron')
    for d in around(6, np.pi / 6):
        spike(d * (r - .05) + (0, y0 - .1, 0), d * (r + .1) + (0, y0 - .55, 0), .12, 'steel', a)
    a.add(block((.3, .34, .26), (0, 2.34, r + .1), .04), 'iron_dark')
    padlock(a, 0, 2.42, r + .2, 1.1)
    skull(a, -.3, .25, 25, y0 + .02, size=1.25)
    bone(a, (.1, y0 + .14, -.5), (.6, y0 + .14, .1), .08)
    bone(a, (.0, y0 + .14, .62), (.62, y0 + .16, .42), .08)
    return a.build()


def cage_dais():
    """The round stone dais under a hanging cage (3 m across): two worn steps of fat wedge stones."""
    a, rng = Assembly(), random('cage_dais')
    a.add(post(1.16, 0, .36, sides=16), 'stone_dark')
    for radius, height, count in ((1.28, .2, 12), (.92, .42, 8)):
        for k in range(count):
            width = 2 * radius * np.tan(np.pi / count) * 1.02
            piece = block((width, height, .5), (0, height / 2, radius), .05)
            a.add(piece.rotate((0, 360 * k / count + rng.uniform(-1.5, 1.5), 0)), 'stone')
    return a.build()


# ---------------------------------------------------------------------------- the execution yard

def _deck(a, rng, width, depth, height, leg=.4, count=7):
    """A plank deck on thick legs, its top at `height`."""
    for x in (-1, 1):
        for z in (-1, 1):
            at = (x * (width / 2 - leg / 2), z * (depth / 2 - leg / 2))
            square_post(a, rng, leg, 0, height - .1, *at)
            a.add(block((leg + .08, .26, leg + .08), (at[0], height * .5, at[1]), .03), 'band')
    for z in (-1, 1):
        board(a, rng, (width, .28, .24), (0, height - .28, z * (depth / 2 - .14)), 'wood_dark', chips=1)
    for x in (-1, 1):
        board(a, rng, (.24, .28, depth), (x * (width / 2 - .14), height - .28, 0), 'wood_dark', chips=1)
    planks(a, rng, width + .12, depth + .12, .2, ((0, 0, 0), (0, height - .1, 0)), count=count)


def guillotine():
    """A guillotine towering over the walls (5.9 m): two great uprights on a plank scaffold, a slanted steel blade as wide
    as the hero hanging under the crossbeam, the neck board and a basket below."""
    a, rng = Assembly(), random('guillotine')
    deck, top = 1.1, 5.7
    _deck(a, rng, 3.3, 2.9, deck)
    for k in range(3):
        board(a, rng, (1.5, .2, .5), (0, .22 + k * .28, 1.45 + 1.25 - k * .42), 'wood', chips=1)
    for x in (-.64, .64):
        strut(a, rng, (x, .06, 2.75), (x, deck - .24, 1.32), .2, 'wood_dark')
    z = -.35
    for x in (-.86, .86):
        square_post(a, rng, .42, deck - .1, top, x, z)
        a.add(block((.5, .4, .5), (x, deck + .22, z), .03), 'band')
        for s in (-1, 1):
            strut(a, rng, (x, deck + .05, z + s * .95), (x, deck + 1.1, z + s * .14), .24, 'wood_dark')
    board(a, rng, (2.5, .5, .56), (0, top - .1, z), 'wood_dark', chips=2)
    for x in (-.86, .86):
        for y in (-.12, .12):
            a.add(rivet((x, top - .1 + y, z + .29), .07), 'bolt')
    # The blade under its iron weight, its edge slanted from side to side.
    y = 3.75
    a.add(facade(outline([(-.68, y - .1), (.68, y - .72), (.68, y + .5), (-.68, y + .5)]), .1, z - .05), 'steel')
    edge = [(-.68, y - .1), (.68, y - .72)]
    a.add(mf.Manifold.batch_hull([block((.02, .16, .1), (x, yy + .12, z), .005) for x, yy in edge]
                                 + [block((.02, .02, .01), (x, yy - .08, z), .001) for x, yy in edge]), 'silver')
    a.add(block((1.36, .46, .34), (0, y + .66, z), .05), 'iron')
    for x in (-.45, 0, .45):
        a.add(rivet((x, y + .66, z + .17), .08), 'bolt')
    a.add(rod((0, y + .85, z), (0, top - .3, z), .07, 6), 'rope')
    # The neck board, with the bench behind it.
    board(a, rng, (1.34, 1.0, .26), (0, deck + .62, z), 'wood', chips=1)
    a.cut(rod((0, deck + .72, z - .4), (0, deck + .72, z + .4), .24, 12), 'socket')
    a.add(block((1.36, .1, .3), (0, deck + .72 + .3, z), .02), 'band')
    board(a, rng, (.74, .2, 1.1), (0, deck + .42, z - .6), 'wood_dark', chips=1)
    board(a, rng, (.6, .5, .24), (0, deck + .16, z - 1.0), 'wood_dark', chips=1)
    # The basket under the hole.
    a.add(lathe([(.34, deck), (.46, deck + .24), (.5, deck + .46)], 12).translate((0, 0, .42)), 'hay')
    a.add(torus(.48, .075, deck + .46, 14, 6).translate((0, 0, .42)), 'rope')
    a.cut(lathe([(.36, deck + .18), (.41, deck + .7)], 12).translate((0, 0, .42)), 'straw_dark')
    return a.build()


def headsman_block():
    """The headsman's platform (2.4 m): a scarred stump with a huge double-bitted axe sunk into it, on a low plank stage."""
    a, rng = Assembly(), random('headsman_block')
    _deck(a, rng, 2.4, 2.1, .5, .34, 5)
    a.add(lathe([(.68, .45), (.58, .75), (.6, 1.25)], 12), 'wood_dark')
    a.add(post(.53, 1.2, 1.29, sides=12), 'endgrain')
    a.add(ring(.5, .66, .82, 1.0, 12), 'band')
    a.cut(rod((-.8, 1.38, .2), (.8, 1.38, .2), .22, 10), 'endgrain')
    # The axe, planted off centre with its haft up and to the side.
    frame = [((0, 0, -38), (0, 0, 0)), ((0, 22, 0), (.02, 1.32, -.18))]
    a.add(framed(rod((0, -.1, 0), (0, 2.0, 0), .085, 8), frame), 'wood')
    a.add(framed(rod((0, 1.45, 0), (0, 1.95, 0), .11, 8), frame), 'leather')
    a.add(framed(ball((0, 2.0, 0), (.14, .12, .14), 8), frame), 'iron')
    for s in (-1, 1):
        head = outline([(s * .06, -.1), (s * .5, -.46), (s * .66, .02), (s * .5, .56), (s * .06, .24)][::s])
        a.add(framed(facade(head, .12, -.06), frame), 'steel')
    a.add(framed(block((.32, .46, .24), (0, .07, 0), .04), frame), 'iron')
    return a.build()


def spectator_stand():
    """Tiered benches for a crowd (3.4 m wide): three steps of heavy planks on braced trestles, back to a wall."""
    a, rng = Assembly(), random('spectator_stand')
    rows = [(.62, .75), (1.24, 0), (1.86, -.75)]
    for x in (-1.45, 0, 1.45):
        for y, z in rows:
            square_post(a, rng, .3, 0, y - .1, x, z)
        strut(a, rng, (x, .35, 1.05), (x, 1.62, -.95), .24, 'wood_dark')
    for y, z in rows:
        planks(a, rng, 3.4, .66, .2, ((0, 0, 0), (0, y, z)), count=2)
    board(a, rng, (3.3, .26, .18), (0, 1.0, -.96), 'wood_dark', chips=1)
    for x in (-1.45, 1.45):
        square_post(a, rng, .26, 1.7, 2.9, x, -1.0, cap=.08)
    board(a, rng, (3.2, .3, .16), (0, 2.55, -1.0), 'wood_dark', chips=2)
    return a.build()


def war_drum():
    """A war drum as tall as the hero (2.5 m), lying in a timber cradle: a banded barrel with a pale hide laced over its
    face and two beaters leaning on it."""
    a, rng = Assembly(), random('war_drum')
    cy, frame = 1.42, None
    lie = [FACING, ((0, 0, 0), (0, cy, 0))]
    a.add(framed(lathe([(.92, -.8), (1.05, -.3), (1.05, .3), (.92, .8)], 16), lie), 'wood')
    for y in (-.42, .42):
        a.add(framed(ring(.94, 1.1, y - .09, y + .09, 16), lie), 'band')
    a.add(framed(lathe([(.94, .7), (1.0, .74), (1.0, .88), (.9, .93), (.4, .95)], 16), lie), 'linen')
    a.add(framed(torus(1.0, .07, .72, 18, 6), lie), 'rope')
    for k in range(10):
        t = 2 * np.pi * (k + .5) / 10
        a.add(framed(rod((np.cos(t) * 1.0, .72, np.sin(t) * 1.0), (np.cos(t) * 1.09, .4, np.sin(t) * 1.09), .05, 5), lie), 'rope')
    for z in (-.5, .5):
        board(a, rng, (2.1, .3, .28), (0, .16, z), 'wood_dark', chips=2)
        for s in (-1, 1):
            strut(a, rng, (s * .92, .2, z), (s * .74, .95, z), .28, 'wood_dark')
    for s in (-1, 1):
        board(a, rng, (.26, .26, 1.5), (s * .74, .3, 0), 'wood', chips=1)
        a.add(rod((s * .7, .08, 1.35), (s * .42, 1.35, 1.02), .065, 7), 'wood_light')
        a.add(ball((s * .4, 1.46, 1.1), (.2, .22, .19), 9), 'leather')
    return a.build()


def straw_cart():
    """A two-wheeled cart heaped with straw (3.4 m long), its shafts resting on the ground."""
    a, rng = Assembly(), random('straw_cart')
    bed = 1.0
    tilt = ((9, 0, 0), (0, 0, -.2))
    planks(a, rng, 2.0, 1.5, .16, [((0, 90, 0), (0, bed, 0)), tilt], count=5, slot='wood_dark')
    for s in (-1, 1):
        for y in (bed + .2, bed + .52):
            board(a, rng, (.14, .32, 2.1), (s * .78, y, 0), 'wood', tilt, 1)
        for z in (-.9, 0, .9):
            board(a, rng, (.2, .9, .2), (s * .86, bed + .28, z), 'wood_dark', tilt, 1)
        board(a, rng, (.18, .2, 3.4), (s * .6, bed - .16, .75), 'wood', tilt, 1)
        wheel(a, .86, .24, [((0, 0, 90), (0, 0, 0)), ((0, 0, 0), (s * 1.12, .92, -.2))], spokes=6, hub=.2, sides=14)
    for z in (-1.02, 1.02):
        for y in (bed + .2, bed + .52):
            board(a, rng, (1.5, .32, .14), (0, y, z), 'wood', tilt, 1)
    a.add(rod((-1.15, .92, -.2), (1.15, .92, -.2), .12, 8), 'iron')
    a.add(framed(cushion((1.36, .95, 1.86), (0, bed + .5, 0), .5), tilt), 'hay')
    for x, y, z, r in ((-.3, 1.05, -.35, .42), (.3, 1.0, .3, .46), (-.15, 1.02, .5, .38)):
        a.add(framed(ball((x, bed + y - .1, z), (r, r * .62, r * 1.1), 8), tilt), 'hay')
    return a.build()


# ---------------------------------------------------------------------------- the warden's office

def strongbox():
    """An iron strongbox taller than the hero (2.5 m): riveted plates, fat corner irons and three padlocked bolts across
    its door."""
    a = Assembly()
    w, h, d = 2.0, 2.2, 1.4
    for x in (-1, 1):
        for z in (-1, 1):
            a.add(lathe([(.2, 0), (.26, .12), (.2, .28)], 8).translate((x * .74, 0, z * .46)), 'iron_dark')
    a.add(block((w, h, d), (0, .24 + h / 2, 0), .08), 'iron')
    for y in (.38, .24 + h - .14):
        a.add(block((w + .14, .28, d + .14), (0, y, 0), .05), 'band')
    for x in (-1, 1):
        for z in (-1, 1):
            a.add(block((.28, h, .28), (x * (w / 2 - .08), .24 + h / 2, z * (d / 2 - .08)), .05), 'band')
        for y in (.38, 1.0, 1.65, 2.3):
            a.add(rivet((x * (w / 2 - .08), y, d / 2 + .07), .075), 'bolt')
    front = d / 2
    a.add(block((1.36, 1.6, .12), (0, 1.35, front + .03), .04), 'iron_dark')
    for y in (.8, 1.35, 1.9):
        a.add(block((1.62, .2, .14), (0, y, front + .12), .04), 'steel')
        for x in (-.66, .66):
            a.add(block((.2, .34, .24), (x, y, front + .12), .04), 'band')
    padlock(a, 0, 1.5, front + .27, 1.35)
    return a.build()


def drawer_cabinet():
    """A record cabinet (2.3 m wide): a slab of a cabinet with twelve deep drawers, big brass rings, one drawer left open
    and stuffed with papers."""
    a, rng = Assembly(), random('drawer_cabinet')
    w, h, d = 2.3, 2.3, .9
    a.add(block((w, h - .1, d), (0, .1 + h / 2, 0), .05), 'wood_dark')
    board(a, rng, (w + .24, .22, d + .2), (0, h + .12, .02), 'wood', chips=2)
    board(a, rng, (w + .16, .24, d + .12), (0, .13, .02), 'wood', chips=1)
    for row in range(4):
        for col in range(3):
            x, y = (col - 1) * .73, .54 + row * .49
            out = .34 if (row, col) == (2, 0) else 0
            board(a, rng, (.66, .42, .16 + out), (x, y, d / 2 + .02 + out / 2), 'wood', chips=1, wobble=.4)
            a.add(loop((0, 0, 0), (.11, .09), .04, 10).translate((x, y - .08, d / 2 + .1 + out)), 'gold')
            if out:
                a.cut(block((.5, .3, .26), (x, y + .2, d / 2 + .2), .02), 'wood_dark')
                for k in range(3):
                    a.add(block((.44, .34, .05), (x, y + .16, d / 2 + .1 + k * .09), .01).rotate((0, 0, 0)), 'parchment')
    for x, turn, slot in ((-.6, 12, 'cloth_red'), (.55, -8, 'cloth_green')):
        a.add(block((.62, .14, .46), (0, 0, 0), .03).rotate((0, turn, 0)).translate((x, h + .29, 0)), slot)
        a.add(block((.54, .1, .42), (0, 0, 0), .02).rotate((0, turn + 9, 0)).translate((x, h + .4, 0)), 'parchment')
    return a.build()


def _key(a, x, top, z, size, slot):
    """A fat key hanging by its bow."""
    a.add(loop((0, 0, 0), (.13 * size, .13 * size), .05 * size, 10, .07 * size).translate((x, top - .1 * size, z)), slot)
    a.add(rod((x, top - .22 * size, z), (x, top - .68 * size, z), .04 * size, 6), slot)
    for y in (.5, .62):
        a.add(block((.15 * size, .07 * size, .06 * size), (x + .08 * size, top - y * size, z), .012), slot)


def key_board():
    """The jailer's key board (2 m wide): a framed plank board on the wall with ten oversized keys on their pegs."""
    a, rng = Assembly(), random('key_board')
    y0, y1 = 1.35, 3.15
    planks(a, rng, 2.0, y1 - y0, .12, ((90, 0, 0), (0, (y0 + y1) / 2, .09)), count=4)
    for y in (y0, y1):
        board(a, rng, (2.2, .2, .2), (0, y, .11), 'wood_dark', chips=1, wobble=.3)
    for x in (-1, 1):
        board(a, rng, (.2, y1 - y0 + .1, .2), (x, (y0 + y1) / 2, .11), 'wood_dark', chips=1, wobble=.3)
    for row, top in enumerate((2.92, 2.12)):
        for k in range(5):
            x = (k - 2) * .37
            a.add(rod((x, top, .1), (x, top + .03, .34), .045, 6), 'iron_dark')
            if (row, k) == (1, 3):
                continue  # one is missing
            _key(a, x, top + .06, .26, 1.0 + .12 * ((k + row) % 2), ('gold', 'iron', 'band')[(k * 2 + row) % 3])
    return a.build()


# ---------------------------------------------------------------------------- the fighting pit

def chief_throne():
    """The warband chief's throne (3.9 m tall): a hide-draped seat of logs and tusks under a giant horned beast skull."""
    a, rng = Assembly(), random('chief_throne')
    for x in (-.86, .86):
        a.add(post(.24, 0, 2.7, x, -.6, 9), 'wood')
        a.add(post(.24, 0, 1.45, x, .55, 9), 'wood')
        for y in (.5, 1.2):
            a.add(ring(.18, .3, y - .1, y + .1, 9).translate((x, 0, .55)), 'rope')
        a.add(rod((x, 1.45, -.7), (x, 1.45, .82), .2, 9), 'wood_dark')
        a.add(cushion((.56, .2, .8), (x, 1.6, .1), .5), 'linen')
        # Tusks curving out and up from the feet and the armrests.
        s = np.sign(x)
        horn(a, [(x + s * .1, .25, .5), (x + s * .55, .3, .8), (x + s * .75, .8, .95), (x + s * .62, 1.3, .92)], .2)
        horn(a, [(x, 1.5, .75), (x + s * .1, 1.6, 1.08), (x + s * .1, 1.95, 1.2)], .15)
    planks(a, rng, 1.6, 1.3, .24, ((0, 0, 0), (0, .82, 0)), count=3, slot='wood_dark')
    board(a, rng, (1.6, .5, .26), (0, .5, .55), 'wood_dark', chips=1)
    for x in (-.46, 0, .46):
        board(a, rng, (.46, 1.9, .24), (x, 1.75, -.6), 'wood_dark', chips=1)
    # Furs over the back and the seat, their hems hanging over the edge.
    a.add(cushion((1.3, 1.35, .2), (0, 1.75, -.44), .5), 'linen')
    a.add(cushion((1.34, .24, 1.2), (0, 1.0, .05), .5), 'linen')
    for x, drop in ((-.44, .5), (0, .72), (.44, .46)):
        a.add(cushion((.48, drop, .14), (x, 1.02 - drop / 2, .72), .5), 'linen')
    # The beast skull: a long wedge of a head with deep sockets, teeth and sweeping horns.
    y = 3.05
    a.add(mf.Manifold.batch_hull([ball((0, y, -.52), (.56, .42, .36), 10), ball((0, y - .62, -.18), (.26, .2, .2), 8)]), 'bone')
    a.add(block((.98, .16, .3), (0, y + .1, -.24), .05), 'bone')
    for s in (-1, 1):
        a.cut(ball((s * .26, y - .1, -.12), (.15, .13, .2), 8), 'socket')
        a.cut(ball((s * .09, y - .62, .03), (.05, .09, .08), 6), 'socket')
        spike((s * .12, y - .66, -.14), (s * .14, y - 1.0, -.04), .07, 'bone', a)
        horn(a, [(s * .42, y + .12, -.5), (s * .95, y + .2, -.5), (s * 1.35, y + .5, -.42), (s * 1.38, y + .95, -.3)], .25)
    return a.build()


def plunder_throne():
    """The warband's loot throne (4.3 m tall): the plunder seat under a horned beast skull, a cleaver as tall as a man and
    a spear stuck in the heap, a fur over the seat and a shield leaning at its foot."""
    a, rng = Assembly(), random('plunder_throne')
    plunder_seat(a, rng)
    # Fur over the chair's seat, its hem hanging over the edge.
    a.add(cushion((1.16, .24, 1.0), (.02, 2.12, -.34), .5), 'linen')
    for x, drop in ((-.36, .5), (.02, .7), (.4, .44)):
        a.add(cushion((.42, drop, .16), (x, 2.1 - drop / 2, .2), .5), 'linen')
    # The beast skull crowning the chair's back.
    y, z = 3.62, -.98
    a.add(rod((0, 3.0, z - .02), (0, y, z), .13, 8), 'wood_dark')
    a.add(mf.Manifold.batch_hull([ball((0, y, z), (.46, .34, .3), 10), ball((0, y - .5, z + .3), (.21, .16, .17), 8)]), 'bone')
    a.add(block((.8, .13, .25), (0, y + .08, z + .24), .04), 'bone')
    for s in (-1, 1):
        a.cut(ball((s * .21, y - .08, z + .33), (.12, .105, .16), 8), 'socket')
        a.cut(ball((s * .075, y - .5, z + .47), (.04, .07, .065), 6), 'socket')
        horn(a, [(s * .34, y + .1, z + .02), (s * .8, y + .14, z + .02), (s * 1.12, y + .4, z + .08), (s * 1.12, y + .76, z + .18)], .2)
    # A cleaver driven into the heap by its haft, a spear across from it.
    a.add(sweep([(-1.3, .3, -.2), (-1.42, 1.3, -.22), (-1.52, 2.9, -.24)], [.09, .085, .09], 7, 8), 'wood')
    for y in (1.5, 1.66, 1.82):
        a.add(torus(.1, .05, 0, 10, 6).rotate((0, 0, 4)).translate((-1.44 - (y - 1.5) * .06, y, -.22)), 'rope')
    a.add(facade(outline([(-.12, -.42), (.12, -.46), (.12, .5), (-.12, .46), (-.5, .72), (-.72, .3), (-.74, -.14), (-.54, -.58)]), .15, -.075).rotate((0, 0, 4)).translate((-1.5, 2.52, -.24)), 'iron')
    a.add(facade(outline([(-.5, .72), (-.72, .3), (-.74, -.14), (-.54, -.58), (-.68, -.56), (-.88, -.14), (-.86, .34), (-.64, .8)]), .08, -.04).rotate((0, 0, 4)).translate((-1.5, 2.52, -.24)), 'steel')
    a.add(sweep([(1.2, .4, -.95), (1.4, 1.5, -1.0), (1.62, 3.1, -1.02)], [.08, .075, .08], 7, 8), 'wood')
    a.add(mf.Manifold.batch_hull([block((.1, .06, .08), (1.62, 3.06, -1.02), .01), block((.36, .06, .08), (1.66, 3.36, -1.02), .01), block((.03, .03, .03), (1.76, 3.96, -1.02), .005)]), 'steel')
    a.add(ring(.07, .13, -.07, .07, 9).rotate((0, 0, -8)).translate((1.61, 3.02, -1.02)), 'rope')
    # A round shield propped on the crates, skulls at the foot.
    lean = ((66, -20, 0), (-.62, .74, 1.2))
    a.add(framed(post(.58, -.07, .07, sides=18), lean), 'wood')
    a.add(framed(ring(.5, .64, -.1, .1, 18), lean), 'iron')
    a.add(framed(lathe([(.2, .02), (.2, .13), (.1, .22)], 12), lean), 'iron')
    skull(a, 1.36, .3, -28, .5, size=1.35)
    skull(a, 1.3, 1.02, 16, 0, size=1.2)
    bone(a, (-.1, .12, 1.5), (.44, .12, 1.62), .075)
    return a.build()


def betting_table():
    """The pit's betting table (2.6 m wide): a trestle plank with heaps of coin, a tally board and two mugs."""
    a, rng = Assembly(), random('betting_table')
    top = 1.15
    planks(a, rng, 2.6, 1.3, .2, ((0, 0, 0), (0, top - .1, 0)), count=4)
    for x in (-.92, .92):
        for s in (-1, 1):
            strut(a, rng, (x, .02, s * .6), (x, top - .2, s * .2), .24, 'wood_dark')
        board(a, rng, (.24, .2, 1.0), (x, .42, 0), 'wood_dark', chips=1)
    board(a, rng, (1.9, .2, .16), (0, .42, 0), 'wood_dark', chips=1)
    a.add(lathe([(.42, top - .02), (.34, top + .12), (.12, top + .27)], 10).translate((-.78, 0, .1)), 'gold')
    for x, z, n in ((-.25, .25, 4), (-.32, -.22, 2), (.02, -.02, 3)):
        for k in range(n):
            a.add(post(.14, top - .01 + k * .085, top + .075 + k * .085, x + rng.uniform(-.02, .02), z + rng.uniform(-.02, .02), 10), 'gold')
    a.add(block((.72, .06, .54), (0, 0, 0), .015).rotate((0, 14, 0)).translate((.52, top + .02, .22)), 'parchment')
    for k in range(4):
        a.add(block((.05, .04, .3), (-.2 + k * .12, .045, 0), .008).rotate((0, 14, 0)).translate((.52, top + .02, .22)), 'ink')
    for x, z in ((.98, -.3), (.62, -.38)):
        a.add(post(.16, top - .02, top + .36, x, z, 10), 'wood')
        a.add(ring(.12, .185, top + .05, top + .13, 10).translate((x, 0, z)), 'band')
        a.add(loop((0, 0, 0), (.11, .12), .05, 8).translate((x + .2, top + .18, z)), 'iron')
        a.cut(post(.12, top + .26, top + .5, x, z, 10), 'socket')
    return a.build()


# ---------------------------------------------------------------------------- the cells

def escape_tunnel():
    """A prisoner's way out (2.5 m wide): stones knocked out of the wall's foot round a black hole, the dug earth heaped
    beside it with a spoon-bent shovel stuck in."""
    a, rng = Assembly(), random('escape_tunnel')
    a.add(facade(outline([(-.66, 0), (.62, 0), (.74, .66), (.4, 1.2), (-.18, 1.32), (-.7, .9)]), .1, 0), 'socket')
    arch = [(-.86, .22, 6), (-.92, .72, -8), (-.62, 1.24, 32), (-.08, 1.5, -4), (.5, 1.38, -28), (.9, .86, -80), (.84, .3, 4)]
    for x, y, turn in arch:
        stone = part(a)
        board(stone, rng, (.56, .42, .4), (0, 0, 0), 'stone', chips=1, chip_slot='stone_cut')
        a.join(stone.build_solid().rotate((rng.uniform(-6, 6), 0, turn)).translate((x, y, .16)))
    for x, z, r in ((-.55, .72, .62), (.2, .9, .5), (.75, .7, .44)):
        a.add(ball((x, -.04, z), (r * 1.15, r * .8, r * .85), 9).trim_by_plane((0, 1, 0), 0), 'soil')
    for x, z, size, turn in ((1.05, 1.05, .34, 20), (-1.1, 1.1, .3, 50), (.35, 1.42, .24, 75)):
        a.add(block((size * 1.4, size, size), (0, 0, 0), .05).rotate((0, turn, 4)).translate((x, size * .46, z)), 'stone_dark')
    frame = [((-16, 0, 20), (0, 0, 0)), ((0, 0, 0), (-.55, .4, .82))]
    a.add(framed(rod((0, 0, 0), (0, 1.6, 0), .07, 7), frame), 'wood')
    a.add(framed(rod((-.2, 1.6, 0), (.2, 1.6, 0), .075, 7), frame), 'wood_dark')
    a.add(framed(block((.44, .56, .08), (0, -.02, 0), .03), frame), 'band')
    return a.build()


KINDS = {
    'ceiling_chain': ceiling_chain, 'chandelier': chandelier, 'gothic_chandelier': gothic_chandelier,
    'crystal_chandelier': crystal_chandelier, 'antler_chandelier': antler_chandelier, 'ceiling_cage': ceiling_cage, 'cage_dais': cage_dais,
    'guillotine': guillotine, 'headsman_block': headsman_block, 'spectator_stand': spectator_stand, 'war_drum': war_drum,
    'straw_cart': straw_cart, 'strongbox': strongbox, 'drawer_cabinet': drawer_cabinet, 'key_board': key_board,
    'chief_throne': chief_throne, 'plunder_throne': plunder_throne, 'betting_table': betting_table, 'escape_tunnel': escape_tunnel,
}
