"""Garrison set pieces: the great hall's high seat, knights and kegs, the guardroom's ballista and stove, the treasury's
scales and gold, and the alchemist's oversized apparatus.

One oversized idea per piece, chunky beside the 2.2 m hero, finished with studs, straps and small goods; barrels and
timber keep crisp facets while metal, stone and cloth are round enough to shade smooth. No lever, crank, tap or hand
wheel. Floor props stand on y = 0 facing +Z; back-to-wall props stay behind their own depth. Suits of armour wear a
helm as large as a hero's head. The crocodile hangs on `prison`'s ceiling chain. Lights, glass, steam and bubbles belong
to the game's scenes (`scenes/props/garrison/`), whose heights follow the constants here.
"""

import numpy as np
import manifold3d as mf
from core import kit
from items.solid import Assembly, lathe, loop
from items.furnishing_kit import (CHAIN_FOOT, FACING, around, ball, block, board, coin, coin_heap, coin_stack, cushion, eye,
                                  facade, framed, hoop, keg, log, outline, part, planks, post, random, ring, rivet, rod, skull,
                                  spike, square_post, star, stones, strut, sweep, tied_sack, torus)


# ---------------------------------------------------------------------------- armour

def great_helm(a, y, slot='steel', trim='gold', plume='cloth_red'):
    """A great helm standing on `y`, sized for a hero's head (1.1 m wide, 1 m tall): a rounded skull, a raised visor with
    a dark eye slit and breaths, a trimmed brow and comb, and a full plume."""
    b = part(a)
    b.add(lathe([(.4, 0), (.49, .08), (.54, .3), (.55, .52), (.5, .74), (.38, .91), (.2, 1.0), (.05, 1.03)], 20), slot)
    # The visor stands proud of the skull and comes to a blunt edge at the front.
    visor = mf.Manifold.batch_hull([ball((0, .3, .2), (.5, .26, .4), 16), block((.12, .5, .1), (0, .28, .62), .03)])
    b.add(visor.trim_by_plane((0, 0, 1), .1), slot)
    b.cut(block((.86, .085, .5), (0, .47, .58), .02), 'socket')
    for s in (-1, 1):
        for k in range(3):
            b.cut(ball((s * (.14 + .1 * (k % 2)), .12 + k * .09, .56), (.032, .032, .3), 6), 'socket')
        b.add(ball((s * .54, .5, .02), (.08, .13, .13), 10), trim)
    b.add(ring(.5, .585, .56, .66, 20), trim)
    b.add(ring(.38, .52, -.02, .07, 20), trim)
    b.add(sweep([(0, .62, .53), (0, .9, .4), (0, 1.05, .1), (0, .98, -.28), (0, .72, -.5)], [.05, .065, .07, .065, .05], 12, 8), trim)
    if plume:
        b.add(sweep([(0, 1.0, .12), (0, 1.3, .12), (0, 1.42, -.16), (0, 1.24, -.5), (0, .86, -.7), (0, .55, -.7)],
                    [.1, .17, .22, .22, .16, .05], 14, 9).scale((.82, 1, 1)), plume)
    a.join(b.build_solid().translate((0, y, 0)))


def breastplate(a, y, slot='steel', trim='gold'):
    """Cuirass, fauld and layered pauldrons from the belt at `y` to the collar .72 above it."""
    a.add(lathe([(.32, .02), (.36, .14), (.47, .36), (.48, .54), (.36, .68), (.24, .74)], 18).scale((1, 1, .82)).translate((0, y, 0)), slot)
    a.add(mf.Manifold.batch_hull([ball((0, y + .42, .3), (.26, .22, .12), 10), ball((0, y + .2, .32), (.05, .08, .08), 8)]), slot)
    a.add(torus(.27, .055, y + .72, 16, 6), trim)
    for k in range(3):
        a.add(lathe([(.37 + k * .045, y - .02 - k * .1), (.44 + k * .045, y - .14 - k * .1), (.36, y - .12 - k * .1)], 16).scale((1, 1, .86)), slot)
    a.add(ring(.3, .43, y - .03, y + .08, 16).scale((1, 1, .86)), 'leather')
    a.add(block((.2, .17, .08), (0, y + .025, .38), .025), trim)
    for s in (-1, 1):
        a.add(ball((s * .55, y + .6, 0), (.3, .24, .32), 14), slot)
        a.add(ball((s * .63, y + .46, 0), (.25, .17, .28), 12), slot)
        a.add(torus(.27, .035, 0, 14, 6).rotate((0, 0, s * 62)).translate((s * .69, y + .52, 0)), trim)
        a.add(ball((s * .56, y + .83, 0), (.07, .06, .07), 8), trim)


def _knight(a, base, weapon, slot='steel', trim='gold', plume='cloth_red'):
    """A whole suit of armour standing on `base`: squat legs, big boots and fists, a hero-sized helm."""
    for s in (-1, 1):
        a.add(lathe([(.15, 0), (.2, .18), (.17, .34), (.22, .44), (.2, .68)], 12).translate((s * .24, base + .08, 0)), slot)
        a.add(cushion((.36, .28, .54), (s * .26, base + .13, .08), .5), slot)
        a.add(ball((s * .24, base + .48, .15), (.14, .13, .1), 10), trim)
    a.add(ball((0, base + .72, 0), (.38, .2, .3), 12), slot)
    waist = base + .86
    breastplate(a, waist, slot, trim)
    if weapon == 'sword':
        hands = [((-.1, waist + .14, .6), -1), ((.1, waist + .22, .6), 1)]
        a.add(mf.Manifold.batch_hull([block((.24, .8, .1), (0, base + .62, .62), .03), block((.05, .1, .05), (0, base + .06, .62), .01)]), slot)
        a.add(sweep([(-.36, waist + .1, .62), (0, waist + .02, .62), (.36, waist + .1, .62)], [.08, .1, .08], 8, 8), trim)
        a.add(rod((0, waist, .62), (0, waist + .42, .62), .075, 8), 'leather')
        a.add(ball((0, waist + .46, .62), (.12, .12, .12), 10), trim)
    else:
        hands = [((-.74, waist + .1, .34), -1), ((.62, waist - .1, .3), 1)]
        x, z = -.74, .34
        a.add(rod((x, base, z), (x, base + 3.1, z), .075, 8), 'wood')
        a.add(facade(outline([(0, -.34), (.3, -.5), (.52, -.3), (.6, 0), (.52, .3), (.3, .5), (0, .34)]), .12, -.06)
              .rotate((0, 180, 0)).translate((x, base + 2.72, z)), slot)
        a.add(mf.Manifold.batch_hull([ball((x, base + 3.02, z), (.12, .1, .08), 8), ball((x, base + 3.55, z), (.02, .03, .02), 6)]), slot)
        spike((x, base + 2.72, z), (x + .42, base + 2.66, z), .12, slot, a)
        for y in (2.36, 3.0):
            a.add(ring(.04, .13, base + y - .06, base + y + .06, 10).translate((x, 0, z)), trim)
    for (hx, hy, hz), s in hands:
        elbow = (s * .8, waist + .22, .12) if weapon == 'sword' else (s * .8, waist + .28, .02)
        a.add(sweep([(s * .58, waist + .5, 0), elbow, (hx, hy, hz)], [.15, .15, .13], 9, 10), slot)
        a.add(ball(elbow, (.17, .16, .17), 10), trim)
        a.add(ball((hx, hy, hz), (.17, .17, .17), 11), slot)
    great_helm(a, waist + .66, slot, trim, plume)


def armor_on_stand(a):
    """A cuirass and great helm on a wooden cross (about hero height)."""
    rng = random('armor_stand')
    board(a, rng, (1.2, .18, .34), (0, .09, 0), 'wood_dark', chips=2)
    board(a, rng, (.34, .18, 1.0), (0, .1, 0), 'wood_dark', chips=2)
    square_post(a, rng, .2, .16, 1.6)
    board(a, rng, (1.1, .16, .18), (0, 1.32, 0))
    breastplate(a, .84)
    great_helm(a, 1.5)


def golden_knight():
    """A gilded knight resting both fists on a greatsword, on a stepped stone plinth with a brass plate (3.9 m tall)."""
    a, rng = Assembly(), random('golden_knight')
    stones(a, rng, -.9, .9, 0, .24, 1.8, 0, 1, 'stone_dark', span=(.5, .8))
    a.add(block((1.44, .5, 1.44), (0, .46, 0), .05), 'stone')
    a.add(block((1.62, .16, 1.62), (0, .74, 0), .05), 'stone')
    a.add(block((.74, .28, .08), (0, .46, .73), .025), 'trim')
    for x in (-.3, .3):
        a.add(rivet((x, .46, .78), .04), 'bolt')
    _knight(a, .82, 'sword', 'gold', 'trim')
    return a.build()


def plinth_knight():
    """A steel suit of armour with a halberd, on a stepped oak plinth (4.1 m tall)."""
    a, rng = Assembly(), random('plinth_knight')
    planks(a, rng, 1.8, 1.8, .24, ((0, 0, 0), (0, .12, 0)), count=3)
    a.add(block((1.36, .22, 1.36), (0, .34, 0), .03), 'wood_dark')
    planks(a, rng, 1.5, 1.5, .16, ((0, 0, 0), (0, .5, 0)), count=3)
    _knight(a, .57, 'halberd')
    return a.build()


# ---------------------------------------------------------------------------- the great hall

def lord_seat():
    """The lord's high seat (3.6 m wide, 4.1 m tall): a red buttoned throne between carved posts on a three-step dais, a
    gold-edged runner down its middle."""
    a, rng = Assembly(), random('lord_seat')
    steps = ((.13, 3.6, 3.3), (.38, 2.95, 2.7), (.63, 2.3, 2.1))
    for y, w, d in steps:
        planks(a, rng, w, d, .27, ((0, 0, 0), (0, y, -1.6 + d / 2)), count=5)
        a.add(block((w + .08, .14, .14), (0, y + .05, -1.6 + d), .035), 'wood_dark')
        for s in (-1, 1):
            a.add(block((.14, .14, d), (s * w / 2, y + .05, -1.6 + d / 2), .035), 'wood_dark')
    base = .765
    # The runner folds over each step; a gold hem runs along both of its edges.
    tread = [(1.76, .0), (1.76, .29), (1.16, .29), (1.16, .54), (.56, .54), (.56, .79), (-.6, .79)]
    for x, w, lift, slot in ((0, 1.1, .02, 'cloth_red'), (-.55, .13, .035, 'trim'), (.55, .13, .035, 'trim')):
        for (z0, y0), (z1, y1) in zip(tread[:-1], tread[1:]):
            a.add(mf.Manifold.batch_hull([block((w, .05, .05), (x, y + lift, z + lift), .012) for z, y in ((z0, y0), (z1, y1))]), slot)
    for x in (-.8, .8):
        square_post(a, rng, .34, base, 3.55, x, -1.2)
        a.add(block((.46, .16, .46), (x, 3.5, -1.2), .04), 'wood_dark')
        a.add(lathe([(.3, 3.56), (.18, 3.74), (.03, 4.06)], 4).rotate((0, 45, 0)).translate((x, 0, -1.2)), 'gold')
        for y in (1.15, 2.95):
            a.add(block((.42, .12, .42), (x, y, -1.2), .03), 'gold')
        square_post(a, rng, .32, base, 1.72, x, -.06)
        a.add(block((.4, .22, 1.36), (x, 1.84, -.56), .07), 'wood_dark')
        # Each arm ends in a carved scroll with a gilt boss.
        a.add(framed(post(.25, -.23, .23, sides=14), ((0, 0, 90), (x, 1.82, .14))), 'wood_dark')
        for s in (-1, 1):
            a.add(ball((x + s * .24, 1.82, .14), (.05, .12, .12), 10), 'gold')
    arch = kit.spline([(-.64, 3.05), (-.5, 3.42), (0, 3.78), (.5, 3.42), (.64, 3.05)], 12)
    a.add(facade(outline([(-.66, 1.2), (.66, 1.2), *arch[::-1]]), .22, -1.32), 'wood_dark')
    a.add(sweep([(-.66, 1.3, -1.12), (-.66, 3.05, -1.12), (-.5, 3.42, -1.12), (0, 3.78, -1.12), (.5, 3.42, -1.12), (.66, 3.05, -1.12), (.66, 1.3, -1.12)], [.075], 26, 8), 'wood')
    a.add(cushion((1.12, 1.86, .28), (0, 2.34, -1.06), .45), 'cloth_red')
    for row in range(5):
        for k in range(3 if row % 2 else 2):
            a.add(ball(((k - (1 if row % 2 else .5)) * .34, 1.733 + row * .31, -.925), (.055, .055, .04), 8), 'gold')
    a.add(facade(star(5, .27, .13, (0, 3.6)), .14, -1.16), 'gold')
    board(a, rng, (1.36, .62, 1.16), (0, base + .3, -.62), 'wood', chips=1)
    a.add(block((1.4, .1, .1), (0, base + .56, -.02), .03), 'gold')
    a.add(cushion((1.2, .34, 1.16), (0, base + .76, -.56), .5), 'cloth_red')
    return a.build()


def keg_rack():
    """The hall's cellar on a cradle (3.6 m wide): three fat kegs below, two above, chocked with wedges, a tankard left
    on top."""
    a, rng = Assembly(), random('keg_rack')
    for x in (-1.12, 0, 1.12):
        keg(a, (x, .76, 0), .56, 1.36, FACING)
    for x in (-.56, .56):
        keg(a, (x, 1.76, 0), .56, 1.36, FACING, 'wood_dark' if x < 0 else 'wood')
    for z in (-.44, .44):
        board(a, rng, (3.7, .28, .24), (0, .15, z), 'wood_dark', chips=2)
        board(a, rng, (3.7, .2, .18), (0, 1.25, z), 'wood_dark', chips=1)
        for x in (-1.76, 1.76):
            square_post(a, rng, .28, 0, 1.72, x, z, cap=.07)
        for x in (-.56, .56):
            a.add(mf.Manifold.batch_hull([block((.44, .04, .24), (x, .28, z), .01), block((.08, .3, .24), (x, .36, z), .01)]), 'wood_light')
    for x in (-1.76, 1.76):
        for y in (.5, 1.2):
            board(a, rng, (.2, .22, 1.0), (x, y, 0), 'wood', chips=1)
    b = part(a)
    b.add(lathe([(.19, 0), (.21, .06), (.18, .36), (.2, .4)], 10), 'wood_light')
    b.cut(post(.14, .3, .5, sides=10), 'crust')
    b.add(ball((0, .36, 0), (.15, .08, .15), 8), 'wax')
    for y in (.09, .3):
        b.add(ring(.14, .225, y - .035, y + .035, 10), 'band')
    b.add(loop((0, 0, 0), (.13, .13), .05, 10).translate((.27, .2, 0)), 'band')
    a.join(b.build_solid().rotate((0, 35, 0)).translate((-.56, 2.28, .2)))
    return a.build()


# ---------------------------------------------------------------------------- the guardroom

def ballista():
    """A siege ballista on a studded turntable (4 m long): laminated arms bent from rope-wound springs in iron housings,
    a stock on splayed legs and a bolt as thick as an arm laid ready."""
    a, rng = Assembly(), random('ballista')
    b = part(a)
    b.add(post(1.5, 0, .2, sides=24), 'wood')
    for x in np.linspace(-1.2, 1.2, 6):
        b.cut(block((.035, .1, 4), (x, .2, 0), .004), 'wood_dark')
    a.join(b.build_solid())
    a.add(ring(1.4, 1.64, 0, .28, 24), 'band')
    for d in around(12, .13):
        a.add(ball(tuple(d * 1.52 + (0, .28, 0)), (.085, .06, .085), 8), 'bolt')
    a.add(lathe([(.62, .18), (.62, .3), (.42, .42), (.36, 1.0), (.46, 1.16)], 12), 'iron')
    for d in around(4, np.pi / 4):
        strut(a, rng, d * 1.04 + (0, .24, 0), d * .28 + (0, 1.08, 0), .3, 'wood')
        a.add(block((.44, .16, .44), (0, 0, 0), .04).rotate((0, 45, 0)).translate(tuple(d * 1.04 + (0, .26, 0))), 'band')
        a.add(ball(tuple(d * 1.16 + (0, .35, 0)), (.06, .05, .06), 6), 'bolt')
    tilt = ((-8, 0, 0), (0, 1.42, 0))
    board(a, rng, (.7, .46, 3.7), (0, 0, .05), 'wood', tilt, 2)
    for x in (-.27, .27):
        board(a, rng, (.17, .22, 3.5), (x, .32, .05), 'wood_dark', tilt, 1)
    for z in (-1.5, -.5, .4):
        a.add(framed(block((.84, .58, .2), (0, .02, z), .04), tilt), 'band')
        for x in (-.43, .43):
            a.add(framed(rivet((x, .04, z), .07, (1, 0, 0)), tilt), 'bolt')
    a.add(framed(block((1.66, .2, .56), (0, .62, 1.3), .05), tilt), 'iron')
    a.add(framed(block((1.66, .2, .56), (0, -.42, 1.3), .05), tilt), 'iron')
    for s in (-1, 1):
        # Springs of twisted rope between the housing's plates.
        for y in np.linspace(-.28, .48, 6):
            a.add(framed(torus(.17, .1, y, 12, 6).translate((s * .6, 0, 1.3)), tilt), 'rope')
        a.add(framed(post(.17, -.4, .6, sides=10).translate((s * .6, 0, 1.3)), tilt), 'rope')
        for y in (-.56, .76):
            a.add(framed(lathe([(.2, y - .07), (.2, y + .07)], 6).translate((s * .6, 0, 1.3)), tilt), 'bolt')
        a.add(framed(sweep([(s * .4, .1, 1.32), (s * 1.1, .1, 1.36), (s * 1.7, .1, 1.12), (s * 2.05, .1, .55)], [.2, .21, .17, .13], 11, 6), tilt), 'wood')
        for t in ((s * 1.0, .1, 1.37), (s * 1.5, .1, 1.24)):
            a.add(framed(ball(t, (.13, .25, .25), 10), tilt), 'band')
        for k in range(3):
            a.add(framed(ball((s * (1.96 + k * .04), .1, .72 - k * .09), (.17, .17, .07), 8), tilt), 'rope')
        a.add(framed(rod((s * 2.0, .12, .58), (0, .5, -1.0), .055, 7), tilt), 'rope')
    a.add(framed(block((.56, .4, .36), (0, .46, -1.1), .06), tilt), 'iron')
    # The winding drum, its rope taken up; nobody left the bars in it.
    a.add(framed(rod((-.62, .18, -1.72), (.62, .18, -1.72), .2, 12), tilt), 'wood_dark')
    for x in (-.24, -.08, .08, .24):
        a.add(framed(torus(.21, .075, 0, 12, 6).rotate((0, 0, 90)).translate((x, .18, -1.72)), tilt), 'rope')
    for x in (-.6, .6):
        a.add(framed(post(.27, -.05, .05, sides=12).rotate((0, 0, 90)).translate((x, .18, -1.72)), tilt), 'band')
    a.add(framed(rod((0, .54, -1.0), (0, .54, 1.9), .12, 10), tilt), 'wood_light')
    a.add(framed(lathe([(.14, 0), (.14, .1), (.33, .16), (.03, .95)], 4).rotate((90, 0, 0)).translate((0, .54, 1.85)), tilt), 'steel')
    for turn in (0, 120, 240):
        fin = facade(outline([(0, -.36), (.3, -.5), (.34, .1), (0, .36)]), .06, -.03).rotate((90, 0, 0)).rotate((0, 0, turn + 90))
        a.add(framed(fin.translate((0, .54, -.55)), tilt), 'cloth_red')
    return a.build()


# Where the stove's fire and pipe mouth are, for its light and smoke.
STOVE_PIPE = (0, 3.62, -.42)


def pot_stove():
    """A fat-bellied guardroom stove (3.6 m tall): a clay dome with bare brick showing, on a round flagged hearth, a
    glowing barred door, a crooked riveted pipe and split logs stacked at its side."""
    a, rng = Assembly(), random('pot_stove')
    a.add(lathe([(1.12, 0), (1.12, .16), (1.04, .22)], 10), 'stone_dark')
    for d in around(3, np.pi / 6):
        a.add(sweep([tuple(d * .55 + (0, .5, 0)), tuple(d * .8 + (0, .36, 0)), tuple(d * .82 + (0, .2, 0))], [.12, .12, .16], 7, 8), 'iron')
    a.add(lathe([(.55, .34), (.82, .5), (.94, .84), (.93, 1.16), (.78, 1.52), (.5, 1.82), (.3, 1.94)], 20), 'clay')
    for y, r in ((.5, .8), (1.38, .85)):
        hoop(a, r, y, .15, 8, sides=20)
    for t, y, r in ((-60, .8, .92), (-46, .95, .93), (52, 1.08, .93), (66, .92, .93), (60, .76, .9), (-52, 1.68, .62), (30, 1.72, .59)):
        s, c = np.sin(np.radians(t)), np.cos(np.radians(t))
        a.add(block((.32, .17, .16), (0, 0, 0), .035).rotate((-24 if y > 1.5 else 0, t, 0)).translate((s * r, y, c * r)), 'clay_dark')
    b = part(a)
    b.add(facade(outline([(-.46, .56), (.46, .56), (.46, .98), *kit.spline([(.46, .98), (.3, 1.22), (0, 1.32), (-.3, 1.22), (-.46, .98)], 8)[1:]]), .5, .62), 'iron')
    b.cut(facade(outline([(-.32, .68), (.32, .68), (.32, .96), (.2, 1.13), (0, 1.19), (-.2, 1.13), (-.32, .96)]), .5, .98), 'lantern_glow')
    a.join(b.build_solid())
    for x in (-.18, 0, .18):
        a.add(rod((x, .62, 1.1), (x, 1.2, 1.1), .045, 7), 'iron_dark')
    for y in (.72, 1.0):
        a.add(framed(post(.075, -.1, .1, sides=8), ((0, 0, 0), (-.5, y, 1.08))), 'band')
    for x, y in ((-.4, .6), (.4, .6), (.4, 1.0), (0, 1.27)):
        a.add(rivet((x, y, 1.12), .05), 'bolt')
    a.add(lathe([(.36, 1.86), (.36, 1.98), (.26, 2.06)], 14), 'iron')
    x, y, z = STOVE_PIPE
    a.add(sweep([(0, 1.95, 0), (0, 2.45, 0), (0, 2.75, -.12), (0, 2.95, -.36), (0, 3.2, z), (0, y - .06, z)], [.21], 14, 12), 'iron')
    for yy, zz in ((2.36, 0), (3.22, z)):
        hoop(a, .21, yy, .13, 4, sides=12, z=zz)
    a.add(torus(.21, .055, y - .06, 12, 6).translate((0, 0, z)), 'iron_dark')
    for k, (lx, ly) in enumerate(((1.28, .17), (1.6, .17), (1.44, .43))):
        log(a, rng, .95, .17, ((90, 0, 0), (lx, ly, -.35)))
    a.add(block((.9, .1, .9), (1.4, .02, .1), .03), 'wood_dark')
    return a.build()


def sandbags():
    """A chest-high breastwork of plump sandbags (3 m wide), laid like bricks, seams stitched, ears tied."""
    a, rng = Assembly(), random('sandbags')
    for row, count in enumerate((4, 3, 2)):
        for k in range(count):
            b = part(a)
            b.add(cushion((.86, .42, .66), (0, 0, 0), .75), 'linen')
            for s in (-1, 1):
                b.add(mf.Manifold.batch_hull([ball((s * .36, .02, 0), (.06, .1, .16), 8), block((.05, .17, .3), (s * .49, .03, 0), .015)]), 'linen')
                b.add(torus(.1, .035, 0, 9, 5).rotate((0, 0, 90)).scale((1, .8, 1.35)).translate((s * .41, .02, 0)), 'rope')
            for z in (-.17, -.06, .05, .16):
                b.add(block((.15, .04, .035), (0, .205, z), .01).rotate((0, 14, 0)), 'leather')
            x = (k - (count - 1) / 2) * .74
            a.join(b.build_solid().rotate((0, rng.uniform(-8, 8), rng.uniform(-3, 3))).translate((x, .19 + row * .345, rng.uniform(-.04, .04))))
    return a.build()


# ---------------------------------------------------------------------------- the treasury

def treasure_scales():
    """The treasury's weighing scales (3.8 m wide, 3.8 m tall): an oak post in a studded iron foot, an arched iron beam
    and two gilt pans, one sunk under a heap of coins, the other holding ringed weights."""
    a, rng = Assembly(), random('treasure_scales')
    a.add(block((1.6, .24, 1.3), (0, .12, 0), .06), 'stone_dark')
    a.add(mf.Manifold.batch_hull([block((1.06, .1, .96), (0, .28, 0), .03), block((.62, .1, .62), (0, .78, 0), .03)]), 'iron')
    for x in (-.4, .4):
        for y in (.38, .62):
            a.add(ball((x * (1.05 - y * .3), y, .46 - (y - .28) * .3), (.055, .055, .05), 7), 'bolt')
    square_post(a, rng, .42, .7, 3.2, 0, 0)
    for y in (1.15, 2.4):
        a.add(block((.52, .16, .52), (0, y, 0), .035), 'band')
        a.add(rivet((0, y, .27), .06), 'bolt')
    a.add(block((.62, .62, .56), (0, 3.02, 0), .07), 'iron')
    a.add(framed(lathe([(.18, -.38), (.18, .38)], 6), [FACING, ((0, 0, 0), (0, 3.02, 0))]), 'bolt')
    board(a, rng, (.5, .3, .5), (0, 3.44, 0), 'wood', chips=1)
    pitch, half = 9, 1.42
    drop = np.sin(np.radians(pitch)) * half
    a.add(sweep([(-half, 2.92 + drop * -1, 0), (-.8, 3.16 - drop / 2, 0), (0, 3.02, 0), (.8, 3.16 + drop / 2, 0), (half, 2.92 + drop, 0)], [.13, .17, .22, .17, .13], 13, 8), 'iron')
    for s in (-1, 1):
        x, y = s * half, 2.92 + s * drop
        pan = y - 1.66
        a.add(block((.26, .3, .3), (x, y, 0), .05), 'wood')
        a.add(lathe([(.05, y - .3), (.13, y - .24), (.13, y - .1)], 10).translate((x, 0, 0)), 'iron')
        for d in around(4, np.pi / 4):
            a.add(rod((x, y - .22, 0), tuple(d * .56 + (x, pan + .06, 0)), .04, 6), 'iron')
            a.add(ball(tuple(d * .57 + (x, pan + .06, 0)), (.075, .075, .075), 8), 'trim')
        a.add(lathe([(.12, pan - .24), (.4, pan - .16), (.6, pan + .02), (.64, pan + .07), (.57, pan + .07), (.36, pan - .08)], 18).translate((x, 0, 0)), 'gold')
    left, right = 2.92 - drop - 1.66, 2.92 + drop - 1.66
    coin_heap(a, rng, (-half, left - .1, 0), .5, .42, 15)
    for dx, dz, r, h in ((-.14, .02, .27, .32), (.27, .12, .16, .24)):
        b = part(a)
        b.add(lathe([(r, 0), (r, h * .75), (r * .7, h), (r * .3, h + .02)], 12), 'iron_dark')
        b.add(loop((0, h + .08, 0), (r * .45, r * .45), .05, 10), 'iron')
        a.join(b.build_solid().translate((half + dx, right - .12, dz)))
    coin_stack(a, rng, -.6, .24, .42, 3)
    return a.build()


def gold_shelf():
    """An iron-strapped oak rack bowed under gold bars (2.7 m wide), a sack and loose coins at its foot."""
    a, rng = Assembly(), random('gold_shelf')
    for x in (-1.22, 1.22):
        for z in (-.38, .38):
            square_post(a, rng, .27, 0, 2.56, x, z, cap=.05)
            for y in (.44, 1.24, 2.04):
                a.add(block((.34, .2, .34), (x, y, z), .035), 'band')
                a.add(rivet((x, y, z + (.18 if z > 0 else -.18)), .05), 'bolt')
        board(a, rng, (.2, .2, .7), (x, 2.36, 0), 'wood_dark', chips=1)
    b = part(a)
    b.add(mf.Manifold.batch_hull([block((.38, .05, .8), (0, .025, 0), .015), block((.24, .05, .62), (0, .2, 0), .015)]), 'gold')
    b.cut(mf.Manifold.batch_hull([block((.12, .01, .4), (0, .195, 0), .002), block((.17, .02, .46), (0, .24, 0), .002)]), 'gold')
    ingot = b.build_solid()
    c = part(a)
    c.add(mf.Manifold.batch_hull([block((.38, .05, .8), (0, .025, 0), .015), block((.24, .05, .62), (0, .2, 0), .015)]), 'gold')
    plain = c.build_solid()
    for y in (.44, 1.24, 2.04):
        planks(a, rng, 2.6, .94, .2, ((0, 0, 0), (0, y, 0)), count=3)
        for row, count in enumerate((5, 4) if y < 2 else (4, 3)):
            for k in range(count):
                x = (k - (count - 1) / 2) * .42 + rng.uniform(-.015, .015)
                a.join((ingot if row else plain).rotate((0, rng.uniform(-4, 4), 0)).translate((x, y + .09 + row * .215, .06)))
    tied_sack(a, (.62, .02, .42), .72, turn=20)
    a.add(block((1.1, .05, .5), (.35, .005, .45), .015), 'linen')
    for x, z in ((.0, .5), (-.12, .38), (.16, .62)):
        a.add(coin((x, .045, z), .14, (rng.uniform(-8, 8), 0, rng.uniform(-8, 8))), 'trim')
    a.add(block((2.3, .12, .14), (0, .06, .3), .02), 'wood_dark')
    return a.build()


# ---------------------------------------------------------------------------- the alchemist

# The still's glass flask (added by the game as real glass) and where its brew's surface lies.
FLASK = (-.8, 1.62, 0)
FLASK_RADIUS = 1.12
BREW_LEVEL = 1.74


def great_still():
    """The great still (4.4 m wide, 4.6 m tall): a round flask of glowing brew cradled over embers in an iron tripod, a
    copper head whose neck loops twice on its way into a riveted condenser, a bottle catching the drops. The flask's glass
    is the game's."""
    a = Assembly()
    cx, cy, _ = FLASK
    a.add(lathe([(.92, 0), (.98, .12), (.98, .34), (.86, .4)], 10).translate((cx, 0, 0)), 'iron_dark')
    b = part(a)
    b.add(post(.88, .3, .44, sides=14), 'coal')
    for k, d in enumerate([*around(9), *around(5, .3)]):
        r = .66 if k < 9 else .32
        b.add(ball(tuple(d * r + (0, .45, 0)), (.17, .12, .16), 8), 'lantern_glow' if k % 3 else 'coal')
    a.join(b.build_solid().translate((cx, 0, 0)))
    for d in around(4, np.pi / 4):
        c = np.array([cx, 0, 0])
        a.add(sweep([tuple(d * .98 + c + (0, 1.02, 0)), tuple(d * 1.26 + c + (0, .8, 0)), tuple(d * 1.3 + c + (0, .4, 0)), tuple(d * 1.36 + c + (0, .1, 0))], [.14, .15, .14, .17], 9, 8), 'iron')
        a.add(ball(tuple(d * 1.4 + c + (0, .09, 0)), (.24, .11, .24), 10), 'iron')
        a.add(rod(tuple(d * .9 + c + (0, .25, 0)), tuple(d * 1.3 + c + (0, .3, 0)), .07, 7), 'iron')
    a.add(ring(.86, 1.14, .94, 1.16, 20).translate((cx, 0, 0)), 'iron')
    for d in around(8):
        a.add(ball(tuple(d * 1.14 + (cx, 1.05, 0)), (.08, .08, .08), 8), 'bolt')
    # The brew, just inside the glass, its surface flat and frothing.
    a.add(ball((cx, cy, 0), (FLASK_RADIUS - .06,) * 3, 24).trim_by_plane((0, -1, 0), -BREW_LEVEL), 'liquid')
    for dx, dz, r in ((.35, .4, .17), (-.3, .55, .13), (.6, -.1, .12), (-.55, .1, .19), (.05, .72, .1), (0, -.5, .16)):
        a.add(ball((cx + dx, BREW_LEVEL, dz), (r, r * .8, r), 10), 'liquid')
    neck = cy + FLASK_RADIUS - .1
    a.add(post(.13, 1.5, neck + .2, cx, 0, 8), 'copper')
    a.add(lathe([(.52, neck - .1), (.52, neck + .06), (.4, neck + .12), (.42, neck + .26), (.6, neck + .5), (.56, neck + .78), (.32, neck + .98), (.22, neck + 1.1)], 20).translate((cx, 0, 0)), 'copper')
    a.add(torus(.52, .07, neck - .02, 20, 7).translate((cx, 0, 0)), 'copper')
    for d in around(8, .2):
        a.add(ball(tuple(d * .57 + (cx, neck + .46, 0)), (.05, .05, .05), 6), 'bolt')
    top = neck + 1.05
    x = cx + 2.56
    # Two full turns of the neck, drifting toward the condenser.
    turns = [(cx + .95 + s * .42 + np.sin(2 * np.pi * s * 2) * .4, top + .12 + np.cos(2 * np.pi * s * 2) * .4, .1 + s * .24) for s in np.linspace(0, 1, 13)]
    a.add(sweep([(cx, top - .1, 0), (cx + .06, top + .3, 0), (cx + .42, top + .56, .04), *turns, (cx + 1.8, top + .46, .2), (cx + 2.3, top + .1, .1), (x, top - .5, 0), (x, 2.1, 0)], [.2, .17, .15, .14, .13], 58, 9), 'copper')
    a.add(lathe([(.34, .72), (.52, .8), (.54, 1.4), (.6, 1.44), (.6, 1.56), (.5, 1.62), (.42, 1.86), (.2, 2.04), (.2, 2.22)], 18).translate((x, 0, 0)), 'copper')
    hoop(a, .53, 1.06, .13, 6, 'band', 18, .06, x)
    for d in around(3, np.pi / 2 + .5):
        a.add(sweep([tuple(d * .4 + (x, .85, 0)), tuple(d * .56 + (x, .5, 0)), tuple(d * .64 + (x, .1, 0))], [.1, .1, .13], 7, 8), 'iron')
    a.add(sweep([(x + .1, .95, .45), (x + .14, .95, .78), (x + .14, .78, .86)], [.09, .08, .09], 7, 8), 'copper')
    a.add(lathe([(.22, 0), (.27, .1), (.24, .26), (.1, .42), (.1, .56), (.14, .6)], 14).translate((x + .14, 0, .88)), 'glaze')
    a.add(rod((x + .14, .3, .88), (x + .14, .82, .87), .045, 6), 'copper')
    a.add(block((.24, .07, 1.0), (x + .1, .035, .45), .02), 'iron')
    return a.build()


def ceiling_crocodile():
    """A stuffed crocodile (3.8 m long) slung from the ceiling on two ropes, as every alchemist keeps one: a big snaggled
    head, goggling glass eyes, two rows of scutes and a stitched belly."""
    a = Assembly()
    y = 3.75
    body = [(-1.95, y + .5, .42), (-1.5, y + .22, .3), (-1.05, y + .06, .1), (-.5, y, 0), (.1, y, 0), (.55, y + .06, 0)]
    a.add(sweep(body, [.04, .14, .25, .42, .44, .34], 18, 14), 'hide')
    a.add(sweep([(p[0], p[1] - .13, p[2]) for p in body[2:]], [.16, .34, .36, .26], 12, 12).scale((1, 1, .92)), 'linen')
    head = y + .2
    a.add(mf.Manifold.batch_hull([ball((.72, head, 0), (.36, .3, .38), 14), ball((1.2, head + .02, 0), (.2, .14, .26), 12), ball((1.72, head + .04, 0), (.17, .13, .23), 12)]), 'hide')
    a.add(mf.Manifold.batch_hull([ball((.66, head - .22, 0), (.3, .17, .33), 12), ball((1.62, head - .4, 0), (.16, .08, .2), 12)]), 'hide')
    a.add(mf.Manifold.batch_hull([ball((.8, head - .15, 0), (.2, .1, .27), 10), ball((1.6, head - .33, 0), (.12, .05, .15), 10)]), 'cloth_red')
    for k in range(5):
        for s in (-1, 1):
            at = 1.02 + k * .16
            spike((at, head + .0, s * (.27 - k * .015)), (at, head - .2, s * (.25 - k * .015)), .055, 'bone', a)
            if k % 2:
                spike((at - .04, head - .34 - k * .015, s * .2), (at - .04, head - .16, s * .22), .045, 'bone', a)
    for s in (-1, 1):
        a.add(ball((.78, head + .28, s * .2), (.2, .2, .17), 12), 'hide')
        a.add(ball((.86, head + .34, s * .24), (.15, .155, .14), 12), 'wax')
        a.add(ball((.95, head + .36, s * .3), (.075, .085, .075), 8), 'socket')
        a.add(ball((1.76, head + .15, s * .1), (.08, .07, .07), 8), 'hide')
        for x, lean in ((-.62, -.12), (.28, .14)):
            a.add(sweep([(x, y - .12, s * .3), (x + lean * .4, y - .26, s * .56), (x + lean, y - .5, s * .6)], [.17, .15, .11], 8, 9), 'hide')
            for t in (-1, 0, 1):
                a.add(ball((x + lean + .06, y - .52, s * .6 + t * .07), (.13, .08, .055), 7), 'hide')
    for x, py, r, z in ((-1.32, .16, .16, .22), (-1.08, .08, .23, .12), (-.84, .04, .32, .05), (-.58, .01, .4, 0), (-.3, 0, .43, 0), (-.02, 0, .44, 0), (.24, .01, .42, 0)):
        for s in (-1, 1):
            lift = np.sqrt(max(0, r * r - (.13 * min(1, r * 3)) ** 2))
            spike((x, y + py + lift - .08, z + s * .13 * min(1, r * 3)), (x - .05, y + py + lift + .14, z + s * .15 * min(1, r * 3)), .1, 'hide', a)
    for x in (-.42, -.22, -.02, .18):
        a.add(sweep([(x - .04, y - .47, -.09), (x, y - .52, 0), (x + .04, y - .47, .09)], [.028], 5, 6), 'leather')
    hook = CHAIN_FOOT - .46
    for x, r in ((-.8, .34), (.44, .4)):
        for k in (-1, 0, 1):
            a.add(torus(r, .05, 0, 16, 6).rotate((0, 0, 90)).translate((x + k * .085, y + .02, 0)), 'rope')
        a.add(rod((x, y + r - .02, 0), (0, hook, 0), .06, 8), 'rope')
        a.add(ball((x, y + r + .06, 0), (.12, .1, .11), 9), 'rope')
    a.add(ball((0, hook - .02, 0), (.15, .13, .13), 10), 'rope')
    a.add(lathe([(.12, hook - .04), (.18, hook + .06), (.11, hook + .24)], 10), 'iron')
    eye(a, CHAIN_FOOT - .1)
    return a.build()


def jar_shelf():
    """A specimen shelf (2.6 m wide): two deep rows of corked jars and flasks with tied paper tags, glowing brews among
    them, a skull and heavy books on top."""
    a, rng = Assembly(), random('jar_shelf')
    for x in (-1.2, 1.2):
        board(a, rng, (.24, 2.6, .92), (x, 1.3, 0), 'wood', chips=2, wobble=.2)
        a.add(block((.36, .26, 1.0), (x, .13, .01), .05), 'wood_dark')
    planks(a, rng, 2.3, 2.3, .1, ((90, 0, 0), (0, 1.4, -.38)), count=5, slot='wood_dark')
    for y in (.32, 1.42):
        board(a, rng, (2.4, .2, .9), (0, y, 0), 'wood', chips=1, wobble=.2)
    board(a, rng, (2.84, .24, 1.08), (0, 2.62, .02), 'wood', chips=2, wobble=.2)
    shapes = {
        'jar': [(.25, 0), (.3, .06), (.3, .46), (.22, .56), (.2, .62)],
        'squat': [(.24, 0), (.33, .1), (.33, .28), (.2, .4), (.18, .46)],
        'flask': [(.26, 0), (.33, .12), (.3, .28), (.12, .46), (.11, .66)],
        'tall': [(.19, 0), (.22, .05), (.22, .62), (.15, .72), (.14, .78)],
    }
    row_goods = ((.41, (('squat', 'clay'), ('jar', 'liquid'), ('tall', 'lavender'), ('flask', 'glaze'))),
                 (1.51, (('flask', 'liquid'), ('tall', 'cloth_red'), ('jar', 'glaze'), ('squat', 'liquid'))))
    for y, goods in row_goods:
        for k, (kind, slot) in enumerate(goods):
            x, z = (k - 1.5) * .56, .1 + .05 * (k % 2)
            profile = shapes[kind]
            r, h = profile[-1]
            a.add(lathe(profile, 14).translate((x, y, z)), slot)
            a.add(torus(r, .035, y + h - .02, 12, 6).translate((x, 0, z)), 'glaze_light')
            a.add(lathe([(r * .82, h - .04), (r * .92, h + .1), (r * .8, h + .13)], 10).translate((x, y, z)), 'wood_light')
            if k % 2 == 0:
                a.add(torus(r + .02, .025, y + h - .09, 10, 5).translate((x, 0, z)), 'rope')
                wide = max(p[0] for p in profile)
                a.add(rod((x + .04, y + h - .09, z + r), (x + .05, y + h - .22, z + wide + .02), .02, 5), 'rope')
                a.add(block((.18, .15, .05), (x + .05, y + h - .3, z + wide), .015).rotate((0, 0, 0)), 'parchment')
    skull(a, .72, .08, -18, 2.66, size=1.45)
    for turn, y, slot, w in ((9, 2.8, 'cloth_green', .86), (-6, 2.98, 'cloth_red', .78), (14, 3.16, 'cloth_blue', .66)):
        b = part(a)
        b.add(block((w, .2, .6), (0, 0, 0), .035), slot)
        b.cut(block((w - .08, .13, .6), (.1, 0, .08), .01), 'parchment')
        b.add(block((w - .1, .14, .54), (.03, 0, 0), .01), 'parchment')
        a.join(b.build_solid().rotate((0, turn, 0)).translate((-.52, y, .02)))
    return a.build()


def giant_mortar():
    """A stone mortar as wide as the hero is tall: a footed, lipped bowl with a carved band, a clubbed pestle leaning in
    green powder."""
    a = Assembly()
    b = part(a)
    b.add(lathe([(.66, 0), (.72, .08), (.7, .2), (.46, .32), (.44, .42), (.72, .62), (.96, .96), (1.03, 1.3)], 24), 'stone')
    b.add(torus(1.0, .13, 1.3, 24, 8), 'stone')
    b.add(torus(.95, .07, .98, 24, 6), 'stone')
    b.add(mf.Manifold.batch_hull([ball((0, 1.3, 1.0), (.24, .13, .12), 10), ball((0, 1.3, 1.26), (.12, .08, .08), 10)]), 'stone')
    b.cut(ball((0, 1.52, 0), (.88, .86, .88), 22), 'stone_cut')
    b.cut(ball((0, 1.44, 1.12), (.12, .13, .3), 10), 'stone_cut')
    a.join(b.build_solid())
    a.add(ball((0, .86, 0), (.68, .3, .68), 14), 'herb')
    for x, z, t in ((.3, .3, 20), (-.32, .16, 80), (-.05, -.36, 140), (.05, .44, 200)):
        a.add(ball((0, 0, 0), (.2, .05, .09), 8).rotate((8, t, 12)).translate((x, 1.1, z)), 'leaf')
    a.add(sweep([(-.16, .98, .06), (0, 1.22, .0), (.24, 1.6, -.1), (.62, 2.2, -.24), (.76, 2.42, -.3)], [.3, .24, .16, .15, .23], 14, 12), 'stone_dark')
    a.add(ball((.8, 2.48, -.31), (.25, .23, .25), 12), 'stone_dark')
    return a.build()


# The vat's froth, for its fumes.
VAT_LEVEL = 1.62


def brew_vat():
    """A bubbling vat (2.4 m across): faceted staves in studded hoops, a glowing brew frothing over its lip in fat runs, a
    paddle left in it."""
    a, rng = Assembly(), random('brew_vat')
    b = part(a)
    b.add(lathe([(.92, 0), (1.06, .4), (1.12, .9), (1.06, 1.4), (.98, 1.76)], 12), 'wood')
    for y, r in ((.24, 1.0), (.9, 1.12), (1.5, 1.04)):
        hoop(b, r, y, .2, 12, sides=12, thickness=.08)
    b.cut(post(.86, 1.36, 2.2, sides=12), 'wood_dark')
    a.join(b.build_solid())
    a.add(post(.88, 1.3, VAT_LEVEL - .06, sides=16), 'liquid')
    for x, z, r in ((.2, .32, .3), (-.38, .1, .36), (.12, -.38, .27), (.55, -.12, .2), (-.12, .62, .2), (-.55, -.32, .18), (.5, .5, .16), (.66, .14, .12)):
        a.add(ball((x, VAT_LEVEL - .06, z), (r, r * .85, r), 14), 'liquid')
    for angle, length in ((62, .75), (92, .42)):
        c, s = np.cos(np.radians(angle)), np.sin(np.radians(angle))
        a.add(sweep([(c * .72, 1.6, s * .72), (c * .95, 1.84, s * .95), (c * 1.14, 1.66, s * 1.14), (c * 1.17, 1.6 - length * .6, s * 1.17), (c * 1.16, 1.6 - length, s * 1.16)], [.17, .18, .15, .11, .14], 13, 10), 'liquid')
    lean = [((-62, 24, 0), (-.42, 1.95, -.36))]
    board(a, rng, (.17, .17, 2.0), (0, 0, 0), 'wood_light', lean, 1)
    return a.build()


KINDS = {
    'lord_seat': lord_seat, 'keg_rack': keg_rack, 'golden_knight': golden_knight, 'plinth_knight': plinth_knight,
    'ballista': ballista, 'pot_stove': pot_stove, 'sandbags': sandbags, 'treasure_scales': treasure_scales,
    'gold_shelf': gold_shelf, 'great_still': great_still, 'ceiling_crocodile': ceiling_crocodile, 'jar_shelf': jar_shelf,
    'giant_mortar': giant_mortar, 'brew_vat': brew_vat,
}
