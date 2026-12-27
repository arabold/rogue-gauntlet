"""Torture chamber set pieces for the Prison: iron maidens, racks and wheels, a branding forge and a pendulum.

Each chamber is staged around one oversized machine, so these are drawn the way the pack draws characters: big heads,
big wheels, big locks and few details, far heavier than the real thing beside the 2.2 m hero. Floor props stand on
y = 0 facing +Z; back-to-wall props stay behind their own depth, wall props hang with a flat back on z = 0. None carries a
lever, crank or hand wheel: this is scenery, and a handle would promise the player something to pull.
"""

import numpy as np
import manifold3d as mf
from items.solid import Assembly, lathe, loop
from items.furnishing_kit import (FACING, around, ball, bend, block, board, chain, cushion, disc, facade, framed, outline,
                                  padlock, part, planks, post, random, rect, ring, rivet, rod, spike, square_post, star, stones,
                                  strut, torus, wheel)

GOWN = 'rock@iron_cast'  # the maiden's gown, a shade lighter than cast iron so she stands out in a dark room


def _gear(radius, thickness, teeth=10):
    """A chunky cogwheel around local Y with square teeth."""
    blank = mf.CrossSection([np.column_stack([np.cos(t := np.linspace(0, 2 * np.pi, 20, endpoint=False)), np.sin(t)]) * radius * .84])
    for k in range(teeth):
        blank = blank + rect(radius * .34, radius * .3, (radius * .85, 0)).rotate(360 * k / teeth)
    return mf.Manifold.extrude(blank, thickness).translate((0, 0, -thickness / 2)).rotate((-90, 0, 0))


def _strap(a, x, top, width, thick=.07):
    """A broad leather strap across a table (along Z) at x with a big square buckle on it."""
    a.add(block((.26, thick, width + .06), (x, top + thick / 2 - .015, 0), .025), 'leather')
    for s in (-1, 1):
        a.add(block((.26, .3, .07), (x, top - .11, s * (width / 2 + .02)), .025), 'leather')
    a.add(loop((0, 0, 0), (.24, .2), .07, 4, .09, .5).rotate((90, 0, 0)).translate((x, top + thick + .01, width * .2)), 'band')


# ---------------------------------------------------------------------------- the iron ladies

MAIDEN = [(.9, .16), (1.0, .55), (1.0, 1.05), (.9, 1.55), (.66, 2.0)]


def _maiden_radius(y):
    return float(np.interp(y, [p[1] for p in MAIDEN], [p[0] for p in MAIDEN]))


def _maiden_head(a, y):
    """The lady's oversized serene face in a braid and an iron bonnet, its middle at height y."""
    # The bonnet is a flared shell behind the face, the braid a rope of beads in front of its rim.
    a.add(ball((0, y + .04, -.12), (.68, .74, .56), 14), GOWN)
    a.add(ring(.58, .78, -.1, .1, 16).rotate((90, 0, 0)).scale((1, 1.08, 1)).translate((0, y + .06, .12)), 'band')
    a.add(ball((0, y, .2), (.54, .61, .5), 20), 'band')
    for k in range(15):
        t = np.radians(-38 + k * (256 / 14))
        a.add(ball((np.cos(t) * .56, y + .03 + np.sin(t) * .62, .32), (.13, .13, .13), 8), 'iron')
    for s in (-1, 1):
        # Closed eyes: one fat downturned lash each, under a high, calm brow.
        a.add(bend([(s * .07, y - .0, .665), (s * .15, y - .07, .665), (s * .27, y - .08, .62), (s * .38, y - .01, .55)],
                   [.034, .044, .044, .03], 6), 'iron_dark')
        a.add(bend([(s * .09, y + .2, .665), (s * .22, y + .27, .61), (s * .36, y + .2, .53)], [.024, .034, .02], 6), 'iron')
    a.add(bend([(0, y + .06, .68), (0, y - .08, .73), (0, y - .13, .68)], [.035, .06, .045], 8), 'band')
    a.add(ball((0, y - .31, .62), (.13, .055, .07), 10), 'iron_dark')


def iron_maiden(open=False):
    """An iron maiden (3.9 m tall, 2.2 m across): a riveted iron bell of a gown under a studded collar, and on it a lady's
    face as big as the hero's whole head and shoulders, eyes shut. With `open` both doors of the gown stand wide on the
    spikes inside."""
    a = Assembly()
    a.add(lathe([(1.12, 0), (1.12, .14), (1.02, .22)], 12), 'iron_dark')
    gown = a.label(lathe([(.88, .1), *MAIDEN[1:], (.5, 2.2)], 12), GOWN)
    rims = (.62, 1.22)
    for y in rims:
        r = _maiden_radius(y)
        gown = gown + a.label(ring(r - .1, r + .05, y - .09, y + .09, 12), 'band')
    doors = []
    if open:
        hollow = lathe([(.76, .3), (.86, .6), (.86, 1.05), (.76, 1.55), (.66, 1.72)], 12)
        gap = mf.Manifold.extrude(outline([(-.84, .5), (-.84, 2), (.84, 2), (.84, .5)]), 1.36).rotate((90, 0, 0)).translate((0, 1.68, 0))
        leaf = (gown - a.label(hollow, 'iron_dark')) ^ a.label(gap, 'iron_dark')
        gown = gown - a.label(hollow, 'socket') - a.label(gap, 'iron_dark')
        for s in (-1, 1):
            half = leaf ^ a.label(block((2, 4, 4), (s * 1.0, 1, 0), 0), 'iron_dark')
            spikes = part(a)
            for y in (.6, 1.0, 1.4):
                for turn in (18, 40):
                    d = np.array([s * np.sin(np.radians(turn)), 0, np.cos(np.radians(turn))])
                    r = _maiden_radius(y) - .16
                    spike(d * r + (0, y, 0), d * (r - .34) + (0, y, 0), .11, 'steel', spikes)
            # Each door turns on its hinge at the gown's side.
            hinge = np.array([s * .84, 0, .56])
            half = (half + spikes.build_solid()).translate(tuple(-hinge)).rotate((0, s * 118, 0)).translate(tuple(hinge))
            doors.append(half)
    a.join(gown)
    for half in doors:
        a.join(half)
    if open:
        for d in around(7, np.pi * 1.06)[:]:
            if d[2] > .2:
                continue
            for y in (.62, 1.02, 1.42):
                r = _maiden_radius(y) - .12
                spike(d * r + (0, y, 0), d * (r - .36) + (0, y, 0), .11, 'steel', a)
    for s in (-1, 1):
        for y in (.5, .95, 1.4):
            r = .84 if open else .9
            a.add(rod((s * r, y - .13, .56 if open else .42), (s * r, y + .13, .56 if open else .42), .1, 8), 'band')
    if not open:
        a.cut(block((.05, 1.5, .1), (0, .98, 1.0), .01), 'iron_dark')
        padlock(a, 0, 1.18, 1.08, .8)
    # Rivets round the rims, clear of an open front.
    for y in rims:
        for d in around(12, np.pi / 12):
            if open and d[2] > .45:
                continue
            a.add(rivet(tuple(d * (_maiden_radius(y) + .035) + (0, y, 0)), .065, tuple(np.sign(np.round(d)) * (np.abs(d) > .7))), 'bolt')
    # The studded collar the head sits in.
    a.add(lathe([(.99, 1.72), (1.02, 1.8), (.56, 2.2), (.4, 2.4), (.4, 1.72)], 12), GOWN)
    a.add(torus(1.0, .07, 1.77, 12, 6), 'band')
    for d in around(12, np.pi / 12):
        a.add(ball(tuple(d * .86 + (0, 1.94, 0)), (.075, .075, .075), 7), 'bolt')
    _maiden_head(a, 2.98)
    return a.build()


# ---------------------------------------------------------------------------- racks and wheels

def torture_rack():
    """A stretching rack (4.3 x 2.4 m): a massive plank bed on stump legs between two rope rollers, each turned by a pair
    of iron-shod wheels as tall as the bed is high, iron cuffs on ropes at both ends."""
    a, rng = Assembly(), random('torture_rack')
    top, axle, end = 1.0, .98, 1.72
    for x in (-1.15, 1.15):
        for z in (-.6, .6):
            square_post(a, rng, .34, 0, top - .1, x, z)
        board(a, rng, (.26, .26, 1.3), (x, .34, 0), 'wood_dark', chips=1)
    for z in (-.68, .68):
        board(a, rng, (4.0, .4, .28), (0, top - .16, z), 'wood_dark', chips=2)
    planks(a, rng, 1.4, 2.6, .2, ((0, 90, 0), (0, 0, 0)), count=6, y=top - .02)
    for s in (-1, 1):
        x = s * end
        a.add(rod((x, axle, -1.1), (x, axle, 1.1), .13, 8), 'iron')
        a.add(rod((x, axle, -.6), (x, axle, .6), .24, 12), 'wood_light')
        # Fat coils of rope, heaped higher in the middle.
        for z, r in ((-.34, .3), (-.17, .35), (0, .37), (.17, .35), (.34, .3)):
            a.add(torus(r, .1, 0, 14, 7).rotate((90, 0, 0)).translate((x, axle, z)), 'rope')
        for z in (-1.02, 1.02):
            wheel(a, .72, .24, [FACING if z > 0 else ((-90, 0, 0), (0, 0, 0)), ((0, 0, 20 * s), (x, axle, z))], 6)
        for z in (-.36, .36):
            cuff = s * .86
            a.add(bend([(x, axle + .32, z * .5), (s * 1.32, top + .22, z * .8), (cuff + s * .16, top + .15, z)], [.075] * 3, 6), 'rope')
            a.add(loop((0, 0, 0), (.22, .22), .09, 10, .14).rotate((90, 0, 0)).translate((cuff - s * .04, top + .13, z)), 'band')
    return a.build()


def breaking_wheel():
    """A breaking wheel (2.9 m tall): a cartwheel taller than the hero, tilted back on a braced timber stand, with
    leather straps buckled round its rim."""
    a, rng = Assembly(), random('breaking_wheel')
    for s in (-1, 1):
        board(a, rng, (.34, .3, 1.7), (s * .72, .15, -.1), 'wood_dark', chips=2)
        strut(a, rng, (s * .72, .2, -.75), (s * .4, 1.72, -.42), .28)
        strut(a, rng, (s * .72, .2, .5), (s * .5, 1.05, -.32), .22)
    board(a, rng, (1.7, .26, .3), (0, .3, -.55), 'wood_dark', chips=1)
    board(a, rng, (1.25, .36, .34), (0, 1.6, -.42), 'wood', chips=1)
    frame = [FACING, ((-14, 0, 0), (0, 1.62, .02))]
    a.add(framed(rod((0, -.5, 0), (0, .1, 0), .16, 8), frame), 'iron')
    wheel(a, 1.22, .3, frame, 8, hub=.26, sides=20)
    for turn in (38, 142, 218, 322):
        t = np.radians(turn)
        strap = block((.36, .42, .22), (1.12, 0, 0), .05).rotate((0, -turn, 0))
        a.add(framed(strap, frame), 'leather')
        a.add(framed(loop((0, 0, 0), (.15, .13), .05, 4, .07, .5).rotate((90, 0, 0)).translate((np.cos(t) * 1.1, .22, np.sin(t) * 1.1)), frame), 'band')
    return a.build()


def treadwheel():
    """A punishment treadwheel (3.5 m tall, 1.7 m deep, back to the wall): an eight-sided drum of rough treads on an iron
    axle between two braced trestles."""
    a, rng = Assembly(), random('treadwheel')
    radius, hub, half = 1.5, 1.86, .42
    for z in (-1, 1):
        board(a, rng, (2.7, .28, .3), (0, .14, z * .78), 'wood_dark', chips=2)
        for s in (-1, 1):
            strut(a, rng, (s * 1.05, .2, z * .78), (s * .12, hub, z * .78), .26)
        a.add(block((.5, .44, .34), (0, hub, z * .78), .06), 'band')
        a.add(rivet((0, hub, z * .96), .12, (0, 0, z)), 'bolt')
    for s in (-1, 1):
        board(a, rng, (.3, .24, 1.7), (s * 1.18, .14, 0), 'wood_dark', chips=1)
    a.add(rod((0, hub, -.86), (0, hub, .86), .15, 8), 'iron')
    a.add(rod((0, hub, -.5), (0, hub, .5), .3, 8), 'band')
    for z in (-half, half):
        a.add(ring(radius - .24, radius, -.09, .09, 8).rotate((90, 0, 22.5)).translate((0, hub, z)), 'wood')
        for k in range(4):
            a.add(block((radius * 2 - .3, .17, .13), (0, 0, 0), .03).rotate((0, 0, 45 * k)).translate((0, hub, z)), 'wood')
    for k in range(16):
        # Two treads to each side of the drum.
        side = 45 * (k // 2) + 22.5
        shift = (-.29 if k % 2 else .29)
        board(a, rng, (.44, .13, half * 2 + .3), (shift, radius * np.cos(np.pi / 8) - .03, 0), 'wood_light' if k % 5 == 2 else 'wood',
              [((0, 0, side + 22.5), (0, hub, 0))], chips=1, wobble=1.5)
    return a.build()


def stocks():
    """A pillory (2.7 m wide, 2.6 m tall) of timbers as thick as the hero's arm is long: a split yoke with a head and two
    wrist holes, held shut by a gold padlock bigger than a head."""
    a, rng = Assembly(), random('stocks')
    seam, post_x = 1.55, 1.05
    for x in (-post_x, post_x):
        board(a, rng, (.42, .3, 1.6), (x, .15, 0), 'wood_dark', chips=2)
        square_post(a, rng, .36, .2, 2.45, x, 0, cap=.1)
        for z in (-1, 1):
            strut(a, rng, (x, .24, z * .68), (x, 1.05, z * .14), .22)
    for s in (-1, 1):
        board(a, rng, (1.9, .46, .26), (0, seam + s * .232, 0), 'wood', chips=2)
    for x, radius in ((0, .27), (-.6, .15), (.6, .15)):
        a.cut(rod((x, seam + .006, -.3), (x, seam + .006, .3), radius, 14), 'wood_light')
    a.cut(block((1.67, .03, .5), (0, seam + .004, 0), 0), 'wood_dark')
    for x in (-.86, .86):
        a.add(block((.18, .78, .34), (x, seam, 0), .03), 'band')
        for y in (seam - .26, seam + .26):
            a.add(rivet((x * 1.012, y, .163), .06), 'bolt')
    a.add(block((.24, .3, .12), (.33, seam - .1, .16), .03), 'iron')
    padlock(a, .33, seam - .1, .26, 1.15)
    return a.build()


def ball_and_chain():
    """A heap of three iron balls as big as heads, chained to open leg cuffs."""
    a = Assembly()
    for x, z, r in ((-.42, -.1, .46), (.4, -.22, .4), (.02, .42, .34)):
        a.add(ball((x, r - .03, z), (r, r, r), 14), 'iron')
        a.add(ring(r - .04, r + .035, -.07, .07, 14).rotate((20 * x, 0, 24 * z)).translate((x, r - .03, z)), 'band')
        a.add(loop((0, 0, 0), (.12, .12), .05, 10).rotate((0, 60 * z, 0)).translate((x, r * 2 + .02, z)), 'band')
    a.add(block((.7, .14, .5), (0, .1, 0), .03), 'iron_dark')
    for path, end in (([(.42, .1, .1), (.72, .07, .3), (.9, .07, .55)], (.98, .75)), ([(-.4, .1, .3), (-.72, .07, .5), (-.66, .07, .78)], (-.5, .95))):
        points = np.asarray(path)
        for k, t in enumerate(np.linspace(0, 1, 5)):
            p = (1 - t) ** 2 * points[0] + 2 * t * (1 - t) * points[1] + t ** 2 * points[2]
            a.add(loop((0, 0, 0), (.13, .09), .05, 10, .06).rotate((90 if k % 2 else 40, 0, 0)).rotate((0, -50 if end[0] > 0 else 60, 0)).translate(tuple(p)), 'iron')
        a.add(loop((0, 0, 0), (.24, .22), .08, 12, .14).rotate((90, 0, 0)).translate((end[0], .08, end[1])), 'band')
    return a.build(loose=True)


# ---------------------------------------------------------------------------- the iron ladies' company

def spiked_chair():
    """An interrogation chair (1.7 m wide, 2.7 m tall): a throne of rough timber studded with fat iron spikes, straps on
    its arms."""
    a, rng = Assembly(), random('spiked_chair')
    for x in (-.66, .66):
        square_post(a, rng, .3, 0, 2.5, x, -.55, cap=.08)
        square_post(a, rng, .3, 0, 1.36, x, .5)
        board(a, rng, (.36, .2, 1.4), (x, 1.42, .0), 'wood', chips=1)
        a.add(block((.44, .1, .24), (x, 1.5, .34), .03), 'leather')
        a.add(loop((0, 0, 0), (.14, .13), .05, 4, .07, .5).rotate((90, 0, 0)).translate((x, 1.56, .34)), 'band')
    planks(a, rng, 1.5, 1.2, .22, ((0, 0, 0), (0, .8, 0)), count=3, slot='wood_dark')
    for y in (1.2, 1.64, 2.08):
        board(a, rng, (1.3, .4, .2), (0, y, -.55), 'wood_dark', chips=1)
    board(a, rng, (1.3, .42, .2), (0, .42, .5), 'wood', chips=1)
    for x in (-.36, 0, .36):
        for y in (1.24, 1.64, 2.04):
            spike((x, y, -.48), (x, y, -.16), .085, 'steel', a)
        for z in (-.12, .28):
            spike((x, .88, z), (x, 1.16, z), .085, 'steel', a)
    return a.build()


def spike_barrel():
    """A squat barrel crammed with iron spits and spikes."""
    a, rng = Assembly(), random('spike_barrel')
    a.add(lathe([(.52, 0), (.64, .3), (.68, .62), (.63, .95), (.54, 1.2)], 12), 'wood')
    for k in range(12):
        t = np.radians(30 * k)
        a.cut(block((.05, 1.4, .03), (0, .6, 0), .004).rotate((0, 90 - 30 * k, 0)).translate((np.cos(t) * .685, 0, np.sin(t) * .685)), 'wood_dark')
    a.cut(post(.45, 1.0, 1.4, sides=12), 'socket')
    for y, r in ((.22, .635), (.95, .65)):
        a.add(ring(r - .1, r + .03, y - .08, y + .08, 12), 'band')
    for k in range(7):
        t, lean = 2 * np.pi * k / 7 + .3, rng.uniform(.16, .34)
        d = np.array([np.cos(t), 0, np.sin(t)])
        foot, tip = d * .2 + (0, .8, 0), d * (.2 + lean) + (0, rng.uniform(1.75, 2.25), 0)
        neck = foot + (tip - foot) * .8
        a.add(rod(tuple(foot), tuple(foot + (tip - foot) * .86), .06, 6), 'iron')
        spike(neck, tip, .13, 'steel', a)
    return a.build()


def _tongs(a, x, top, spread, z=.18, jaw=.2):
    """Oversized tongs hanging jaws up from their rivet: two crossed arms with curled jaws."""
    for s in (-1, 1):
        a.add(bend([(x + s * spread, top - 1.35, z), (x + s * .09, top - .5, z), (x - s * .02, top - .28, z), (x - s * jaw, top - .08, z),
                    (x - s * jaw * .95, top + .16, z), (x - s * .06, top + .3, z)], [.065, .07, .085, .085, .08, .05], 6), 'iron')
    a.add(rivet((x, top - .28, z + .08), .12), 'bolt')


def tool_wall():
    """A tool board for the wall (2.7 m wide): great tongs, a pair of shears and a hook-headed cleaver on wooden pegs."""
    a, rng = Assembly(), random('tool_wall')
    board(a, rng, (2.7, .34, .16), (0, 2.6, .08), 'wood', chips=2, wobble=0)
    for x in (-1.2, 1.2):
        a.add(rivet((x, 2.6, .16), .08), 'bolt')
    for x in (-.8, .1, .9):
        a.add(block((.4, .16, .4), (x, 2.5, .22), .03), 'wood_dark')
    _tongs(a, -.8, 2.78, .2)
    # Shears: two broad blades below the pivot, ring handles above.
    for s in (-1, 1):
        a.add(facade(outline([(.1 + s * .02, 2.5), (.1 + s * .3, 1.95), (.1 + s * .3, 1.6), (.1 + s * .06, 1.05), (.1 - s * .03, 1.9)]), .09, .2 + s * .03), 'steel')
        a.add(bend([(.1 - s * .02, 2.45, .24), (.1 + s * .16, 2.66, .24)], [.08, .07], 6), 'iron')
        a.add(loop((.1 + s * .22, 2.84, .24), (.2, .2), .08, 12), 'iron')
    a.add(rivet((.1, 2.44, .31), .11), 'bolt')
    a.add(rod((.9, 2.7, .24), (.9, 1.95, .24), .08, 8), 'wood_light')
    a.add(facade(outline([(.62, 1.98), (1.2, 1.98), (1.26, 1.3), (1.05, 1.14), (.72, 1.3)]), .1, .19), 'steel')
    a.add(block((.62, .14, .16), (.9, 1.98, .24), .03), 'band')
    a.cut(rod((1.08, 1.8, 0), (1.08, 1.8, .5), .07, 8), 'iron_dark')
    a.cut(block((5, 5, 1), (0, 2, -.5), 0), 'wood')
    return a.build()


# ---------------------------------------------------------------------------- the branding forge

def _brand(a, mark, x, y, z):
    """A branding iron's head at (x, y) facing +Z: a skull, a moon, a star or a horseshoe."""
    if mark == 'star':
        shape = star(5, .24, .11, (0, 0)) - star(5, .12, .05, (0, 0))
    elif mark == 'moon':
        shape = disc(.22) - disc(.19, (.09, .06))
    elif mark == 'shoe':
        shape = disc(.22) - disc(.12) - rect(.18, .3, (0, .17))
    else:
        shape = (disc(.21, (0, .05)) + rect(.22, .2, (0, -.14))) - disc(.06, (-.085, .04)) - disc(.06, (.085, .04)) - rect(.05, .1, (0, -.2))
    a.add(facade(shape, .12, 0).translate((x, y, z - .06)), 'band')


def branding_rack():
    """A rack of branding irons (3 m wide, 2.4 m tall): four long irons, each with its own great mark, standing in a
    notched trestle."""
    a, rng = Assembly(), random('branding_rack')
    for x in (-1.35, 1.35):
        board(a, rng, (.4, .26, 1.1), (x, .13, 0), 'wood_dark', chips=1)
        square_post(a, rng, .32, .2, 2.0, x, 0, cap=.08)
        strut(a, rng, (x, .22, .45), (x, .9, .1), .2)
    board(a, rng, (2.7, .28, .24), (0, 1.62, -.04), 'wood', chips=2)
    board(a, rng, (2.7, .24, .24), (0, .5, -.04), 'wood', chips=1)
    for x, mark in ((-.92, 'skull'), (-.3, 'moon'), (.32, 'shoe'), (.94, 'star')):
        board(a, rng, (.34, .18, .4), (x, 1.62, .16), 'wood_dark', chips=1)
        a.add(rod((x, .82, .24), (x, 1.92 if mark != 'star' else 2.02, .24), .06, 6), 'iron')
        a.add(rod((x, .36, .24), (x, .86, .24), .1, 8), 'wood_light')
        a.add(block((.12, .12, .3), (x, .55, .12), .02), 'iron_dark')
        _brand(a, mark, x, 2.12, .24)
    return a.build()


def fire_pit():
    """A branding pit (3 m across with its irons, 1 m tall): a wide iron bowl of coals on four lion feet, long-handled
    irons stuck in it. The lit scene adds the fire."""
    a, rng = Assembly(), random('fire_pit')
    a.add(lathe([(.5, .24), (.92, .36), (1.2, .66), (1.24, .9), (.001, .9)], 16), 'pot')
    a.add(torus(1.22, .11, .9, 16, 8), 'band')
    a.cut(lathe([(1.13, 1.3), (1.11, .88), (.85, .62), (.001, .6)], 16), 'pot_inner')
    for d in around(4, np.pi / 4):
        a.add(bend([tuple(d * .98 + (0, .62, 0)), tuple(d * 1.2 + (0, .42, 0)), tuple(d * 1.16 + (0, .14, 0))], [.2, .18, .15], 7), 'iron')
        a.add(ball(tuple(d * 1.26 + (0, .1, 0)), (.24, .15, .24), 9), 'iron')
        for toe in (-32, 0, 32):
            t = np.radians(toe)
            out = np.array([d[0] * np.cos(t) - d[2] * np.sin(t), 0, d[0] * np.sin(t) + d[2] * np.cos(t)])
            a.add(ball(tuple(d * 1.26 + out * .22 + (0, .08, 0)), (.1, .09, .1), 6), 'iron')
    a.add(lathe([(.001, .56), (1.12, .74), (.8, .88), (.001, .98)], 14), 'coal')
    for k in range(13):
        t, r = 2.4 * k, .92 * np.sqrt((k + .4) / 13)
        size = rng.uniform(.26, .36)
        a.add(cushion((size, size * .7, size * .9), (0, 0, 0), .5).rotate((0, rng.uniform(0, 180), 0))
              .translate((np.cos(t) * r, .98 - .16 * r, np.sin(t) * r)), 'coal')
    for turn in (20, 78, 150, 212, 300):
        d = np.array([np.cos(np.radians(turn)), 0, np.sin(np.radians(turn))])
        a.add(rod(tuple(d * .3 + (0, .9, 0)), tuple(d * 1.38 + (0, 1.24, 0)), .055, 6), 'iron')
        a.add(rod(tuple(d * 1.32 + (0, 1.22, 0)), tuple(d * 1.74 + (0, 1.353, 0)), .095, 8), 'wood_light')
    return a.build()


def forge_furnace():
    """A forge furnace (2.9 m wide, 3.9 m tall, back to the wall): a fat round belly of stone hooped with iron, narrowing
    into a chimney, with a deep arched fire hole over a stone sill. The lit scene adds the fire."""
    a, rng = Assembly(), random('forge_furnace')
    back, waist = -1.15, [(1.36, .9), (1.24, 1.7), (.92, 2.35), (.66, 2.8), (.6, 3.6)]
    a.add(lathe([(1.45, 0), (1.45, .3), (1.3, .34), *waist], 12), 'stone')

    def radius(y):
        return float(np.interp(y, [.34] + [w[1] for w in waist], [1.3] + [w[0] for w in waist]))
    # Loose courses of raised blocks across the belly, clear of the fire hole and the hoops.
    for y, count, phase in ((.66, 9, .2), (1.3, 9, .55), (2.28, 7, .3), (3.2, 5, .2)):
        for k in range(count):
            t = 2 * np.pi * (k + phase) / count
            if np.sin(t) < -.6 or (np.sin(t) > .6 and y < 2):
                continue
            lean = 0 if y < 1.6 else 32 if y < 2.6 else 8
            a.add(block((rng.uniform(.4, .56), .26, .2), (0, 0, 0), .05).rotate((-lean, 0, 0)).rotate((0, 90 - np.degrees(t), 0))
                  .translate((np.cos(t) * radius(y) * .97, y, np.sin(t) * radius(y) * .97)), 'stone')
    for y, height in ((1.94, .2), (2.74, .18)):
        r = radius(y)
        a.add(lathe([(r - .2, y - height / 2), (radius(y - height / 2) + .07, y - height / 2), (radius(y + height / 2) + .07, y + height / 2),
                     (r - .2, y + height / 2)], 12), 'band')
        for d in around(6, np.pi / 6):
            a.add(ball(tuple(d * (r + .05) + (0, y, 0)), (.08, .08, .08), 7), 'bolt')
    stones(a, rng, -.76, .76, 3.45, 3.86, 1.45, -.02, 1, 'stone_dark', span=(.5, .6))
    a.cut(block((.72, 1.2, .72), (0, 3.9, 0), .04), 'socket')
    # The fire hole: a stone collar out to the belly's front, faced with an arch of separate blocks.
    mouth = mf.CrossSection.hull(rect(1.2, .1, (0, .6)) + disc(.6, (0, .95), 16))
    a.add(facade(mouth.offset(.2, mf.JoinType.Round) ^ rect(4, 3, (0, 1.86)), .7, .72), 'stone_dark')
    for t in np.linspace(0, 180, 7):
        board(a, rng, (.34, .36, .34), (.76, 0, 0), 'stone_dark', [((0, 0, t), (0, .95, 1.42))], chips=1, wobble=1.5, chip_slot='stone_cut')
    for s in (-1, 1):
        board(a, rng, (.34, .5, .36), (s * .76, .56, 1.42), 'stone_dark', chips=1, chip_slot='stone_cut')
    a.cut(facade(mouth, 2.4, -.55), 'socket')
    board(a, rng, (2.0, .34, .74), (0, .4, 1.38), 'stone', chips=2, wobble=0, chip_slot='stone_cut')
    for _ in range(12):
        a.add(ball((rng.uniform(-.45, .45), .58, rng.uniform(.1, 1.3)), (.18, .13, .18), 7), 'coal')
    a.cut(block((5, 6, 2), (0, 2, back - 1), 0), 'stone_cut')
    return a.build()


def bellows():
    """A forge bellows (2.4 m long) as big as a bed on a low trestle: two paddle boards, fat leather folds between and an
    iron nozzle toward +X."""
    a, rng = Assembly(), random('bellows')
    paddle = outline([(-.85, -.5), (-.95, -.2), (-.95, .2), (-.85, .5), (-.3, .62), (.35, .42), (.95, .16), (.95, -.16), (.35, -.42), (-.3, -.62)])

    def layer(angle, grow, thick, slot):
        slab = mf.Manifold.extrude(paddle.offset(grow, mf.JoinType.Miter), thick).translate((-.95, 0, -thick / 2)).rotate((-90, 0, 0))
        a.add(slab.rotate((0, 0, -angle)).translate((.95, .95, 0)), slot)
    layer(-2, 0, .15, 'wood')
    for angle, grow in ((3, -.1), (6, -.02), (10, -.12), (14, -.02), (18, -.12)):
        layer(angle, grow, .19, 'leather')
    layer(22, 0, .15, 'wood')
    for turn in (-2, 22):
        t = np.radians(180 - turn)
        d = np.array([np.cos(t), np.sin(t), 0])
        a.add(rod(tuple(d * 1.8 + (.95, .95, 0)), tuple(d * 2.4 + (.95, .95, 0)), .1, 8), 'wood_light')
    a.add(block((.36, .38, .4), (.9, .97, 0), .05), 'band')
    a.add(lathe([(.17, 0), (.1, .55)], 8).rotate((0, 0, -90)).translate((1.0, .96, 0)), 'iron')
    for x in (-.55, .6):
        board(a, rng, (.22, .22, 1.3), (x, .84, 0), 'wood_dark', chips=1)
        for z in (-.5, .5):
            square_post(a, rng, .22, 0, .84, x, z, slot='wood_dark')
    return a.build()


def anvil_block():
    """A fat anvil on a banded stump with tongs across it (1.5 m tall)."""
    a, rng = Assembly(), random('anvil_block')
    a.add(lathe([(.62, 0), (.56, .35), (.56, .72)], 10), 'wood_dark')
    a.add(ring(.5, .62, .4, .56, 10), 'band')
    a.add(mf.Manifold.batch_hull([block((.95, .16, .62), (0, .78, 0), .04), block((.5, .1, .36), (0, .98, 0), .03)]), 'iron')
    a.add(mf.Manifold.batch_hull([block((.5, .1, .36), (0, .98, 0), .03), block((1.0, .2, .52), (-.1, 1.3, 0), .04)]), 'iron')
    a.add(block((1.05, .16, .54), (-.12, 1.38, 0), .035), 'band')
    a.add(bend([(.3, 1.32, 0), (.65, 1.36, 0), (1.0, 1.44, 0)], [.24, .17, .03], 8), 'iron')
    return a.build()


def strapped_table():
    """A slab table (3 x 1.5 m) of thick timber with a stone top, broad leather straps with buckles as big as hands and
    a wooden neck rest."""
    a, rng = Assembly(), random('strapped_table')
    for x in (-1.05, 1.05):
        for z in (-.46, .46):
            square_post(a, rng, .34, 0, .8, x, z)
        board(a, rng, (.3, .24, 1.35), (x, .3, 0), 'wood_dark', chips=1)
    board(a, rng, (2.3, .22, .26), (0, .3, 0), 'wood_dark', chips=1)
    planks(a, rng, 2.8, 1.4, .2, ((0, 0, 0), (0, .84, 0)), count=4)
    board(a, rng, (2.5, .2, 1.16), (0, 1.0, 0), 'stone', chips=2, wobble=0, chip_slot='stone_cut')
    for x in (-.35, .3, .92):
        _strap(a, x, 1.1, 1.16)
    a.add(block((.32, .22, .7), (-.98, 1.19, 0), .06), 'wood')
    a.cut(rod((-1.3, 1.36, 0), (-.7, 1.36, 0), .19, 10), 'wood_light')
    return a.build()


# ---------------------------------------------------------------------------- the pendulum

def pendulum_frame():
    """The pendulum (4.4 m wide, 4.4 m tall): a crescent blade as wide as the hero is tall, hanging in a gallows frame over
    a strapped stone table, its cogwheels on one post."""
    a, rng = Assembly(), random('pendulum_frame')
    span, top = 1.85, 3.9
    for s in (-1, 1):
        x = s * span
        board(a, rng, (.56, .34, 2.3), (x, .17, 0), 'wood_dark', chips=2)
        square_post(a, rng, .46, .3, top, x, 0)
        for z in (-1, 1):
            strut(a, rng, (x, .3, z * .95), (x, 1.75, z * .2), .28)
        strut(a, rng, (x - s * .1, 2.85, 0), (x - s * .95, top, 0), .26)
        a.add(block((.6, .5, .62), (x, top + .05, 0), .05), 'band')
        for y in (top - .08, top + .18):
            a.add(rivet((x - .15 * (1 if y < top else -1), y, .31), .07), 'bolt')
    board(a, rng, (4.5, .46, .52), (0, top + .06, 0), 'wood', chips=3)
    a.add(block((.56, .66, .66), (0, top + .04, 0), .05), 'band')
    # The blade hangs a little out of true, as if it still swung.
    swing = ((0, 0, 9), (0, top - .2, 0))
    a.add(framed(block((.2, 1.55, .2), (0, -.72, 0), .04), swing), 'wood_light')
    a.add(framed(block((.36, .34, .3), (0, -1.42, 0), .04), swing), 'iron')
    moon = disc(.86, (0, -1.42), 28) - disc(.92, (0, -.98), 28)
    blade = mf.Manifold.batch_hull([facade(moon, .14, -.07)]) ^ facade(moon, 1, -.5)
    a.add(framed(blade, swing), 'steel')
    a.add(framed(facade((disc(.6, (0, -1.36), 24) - disc(.72, (0, -.99), 24)), .24, -.12), swing), 'iron')
    a.add(framed(block((.24, .5, .22), (0, -1.75, 0), .04), swing), 'iron')
    # The table under it.
    for x in (-.8, .8):
        a.add(block((.42, .66, .95), (x, .33, 0), .06), 'stone_dark')
    board(a, rng, (2.6, .28, 1.25), (0, .78, 0), 'stone', chips=2, wobble=0, chip_slot='stone_cut')
    for x in (-.72, .72):
        _strap(a, x, .92, 1.25)
    a.add(block((3.8, .2, .3), (0, .12, 0), .04), 'wood_dark')
    # Cogwheels on the right post's front.
    x = span
    for y, z, r, teeth in ((2.35, .36, .56, 10), (1.5, .36, .42, 8)):
        a.add(_gear(r, .18, teeth).rotate((90, 0, 0)).translate((x, y, z)), 'wood')
        a.add(rod((x, y, 0), (x, y, z + .2), .14, 8), 'band')
    return a.build()


def oubliette():
    """An oubliette (2.8 m across): a round stone curb over a black hole, barred by an iron grate, with a rope winch at
    its side to lift it."""
    a, rng = Assembly(), random('oubliette')
    a.add(post(1.3, 0, .2, sides=16), 'stone_dark')
    for k in range(9):
        board(a, rng, (.86, .42, .46), (0, .21, 1.14), 'stone', [((0, 40 * k, 0), (0, 0, 0))], chips=2, wobble=1.0, chip_slot='stone_cut')
    a.cut(post(.98, .1, .8, sides=18), 'socket')
    a.add(ring(.84, 1.06, .28, .46, 18), 'band')
    for k in range(-2, 3):
        x = k * .36
        half = np.sqrt(.95 ** 2 - x ** 2)
        a.add(block((.13, .12, half * 2), (x, .37, 0), .025), 'iron')
        a.add(block((half * 2, .12, .13), (0, .37, x), .025), 'iron')
    for d in around(8, np.pi / 8):
        a.add(ball(tuple(d * .95 + (0, .47, 0)), (.08, .06, .08), 7), 'bolt')
    # The winch: a rope drum between two cheeks behind the curb, its rope hooked to the grate.
    for x in (-.55, .55):
        a.add(mf.Manifold.batch_hull([block((.24, .2, .8), (x, .1, -1.55), .04), block((.24, .3, .36), (x, 1.05, -1.55), .05)]), 'wood')
    board(a, rng, (1.4, .22, .7), (0, .11, -1.5), 'wood_dark', chips=1)
    a.add(rod((-.86, .95, -1.55), (.86, .95, -1.55), .1, 8), 'iron')
    for k in range(4):
        a.add(torus(.24, .12, 0, 12, 7).rotate((0, 0, 90)).translate((-.3 + .2 * k, .95, -1.55)), 'rope')
    a.add(rod((-.5, .95, -1.55), (.5, .95, -1.55), .24, 10), 'wood_light')
    a.add(rod((0, 1.12, -1.35), (0, .5, -.7), .07, 6), 'rope')
    a.add(loop((0, 0, 0), (.15, .15), .06, 10).translate((0, .5, -.68)), 'iron')
    return a.build()


def hourglass():
    """A giant hourglass on a crate (2.9 m in all), its sand half run."""
    a, rng = Assembly(), random('hourglass')
    board(a, rng, (1.3, .16, 1.3), (0, .08, 0), 'wood_dark', chips=1)
    a.add(block((1.14, .9, 1.14), (0, .55, 0), .05), 'wood')
    for x in (-.56, .56):
        for z in (-.56, .56):
            board(a, rng, (.22, .96, .22), (x, .54, z), 'wood_dark', chips=1, wobble=0)
    for turn in (0, 90, 180, 270):
        strut_frame = [((0, 0, 40), (0, .54, .57)), ((0, turn, 0), (0, 0, 0))]
        board(a, rng, (1.05, .16, .1), (0, 0, 0), 'wood_dark', strut_frame, chips=0, wobble=0)
    board(a, rng, (1.34, .16, 1.34), (0, 1.05, 0), 'wood_dark', chips=2)
    y0 = 1.12
    for y in (y0 + .09, y0 + 1.7):
        a.add(lathe([(.6, y - .09), (.64, y - .03), (.64, y + .03), (.6, y + .09)], 10), 'wood')
    for d in around(3):
        x, z = d[0] * .5, d[2] * .5
        a.add(lathe([(.08, y0 + .1), (.11, y0 + .4), (.06, y0 + .88), (.11, y0 + 1.36), (.08, y0 + 1.66)], 7).translate((x, 0, z)), 'wood_light')
    a.add(lathe([(.36, y0 + .14), (.4, y0 + .34), (.32, y0 + .58)], 12), 'sand')
    a.add(lathe([(.32, y0 + .58), (.07, y0 + .88), (.2, y0 + 1.08)], 12), 'stone_light')
    a.add(lathe([(.2, y0 + 1.08), (.33, y0 + 1.22)], 12), 'sand')
    a.add(lathe([(.33, y0 + 1.22), (.4, y0 + 1.46), (.36, y0 + 1.64)], 12), 'stone_light')
    return a.build()


def gear_train():
    """The pendulum's drive (2.7 m wide, 3.2 m tall, back to the wall): three great cogwheels meshing in a timber frame,
    an iron weight hanging on a chain at either side."""
    a, rng = Assembly(), random('gear_train')
    board(a, rng, (2.8, .28, .9), (0, .14, 0), 'wood_dark', chips=2)
    for x in (-1.15, 1.15):
        square_post(a, rng, .32, .2, 2.95, x, -.1, cap=.08)
        strut(a, rng, (x, .26, .36), (x, 1.1, .04), .2)
    for y in (.75, 2.8):
        board(a, rng, (2.4, .28, .26), (0, y, -.16), 'wood', chips=2)
    board(a, rng, (.3, 2.2, .22), (-.38, 1.75, -.2), 'wood_dark', chips=1)
    board(a, rng, (.3, 2.2, .22), (.5, 1.75, -.2), 'wood_dark', chips=1)
    for x, y, r, teeth, turn, slot in ((-.38, 1.3, .74, 12, 0, 'wood'), (.5, 2.02, .56, 9, 12, 'iron'), (.5, 1.0, .4, 7, 20, 'wood')):
        a.add(_gear(r, .2, teeth).rotate((90, 0, 0)).rotate((0, 0, turn)).translate((x, y, .16)), slot)
        a.add(rod((x, y, -.2), (x, y, .34), .17, 8), 'band')
        a.add(rod((x, y, .3), (x, y, .4), .09, 6), 'bolt')
    for x, links in ((-.86, 4), (.98, 7)):
        a.add(rod((x, 2.72, -.1), (x, 2.72, .24), .08, 8), 'band')
        end = chain(a, x, 2.66, links, .16, 1.2)
        a.add(lathe([(.09, end - .08), (.2, end - .2), (.2, end - .58), (.14, end - .66)], 8).translate((x, 0, .16)), 'iron')
    return a.build()


KINDS = {
    'iron_maiden': iron_maiden, 'torture_rack': torture_rack, 'breaking_wheel': breaking_wheel, 'treadwheel': treadwheel,
    'stocks': stocks, 'ball_and_chain': ball_and_chain, 'spiked_chair': spiked_chair, 'spike_barrel': spike_barrel,
    'tool_wall': tool_wall, 'branding_rack': branding_rack, 'fire_pit': fire_pit, 'forge_furnace': forge_furnace,
    'bellows': bellows, 'anvil_block': anvil_block, 'strapped_table': strapped_table, 'pendulum_frame': pendulum_frame,
    'oubliette': oubliette, 'hourglass': hourglass,
    'gear_train': gear_train,
}
