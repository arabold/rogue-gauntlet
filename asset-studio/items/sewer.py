"""Sewer set pieces: the smugglers' landing, the rat king's court and the drowned shrine of a fish god.

Same rules as `garrison`: one oversized idea per piece, chunky beside the 2.2 m hero, finished with rope, studs and small
goods; no lever, crank, tap or hand wheel. Floor props stand on y = 0 facing +Z; back-to-wall props stay behind their own
depth, wall props hang with a flat back on z = 0. Lights and mist belong to the game's scenes (`scenes/props/sewer/`),
whose heights follow the constants here.
"""

import numpy as np
import manifold3d as mf
from core import kit
from items.solid import Assembly, lathe, loop
from items.furnishing_kit import (around, ball, bend, block, board, bone, candle, coin, coin_stack, crate, cushion, facade,
                                  framed, keg, lantern, outline, part, planks, post, random, ring, rivet, rod, skull,
                                  square_post, star, stones, strut, sweep, tied_sack, torus)


# ---------------------------------------------------------------------------- the smugglers' landing

BARGE_LANTERN = (0, 1.86, -2.36)


def _hull_line(width, length, count=13):
    """Half outline of a boat's deck from stern to bow: full amidships, blunt stern, sharper bow."""
    t = np.linspace(-1, 1, count)
    fullness = np.where(t < 0, 1 - np.abs(t) ** 3.4 * .62, np.sqrt(np.clip(1 - np.abs(t) ** 2.2, 0, 1)))
    return [(width * f, length * z) for f, z in zip(fullness, t)]


def _deck(width, length, y0, y1):
    line = _hull_line(width, length)
    points = line + [(-x, z) for x, z in line[::-1] if x > 1e-6]
    section = mf.CrossSection([np.array([(x, -z) for x, z in points], float)], mf.FillRule.NonZero)
    return mf.Manifold.extrude(section, y1 - y0).rotate((-90, 0, 0)).translate((0, y0, 0))


def smugglers_barge():
    """A tubby smugglers' barge (4.9 m long) hauled out on log rollers: lapped planks under a heavy gunwale, roped stem
    and stern, heaped with crates, a roped bale, kegs and sacks, a lantern at its stern."""
    a, rng = Assembly(), random('smugglers_barge')
    for z in (-1.35, 0, 1.3):
        a.add(rod((-1.5, .2, z), (1.5, .2, z), .2, 10), 'wood_dark')
        for x in (-1.5, 1.5):
            a.add(framed(post(.15, -.02, .02, sides=10), ((0, 0, 90), (x, .2, z))), 'wood_light')
    b = part(a)
    for k, (w, l, y0, y1) in enumerate(((.8, 1.7, .32, .62), (1.02, 1.98, .58, .86), (1.18, 2.18, .82, 1.1), (1.3, 2.34, 1.06, 1.36))):
        b.add(_deck(w, l, y0, y1), 'wood' if k % 2 else 'wood_dark')
    b.cut(_deck(1.1, 2.1, .9, 2.4), 'wood_dark')
    for x in np.linspace(-.8, .8, 5):
        b.cut(block((.035, .1, 5), (x, .9, 0), .004), 'soil')
    a.join(b.build_solid())
    line = _hull_line(1.27, 2.32, 17)
    for s in (-1, 1):
        a.add(bend([(s * max(x, .02), 1.38, z) for x, z in line], [.13] * len(line), 6), 'wood_light')
        for z in (-1.7, -.9, -.1, .7, 1.4):
            x = np.interp(z, [p[1] for p in line], [p[0] for p in line])
            a.add(ball((s * (x + .1), 1.4, z), (.06, .06, .06), 7), 'bolt')
            a.add(block((.1, .56, .16), (s * (x - .14), 1.12, z), .025), 'wood')
    board(a, rng, (1.1, .5, .2), (0, 1.2, -2.3), 'wood', chips=1)
    a.add(sweep([(0, .5, 1.72), (0, .9, 2.24), (0, 1.5, 2.46), (0, 1.98, 2.4)], [.15, .17, .17, .2], 9, 8), 'wood_dark')
    for y in (1.5, 1.6, 1.7):
        a.add(torus(.2, .06, y, 12, 6).translate((0, 0, 2.43)), 'rope')
    a.add(sweep([(0, 1.56, 2.3), (.25, 1.5, 2.1), (.5, 1.42, 1.85), (.86, 1.42, 1.5)], [.055], 9, 7), 'rope')
    crate(a, (-.44, .88, -1.25), .9, 7)
    crate(a, (.5, .88, -1.35), .74, -11)
    crate(a, (-.28, 1.76, -1.2), .62, 28)
    # A bale of cloth under crossed ropes.
    a.add(cushion((1.1, .84, .8), (-.3, 1.3, -.28), .6), 'linen')
    a.add(loop((0, 0, 0), (.58, .44), .055, 16).translate((-.3, 1.3, -.28)), 'rope')
    a.add(loop((0, 0, 0), (.42, .44), .055, 16).rotate((0, 90, 0)).translate((-.3, 1.3, -.28)), 'rope')
    a.add(ball((-.3, 1.75, -.28), (.13, .09, .13), 9), 'rope')
    keg(a, (.58, 1.42, -.42), .42, .98)
    keg(a, (.02, 1.32, .52), .4, 1.0, ((0, 0, 90), (0, 0, 0)), 'wood_dark')
    for at, size, slot, turn in (((-.5, .86, 1.12), 1.1, 'linen', 30), ((.42, .86, 1.16), 1.2, 'linen', -40), ((-.02, .86, 1.62), .8, 'clay', 80)):
        tied_sack(a, at, size, slot, turn=turn)
    x, y, z = BARGE_LANTERN
    a.add(post(.1, 1.3, y + .02, 0, z, 8), 'wood_dark')
    lantern(a, (x, y - .02, z), 1.1)
    return a.build()


def _tooth_wheel(a, radius, teeth, frame, slot='iron'):
    """A fat toothed wheel around Y before `frame`."""
    a.add(framed(post(radius * .84, -.12, .12, sides=16), frame), slot)
    for d in around(teeth):
        a.add(framed(block((radius * .34, .24, radius * .3), (0, 0, 0), .03).rotate((0, -np.degrees(np.arctan2(d[2], d[0])), 0)).translate(tuple(d * radius * .9)), frame), slot)
    a.add(framed(lathe([(radius * .3, -.2), (radius * .3, .2)], 6), frame), 'bolt')


def cargo_crane():
    """A dock crane (4.9 m tall): a strapped mast on a bolted stone foot, braces and toothed wheels, a long jib with a
    sheave at its tip and a roped crate slung from a hook as big as a head."""
    a, rng = Assembly(), random('cargo_crane')
    a.add(lathe([(1.12, 0), (1.12, .2), (1.02, .28)], 8).rotate((0, 22.5, 0)), 'stone_dark')
    a.add(ring(.62, .92, .24, .42, 16), 'iron')
    for d in around(8, .2):
        a.add(ball(tuple(d * .78 + (0, .43, 0)), (.075, .055, .075), 8), 'bolt')
    square_post(a, rng, .56, .3, 4.1, 0, 0, 'wood_dark')
    for d in ((1, 0), (-1, 0), (0, -1)):
        strut(a, rng, (d[0] * .74, .36, d[1] * .74), (d[0] * .2, 1.6, d[1] * .2), .3)
    for y in (1.62, 2.7):
        a.add(block((.72, .22, .72), (0, y, 0), .05), 'band')
        for s in (-1, 1):
            a.add(rivet((s * .2, y, .37), .06), 'bolt')
    strut(a, rng, (0, 3.36, -1.0), (0, 4.62, 2.6), .44)
    strut(a, rng, (0, 2.6, .2), (0, 4.0, 1.42), .3, 'wood_dark')
    a.add(block((.7, .66, .72), (0, 3.68, 0), .06), 'band')
    for s in (-1, 1):
        a.add(framed(lathe([(.17, -.05), (.17, .05)], 6), ((0, 0, 90), (s * .37, 3.7, 0))), 'bolt')
    # Two meshing wheels on the mast's side drive the rope drum behind it.
    _tooth_wheel(a, .52, 10, ((0, 0, 90), (.5, 2.2, -.12)))
    _tooth_wheel(a, .36, 8, ((0, 11, 90), (.5, 2.96, -.34)))
    a.add(rod((-.55, 2.96, -.62), (.55, 2.96, -.62), .2, 12), 'wood')
    for x in (-.32, -.18, -.04, .1, .24):
        a.add(torus(.2, .08, 0, 12, 6).rotate((0, 0, 90)).translate((x, 2.96, -.62)), 'rope')
    a.add(rod((0, 3.12, -.72), (0, 4.0, -.35), .06, 7), 'rope')
    a.add(sweep([(0, 4.0, -.35), (0, 4.24, .5), (0, 4.62, 1.6), (0, 4.95, 2.5)], [.06], 8, 7), 'rope')
    for s in (-1, 1):
        a.add(facade(outline([(-.3, -.3), (.3, -.3), (.36, .1), (.16, .4), (-.24, .36)]), .1, -.05).rotate((0, 90, 0)).translate((s * .26, 4.62, 2.56)), 'iron')
    a.add(framed(lathe([(.34, -.18), (.24, 0), (.34, .18)], 16), ((0, 0, 90), (0, 4.62, 2.6))), 'iron_dark')
    a.add(framed(lathe([(.1, -.36), (.1, .36)], 6), ((0, 0, 90), (0, 4.62, 2.6))), 'bolt')
    a.add(rod((0, 4.7, 2.86), (0, 3.3, 2.86), .07, 8), 'rope')
    a.add(lathe([(.1, 3.02), (.22, 3.1), (.24, 3.28), (.12, 3.4)], 12).translate((0, 0, 2.86)), 'iron')
    a.add(sweep([(0, 3.05, 2.86), (0, 2.8, 2.86), (0, 2.52, 2.9), (0, 2.4, 3.1), (0, 2.54, 3.3), (0, 2.74, 3.32)], [.09, .1, .13, .14, .11, .04], 14, 10), 'iron')
    s = 1.0
    crate(a, (0, .95, 2.94), s, 14)
    for turn in (14, 104):
        t = np.radians(turn)
        dx, dz = np.cos(t) * .56, -np.sin(t) * .56
        a.add(sweep([(dx, .93, 2.94 + dz), (dx, 1.94, 2.94 + dz), (dx * .5, 2.2, 3.0 + dz * .5), (0, 2.46, 3.08), (-dx * .5, 2.2, 3.0 - dz * .5), (-dx, 1.94, 2.94 - dz), (-dx, .93, 2.94 - dz)], [.058], 19, 7), 'rope')
        a.add(rod((dx, .93, 2.94 + dz), (-dx, .93, 2.94 - dz), .058, 7), 'rope')
    return a.build()


STALL_LANTERN = (1.12, 1.25, .62)


def market_stall():
    """The smugglers' counter (3.6 m wide): a plank bar with a red runner under a sagging striped awning, bottles, a
    small pair of scales, a keg, coins and a lantern on it, hams hung from its beam and a crate at its side."""
    a, rng = Assembly(), random('market_stall')
    for x in (-1.5, 1.5):
        square_post(a, rng, .27, 0, 3.4, x, -.7, cap=.05)
        square_post(a, rng, .27, 0, 2.62, x, .74)
        strut(a, rng, (x, 3.2, -.7), (x, 2.52, .74), .2, 'wood_dark')
        a.add(block((.38, .2, .38), (x, .1, .74), .04), 'wood_dark')
    planks(a, rng, 3.0, 1.1, .12, ((90, 0, 0), (0, .56, .6)), count=4)
    for x in (-1.0, 0, 1.0):
        board(a, rng, (.18, 1.0, .1), (x, .56, .69), 'wood_dark', chips=1)
    planks(a, rng, 3.4, 1.16, .2, ((0, 0, 0), (0, 1.18, .42)), count=3)
    board(a, rng, (3.3, .22, .22), (0, 3.24, -.7), 'wood_dark', chips=1)
    board(a, rng, (3.3, .22, .22), (0, 2.5, .74), 'wood_dark', chips=1)
    board(a, rng, (2.9, .14, .6), (0, 2.0, -.6), 'wood', chips=1)
    # The awning: striped cloth sagging between its beams, its hem scalloped.
    count, width = 7, 3.7
    rows = np.linspace(0, 1, 7)
    def cloth(u, x):
        sag = .16 * np.sin(np.pi * u) * (1 + .3 * np.cos(x * 1.7))
        return -.92 + 2.14 * u, 3.52 - .98 * u - sag
    for k in range(count):
        x = (k + .5 - count / 2) * width / count
        slot = 'cloth_red' if k % 2 == 0 else 'linen'
        points = [cloth(u, x) for u in rows]
        for (z0, y0), (z1, y1) in zip(points[:-1], points[1:]):
            a.add(mf.Manifold.batch_hull([block((width / count + .012, .11, .06), (x, y, z), .012) for z, y in ((z0, y0), (z1, y1))]), slot)
        z, y = points[-1]
        half = width / count / 2 + .004
        hem = [(np.cos(t) * half + x, y - .2 - np.sin(t) * .2) for t in np.linspace(0, np.pi, 8)]
        a.add(facade(outline([(x - half, y + .03), *hem[::-1], (x + half, y + .03)]), .1, z - .06), slot)
    a.add(block((.7, .05, 1.2), (.1, 1.29, .42), .015), 'cloth_red')
    a.add(block((.7, .5, .06), (.1, 1.06, 1.03), .015), 'cloth_red')
    a.add(block((.74, .09, .09), (.1, .84, 1.03), .02), 'trim')
    keg(a, (-1.12, 1.6, .36), .34, .7, ((90, 0, 0), (0, 0, 0)))
    for x, z, slot, k in ((-.62, .22, 'glaze', 1.0), (-.44, .5, 'clay', .85), (-.7, .62, 'cloth_green', .8)):
        a.add(lathe([(.16, 0), (.19, .06), (.18, .24), (.07, .38), (.06, .5), (.085, .54)], 12).scale((k,) * 3).translate((x, 1.26, z)), slot)
        a.add(post(.05 * k, 1.26 + .5 * k, 1.26 + .62 * k, x, z, 8), 'wood_light')
    b = part(a)
    b.add(lathe([(.2, 0), (.2, .05), (.05, .12), (.05, .62), (.08, .68)], 10), 'gold')
    b.add(rod((-.32, .58, 0), (.32, .64, 0), .035, 7), 'gold')
    for s in (-1, 1):
        b.add(rod((s * .3, .6 + s * .03, 0), (s * .3, .3, 0), .022, 5), 'gold')
        b.add(lathe([(.06, .2), (.18, .28), (.18, .32)], 12).translate((s * .3, 0, 0)), 'gold')
    a.join(b.build_solid().translate((.14, 1.29, .4)))
    coin_stack(a, rng, .62, 1.26, .7, 4)
    coin_stack(a, rng, .78, 1.26, .48, 2)
    lantern(a, STALL_LANTERN, .95)
    for x, slot in ((-.9, 'clay'), (-.35, 'clay_dark')):
        a.add(rod((x, 2.5, .66), (x, 2.24, .62), .035, 6), 'rope')
        a.add(mf.Manifold.batch_hull([ball((x, 2.18, .62), (.07, .1, .07), 8), ball((x, 1.98, .62), (.18, .2, .16), 12)]), slot)
        a.add(rod((x, 1.86, .62), (x, 1.7, .62), .05, 7), 'bone')
        a.add(ball((x, 1.69, .62), (.08, .06, .07), 8), 'bone')
    return a.build()


def hammock():
    """A smuggler's hammock (3.7 m long) slung on fans of rope between two mooring posts, a pillow at its head and a red
    blanket spilling over its side."""
    a, rng = Assembly(), random('hammock')
    span = 1.0

    def cloth(u, v):
        """Height over the slack cloth: u along (-1..1), v across (-1..1)."""
        return .78 + .62 * u * u + .2 * v * v * (1 - .6 * u * u)

    for x in (-1.6, 1.6):
        a.add(lathe([(.27, 0), (.25, .5), (.25, 2.34), (.2, 2.42)], 10).translate((x, 0, 0)), 'wood')
        a.add(ring(.18, .3, 2.12, 2.28, 10).translate((x, 0, 0)), 'band')
        a.add(lathe([(.46, 0), (.44, .12), (.34, .2)], 10).translate((x, 0, 0)), 'stone_dark')
        for y in (1.66, 1.78, 1.9):
            a.add(torus(.26, .07, y, 14, 6).translate((x, 0, 0)), 'rope')
        s = np.sign(x)
        for z in np.linspace(-.5, .5, 5):
            a.add(sweep([(s * 1.36, 1.78, 0), (s * 1.18, 1.62, z * .55), (s * (span + .02), cloth(1, z / .5) + .02, z)], [.04], 5, 6), 'rope')
        a.add(rod((s * span, cloth(1, -1), -.6), (s * span, cloth(1, 1), .6), .085, 9), 'wood_dark')
        for z in (-.6, .6):
            a.add(ball((s * span, cloth(1, 1), z), (.12, .12, .12), 9), 'wood_dark')
    us, vs = np.linspace(-1, 1, 11), np.linspace(-1, 1, 5)
    def quilt(us, vs, lift, thick, slot):
        for u0, u1 in zip(us[:-1], us[1:]):
            for v0, v1 in zip(vs[:-1], vs[1:]):
                corners = [(u * span, cloth(u, v) + lift + d, v * .54) for u in (u0, u1) for v in (v0, v1) for d in (0, thick)]
                a.add(mf.Manifold.hull_points(np.array(corners, float)), slot)
    quilt(us, vs, 0, .1, 'linen')
    quilt(np.linspace(-.72, .24, 6), np.linspace(-1.02, 1.1, 6), .07, .1, 'cloth_red')
    # Its loose side falls in one sheet with a wavering hem.
    folds = np.linspace(-.72, .24, 9)
    drop = [.5 + .05 * np.sin(k * 1.9) for k in range(9)]
    out = [.6 + .025 * np.cos(k * 2.6) for k in range(9)]
    for slot, top, foot, thick in (('cloth_red', -.16, 0, .09), ('linen', None, .1, .11)):
        for k in range(8):
            corners = []
            for j in (k, k + 1):
                y = cloth(folds[j], 1) - drop[j]
                high = cloth(folds[j], 1.1) + .16 if top is not None else y + foot
                corners += [(folds[j] * span, h, out[j] + d) for h in (y, high) for d in (-thick / 2, thick / 2)]
            a.add(mf.Manifold.hull_points(np.array(corners, float)), slot)
    a.add(cushion((.46, .3, .8), (0, 0, 0), .7).rotate((0, 0, 34)).translate((.74, 1.32, 0)), 'parchment')
    return a.build()


def map_board():
    """The smugglers' route map (3 m wide): a stained, curling chart of the canals nailed to an iron-cornered board, routes
    inlaid in blue, a red cross, a compass star and a dagger pinning its corner."""
    a, rng = Assembly(), random('map_board')
    for x in (-1.28, 1.28):
        square_post(a, rng, .3, 0, 3.2, x, 0, cap=.09)
        board(a, rng, (.36, .26, 1.24), (x, .14, 0), 'wood_dark', chips=1)
        for s in (-1, 1):
            strut(a, rng, (x, .2, s * .52), (x, 1.05, s * .1), .2, 'wood_dark')
    planks(a, rng, 2.6, 2.1, .16, ((90, 0, 0), (0, 1.9, .04)), count=5, slot='wood_dark')
    for y in (.86, 2.94):
        board(a, rng, (2.9, .26, .32), (0, y, .04), 'wood', chips=1)
        for x in (-1.12, 1.12):
            a.add(block((.3, .34, .38), (x, y, .04), .035), 'band')
            a.add(rivet((x, y, .24), .06), 'bolt')
    b = part(a)
    left = [(-1.06, 1.12), (-1.0, 1.5), (-1.08, 1.9), (-1.02, 2.3), (-1.08, 2.68)]
    right = [(1.06, 2.66), (1.0, 2.2), (1.07, 1.8), (1.0, 1.4), (1.06, 1.14)]
    b.add(facade(outline([*left, (-.4, 2.63), (.35, 2.7), *right, (.4, 1.18), (-.3, 1.1)]), .1, .1), 'parchment')
    # Routes lie in the sheet: grooves cut to blue, the mark and compass to red and ink.
    routes = [[(-.86, 1.32), (-.5, 1.42), (-.42, 1.8), (-.05, 1.98), (.12, 2.42)], [(-.42, 1.8), (-.78, 2.05), (-.72, 2.42)],
              [(-.05, 1.98), (.34, 1.76), (.72, 1.86), (.76, 2.3)], [(.34, 1.76), (.4, 1.36)]]
    for path in routes:
        smooth = kit.spline(path, 3 * len(path) - 1)
        for (x0, y0, *_), (x1, y1, *_) in zip(smooth[:-1], smooth[1:]):
            b.cut(mf.Manifold.batch_hull([post(.055, -.03, .06, sides=8).rotate((90, 0, 0)).translate((x, y, .2)) for x, y in ((x0, y0), (x1, y1))]), 'glaze')
    for turn in (45, -45):
        b.cut(block((.36, .09, .06), (0, 0, 0), .008).rotate((0, 0, turn)).translate((.76, 2.42, .2)), 'cloth_red')
    b.cut(facade(star(4, .2, .06, (.72, 1.4)), .1, .165), 'ink')
    a.join(b.build_solid())
    for x, y in ((-1.02, 2.62), (.98, 1.2), (-.98, 1.18)):
        a.add(ball((x, y, .2), (.08, .08, .06), 9), 'band')
    for x, y, turn in ((-1.04, 1.9, 0), (1.03, 1.84, 0)):
        a.add(framed(rod((0, -.34, 0), (0, .34, 0), .055, 8), ((0, 0, turn), (x, y, .21))), 'parchment_dark')
    a.add(mf.Manifold.batch_hull([block((.13, .05, .04), (.98, 2.6, .34), .01), block((.03, .03, .04), (.94, 2.56, .16), .008)]), 'steel')
    a.add(framed(block((.3, .07, .09), (0, 0, 0), .02), ((0, 0, 0), (.98, 2.61, .38))), 'gold')
    a.add(rod((.98, 2.61, .38), (1.0, 2.66, .62), .055, 8), 'leather')
    a.add(ball((1.0, 2.67, .64), (.08, .08, .07), 9), 'gold')
    return a.build()


# ---------------------------------------------------------------------------- the rat king's court

# Tops of the candles on the throne's heap, where the game lights them.
THRONE_CANDLES = ((-1.3, 1.02, .72), (1.36, 1.24, .3))


def plunder_seat(a, rng):
    """A stolen red chair, crooked, on a heap of plunder (4 m across, 3.7 m tall): crates, burst kegs, sacks, books,
    trodden coins and a ragged standard. Whoever sits on it adds their own trophies."""
    a.add(mf.Manifold.batch_hull([ball((0, 0, 0), (1.7, .3, 1.6), 16), ball((0, .1, -.2), (1.1, .62, 1.0), 14)]).trim_by_plane((0, 1, 0), 0), 'soil')
    crate(a, (-.62, .12, -.42), 1.1, 9, 2)
    crate(a, (.56, .08, -.5), 1.16, -7, -2)
    crate(a, (.02, .02, .42), .92, 24, 4)
    planks(a, rng, 1.9, 1.5, .16, ((0, 4, 2.5), (0, 1.26, -.34)), count=4, slot='wood_dark')
    keg(a, (1.24, .5, .56), .46, 1.08, ((90, 52, 0), (0, 0, 0)), open_end=True)
    keg(a, (-1.24, .52, -.62), .46, 1.0, ((4, 0, 6), (0, 0, 0)), 'wood_dark')
    keg(a, (1.38, .56, -.62), .46, 1.0, ((-3, 0, -7), (0, 0, 0)))
    tied_sack(a, (-1.12, .06, .52), 1.05, turn=40)
    tied_sack(a, (-.7, .02, 1.12), .82, 'clay', turn=-20)
    for turn, y, slot in ((18, .2, 'cloth_blue'), (-8, .38, 'cloth_red'), (30, .55, 'cloth_green')):
        b = part(a)
        b.add(block((.62, .17, .48), (0, 0, 0), .03), slot)
        b.cut(block((.6, .1, .5), (.08, 0, .06), .008), 'parchment')
        b.add(block((.5, .11, .42), (0, 0, 0), .008), 'parchment')
        a.join(b.build_solid().rotate((0, turn, 0)).translate((.62, y, 1.06)))
    # The chair, knocked about but upholstered.
    c = part(a)
    for x in (-.56, .56):
        square_post(c, rng, .24, 0, 2.05, x, -.5)
        square_post(c, rng, .24, 0, .98, x, .46)
        board(c, rng, (.32, .2, 1.24), (x, 1.02, -.02), 'wood_dark', chips=1)
        c.add(framed(post(.17, -.18, .18, sides=12), ((0, 0, 90), (x, 1.0, .6))), 'wood_dark')
    c.add(lathe([(.17, 2.0), (.22, 2.1), (.03, 2.4)], 8).translate((.56, 0, -.5)), 'gold')
    planks(c, rng, 1.2, 1.1, .18, ((0, 0, 0), (0, .46, -.02)), count=3, slot='wood_dark')
    c.add(cushion((1.04, .3, 1.02), (0, .64, 0), .55), 'cloth_red')
    board(c, rng, (1.04, 1.5, .16), (0, 1.28, -.54), 'wood_dark', chips=2)
    c.add(cushion((.9, 1.2, .24), (0, 1.38, -.42), .5), 'cloth_red')
    for x in (-.2, .2):
        for y in (1.1, 1.42, 1.74):
            c.add(ball((x, y, -.305), (.05, .05, .035), 8), 'gold')
    a.join(c.build_solid().rotate((0, 5, -4)).translate((0, 1.3, -.42)))
    # A ragged standard behind, coins trodden into the foot of the heap.
    a.add(rod((.86, .5, -1.2), (.98, 4.0, -1.24), .09, 8), 'wood')
    a.add(rod((.5, 3.7, -1.16), (1.56, 3.84, -1.16), .07, 8), 'wood_dark')
    rag = [(.56, 3.76), (1.5, 3.88), (1.5, 3.0), (1.36, 3.2), (1.24, 2.72), (1.1, 3.04), (.96, 2.52), (.82, 3.0), (.7, 2.8), (.58, 3.06)]
    a.add(facade(outline(rag), .09, -1.17), 'cloth_red')
    for k in range(9):
        t = .5 + k * .24
        a.add(coin((np.cos(t) * 1.42, .1 + .02 * (k % 3), np.sin(t) * 1.34), .15, (rng.uniform(-20, 20), 0, rng.uniform(-20, 20))), 'trim' if k % 2 else 'gold')


def rat_throne():
    """The rat king's throne (4 m tall): the plunder seat with cutlery stuck in like banners, a tin crown on its post, and
    skulls with candles run down over them."""
    a, rng = Assembly(), random('rat_throne')
    plunder_seat(a, rng)
    # A tin crown hung over the chair's broken post.
    b = part(a)
    b.add(ring(.24, .33, 0, .2, 14), 'silver')
    for d in around(7):
        b.add(mf.Manifold.batch_hull([block((.2, .04, .07), (0, .18, 0), .01), ball((0, .46, 0), (.04, .04, .035), 6)])
              .rotate((0, 90 - np.degrees(np.arctan2(d[2], d[0])), 0)).translate(tuple(d * .285)), 'silver')
    a.join(b.build_solid().rotate((0, 0, 14)).translate((-.44, 3.24, -.96)))
    a.add(rod((-.42, 3.2, -.94), (-.4, 3.5, -.95), .1, 8), 'wood_dark')
    a.add(rod((-.62, 3.36, -.96), (-.2, 3.46, -.96), .05, 6), 'wood_dark')
    # Cutlery.
    a.add(sweep([(-1.36, .3, -.2), (-1.52, 1.4, -.2), (-1.62, 2.36, -.22)], [.08, .07, .08], 7, 8), 'steel')
    a.add(ball((-1.68, 2.74, -.22), (.27, .42, .09), 14), 'steel')
    a.add(sweep([(1.2, .4, -.95), (1.44, 1.5, -1.0), (1.66, 2.62, -1.02)], [.08, .07, .08], 7, 8), 'steel')
    a.add(cushion((.5, .32, .13), (1.67, 2.62, -1.02), .5), 'steel')
    for k in range(4):
        a.add(rod((1.5 + k * .12, 2.68, -1.02), (1.57 + k * .12, 3.14, -1.02), .046, 7), 'steel')
    # Bones at the foot of the heap; skulls hold the candles.
    skull(a, -1.3, .7, 24, .28, size=1.35)
    skull(a, 1.36, .3, -28, .5, size=1.35)
    for k, (x, y, z) in enumerate(THRONE_CANDLES):
        candle(a, None, x, z, y - .4, .36, .12, 3, k)
    bone(a, (-.24, .14, 1.38), (.3, .12, 1.56), .075)
    bone(a, (-1.62, .1, -.05), (-1.5, .14, .5), .075)
    return a.build()


RAT_LANTERN = (.66, 1.12, .3)


def rat_door():
    """A rats' front door at the foot of a wall (1.6 m tall): a round-topped plank door with a brass knob in a brick arch, a
    doorstep, a tiny barred window and a lantern on a bracket beside it."""
    a, rng = Assembly(), random('rat_door')
    arch = kit.spline([(.44, .72), (.32, 1.02), (0, 1.16), (-.32, 1.02), (-.44, .72)], 10)
    b = part(a)
    b.add(facade(outline([(-.44, 0), (.44, 0), *arch]), .16, 0), 'wood')
    for x in (-.15, .14):
        b.cut(block((.035, 1.4, .05), (x, .6, .16), .005), 'wood_dark')
    b.cut(framed(post(.14, -.05, .05, sides=12), ((90, 0, 0), (0, .84, .16))), 'socket')
    b.add(framed(torus(.15, .035, 0, 14, 6), ((90, 0, 0), (0, .84, .16))), 'band')
    b.add(rod((0, .7, .15), (0, .98, .15), .025, 6), 'iron')
    for y in (.24, .58):
        b.add(facade(outline([(-.44, y - .055), (.2, y - .055), (.3, y), (.2, y + .055), (-.44, y + .055)]), .05, .14), 'band')
        for x in (-.32, .05):
            b.add(rivet((x, y, .2), .035), 'bolt')
    a.join(b.build_solid())
    a.add(ball((.31, .42, .21), (.07, .07, .07), 10), 'gold')
    for k, t in enumerate(np.linspace(-14, 194, 9)):
        c, s = np.cos(np.radians(t)), np.sin(np.radians(t))
        size = (.3, .3 if k != 4 else .27, .32 if k != 4 else .4)
        a.add(block(size, (0, 0, 0), .055).rotate((0, 0, t)).translate((c * .6, .68 + s * .62, size[2] / 2)), 'stone' if k % 2 else 'stone_light' if k == 4 else 'stone_dark')
    for x in (-.6, .6):
        a.add(block((.34, .42, .34), (x, .21, .17), .055), 'stone')
    a.add(block((1.46, .13, .62), (0, .05, .31), .045), 'stone_dark')
    a.add(block((.6, .045, .34), (0, .13, .4), .012), 'straw_dark')
    x, y, z = RAT_LANTERN
    a.add(sweep([(.6, 1.0, .1), (x, y + .4, .12), (x, y + .4, z)], [.045], 8, 7), 'iron')
    lantern(a, (x, y - .16, z), .62)
    return a.build()


# ---------------------------------------------------------------------------- the drowned shrine

def fish_idol():
    """The drowned god (4 m tall): a stone fish's giant head rising from a cracked plinth, thick lips agape, brows heavy
    over glowing teal eyes, ribbed fins, rows of carved scales and moss and barnacles over its back."""
    a, rng = Assembly(), random('fish_idol')
    stones(a, rng, -1.86, 1.86, 0, .3, 3.3, 0, 1, 'stone_dark', span=(.6, 1.0))
    b = part(a)
    head = mf.Manifold.batch_hull([ball((0, 1.62, -.42), (1.32, 1.42, 1.14), 28), ball((0, 1.7, .62), (1.06, .98, .62), 22), ball((0, .7, -.2), (1.3, .62, 1.24), 24)])
    b.add(head.trim_by_plane((0, 1, 0), .24), 'stone')
    # Scales: shallow crescents in rows over the cheeks and back, cut into the stone's own colour.
    for row, z in enumerate((-.3, -.66, -1.02)):
        for k in range(5):
            for s in (-1, 1):
                t = np.radians(12 + k * 19 + (row % 2) * 9)
                center = np.array([s * np.cos(t) * 1.3, 1.5 + np.sin(t) * 1.36, z])
                out = np.array([s * np.cos(t), np.sin(t), -.25 * row])
                out /= np.linalg.norm(out)
                pitch, yaw = np.degrees(np.arcsin(out[1])), np.degrees(np.arctan2(out[0], out[2]))
                arc = mf.Manifold.revolve(mf.CrossSection([np.array([(.2, -.12), (.245, -.12), (.245, .3), (.2, .3)], float)]), 14, 180)
                b.cut(arc.rotate((0, 0, 90)).rotate((-pitch, 0, 0)).rotate((0, yaw, 0)).translate(tuple(center)), 'stone_cut')
    b.cut(mf.Manifold.batch_hull([ball((0, 1.24, 1.3), (.74, .44, .5), 18), ball((0, 1.12, .3), (.5, .3, .3), 14)]), 'stone_dark')
    a.join(b.build_solid())
    # Down-turned lips, thick as a hero's arm.
    lip = [(np.cos(t) * .84, 1.24 + np.sin(t) * .5 - .16 * np.cos(t) ** 2, 1.12 + .14 * np.sin(t) ** 2 - .16 * np.cos(t) ** 2) for t in np.linspace(0, 2 * np.pi, 25)]
    a.add(bend(lip, [.19 + .035 * np.sin(t) for t in np.linspace(0, 2 * np.pi, 25)], 10), 'stone')
    for s in (-1, 1):
        a.add(ball((s * .84, 1.05, .96), (.24, .24, .24), 12), 'stone')
        a.add(ball((s * .22, 1.98, 1.14), (.09, .06, .08), 8), 'stone_dark')
        eye = np.array([s * 1.0, 2.14, .52])
        a.add(ball(tuple(eye), (.36, .44, .44), 18), 'stone')
        a.add(ball(tuple(eye + (s * .14, .0, .1)), (.28, .33, .33), 16), 'liquid')
        a.add(ball(tuple(eye + (s * .36, .02, .2)), (.09, .13, .13), 10), 'socket')
        a.add(sweep([(s * .82, 2.44, .98), (s * 1.16, 2.62, .72), (s * 1.26, 2.52, .26), (s * 1.1, 2.3, -.02)], [.1, .17, .16, .08], 11, 9), 'stone_dark')
        # Pectoral fins: a scalloped fan with raised ribs.
        fin = part(a)
        rim = [(np.cos(np.radians(t)) * r, np.sin(np.radians(t)) * r) for t, r in ((62, .8), (48, 1.06), (36, .96), (22, 1.2), (8, 1.04), (-8, 1.18), (-22, .98), (-36, 1.02), (-50, .72))]
        fin.add(facade(outline([(0, .22), *rim, (0, -.28)]), .16, -.08), 'stone_dark')
        for t, r in ((48, 1.04), (22, 1.17), (-8, 1.15), (-36, 1.0)):
            c, q = np.cos(np.radians(t)), np.sin(np.radians(t))
            fin.add(rod((c * .1, q * .1, 0), (c * r, q * r, 0), .12, 8), 'stone')
        shape = fin.build_solid().rotate((0, 34, 0)).translate((1.12, 1.12, -.1))
        a.join(shape if s > 0 else shape.mirror((1, 0, 0)))
        for k in range(3):
            z = -.02 - k * .2
            a.add(sweep([(s * 1.14, 1.9, z + .2), (s * 1.34, 1.56, z + .12), (s * 1.3, 1.1, z + .16)], [.05, .09, .05], 9, 8), 'stone_dark')
    # The dorsal crest.
    crest = part(a)
    tips = ((.62, 2.7, .3), (.3, 3.4, .42), (-.12, 3.86, .5), (-.6, 3.8, .5), (-1.05, 3.4, .42), (-1.4, 2.8, .3))
    web = [(.72, 2.4), *[p for k, (z, y, _) in enumerate(tips) for p in ([(z, y)] + ([((z + tips[k + 1][0]) / 2, (y + tips[k + 1][1]) / 2 - .24)] if k + 1 < len(tips) else []))], (-1.3, 2.0), (-.4, 2.3)]
    crest.add(facade(outline(web), .18, -.09).rotate((0, -90, 0)), 'stone_dark')
    for z, y, _ in tips:
        root = np.array([0, 2.45, z * .62 - .1])
        crest.add(bend([tuple(root), (0, (root[1] + y) / 2, (root[2] + z) / 2), (0, y + .08, z)], [.15, .12, .05], 8), 'stone')
    a.join(crest.build_solid())
    for x, y, z, r in ((.5, 2.88, -.62, .46), (-.62, 2.72, -.74, .5), (-1.14, 1.94, -.86, .36), (1.22, .34, 1.02, .34), (-1.3, .34, .98, .4), (1.2, 1.46, -.96, .34), (-.34, 2.95, .1, .28)):
        a.add(ball((x, y, z), (r, r * .36, r * .86), 14), 'moss')
        a.add(ball((x + r * .5, y - .02, z + r * .4), (r * .5, r * .3, r * .5), 12), 'moss')
    # Weed trailing down its cheek, barnacles by its fin.
    a.add(sweep([(.62, 2.9, -.3), (1.0, 2.6, -.16), (1.24, 2.1, -.2), (1.34, 1.6, -.24)], [.07, .08, .07, .04], 13, 7), 'moss')
    a.add(sweep([(-.6, 2.78, -.5), (-1.12, 2.36, -.38), (-1.36, 1.72, -.44), (-1.36, 1.1, -.4)], [.07, .08, .07, .04], 13, 7), 'moss')
    for x, y, z, r in ((1.0, .42, 1.36, .13), (.82, .4, 1.46, .1), (-.92, .4, 1.4, .12), (-1.12, .4, 1.3, .09), (1.16, .38, 1.5, .08)):
        a.add(lathe([(r * 1.3, -.1), (r, .08), (r * .6, .12)], 9).translate((x, y - .06, z)), 'bone')
    return a.build()


def frog_statue():
    """A squat stone frog on a carved block (2.7 m tall): bulging lidded eyes, a wide groove of a mouth, warty shoulders
    and long toes gripping the slab, moss on its back."""
    a, rng = Assembly(), random('frog_statue')
    stones(a, rng, -.88, .88, 0, .24, 1.7, 0, 1, 'stone_dark', span=(.5, .8))
    a.add(block((1.52, .46, 1.46), (0, .44, 0), .06), 'stone_dark')
    a.add(block((1.8, .18, 1.72), (0, .74, 0), .055), 'stone')
    b = part(a)
    b.add(mf.Manifold.batch_hull([ball((0, 1.34, -.26), (.74, .62, .62), 20), ball((0, 1.78, .24), (.72, .36, .5), 20), ball((0, 1.12, .16), (.58, .34, .42), 16)]), 'stone')
    b.cut(bend([(x, 1.68 + .1 * (x / .74) ** 2, .24 + .53 * np.sqrt(max(0, 1 - (x / .8) ** 2))) for x in np.linspace(-.76, .76, 13)], [.045] * 13, 7), 'stone_cut')
    for s in (-1, 1):
        b.cut(ball((s * .13, 1.92, .7), (.04, .035, .06), 7), 'stone_cut')
    a.join(b.build_solid())
    a.add(mf.Manifold.batch_hull([ball((0, 1.46, .4), (.5, .2, .3), 16), ball((0, 1.1, .3), (.42, .22, .28), 14)]), 'stone_light')
    for s in (-1, 1):
        a.add(ball((s * .44, 2.14, .2), (.29, .3, .3), 16), 'stone')
        a.add(ball((s * .49, 2.17, .32), (.2, .2, .21), 14), 'liquid')
        a.add(ball((s * .53, 2.18, .49), (.07, .11, .06), 8), 'socket')
        a.add(sweep([(s * .24, 2.3, .4), (s * .46, 2.44, .42), (s * .7, 2.3, .3)], [.07, .1, .07], 8, 8), 'stone')
        a.add(ball((s * .74, 1.12, -.24), (.34, .42, .58), 16), 'stone')
        a.add(ball((s * .84, .9, .14), (.22, .12, .34), 12), 'stone')
        a.add(sweep([(s * .5, 1.44, .3), (s * .72, 1.16, .54), (s * .56, .9, .62)], [.2, .17, .15], 9, 10), 'stone')
        for t in (-1, 0, 1):
            x = s * .56 + t * .15
            a.add(sweep([(s * .56, .9, .6), (x, .88, .74), (x * 1.0 + t * .05, .84, .84)], [.1, .075, .085], 6, 8), 'stone')
            a.add(sweep([(s * .84, .9, .3), (s * .84 + t * .1, .88, .5), (s * .84 + t * .13, .84, .56)], [.1, .07, .08], 6, 8), 'stone')
        for x, y, z, r in ((.5, 1.82, -.36, .1), (.36, 1.88, -.6, .08), (.7, 1.6, -.12, .08), (.92, 1.42, -.3, .07), (.86, 1.4, .0, .06)):
            a.add(ball((s * x, y, z), (r, r, r), 9), 'stone')
    for x, y, z, r in ((-.12, 1.94, -.34, .42), (.24, 1.86, -.56, .3), (.72, .84, .62, .2), (-.8, .84, -.6, .26)):
        a.add(ball((x, y, z), (r, r * .36, r * .85), 13), 'moss')
    a.add(sweep([(-.4, 1.94, -.3), (-.78, 1.6, -.4), (-.98, 1.2, -.36), (-1.0, .8, -.3)], [.06, .07, .05], 11, 7), 'moss')
    return a.build()


KINDS = {
    'smugglers_barge': smugglers_barge, 'cargo_crane': cargo_crane, 'market_stall': market_stall, 'hammock': hammock,
    'map_board': map_board, 'rat_throne': rat_throne, 'rat_door': rat_door,
    'fish_idol': fish_idol, 'frog_statue': frog_statue,
}
