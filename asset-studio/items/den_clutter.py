"""What piles up in the nest rooms round their great nests: the rats' bones, the bats' cave rock and the slimes' goo.

Wall-side pieces stand with their back at z = 0 and face +Z.
"""

import numpy as np
from items.furnishing_kit import (ball, bone, floored, floorless, loft, random, skull, solid, sweep, wall_backed)
from items.great_nests import _guano, _guano_runs
from items.mining import _rock_chunk
from items.solid import Assembly
from items.waterworks import _melted


# ---------------------------------------------------------------------------- bones

def bone_drift():
    """Bones swept up against the wall (3 m wide, 1.2 m tall): a bank of filth stuck full of skulls, ribs and long bones."""
    a, rng = Assembly(), random('bone_drift')
    a.add(_melted([((0, 0, .3), (1.25, .92, .85)), ((-.85, 0, .35), (.8, .55, .75)), ((.9, 0, .4), (.75, .5, .7))], .14), 'soil')
    top = lambda x, z: max(.04, .86 * (1 - (x / 1.65) ** 2) * (1 - (z / 1.25) ** 2))
    for x, z, turn, size, tilt in ((-.1, .72, 8, 1.8, -8), (-.95, .72, -26, 1.45, -4), (.72, .86, 32, 1.5, 6), (.38, .34, -14, 1.35, -12), (-.5, .3, 24, 1.3, 14), (1.35, .55, 48, 1.2, 0)):
        skull(a, x, z, turn, top(x, z) - .1, tilt=tilt, size=size)
    for x, z, lean in ((-.75, .16, -.24), (-.3, .12, .1), (.75, .14, .26), (1.05, .18, .4)):
        a.add(sweep([(x, .3, z), (x + lean * .6, .86, z + .06), (x + lean, 1.2, z + .3), (x + lean * .9, 1.32, z + .6)], [.1, .1, .08, .04], 7, 6), 'bone')
    for k in range(17):
        x, z, t = rng.uniform(-1.4, 1.4), rng.uniform(.4, 1.25), rng.uniform(0, np.pi)
        half = np.array([np.cos(t), 0, np.sin(t)]) * rng.uniform(.26, .42)
        ends = [np.array([x, 0, z]) + s * half for s in (-1, 1)]
        bone(a, *[(p[0], top(p[0], p[2]) + .07, p[2]) for p in ends], rng.uniform(.06, .085), 4)
    return wall_backed(floorless(a))


def _scattered(name, reach, count, skulls, ribs=()):
    a, rng = Assembly(), random(name)
    for x, z, turn, size in skulls:
        skull(a, x, z, turn, -.02, tilt=rng.uniform(-18, 6), size=size)
    for x, z, turn in ribs:
        a.add(sweep([(-.34, .06, .1), (-.2, .07, -.1), (.08, .08, -.16), (.34, .06, .02)], [.07, .075, .07, .035], 6, 5).rotate((0, turn, 0)).translate((x, 0, z)), 'bone')
    for k in range(count):
        t, r, way = 2 * np.pi * (k + rng.uniform(-.25, .25)) / count, reach * rng.uniform(.45, 1), rng.uniform(0, np.pi)
        c, half = np.array([np.cos(t) * r, .08, np.sin(t) * r]), np.array([np.cos(way), 0, np.sin(way)]) * rng.uniform(.18, .34)
        bone(a, c - half, c + half, rng.uniform(.055, .08), 4)
    return floored(a, 'bone')


def bone_scatter_a():
    """Gnawed bones lying about (2 m across), a skull among them."""
    return _scattered('bone_scatter_a', .85, 6, ((.05, -.1, 25, 1.35),), ((-.6, .5, 40), (.5, .62, 160)))


def bone_scatter_b():
    """Gnawed bones lying about (2.3 m across), without a skull."""
    return _scattered('bone_scatter_b', 1.0, 7, (), ((.1, .05, 70), (-.6, -.7, 200)))


def bones_loose():
    """Two gnawed bones and a small skull (1 m across), for the gaps between bigger heaps."""
    a = Assembly()
    skull(a, -.2, .1, 35, -.02, tilt=-10, size=1.0)
    bone(a, (.1, .08, -.36), (.4, .08, .1), .065, 4)
    bone(a, (-.42, .07, -.32), (-.02, .07, -.4), .055, 4)
    return floored(a, 'bone')


# ---------------------------------------------------------------------------- cave rock

def _spire(a, rng, x, z, radius, height, lean=(0, 0), slot='crag', sides=7, rings=6):
    """A faceted dripstone from the floor up, ringed where it grew."""
    rows = []
    for k in range(rings):
        f = k / (rings - 1)
        r = radius * (1 - f) ** .8 * (1.12 if k % 2 else .9) + .05
        t = np.arange(sides) * 2 * np.pi / sides + (.4 if k % 2 else 0)
        grow = r * rng.uniform(.88, 1.1, sides)
        rows.append(np.stack([x + lean[0] * f + np.cos(t) * grow, np.full(sides, height * f - .1 * (k == 0)), z + lean[1] * f + np.sin(t) * grow], 1))
    a.add(loft(rows), slot)


def stalagmites_tall():
    """A stand of dripstones (2.4 m across, 2.7 m tall) grown together at the foot, guano on the floor round it."""
    a, rng = Assembly(), random('stalagmites_tall')
    for x, z, r, h, lean in ((0, 0, .62, 2.7, (.12, -.05)), (.68, .3, .44, 1.7, (.14, .06)), (-.62, .34, .4, 1.35, (-.12, .1)), (.2, -.62, .36, 1.1, (.05, -.12)), (-.2, .78, .27, .7, (0, .08))):
        _spire(a, rng, x, z, r, h, lean)
    for at, size in (((.35, .1, .7), (.6, .4, .5)), ((-.75, .1, -.3), (.7, .5, .6))):
        a.add(solid(_rock_chunk(at, size, rng, tilt_deg=rng.uniform(-10, 10))), 'crag')
    _guano(a, rng, ((.75, .85, .3), (-.8, .75, .26)))
    return floored(a, 'crag')


def stalagmites_low():
    """A low stand of dripstones (1.6 m across, 1.3 m tall)."""
    a, rng = Assembly(), random('stalagmites_low')
    for x, z, r, h, lean in ((0, 0, .42, 1.3, (-.08, .04)), (.5, .16, .32, .86, (.1, 0)), (-.42, .28, .28, .6, (-.06, .06)), (.1, -.46, .26, .5, (0, -.06))):
        _spire(a, rng, x, z, r, h, lean)
    return floored(a, 'crag')


def cave_ledge():
    """Rock broken out of the wall (3.4 m wide, 2 m tall): stepped slate blocks and a dripstone, streaked with guano."""
    a, rng = Assembly(), random('cave_ledge')
    for at, size in (((-.55, .7, .2), (1.7, 2.3, 1.4)), ((.7, .5, .3), (1.5, 1.6, 1.4)), ((-1.35, .3, .3), (1.0, 1.0, 1.1)), ((1.4, .24, .35), (.9, .8, 1.0)), ((.1, .2, 1.0), (.95, .7, .8)), ((-.85, .14, 1.1), (.6, .5, .55))):
        a.add(solid(_rock_chunk(at, size, rng, tilt_deg=rng.uniform(-7, 7))), 'crag')
    _spire(a, rng, .95, 1.05, .27, 1.0, (.05, .03))
    _guano_runs(a, rng, ((-.5, .45, .42, 1.0), (.72, .6, .34, .7)), .4, 2.6)
    return wall_backed(floorless(a), loose=True)


def cave_scree():
    """Slate chips fallen from the roof (2 m across), low enough to walk over."""
    a, rng = Assembly(), random('cave_scree')
    for k in range(17):
        t, r, s = k * 2.4 + rng.uniform(-.3, .3), .24 * np.sqrt(k) + .06, rng.uniform(.2, .48)
        a.add(solid(_rock_chunk((np.cos(t) * r, s * .16, np.sin(t) * r), (s, s * .7, s * .9), rng, tilt_deg=rng.uniform(-16, 16))), 'crag')
    return floored(a, 'crag')


def cave_rocks():
    """Three fallen slate blocks (1.2 m across, .5 m tall), for the gaps between bigger rocks."""
    a, rng = Assembly(), random('cave_rocks')
    for at, size in (((0, .2, 0), (.8, .72, .7)), ((.5, .1, .2), (.42, .4, .4)), ((-.36, .08, .4), (.36, .32, .34))):
        a.add(solid(_rock_chunk(at, size, rng, tilt_deg=rng.uniform(-14, 14))), 'crag')
    return floored(a, 'crag')


# ---------------------------------------------------------------------------- goo

def goo_curtain():
    """Goo run down the wall (2.8 m wide, from 3.3 m up): a thick lip with uneven runs, each ending in a fat drop or on the floor."""
    a = Assembly()
    a.add(sweep([(-1.35, 3.0, .02), (-.7, 3.22, .05), (0, 3.12, .06), (.7, 3.3, .05), (1.35, 3.05, .02)], [.12, .24, .28, .24, .12], 12, 8), 'slime')
    for x, foot, r in ((-1.12, 2.05, .13), (-.76, .9, .17), (-.36, 1.7, .15), (.02, 0, .22), (.44, 1.25, .16), (.8, 2.1, .13), (1.1, .55, .15)):
        ys = np.linspace(3.1, max(foot, .05), 6)
        a.add(sweep([(x + .05 * np.sin(k * 2.3 + x * 5), y, .05) for k, y in enumerate(ys)], [r * 1.35, r, r * .74, r * .66, r * .74, r], 10, 7), 'slime')
        a.add(ball((x + .05 * np.sin(5 * 2.3 + x * 5), max(foot, .05), .07), (r * 1.3, r * 1.6, r * 1.2), 8), 'slime')
    a.add(_melted([((.02, 0, .1), (.6, .24, .4)), ((.4, 0, .14), (.4, .13, .28))], .1), 'slime')
    return wall_backed(floorless(a), loose=True)


def goo_drift():
    """Goo banked up against the wall (3 m wide, 1.3 m tall), bubbling, a ribcage and a skull sunk in it."""
    a = Assembly()
    a.add(_melted([((-.2, 0, .2), (1.0, 1.25, .85)), ((.85, 0, .3), (.8, .7, .8)), ((-1.1, 0, .3), (.6, .55, .7)), ((.2, 0, 1.0), (.75, .26, .5)), ((-.8, 0, 1.0), (.5, .16, .4))], .12), 'slime')
    for at, r in (((.3, .82, .62), .2), ((-.72, .66, .72), .24), ((1.1, .46, .72), .17), ((-.05, .5, 1.0), .15), ((-.2, 1.2, .4), .15), ((.72, .26, 1.1), .12)):
        a.add(ball(at, (r, r, r), 8), 'slime')
    skull(a, .72, .68, 24, .5, tilt=-14, size=1.4)
    bone(a, (-.7, .9, .5), (-1.2, 1.42, .62), .09)
    bone(a, (.25, .2, 1.2), (.86, .3, 1.5), .085)
    return wall_backed(floorless(a))


def goo_spatter():
    """Goo flung over the floor (2.2 m across): flat splats and fat drops, low enough to walk through."""
    a, rng = Assembly(), random('goo_spatter')
    blobs = [((0, 0, 0), (.62, .09, .5)), ((.5, 0, .24), (.4, .07, .3)), ((-.42, 0, -.2), (.42, .08, .32)), ((.1, 0, -.5), (.3, .06, .26))]
    a.add(_melted(blobs, .07), 'slime')
    for k in range(9):
        t, r, s = 2 * np.pi * k / 9 + rng.uniform(-.3, .3), rng.uniform(.75, 1.1), rng.uniform(.07, .17)
        a.add(ball((np.cos(t) * r, 0, np.sin(t) * r), (s, s * .55, s * rng.uniform(.8, 1.4)), 9), 'slime')
    return floored(a, 'slime')


def goo_drops():
    """A few fat drops of goo (.9 m across), for the gaps between bigger puddles."""
    a, rng = Assembly(), random('goo_drops')
    for x, z, r in ((0, 0, .26), (.34, .14, .15), (-.24, .28, .13), (.12, -.34, .17), (-.36, -.14, .1)):
        a.add(ball((x, 0, z), (r, r * .5, r * rng.uniform(.85, 1.2)), 10), 'slime')
    return floored(a, 'slime')


KINDS = {f.__name__: f for f in (bone_drift, bone_scatter_a, bone_scatter_b, bones_loose,
                                 stalagmites_tall, stalagmites_low, cave_ledge, cave_scree, cave_rocks,
                                 goo_curtain, goo_drift, goo_spatter, goo_drops)}
