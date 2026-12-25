"""Pieces for the Mines' common rooms: the kobolds' camp and the rail junction.

Same rules as `mining` and `sewer`: chunky beside the 2.2 m hero, no lever, crank or hand wheel. The kobolds' own things
are built for someone half the hero's height, from what the mine left lying about. Floor props stand on y = 0 facing +Z.
"""

import numpy as np
import manifold3d as mf
from items.furnishing_kit import (around, ball, block, board, coin, coin_heap, cushion, framed, keg, lantern, part, planks, post,
                                  random, ring, rivet, rod, square_post, strut, sweep, torus)
from items.mining import _RAIL_PROFILE, _crystal_spire, _rock_chunk
from items.solid import Assembly, lathe, loop

PLATE = .07  # the turntable's deck, just under the rails that cross it


# ---------------------------------------------------------------------------- kobold camp

def _sheet(points, thickness=.07):
    """A cloth panel through three or four corners."""
    return mf.Manifold.batch_hull([ball(p, (thickness,) * 3, 6) for p in points])


def hide_tent():
    """A kobold's tent (1.9 m tall, 2.6 m deep): patched hides sagging over crooked mine timbers, its flap thrown open."""
    a, rng = Assembly(), random('hide_tent')
    front, back, top = 1.2, -1.2, 1.62
    for z, lean in ((front, .06), (back, -.05)):
        for s in (-1, 1):
            a.add(rod((s * 1.22, -.02, z), (-s * .2 + lean, top + .34, z), .09, 7), 'wood')
        a.add(torus(.13, .05, top + .05, 9, 6).translate((lean, 0, z)), 'rope')
    a.add(rod((.04, top + .04, front + .2), (-.05, top - .02, back - .2), .085, 7), 'wood_dark')
    for s in (-1, 1):
        for k, z0 in enumerate(np.linspace(back, front, 5)[:-1]):
            z1 = z0 + (front - back) / 4
            sag = .1 if k in (1, 2) else .02
            ridge, eave = (.0, top + .04 - sag * .6), (s * (1.14 + .05 * (k % 2)), .1)
            mid = ((ridge[0] + eave[0]) / 2 - s * sag, (ridge[1] + eave[1]) / 2 - sag)
            slot = ('leather', 'linen', 'leather', 'clay_dark')[(k + (s > 0)) % 4] if k != 1 else 'linen'
            for p, q in ((ridge, mid), (mid, eave)):
                a.add(_sheet([(*p, z0 - .03), (*p, z1 + .03), (*q, z0 - .03), (*q, z1 + .03)]), 'linen' if slot == 'clay_dark' else slot)
        a.add(_sheet([(s * .1, 1.5, front + .02), (s * .62, .96, front + .06), (s * 1.16, .1, front + .16), (s * .84, .14, front + .3)], .06), 'leather')
    a.add(_sheet([(0, top, back), (-1.1, .08, back), (1.1, .08, back)], .05), 'leather')
    # Patches with fat stitches.
    for s, z, y in ((1, .3, .9), (-1, -.4, .8), (1, -.7, .6)):
        x = s * (1.14 * (1 - y / 1.7) + (-.05 if abs(z) < .6 else .06))
        frame = ((0, 0, -s * 54), (x, y, z))
        a.add(framed(block((.5, .08, .46), (0, .04, 0), .03), frame), 'clay' if s > 0 else 'clay_worn')
        for u in (-.18, 0, .18):
            for v in (-.23, .23):
                a.add(framed(block((.05, .06, .15), (u, .09, v), .015), frame), 'bone')
    # A straw bed shows inside.
    a.add(cushion((2.24, .26, 2.1), (0, .12, -.06), .5), 'hay')
    a.add(cushion((.7, .22, .4), (0, .32, -.7), .6), 'linen')
    for s, z in ((-1, front), (1, front), (-1, back), (1, back), (-1, 0), (1, 0)):
        a.add(rod((s * 1.3, .16, z * .7), (s * 1.42, -.02, z * .7), .07, 6), 'wood_dark')
        a.add(rod((s * 1.1, .22, z * .7), (s * 1.34, .1, z * .7), .045, 6), 'rope')
    return a.build()


def camp_cookfire():
    """The camp's cooking fire (2.4 m tall): fat stones round logs, three crooked poles over it and a lidded iron pot on a
    chain. The lit scene adds the fire."""
    a, rng = Assembly(), random('camp_cookfire')
    a.add(post(1.06, -.02, .1, sides=14), 'coal')
    for k, d in enumerate(around(10, .1)):
        a.add(_rock_chunk(tuple(d * .98 + (0, .18, 0)), (.52, .42, .46), rng, tilt_deg=rng.uniform(-10, 10), slot='stone' if k % 3 else 'stone_dark'))
    for d in around(5, .5):
        a.add(rod(tuple(d * .66 + (0, .14, 0)), tuple(-d * .06 + (0, .5, 0)), .12, 7), 'bark')
    for k, d in enumerate(around(3, .35)):
        a.add(rod(tuple(d * 1.3 + (0, -.02, 0)), tuple(-d * .2 + (0, 2.46 + .08 * k, 0)), .09, 7), 'wood')
    a.add(torus(.16, .06, 2.16, 10, 6), 'rope')
    a.add(torus(.17, .06, 2.26, 10, 6), 'rope')
    a.add(rod((0, 2.2, 0), (0, 1.5, 0), .05, 6), 'iron')
    a.add(lathe([(.001, .74), (.34, .78), (.52, 1.0), (.5, 1.24), (.44, 1.32)], 16), 'pot')
    a.add(torus(.46, .07, 1.32, 16, 6), 'iron')
    a.add(lathe([(.48, 1.34), (.4, 1.44), (.12, 1.54), (.001, 1.56)], 16), 'iron')
    a.add(loop((0, 1.6, 0), (.14, .13), .045, 10), 'band')
    for s in (-1, 1):
        a.add(rod((s * .5, 1.24, 0), (0, 1.86, 0), .04, 6), 'iron')
    return a.build()


def lookout_platform():
    """A kobold lookout (2.3 m tall): scrap planks on two kegs and a post, a rail on two sides, a ladder and a rag flag."""
    a, rng = Assembly(), random('lookout_platform')
    keg(a, (-.6, .56, -.5), .46, 1.14)
    keg(a, (.6, .56, -.5), .46, 1.14, slot='wood_dark')
    square_post(a, rng, .26, 0, 1.2, -.66, .56, 'wood_dark')
    square_post(a, rng, .26, 0, 1.2, .66, .56, 'wood_dark')
    planks(a, rng, 2.2, 1.9, .15, ((0, 0, 0), (0, 1.2, 0)), count=5, chips=2)
    for x, z, y in ((-.96, -.8, 2.1), (.96, -.8, 2.04), (.96, .76, 1.96)):
        square_post(a, rng, .17, 1.2, y, x, z)
    strut(a, rng, (-1.04, 1.84, -.82), (1.06, 1.94, -.82), .15, 'wood_dark')
    strut(a, rng, (.98, 1.92, -.9), (.98, 1.76, .88), .15, 'wood_dark')
    for s in (-1, 1):
        strut(a, rng, (-.4 + s * .3, -.02, 1.5), (-.4 + s * .3, 1.34, .92), .13)
    for k in range(3):
        y = .34 + .36 * k
        a.add(rod((-.76, y, 1.42 - .43 * y / 1.0 * .98), (-.04, y, 1.42 - .43 * y / 1.0 * .98), .065, 7), 'wood_light')
    a.add(rod((-.96, 1.9, -.8), (-1.0, 3.0, -.84), .065, 7), 'wood')
    a.add(mf.Manifold.batch_hull([ball(p, (.05, .05, .05), 6) for p in ((-1.0, 2.94, -.84), (-1.0, 2.44, -.84), (-.5, 2.78, -.72), (-.52, 2.46, -.74))]), 'cloth_red')
    a.add(mf.Manifold.batch_hull([ball(p, (.05, .05, .05), 6) for p in ((-.5, 2.78, -.72), (-.52, 2.46, -.74), (-.16, 2.6, -.86))]), 'cloth_red')
    return a.build()


def drying_line():
    """Washing day underground (3 m wide): a sagging rope between two crooked posts, rags, a fish and a stolen sock."""
    a, rng = Assembly(), random('drying_line')
    for s in (-1, 1):
        a.add(rod((s * 1.5, -.02, 0), (s * 1.42, 1.9, 0), .11, 8), 'wood')
        a.add(_rock_chunk((s * 1.5, .16, .02), (.62, .4, .56), rng, slot='rock'))
        a.add(torus(.12, .05, 1.7, 9, 6).translate((s * 1.43, 0, 0)), 'rope')
    line = lambda x: 1.7 - .24 * (1 - (x / 1.42) ** 2)
    a.add(sweep([(x, line(x), 0) for x in np.linspace(-1.44, 1.44, 7)], [.045], 14, 6), 'rope')
    for x, w, drop, slot in ((-.98, .5, .72, 'linen'), (-.36, .56, .86, 'cloth_blue'), (.94, .44, .62, 'cloth_red')):
        y = line(x)
        for z, d in ((.05, drop), (-.05, drop * .7)):
            a.add(mf.Manifold.batch_hull([block((w, .1, .07), (x, y + .02, z), .02), block((w * .92, .1, .07), (x + .03, y - d, z * 1.9), .02)]), slot)
        for t in (-.3, .3):
            a.add(block((.07, .2, .2), (x + w * t, y + .03, 0), .02), 'wood_light')
    y = line(.34)
    a.add(rod((.34, y, 0), (.34, y - .2, 0), .035, 6), 'rope')
    fish = part(a)
    fish.add(ball((0, -.46, 0), (.17, .34, .1), 12), 'band')
    fish.add(mf.Manifold.batch_hull([ball((0, -.74, 0), (.05, .05, .04), 6), ball((-.2, -1.0, 0), (.04, .04, .03), 6), ball((.2, -1.0, 0), (.04, .04, .03), 6)]), 'band')
    fish.add(mf.Manifold.batch_hull([ball((.12, -.36, 0), (.04, .04, .03), 6), ball((.26, -.54, 0), (.04, .04, .03), 6), ball((.12, -.56, 0), (.04, .04, .03), 6)]), 'iron')
    fish.add(ball((0, -.13, 0), (.06, .06, .05), 7), 'band')
    a.join(fish.build_solid().translate((.34, y, 0)))
    return a.build()


def straw_nest():
    """A kobold's nest (1.5 m across): a ring of heaped straw round a rag blanket, a bone and a shiny coin in it."""
    a, rng = Assembly(), random('straw_nest')
    a.add(torus(.55, .19, .14, 18, 8).scale((1.06, 1, .96)), 'hay')
    a.add(post(.54, 0, .14, sides=16), 'straw_dark')
    for k in range(30):
        t = 2 * np.pi * k / 30 + rng.uniform(-.1, .1)
        d, side = np.array([np.cos(t), 0, np.sin(t)]), np.array([-np.sin(t), 0, np.cos(t)])
        c = d * rng.uniform(.44, .7) + (0, .26 + rng.uniform(-.06, .06), 0)
        span = side * .26 + d * rng.uniform(-.12, .2) + (0, rng.uniform(-.1, .06), 0)
        a.add(rod(tuple(c - span), tuple(c + span), .042, 5), 'hay' if k % 3 else 'straw_dark')
    a.add(cushion((.86, .2, .62), (0, .2, 0), .6).rotate((0, 24, 0)), 'linen')
    a.add(cushion((.4, .2, .28), (-.22, .32, -.14), .6).rotate((0, 24, 0)), 'cloth_green')
    a.add(coin((.2, .33, .1), .13, (12, 0, 8)), 'gold')
    a.cut(block((4, 1, 4), (0, -.5, 0), 0), 'hay')
    return a.build()


def kobold_hoard():
    """What the kobolds have dug up and stolen (2.2 m across): a heap of ore, coins and crystals round an upturned
    miner's helmet, a candle stub still on it."""
    a, rng = Assembly(), random('kobold_hoard')
    for at, size, slot in (((-.5, .3, -.3), (1.0, .8, .9), 'rock'), ((.4, .26, -.4), (.96, .7, .84), 'rock_dark'), ((0, .56, -.44), (.8, .7, .7), 'rock'), ((-.86, .18, .2), (.6, .44, .52), 'rock_dark'),
                           ((-.3, .66, -.1), (.44, .36, .4), 'ore_gold'), ((.46, .5, -.22), (.42, .34, .38), 'ore_gold'), ((.1, .96, -.42), (.4, .34, .38), 'ore_gold'), ((-.82, .5, -.24), (.36, .3, .32), 'ore_gold')):
        a.add(_rock_chunk(at, size, rng, tilt_deg=rng.uniform(-14, 14), slot=slot))
    coin_heap(a, rng, (.34, 0, .42), .68, .34, 16)
    for at, h, r, tilt in (((-.98, .1, -.2), .8, .17, (0, 0, 22)), ((.74, .1, -.42), .92, .18, (-8, 0, -20)), ((.78, .1, .02), .56, .13, (10, 0, -34))):
        a.add(_crystal_spire(r, h, tilt, at), 'ore_crystal_blue')
    b = part(a)
    b.add(lathe([(.001, 0), (.22, .05), (.36, .24), (.38, .4)], 14), 'steel')
    b.add(ring(.32, .5, .36, .46, 14), 'band')
    b.cut(lathe([(.001, .1), (.2, .14), (.31, .3), (.33, .6)], 14), 'iron_dark')
    b.add(lathe([(.001, .2), (.32, .3), (.2, .44), (.001, .5)], 12), 'gold')
    a.join(b.build_solid().rotate((16, 0, 10)).translate((-.42, .06, .52)))
    a.cut(block((6, 2, 6), (0, -1.0, 0), 0), 'rock')
    return a.build()


# ---------------------------------------------------------------------------- rail junction

def rail_turntable():
    """A flush turntable (3.8 m across) where the mine's tracks cross: a plank deck in a bolted iron ring. Walkable."""
    a, rng = Assembly(), random('rail_turntable')
    a.add(ring(1.64, 1.94, 0, PLATE + .025, 28), 'iron')
    for d in around(12, .13):
        a.add(ball(tuple(d * 1.79 + (0, PLATE + .02, 0)), (.075, .035, .075), 7), 'bolt')
    disc = post(1.7, 0, 1, sides=28)
    for k, x in enumerate(np.linspace(-1.5, 1.5, 9)):
        a.add(block((.37, PLATE - rng.uniform(0, .012), 3.4), (x, PLATE / 2 - .006, 0), .014) ^ disc, 'wood' if k % 3 else 'wood_dark')
    a.add(post(1.68, 0, PLATE * .5, sides=28), 'wood_dark')
    rail = mf.Manifold.extrude(mf.CrossSection([_RAIL_PROFILE]), 3.98).translate((0, 0, -1.99))
    for s in (-1, 1):
        a.add(rail.translate((s * .5, 0, 0)), 'iron')
        # The crossing rails are cut where a wheel's flange passes the others.
        cross = rail.rotate((0, 90, 0)).translate((0, 0, s * .5))
        for t in (-1, 1):
            cross = cross - block((.16, .4, .4), (t * .5 - t * .1, .1, s * .5), 0)
        a.add(cross, 'iron')
        a.add(block((.3, .05, 3.2), (s * .5, .055, 0), .01) ^ disc, 'iron_dark')
        a.add(block((3.2, .05, .3), (0, .055, s * .5), .01) ^ disc, 'iron_dark')
    return a.build(loose=True)


def ore_hopper():
    """An ore hopper (3.7 m tall) on splayed timber legs: a plank funnel heaped with rock and gold, an iron chute below."""
    a, rng = Assembly(), random('ore_hopper')
    for x in (-1, 1):
        for z in (-1, 1):
            a.add(mf.Manifold.batch_hull([block((.32, .1, .32), (x * 1.12, .05, z * .98), .02), block((.28, .1, .28), (x * .8, 2.3, z * .72), .02)]), 'wood')
            a.add(block((.46, .24, .46), (x * 1.1, .12, z * .97), .04), 'band')
    for s in (-1, 1):
        board(a, rng, (2.1, .2, .16), (0, 1.0, s * .92), 'wood_dark')
        board(a, rng, (.16, .2, 1.84), (s * 1.02, 1.0, 0), 'wood_dark')
        strut(a, rng, (-1.0, .4, s * .96), (.84, 2.0, s * .78), .17, 'wood_dark')
    b = part(a)
    outer = [block((1.0, .1, .9), (0, 1.7, 0), 0), block((2.1, .1, 1.9), (0, 2.5, 0), 0), block((2.3, .1, 2.1), (0, 3.2, 0), 0)]
    b.add(mf.Manifold.batch_hull(outer[:2]), 'wood')
    b.add(mf.Manifold.batch_hull(outer[1:]), 'wood')
    b.cut(mf.Manifold.batch_hull([block((1.8, .1, 1.6), (0, 2.6, 0), 0), block((2.02, .1, 1.82), (0, 3.4, 0), 0)]), 'wood_dark')
    for y in (2.74, 2.98):
        w = 2.06 + (y - 2.5) * .28
        groove = mf.CrossSection.square((4, 4), True) - mf.CrossSection.square((w, w - .2), True)
        b.cut(mf.Manifold.extrude(groove, .035).rotate((90, 0, 0)).translate((0, y, 0)), 'wood_dark')
    a.join(b.build_solid())
    for y, w, d in ((2.5, 2.2, 2.0), (3.2, 2.42, 2.22)):
        for s in (-1, 1):
            a.add(block((w, .2, .14), (0, y, s * (d / 2 - .07)), .03), 'wood_dark')
            a.add(block((.14, .21, d - .1), (s * (w / 2 - .07), y, 0), .03), 'wood_dark')
        for x in (-1, 1):
            for z in (-1, 1):
                a.add(block((.36, .28, .36), (x * (w / 2 - .12), y, z * (d / 2 - .12)), .04), 'band')
                a.add(rivet((x * (w / 2 - .12), y, z * (d / 2 + .06)), .06, (0, 0, z)), 'bolt')
    a.add(block((1.8, .5, 1.6), (0, 2.8, 0), .1), 'rock_dark')
    for k in range(13):
        t, r = 2.4 * k, .78 * np.sqrt((k + .3) / 13)
        size = rng.uniform(.46, .64)
        a.add(_rock_chunk((np.cos(t) * r, 3.36 - .34 * r, np.sin(t) * r * .88), (size, size * .8, size), rng, tilt_deg=rng.uniform(-20, 20), slot='ore_gold' if k % 4 == 1 else 'rock' if k % 2 else 'rock_dark'))
    chute = part(a)
    chute.add(mf.Manifold.batch_hull([block((.8, .5, .1), (0, 1.66, .3), .02), block((.66, .4, .1), (0, 1.12, 1.24), .02)]), 'iron')
    chute.cut(mf.Manifold.batch_hull([block((.58, .5, .1), (0, 1.8, .2), 0), block((.46, .4, .1), (0, 1.24, 1.4), 0)]), 'iron_dark')
    a.join(chute.build_solid())
    return a.build()


def rail_stack():
    """Spare track (3 m long): sleepers piled crosswise under a bundle of fat rails."""
    a, rng = Assembly(), random('rail_stack')
    for x in (-.96, 0, .96):
        board(a, rng, (.34, .26, 1.5), (x, .13, 0), 'wood_dark', chips=2)
    for k, z in enumerate((-.5, -.17, .17, .5)):
        board(a, rng, (2.7, .24, .3), (rng.uniform(-.1, .1), .37, z), 'wood', chips=2)
    for z, y in ((-.44, .6), (-.14, .6), (.16, .6), (.46, .6), (-.28, .8), (.02, .8), (.32, .8)):
        shift = rng.uniform(-.12, .12)
        for h, w, t in ((0, .22, .06), (.075, .08, .12), (.15, .16, .08)):
            a.add(block((3.0, t, w), (shift, y - .08 + h, z), .014), 'band')
    for x in (-1.0, 1.0):
        a.add(sweep([(x, .16, -.71), (x, .5, -.68), (x, .74, -.56), (x, .92, -.34), (x, .95, 0), (x, .93, .36), (x, .74, .58), (x, .5, .68), (x, .16, .71)], [.06], 18, 7), 'rope')
    return a.build()


KINDS = {
    'hide_tent': hide_tent, 'camp_cookfire': camp_cookfire, 'lookout_platform': lookout_platform, 'drying_line': drying_line,
    'straw_nest': straw_nest, 'kobold_hoard': kobold_hoard,
    'rail_turntable': rail_turntable, 'ore_hopper': ore_hopper, 'rail_stack': rail_stack,
}
