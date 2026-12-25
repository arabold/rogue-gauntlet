"""Set pieces for the rare rooms, which a run holds two of at most: the royal tomb, the walled rose garden, the hidden
distillery, the drowned forum, the giant geode, the lost caravan, the hall of hours and the Overlord's trophy hall.

One wonder per room and a few pieces that belong to nothing else, chunky beside the 2.2 m hero. Nothing here can be used:
no lever, crank or tap, and no face. Floor props stand on y = 0 facing +Z; pieces that stand against a wall keep their
back near z = 0 or behind their own depth. Glass is the game's (`scenes/props/rare/`), whose heights follow the constants.
"""

import numpy as np
import manifold3d as mf
from core import kit
from items.foliage import lump, rose
from items.furnishing_kit import (around, ball, bend, block, board, bone, coin_heap, crate, cushion, disc, facade, framed, hoop,
                                  horn, jag, keg, lantern, outline, padlock, part, planks, post, random, rect, ring, rod, skull,
                                  square_post, star, stones, strut, sweep, tied_sack, torus, wheel)
from items.garrison import _knight, great_helm
from items.mining import _crystal_spire, _rock_chunk
from items.solid import Assembly, lathe, loop
from items.torture import _gear


def _grounded(a, slot):
    """Everything stands on, or grows out of, the floor plane."""
    a.cut(block((40, 4, 40), (0, -2, 0), 0), slot)
    return a.build(loose=True)


def _arch(width, spring, lift=0.0, count=9):
    """A round arch's outline standing on y = `lift`."""
    t = np.linspace(0, np.pi, count)
    return outline([(-width / 2, lift), (width / 2, lift), *zip(np.cos(t) * width / 2, spring + np.sin(t) * width / 2)])


def _pointed(width, spring, rise, lift=0.0):
    """A pointed arch's outline: straight to `spring`, then two arcs meeting `rise` higher."""
    right = [(width / 2 * (1 - s ** 1.7), spring + rise * s) for s in np.linspace(0, 1, 6)]
    return outline([(-width / 2, lift), (width / 2, lift)] + right + [(-x, y) for x, y in right[-2::-1]])


def _crown(a, at, radius, frame=None, slot='gold', gem='cloth_red', points=6):
    """A fat crown around the Y axis: a rolled band, broad points with a ball on each, and a gem between them."""
    b, h = part(a), radius * .5
    b.add(ring(radius * .82, radius, 0, h, 18), slot)
    b.add(torus(radius * .95, radius * .11, h * .1, 18, 6), 'trim' if slot == 'gold' else slot)
    b.add(torus(radius * .95, radius * .09, h, 18, 6), 'trim' if slot == 'gold' else slot)
    for k, d in enumerate(around(points)):
        turn = 90 - np.degrees(np.arctan2(d[2], d[0]))
        tooth = facade(outline([(-radius * .36, h * .8), (radius * .36, h * .8), (0, h + radius * .72)]), radius * .16, radius * .8)
        b.add(tooth.rotate((0, turn, 0)), slot)
        b.add(ball(tuple(d * radius * .88 + (0, h + radius * .76, 0)), (radius * .15,) * 3, 8), 'trim' if slot == 'gold' else slot)
        if gem:
            b.add(ball(tuple(d * radius + (0, h * .52, 0)), (radius * .13,) * 3, 7), gem)
    a.join(framed(b.build_solid(), [frame or ((0, 0, 0), (0, 0, 0)), ((0, 0, 0), at)]))


class _Carved(Assembly):
    """An assembly whose leather is carved in the same stone as the rest."""

    def label(self, shape, slot):
        return super().label(shape, 'stone' if slot == 'leather' else slot)


# ---------------------------------------------------------------------------- the royal tomb

def king_tomb():
    """The first king's tomb (4.6 m wide): an armoured king carved in pale stone, crowned in gold, lying on an arcaded chest
    on a two-step dais, a crown on a post at each corner."""
    a, rng = Assembly(), random('king_tomb')
    stones(a, rng, -2.3, 2.3, 0, .24, 3.3, 0, 1, 'stone_dark', span=(.6, 1.0))
    stones(a, rng, -1.95, 1.95, .24, .48, 2.5, 0, 1, 'stone', span=(.6, 1.0))
    a.add(block((3.4, .2, 1.9), (0, .56, 0), .05), 'stone_dark')
    a.add(block((3.1, 1.0, 1.6), (0, 1.1, 0), .04), 'stone')
    for s in (0, 180):
        for x in (-1.12, -.37, .37, 1.12):
            a.cut(facade(_pointed(.52, .95, .32, .74), .3, .72).translate((x, 0, 0)).rotate((0, s, 0)), 'stone_cut')
    for s in (90, -90):
        for x in (-.37, .37):
            a.cut(facade(_pointed(.52, .95, .32, .74), .3, 1.47).translate((x, 0, 0)).rotate((0, s, 0)), 'stone_cut')
    a.add(block((3.5, .22, 2.0), (0, 1.66, 0), .06), 'stone_light')
    king = _Carved()
    king.slots = a.slots
    _knight(king, 0, 'sword', 'stone_light', 'stone', None)
    a.join(king.build_solid().scale((1.08,) * 3).rotate((-90, 0, 0)).rotate((0, 90, 0)).translate((1.36, 1.98, 0)))
    _crown(a, (-1.12, 2.3, 0), .52, ((0, 0, 90), (0, 0, 0)), points=7)
    for x in (-2.0, 2.0):
        for z in (-1.32, 1.32):
            a.add(block((.62, .2, .62), (x, .3, z), .04), 'stone')
            a.add(block((.46, .8, .46), (x, .66, z), .05), 'stone')
            a.add(block((.62, .16, .62), (x, 1.12, z), .04), 'stone_light')
            _crown(a, (x, 1.2, z), .28, slot='stone_light', gem=None, points=5)
    return _grounded(a, 'stone_dark')


def crown_pedestal():
    """The king's crown on a tasselled crimson cushion (1.5 m wide, 2.2 m tall)."""
    a, rng = Assembly(), random('crown_pedestal')
    stones(a, rng, -.7, .7, 0, .24, 1.4, 0, 1, 'stone_dark')
    a.add(lathe([(.5, .22), (.4, .4), (.36, .8), (.44, 1.0), (.62, 1.08), (.62, 1.22)], 8).rotate((0, 22.5, 0)), 'stone')
    a.add(cushion((1.3, .34, 1.3), (0, 1.36, 0), .6), 'cloth_red')
    for x in (-1, 1):
        for z in (-1, 1):
            a.add(ball((x * .55, 1.34, z * .55), (.13, .12, .13), 8), 'trim')
            a.add(lathe([(.05, 0), (.11, -.3), (.08, -.32)][::-1], 7).translate((x * .6, 1.28, z * .6)), 'trim')
    _crown(a, (0, 1.44, 0), .5, ((6, 12, 0), (0, 0, 0)))
    return _grounded(a, 'stone_dark')


def crossed_swords():
    """Two ceremonial greatswords crossed on a stone rack (2.4 m wide, 2.9 m tall)."""
    a, rng = Assembly(), random('crossed_swords')
    stones(a, rng, -1.15, 1.15, 0, .3, 1.0, 0, 1, 'stone_dark')
    for x in (-.72, .72):
        a.add(block((.42, 1.1, .5), (x, .8, -.12), .06), 'stone')
        a.add(block((.56, .2, .62), (x, 1.4, -.12), .05), 'stone_light')
    a.add(block((1.6, .34, .34), (0, 1.0, -.14), .05), 'stone')
    for s in (-1, 1):
        b = part(a)
        b.add(mf.Manifold.batch_hull([block((.34, 1.7, .05), (0, .95, 0), .01), block((.2, 1.75, .13), (0, .95, 0), .03), block((.04, .1, .04), (0, .0, 0), .01)]), 'steel')
        b.add(sweep([(-.44, 1.92, 0), (-.2, 1.84, 0), (0, 1.86, 0), (.2, 1.84, 0), (.44, 1.92, 0)], [.1, .09, .11, .09, .1], 10, 8), 'gold')
        b.add(rod((0, 1.85, 0), (0, 2.42, 0), .085, 8), 'leather')
        b.add(ball((0, 2.5, 0), (.16, .16, .12), 10), 'gold')
        b.add(ball((0, 2.5, .1), (.07, .07, .05), 8), 'cloth_red')
        a.join(b.build_solid().translate((0, -1.0, 0)).rotate((0, 0, s * 27)).translate((0, 1.36, .17 + s * .07)))
    return _grounded(a, 'stone_dark')


def shield_niche():
    """The royal arms (2.9 m wide, 3.6 m tall, back to the wall): a great blue shield under a round stone arch."""
    a, rng = Assembly(), random('shield_niche')
    for x in (-1.1, 1.1):
        a.add(block((.78, .3, .86), (x, .15, .43), .05), 'stone_dark')
        for k in range(4):
            board(a, rng, (.6 + .05 * (k % 2), .43, .64), (x, .51 + k * .425, .33), 'stone', chip_slot='stone_dark')
        a.add(block((.76, .22, .8), (x, 2.08, .4), .05), 'stone_light')
    for k in range(7):
        t = np.radians(180 * (k + .5) / 7)
        v = block((.68, .56, .66), (0, 0, 0), .05).rotate((0, 0, np.degrees(t) - 90)).translate((np.cos(t) * 1.1, 2.18 + np.sin(t) * 1.1, .33))
        a.add(v, 'stone_light' if k == 3 else 'stone')
    a.add(facade(_arch(1.9, 2.18), .14, 0), 'stone_dark')
    shape = outline([(-.72, .72), (-.4, .82), (0, .76), (.4, .82), (.72, .72), (.72, -.05), (.5, -.62), (0, -1.02), (-.5, -.62), (-.72, -.05)])
    b = part(a)
    b.add(facade(shape, .16, 0), 'gold')
    b.add(facade(shape.offset(-.12), .2, .02), 'cloth_blue')
    b.add(facade(star(5, .4, .18, (0, .16)), .1, .17), 'trim')
    b.add(facade(rect(.86, .13, (0, -.42)), .08, .17), 'trim')
    a.join(b.build_solid().rotate((-4, 0, 0)).translate((0, 1.72, .3)))
    a.add(block((.9, .3, .5), (0, .64, .3), .06), 'stone')
    a.add(block((1.5, .5, .56), (0, .25, .3), .06), 'stone_dark')
    return _grounded(a, 'stone_dark')


def royal_banner():
    """The king's standard on a stone foot (1.5 m wide, 3.9 m tall), blue with a gold star."""
    a = Assembly()
    a.add(lathe([(.62, 0), (.62, .2), (.46, .28), (.46, .46), (.3, .56)], 8), 'stone')
    a.add(rod((0, .4, 0), (0, 3.55, 0), .1, 8), 'wood')
    a.add(ball((0, 3.68, 0), (.17, .2, .17), 10), 'gold')
    a.add(rod((-.76, 3.3, .1), (.76, 3.3, .1), .09, 8), 'wood_dark')
    for s in (-1, 1):
        a.add(ball((s * .8, 3.3, .1), (.14, .14, .14), 10), 'gold')
    cloth = outline([(-.6, 3.34), (.6, 3.34), (.6, 1.5), (.3, 1.24), (0, 1.0), (-.3, 1.24), (-.6, 1.5)])
    a.add(facade(cloth, .1, .13), 'gold')
    a.add(facade(cloth.offset(-.1), .14, .11), 'cloth_blue')
    a.add(facade(star(5, .36, .16, (0, 2.4)), .06, .22), 'trim')
    a.add(facade(disc(.14, (0, 1.68), 12), .06, .22), 'trim')
    return _grounded(a, 'stone')


# ---------------------------------------------------------------------------- the walled rose garden

def _vine(a, rng, path, radius=.07, leaves=6, roses=2, size=.2, out=(0, .3, 1)):
    """A thorny green vine along `path` with leaves and open roses turned toward `out`."""
    points = kit.spline(path, max(10, len(path) * 4))
    a.add(bend(points, np.linspace(radius, radius * .55, len(points)), 6), 'bark')
    for k in range(leaves):
        p = points[int((k + .6) / leaves * (len(points) - 1))]
        way = rng.uniform(-1, 1, 3) * (1, .7, .4) + np.asarray(out) * .5
        way /= np.linalg.norm(way)
        side = np.cross(way, (0, 1, .2))
        side /= np.linalg.norm(side)
        reach, lift = .3, np.cross(side, way) * .05
        a.add(kit.hull(np.array([p, p + way * reach, p + way * reach * .5 + side * .12 + lift, p + way * reach * .5 - side * .12 + lift,
                                 p + way * reach * .5 - lift]), 'leaf'), 'leaf' if k % 2 else 'moss')
    for k in range(roses):
        p = points[int((k + .75) / roses * (len(points) - 1))]
        rose(a, p + np.asarray(out) * .1, np.asarray(out) + rng.uniform(-.35, .35, 3), size * rng.uniform(.9, 1.15))


def rose_tree():
    """An old rose tree (3.8 m tall) with a gnarled trunk and a round crown of giant roses, in a stone ring of earth."""
    a, rng = Assembly(), random('rose_tree')
    for k in range(14):
        t = 360 * k / 14
        a.add(block((.74, .5, .4), (0, 0, 0), .06).rotate((0, rng.uniform(-3, 3), rng.uniform(-2, 2))).translate((0, .24 + rng.uniform(-.02, .03), 1.55)).rotate((0, t, 0)),
              'stone' if k % 3 else 'stone_dark')
    a.add(lathe([(1.42, 0), (1.42, .34), (.9, .42), (.2, .52)], 18), 'soil')
    for k, d in enumerate(around(5, .4)):
        a.add(bend(kit.spline([tuple(d * .95 + (0, .3, 0)), tuple(d * .42 + (0, .55, 0)), tuple(d * .24 + (0, 1.0, 0)), (0, 1.6, 0)], 9), np.linspace(.12, .24, 10), 7), 'bark')
    side = [(-.02, .4, 0), (.2, .95, .08), (-.1, 1.5, -.05), (.1, 2.1, .02)]
    a.add(bend(kit.spline(side, 12), np.linspace(.38, .27, 13), 9), 'bark')
    for d in around(5, .9):
        a.add(bend(kit.spline([(0, 1.6, 0), tuple(d * .5 + (0, 2.0, 0)), tuple(d * .9 + (0, 2.4, 0))], 7), np.linspace(.2, .1, 8), 7), 'bark')
    lobes = [((0, 3.0, 0), 1.05)] + [(tuple(d * .86 + (0, 2.5 + .14 * (k % 2), 0)), .74) for k, d in enumerate(around(6))]
    for k, (at, r) in enumerate(lobes):
        a.add(lump(rng, at, (r, r * 1.2, r), 'leaf' if k % 2 else 'moss', 26), 'leaf' if k % 2 else 'moss')
    for k in range(13):
        t, h = k * 2.4, [.12, .5, .85, 1.0][k % 4]
        d = np.array([np.cos(t) * np.sqrt(1.04 - h * h * .9), h, np.sin(t) * np.sqrt(1.04 - h * h * .9)])
        rose(a, np.array([0, 2.58, 0]) + d * (1.2, 1.36, 1.2), d + (0, .3, 0), rng.uniform(.27, .34))
    for x, z in ((1.0, .5), (-.8, .8), (.3, 1.1)):
        rose(a, np.array([x, .43, z]), (.2, 1, .3), .2)
    return _grounded(a, 'soil')


def rose_arch():
    """A timber garden arch overgrown with roses (2.9 m wide, 3.4 m tall)."""
    a, rng = Assembly(), random('rose_arch')
    for x in (-1.15, 1.15):
        for z in (-.38, .38):
            square_post(a, rng, .24, 0, 2.2, x, z)
        for y in (.6, 1.25, 1.9):
            board(a, rng, (.16, .16, .9), (x, y, 0), 'wood_dark')
    for z in (-.38, .38):
        for k in range(5):
            t = np.radians(180 * (k + .5) / 5)
            board(a, rng, (.84, .26, .24), (0, 0, 0), 'wood', [((0, 0, np.degrees(t) - 90), (np.cos(t) * 1.15, 2.2 + np.sin(t) * 1.0, z))])
    for k in range(6):
        t = np.radians(180 * k / 5)
        board(a, rng, (.16, .16, 1.05), (np.cos(t) * 1.24, 2.2 + np.sin(t) * 1.1, 0), 'wood_dark')
    for s, z in ((-1, .5), (1, .5), (-1, -.5)):
        path = [(s * 1.5, 0, z * 1.1), (s * 1.24, .7, z * 1.1), (s * 1.34, 1.5, z), (s * 1.3, 2.3, z * 1.1), (s * .95, 3.1, z), (s * .3, 3.36, z * .8)]
        _vine(a, rng, path, .09, 12, 5, .25, (s * .5, .4, np.sign(z)))
    return _grounded(a, 'wood_dark')


def rose_trellis():
    """Climbing roses on a lattice against the wall (2.6 m wide, 3 m tall)."""
    a, rng = Assembly(), random('rose_trellis')
    for x in (-1.1, -.37, .37, 1.1):
        board(a, rng, (.2, 2.9, .14), (x, 1.45, .14), 'wood')
    for y in (.5, 1.25, 2.0, 2.7):
        board(a, rng, (2.6, .18, .12), (0, y, .24), 'wood_dark')
    _vine(a, rng, [(-1.2, 0, .5), (-.9, .7, .38), (-.4, 1.2, .36), (-.7, 1.9, .36), (-.2, 2.5, .36), (.4, 2.9, .34)], .1, 14, 4, .27, (0, .25, 1))
    _vine(a, rng, [(1.15, 0, .5), (.8, .6, .38), (1.05, 1.3, .36), (.5, 1.8, .36), (.8, 2.4, .36)], .09, 12, 4, .27, (0, .25, 1))
    _vine(a, rng, [(.1, 0, .52), (.25, .6, .4), (-.1, 1.1, .38)], .08, 6, 2, .24, (0, .25, 1))
    return _grounded(a, 'wood_dark')


def rose_planter():
    """A long stone bed of roses (2.8 m)."""
    a, rng = Assembly(), random('rose_planter')
    for z in (-.44, .44):
        stones(a, rng, -1.4, 1.4, 0, .56, .24, z, 1, 'stone', span=(.55, .8))
    for x in (-1.32, 1.32):
        a.add(block((.3, .64, 1.14), (x, .32, 0), .05), 'stone_dark')
    a.add(block((2.6, .46, .8), (0, .23, 0), .03), 'soil')
    for k, x in enumerate((-.95, -.32, .32, .95)):
        a.add(lump(rng, (x, .62, rng.uniform(-.06, .06)), (.46, .62, .44), 'x', 18), 'leaf' if k % 2 else 'moss')
        for s in (-1, 1):
            rose(a, np.array([x + s * .17, .98 + .07 * (k % 2) + .04 * s, s * .16]), (s * .3, 1, s * .4 + .2), rng.uniform(.2, .26))
    return _grounded(a, 'stone_dark')


def garden_bench():
    """A mossy stone bench (2.4 m wide) the roses are taking back."""
    a, rng = Assembly(), random('garden_bench')
    for x in (-.8, .8):
        a.add(block((.4, .5, .72), (x, .25, .5), .06), 'stone_dark')
    a.add(block((2.3, .24, .92), (0, .6, .5), .06), 'stone')
    a.add(facade(outline([(-1.05, .7), (1.05, .7), (1.05, 1.25), (.6, 1.36), (0, 1.62), (-.6, 1.36), (-1.05, 1.25)]), .24, .04), 'stone')
    a.add(facade(disc(.24, (0, 1.2), 14), .08, .24), 'stone_light')
    for at, r in (((-.95, .72, .72), .26), ((.3, .72, .24), .2), ((-.5, 1.4, .15), .2)):
        a.add(lump(rng, at, (r * 1.5, r * .5, r), 'moss'), 'moss')
    _vine(a, rng, [(1.5, 0, .9), (1.25, .5, .85), (.95, .86, .6), (1.1, 1.3, .36), (.6, 1.62, .3), (.15, 1.76, .24)], .09, 12, 4, .25, (.2, .6, .7))
    return _grounded(a, 'stone_dark')


def rose_pot():
    """One giant rose in a clay pot (2 m tall)."""
    a, rng = Assembly(), random('rose_pot')
    a.add(lathe([(.3, 0), (.44, .3), (.5, .55), (.58, .56), (.58, .74), (.46, .75)], 14), 'clay')
    a.add(post(.45, .5, .72, sides=14), 'soil')
    a.add(bend(kit.spline([(0, .6, 0), (.1, 1.0, .03), (-.04, 1.4, .04), (.02, 1.66, .08)], 9), np.linspace(.09, .06, 10), 7), 'moss')
    for y, turn in ((.95, 20), (1.15, 170), (1.32, 280)):
        d = np.array([np.cos(np.radians(turn)), .35, np.sin(np.radians(turn))])
        p, side = np.array([.02, y, .03]), np.cross(d, (0, 1, 0))
        a.add(kit.hull(np.array([p, p + d * .56, p + d * .3 + side * .2, p + d * .3 - side * .2, p + d * .3 - (0, .05, 0)]), 'leaf'), 'leaf')
    rose(a, np.array([.02, 1.7, .1]), (.05, 1, .5), .42)
    return _grounded(a, 'clay')


# ---------------------------------------------------------------------------- the hidden distillery

def copper_still():
    """A fat copper pot still on a brick firebox (4.8 m wide, 4 m tall), its swan neck running into a tall condenser cask."""
    a, rng = Assembly(), random('copper_still')
    x0, x1 = -1.05, 1.6
    a.add(lathe([(1.28, 0), (1.28, .16), (1.16, .2), (1.16, 1.0), (1.26, 1.04), (1.26, 1.2)], 14).translate((x0, 0, 0)), 'clay_dark')
    for row in range(3):
        for k in range(14):
            t = 360 * (k + .5 * (row % 2)) / 14
            if row < 2 and (k in (0, 13) or (k == 1 and not row % 2)):
                continue
            a.add(block((.48, .24, .2), (0, .34 + row * .26, 1.14), .04).rotate((0, t, 0)).translate((x0, 0, 0)), 'clay_dark' if (k + row) % 3 else 'stone')
    a.cut(facade(_arch(.86, .5, .2), .9, .7).translate((x0, 0, 0)), 'coal')
    for x, y in ((-.22, .3), (.08, .34), (.28, .28), (-.05, .26)):
        a.add(ball((x0 + x, y, .82), (.18, .14, .16), 8), 'lantern_glow')
    for x in (-.28, 0, .28):
        a.add(rod((x0 + x, .14, 1.17), (x0 + x, .94, 1.17), .055, 6), 'iron')
    a.add(ring(1.0, 1.24, 1.14, 1.36, 20).translate((x0, 0, 0)), 'iron')
    a.add(lathe([(1.0, 1.2), (1.2, 1.5), (1.24, 1.85), (1.08, 2.25), (.72, 2.56), (.44, 2.7), (.4, 2.86)], 24).translate((x0, 0, 0)), 'copper')
    for y, r in ((1.72, 1.24), (2.72, .42)):
        a.add(torus(r, .07, y, 24, 7).translate((x0, 0, 0)), 'copper')
    for d in around(12):
        a.add(ball(tuple(d * 1.28 + (x0, 1.72, 0)), (.06, .06, .06), 6), 'bolt')
    d = np.array([.42, .42, .8])
    a.add(rod(tuple(np.array([x0, 1.9, 0]) + d * .95), tuple(np.array([x0, 1.9, 0]) + d * 1.25), .26, 12), 'band')
    a.add(sweep([(x0, 2.7, 0), (x0, 3.3, 0), (x0 + .35, 3.8, 0), (x0 + 1.1, 3.85, 0), (x0 + 1.9, 3.5, 0), (x1, 3.0, 0), (x1, 2.5, 0)], [.42, .34, .28, .24, .2, .18, .18], 26, 12), 'copper')
    for x in (-.55, .55):
        board(a, rng, (.34, .3, 1.7), (x1 + x, .15, 0), 'wood_dark')
    b = part(a)
    b.add(lathe([(.82, 0), (.96, .8), (.94, 1.5), (.88, 2.1)], 12), 'wood')
    b.cut(post(.74, 1.86, 2.4, sides=12), 'wood_dark')
    for y, r in ((.2, .87), (1.05, .97), (1.85, .92)):
        hoop(b, r, y, .17, 0, thickness=.06, sides=12)
    coil = np.linspace(0, 3.4 * np.pi, 40)
    b.add(bend(np.column_stack([np.cos(coil) * .5, 1.8 + coil * .032, np.sin(coil) * .5]), [.1] * 40, 7), 'copper')
    a.join(b.build_solid().translate((x1, .28, 0)))
    a.add(sweep([(x1 + .1, .75, .86), (x1 + .1, .75, 1.2), (x1 + .1, .62, 1.32)], [.1, .1, .11], 7, 8), 'copper')
    a.add(lathe([(.26, 0), (.32, .12), (.28, .3), (.11, .44), (.11, .54), (.16, .56)], 14).translate((x1 + .1, 0, 1.36)), 'liquid')
    return _grounded(a, 'clay_dark')


def column_still():
    """A tall column still (1.9 m wide, 3.8 m tall), brew glowing in its three round windows."""
    a = Assembly()
    a.add(lathe([(.8, 0), (.8, .2), (.6, .3)], 12), 'iron_dark')
    a.add(lathe([(.58, .24), (.64, .4), (.64, 3.0), (.5, 3.2), (.22, 3.34), (.2, 3.5)], 18), 'copper')
    for y in (.5, 1.3, 2.1, 2.9):
        a.add(torus(.64, .08, y, 18, 7), 'band')
        for d in around(8, .2):
            a.add(ball(tuple(d * .72 + (0, y, 0)), (.05, .05, .05), 6), 'bolt')
    for y in (.9, 1.7, 2.5):
        a.add(rod((0, y, .5), (0, y, .76), .3, 14), 'band')
        a.cut(rod((0, y, .68), (0, y, .9), .21, 14), 'iron_dark')
        a.add(ball((0, y, .6), (.23, .23, .14), 14), 'liquid')
    a.add(sweep([(0, 3.4, 0), (0, 3.72, 0), (.4, 3.9, 0), (.85, 3.6, 0), (.92, 2.8, 0), (.92, .9, 0), (.92, .3, 0)], [.2, .18, .16, .15, .14, .14, .14], 26, 9), 'copper')
    for y in (1.1, 2.3):
        a.add(rod((.5, y, 0), (.95, y, 0), .07, 7), 'iron')
        a.add(torus(.15, .05, y, 12, 6).translate((.92, 0, 0)), 'band')
    a.add(lathe([(.34, 0), (.4, .14), (.34, .36), (.2, .42)], 12).translate((.92, 0, 0)), 'copper')
    return _grounded(a, 'iron_dark')


def carboy_rack():
    """Three great carboys in rope nests on a low rack (3.2 m wide), blue, green and violet."""
    a, rng = Assembly(), random('carboy_rack')
    planks(a, rng, 3.2, 1.1, .16, ((0, 0, 0), (0, .62, 0)), 3)
    for x in (-1.5, 1.5):
        for z in (-.46, .46):
            square_post(a, rng, .26, 0, 1.2, x, z, cap=.06)
        board(a, rng, (.18, .2, 1.0), (x, 1.02, 0), 'wood_dark')
    for z in (-.46, .46):
        board(a, rng, (3.1, .2, .16), (0, .98, z), 'wood_dark')
    for x, slot in ((-.97, 'ore_crystal_blue'), (0, 'liquid'), (.97, 'amethyst')):
        a.add(lathe([(.3, .7), (.43, .86), (.46, 1.1), (.4, 1.4), (.22, 1.66), (.12, 1.76), (.12, 1.96), (.17, 1.98), (.17, 2.05), (.1, 2.06)], 16).translate((x, 0, 0)), slot)
        a.add(post(.12, 2.02, 2.24, x, 0, 9, .15), 'wood_light')
        for y, r in ((.78, .42), (.9, .47)):
            a.add(torus(r, .07, y, 16, 6).translate((x, 0, 0)), 'rope')
        a.add(torus(.15, .045, 1.8, 12, 6).translate((x, 0, 0)), 'rope')
    return _grounded(a, 'wood_dark')


# ---------------------------------------------------------------------------- the drowned forum

def _fluted(a, x, z, y0, y1, radius, top=True):
    """A fat fluted marble column with a ringed foot and a square capital."""
    b = part(a)
    b.add(block((radius * 2.7, .22, radius * 2.7), (0, y0 + .11, 0), .05), 'marble')
    b.add(torus(radius * 1.12, .1, y0 + .3, 14, 6), 'stone_light')
    b.add(post(radius, y0 + .2, y1 - .3, sides=16, top=radius * .88), 'stone_light')
    for d in around(8, 0):
        b.cut(rod(tuple(d * radius * 1.1 + (0, y0 + .55, 0)), tuple(d * radius * .99 + (0, y1 - .55, 0)), radius * .2, 6), 'stone_light')
    if top:
        b.add(lathe([(radius * .88, y1 - .42), (radius * 1.25, y1 - .2), (radius * 1.25, y1 - .14)], 16), 'stone_light')
        b.add(block((radius * 2.7, .2, radius * 2.7), (0, y1 - .1, 0), .05), 'marble')
    a.join(b.build_solid().translate((x, 0, z)))


def _mossy(a, rng, rows):
    for at, size in rows:
        a.add(lump(rng, at, size, 'moss', 14), 'moss')


def marble_colossus():
    """What is left of a colossus (3 m wide, 3.7 m tall): two sandalled feet and the hem of a robe on a great plinth."""
    a, rng = Assembly(), random('marble_colossus')
    a.add(block((3.0, .34, 3.0), (0, .17, 0), .07), 'marble')
    a.add(block((2.6, .7, 2.6), (0, .66, 0), .06), 'stone_light')
    a.add(block((2.86, .26, 2.86), (0, 1.1, 0), .07), 'marble')
    top = 1.22
    for s in (-1, 1):
        x = s * .52
        z = .3 if s > 0 else .05
        a.add(cushion((.78, .22, 1.62), (x, top + .1, z + .1), .5), 'marble')
        a.add(mf.Manifold.batch_hull([ball((x, top + .34, z + .5), (.33, .18, .3), 12), ball((x, top + .5, z - .35), (.33, .42, .32), 12)]), 'stone_light')
        for k in range(4):
            r = .15 - .02 * k
            a.add(ball((x - s * (.24 - k * .16), top + .27, z + .84 - k * .05), (r * .72, r, r * 1.25), 8), 'stone_light')
        for dz in (.12, .46):
            a.add(sweep([(x - .37, top + .16, z + dz), (x + .013, top + .62 - dz * .22, z + dz), (x + .37, top + .16, z + dz)], [.07], 9, 6), 'marble')
        a.add(lathe([(.3, top + .5), (.34, top + 1.3)], 12).translate((x, 0, z - .32)), 'stone_light')
    robe = part(a)
    t = np.linspace(0, 2 * np.pi, 28, endpoint=False)
    def hem(scale, wave):
        return outline(np.column_stack([np.cos(t) * 1.12 * scale * (1 + wave * np.cos(t * 9)), np.sin(t) * .8 * scale * (1 + wave * np.cos(t * 9))]))
    robe.add(mf.Manifold.extrude(hem(1, .1), 1.75, 4, 8, (.86, .86)).rotate((-90, 0, 0)).translate((0, top + .82, -.2)), 'stone_light')
    robe.add(mf.Manifold.extrude(hem(1.05, .1), .16).rotate((-90, 0, 0)).translate((0, top + .8, -.2)), 'marble')
    robe.cut(jag(top + 2.2, 3.0, 3.0, True, .16, 4).rotate((0, 23, 6)), 'marble_cut')
    a.join(robe.build_solid())
    _mossy(a, rng, [((-1.2, 1.24, 1.0), (.4, .14, .34)), ((1.1, .34, 1.36), (.5, .16, .22)), ((.6, 1.24, -1.1), (.44, .14, .3))])
    return _grounded(a, 'marble')


def marble_hand():
    """The colossus' fallen hand, still holding its scroll (2.9 m long)."""
    a, rng = Assembly(), random('marble_hand')
    a.add(rod((-1.4, .42, .3), (1.4, .42, .3), .34, 14), 'marble')
    for s in (-1, 1):
        a.add(rod((s * 1.3, .42, .3), (s * 1.48, .42, .3), .42, 14), 'stone_light')
    a.add(mf.Manifold.batch_hull([ball((-.42, .74, -.34), (.34, .34, .36), 12), ball((.42, .74, -.34), (.32, .34, .36), 12), ball((0, .6, -.95), (.44, .4, .3), 12)]), 'stone_light')
    a.add(lathe([(.4, 0), (.46, .7), (.42, .76)], 14).rotate((-90, 0, 0)).translate((0, .56, -1.0)), 'stone_light')
    a.cut(jag(0, 2, 2, False, .1, 3).rotate((90, 0, 0)).translate((0, .5, -1.6)), 'marble_cut')
    for k, x in enumerate((-.5, -.17, .16, .48)):
        a.add(sweep([(x, .8, -.2), (x, 1.02 - .03 * k, .2), (x, .82, .62), (x, .44, .74), (x, .22, .6)], [.19, .19, .18, .16, .13], 12, 9), 'stone_light')
    a.add(sweep([(.62, .6, -.6), (.86, .66, -.1), (.7, .8, .3)], [.22, .2, .15], 9, 9), 'stone_light')
    _mossy(a, rng, [((-.1, .94, -.7), (.4, .14, .3)), ((-1.0, .7, .2), (.34, .12, .22))])
    return _grounded(a, 'marble')


def marble_colonnade():
    """Three columns still carrying their lintel (4.9 m wide, 4.2 m tall), one end broken away."""
    a, rng = Assembly(), random('marble_colonnade')
    stones(a, rng, -2.4, 2.4, 0, .26, 1.3, 0, 1, 'marble', span=(.8, 1.2))
    for x in (-1.75, 0, 1.75):
        _fluted(a, x, 0, .24, 3.2, .36)
    b = part(a)
    b.add(block((4.7, .34, .96), (-.05, 3.36, 0), .05), 'stone_light')
    b.add(block((4.7, .4, .82), (-.05, 3.7, 0), .04), 'marble')
    b.add(block((4.9, .22, 1.12), (-.05, 3.98, 0), .06), 'stone_light')
    for k in range(8):
        for s in (-1, 1):
            b.add(block((.3, .3, .1), (-2.05 + k * .56, 3.7, s * .43), .03), 'stone_light')
    b.cut(jag(0, 3, 3, True, .2, 4).rotate((0, 0, -90)).rotate((0, 0, 14)).translate((2.1, 3.6, 0)), 'marble_cut')
    a.join(b.build_solid())
    _mossy(a, rng, [((-1.6, 4.06, .1), (.8, .16, .5)), ((.5, 4.06, .2), (.5, .14, .4)), ((-2.0, .26, .5), (.5, .14, .24))])
    a.add(lump(rng, (-2.0, 3.7, .52), (.26, .62, .14), 'moss'), 'moss')
    return _grounded(a, 'marble')


def fallen_pediment():
    """A temple's gable end leaning on the wall (4.4 m wide, 2.5 m tall)."""
    a, rng = Assembly(), random('fallen_pediment')
    b = part(a)
    whole = outline([(-2.2, 0), (2.2, 0), (2.2, .34), (0, 1.86), (-2.2, .34)])
    b.add(facade(whole, .5, 0), 'marble')
    b.cut(facade(outline([(-1.5, .36), (1.5, .36), (0, 1.4)]), .3, .32), 'marble_cut')
    b.add(facade(disc(.3, (0, .72), 14), .22, .26), 'stone_light')
    for s in (-1, 1):
        b.add(sweep([(s * .27, .6, .4), (s * .6, .83, .4), (s * .86, .6, .4), (s * 1.12, .53, .4)], [.115, .1, .09, .05], 9, 7), 'stone_light')
        b.add(block((2.72, .22, .66), (0, 0, 0), .06).rotate((0, 0, -s * 34.6)).translate((s * 1.1, 1.18, .28)), 'stone_light')
    b.add(block((4.5, .26, .66), (0, .12, .28), .06), 'stone_light')
    b.cut(jag(0, 3, 3, True, .15, 3).rotate((0, 0, -90)).rotate((0, 0, -23)).translate((1.77, .5, .01)), 'marble_cut')
    a.join(b.build_solid().rotate((0, 0, 7)).rotate((-13, 0, 0)).translate((.1, .12, .62)))
    a.add(_rock_chunk((1.95, .24, .95), (.8, .56, .7), rng, slot='x'), 'marble')
    a.add(block((.5, .34, .46), (1.2, .17, 1.4), .06).rotate((0, 25, 0)), 'stone_light')
    _mossy(a, rng, [((-1.7, .3, .98), (.5, .24, .3)), ((.5, 1.7, .4), (.4, .16, .2))])
    return _grounded(a, 'marble')


def snapped_obelisk():
    """A marble obelisk broken in two (2.7 m wide, 2.6 m tall), its tip on the floor beside it."""
    a, rng = Assembly(), random('snapped_obelisk')
    a.add(block((1.3, .3, 1.3), (-.6, .15, 0), .06), 'marble')
    a.add(block((1.04, .34, 1.04), (-.6, .44, 0), .06), 'stone_light')
    whole = mf.Manifold.batch_hull([block((.8, .1, .8), (0, 0, 0), .03), block((.5, .1, .5), (0, 3.0, 0), .02), block((.04, .04, .04), (0, 3.46, 0), .005)])
    b = part(a)
    b.add(whole, 'stone_light')
    b.cut(jag(1.9, 2, 2, True, .16, 3), 'marble_cut')
    a.join(b.build_solid().translate((-.6, .6, 0)))
    b = part(a)
    b.add(whole, 'stone_light')
    b.cut(jag(2.0, 2, 2, False, .14, 3), 'marble_cut')
    a.join(b.build_solid().translate((0, -2.0, 0)).rotate((0, 0, -90)).rotate((0, -35, 0)).translate((.42, .27, .3)))
    _mossy(a, rng, [((-1.0, .3, .5), (.36, .16, .24)), ((-.5, .62, .46), (.3, .12, .12))])
    return _grounded(a, 'marble')


# ---------------------------------------------------------------------------- the giant geode

def _geode(a, rng, radii, wall, spires, face, frame):
    """Half a geode, opened toward `face` (a plane's offset along +Z of its own frame): a faceted rock shell, a pale quartz
    band and `spires` crystals grown inward from it, long in the middle and short at the rim."""
    radii = np.asarray(radii, float)
    d = np.array([[np.cos(t) * np.sqrt(1 - z * z), np.sin(t) * np.sqrt(1 - z * z), z]
                  for z, t in ((1 - 2 * (k + .5) / 44, k * 2.39996) for k in range(44))])
    shell = kit.hull(d * radii * rng.uniform(.95, 1.05, (44, 1)), 'x')
    b = part(a)
    solid = b.label(shell, 'rock')
    def core(depth):
        return ball((0, 0, .02), tuple(radii - depth), 18)
    b.add(solid, 'rock')
    b.cut(core(wall), 'stone_light')
    b.cut(core(wall) ^ block((9, 9, 9), (0, 0, 0), 0), 'stone_light')
    rim = core(wall * .98) - core(wall * 1.9)
    b.add(rim, 'stone_light')
    inner = radii - wall * 1.75
    for k in range(spires):
        t, z = k * 2.39996 + rng.uniform(-.2, .2), -1 + (face / radii[2] + .9) * (k + .4) / spires
        way = np.array([np.cos(t) * np.sqrt(max(0, 1 - z * z)), np.sin(t) * np.sqrt(max(0, 1 - z * z)), z])
        at = way * inner
        deep = 1 - (z + 1) / (face / radii[2] + 1)
        length = min(radii) * (.34 + .5 * deep) * rng.uniform(.8, 1.2)
        aim = -way + (0, 0, .75 * deep + .15)
        aim /= np.linalg.norm(aim)
        spire = _crystal_spire(length * .24, length)
        tilt, yaw = np.degrees(np.arccos(np.clip(aim[1], -1, 1))), np.degrees(np.arctan2(aim[0], aim[2]))
        b.add(spire.rotate((tilt, 0, 0)).rotate((0, yaw, 0)).translate(tuple(at - aim * .05)), ('amethyst', 'amethyst', 'ore_crystal')[k % 3])
    half = b.build_solid().trim_by_plane((0, 0, -1), -face)
    a.join(framed(half, frame))


def _seat(a, rng, rows):
    for k, (at, size) in enumerate(rows):
        a.add(_rock_chunk(at, size, rng, tilt_deg=rng.uniform(-12, 12)), 'rock_dark' if k % 2 else 'rock')


def giant_geode():
    """A geode taller than two heroes (4.2 m wide, 4.4 m tall), split open on a cave of violet crystals."""
    a, rng = Assembly(), random('giant_geode')
    _geode(a, rng, (1.95, 2.3, 1.75), .2, 34, .55, ((-10, 0, 5), (0, 2.12, -.2)))
    _seat(a, rng, [((-1.3, .3, .6), (1.3, .8, 1.0)), ((1.35, .3, .5), (1.3, .76, 1.0)), ((0, .24, -1.2), (1.8, .7, 1.0)), ((-1.5, .24, -.7), (.9, .6, .9)), ((1.5, .22, -.8), (.9, .56, .8))])
    for x, z, h, lean, slot in ((1.0, 1.15, .95, (18, 0, -14), 'amethyst'), (1.35, 1.0, .6, (26, 0, -24), 'ore_crystal'), (-1.1, .85, .85, (22, 0, 20), 'amethyst'), (-.75, 1.05, .5, (30, 0, 8), 'ore_crystal')):
        a.add(_crystal_spire(h * .25, h, lean, (x, .1, z)), slot)
    return _grounded(a, 'rock_dark')


def geode_bowl():
    """The half that fell away, lying open like a bowl of crystals (3 m wide)."""
    a, rng = Assembly(), random('geode_bowl')
    _geode(a, rng, (1.5, 1.3, 1.1), .17, 24, .2, ((-78, 0, 8), (0, .98, 0)))
    _seat(a, rng, [((-.9, .2, .5), (.9, .5, .7)), ((.8, .2, -.6), (.9, .5, .7))])
    return _grounded(a, 'rock_dark')


def geode_small():
    """Two hero-high geodes side by side (2.5 m wide), one cracked on ice blue."""
    a, rng = Assembly(), random('geode_small')
    _geode(a, rng, (.82, 1.05, .8), .12, 16, .25, ((-14, 14, 4), (-.42, .96, 0)))
    _geode(a, rng, (.56, .62, .55), .1, 10, .18, ((-26, -24, -6), (.84, .5, .34)))
    _seat(a, rng, [((-1.0, .16, .36), (.7, .4, .6)), ((.2, .16, -.4), (.9, .46, .7))])
    return _grounded(a, 'rock_dark')


def gem_crate():
    """A miner's crate brimming with cut crystals (1.7 m wide)."""
    a, rng = Assembly(), random('gem_crate')
    b = part(a)
    for y in (.2, .54, .88):
        for z in (-.6, .6):
            board(b, rng, (1.6, .32, .14), (0, y, z))
        for x in (-.75, .75):
            board(b, rng, (.14, .32, 1.2), (x, y, 0))
    for x in (-.74, .74):
        for z in (-.6, .6):
            square_post(b, rng, .22, 0, 1.1, x, z, 'wood_dark')
    b.add(block((1.44, .8, 1.14), (0, .42, 0), .02), 'wood_dark')
    a.join(b.build_solid())
    for k in range(13):
        h = rng.uniform(.5, .95)
        a.add(_crystal_spire(h * .27, h, (rng.uniform(-40, 40), 0, rng.uniform(-40, 40)), (rng.uniform(-.52, .52), .66, rng.uniform(-.38, .38))), ('amethyst', 'ore_crystal', 'ore_crystal_blue')[k % 3])
    a.add(_crystal_spire(.15, .6, (86, 30, 0), (.4, .14, .9)), 'amethyst')
    return _grounded(a, 'wood_dark')


# ---------------------------------------------------------------------------- the lost caravan

def covered_wagon():
    """A merchant's covered wagon (5 m long, 3.9 m tall) sunk on a broken axle, its canvas striped crimson and cream."""
    a, rng = Assembly(), random('covered_wagon')
    b = part(a)
    planks(b, rng, 4.0, 1.9, .2, ((0, 0, 0), (0, 1.1, 0)), 5)
    for s in (-1, 1):
        for y in (1.36, 1.72):
            board(b, rng, (4.1, .36, .16), (0, y, s * .95), 'wood' if y < 1.5 else 'wood_dark')
        for x in (-1.9, -.65, .65, 1.9):
            board(b, rng, (.2, .95, .2), (x, 1.5, s * 1.03), 'wood_dark')
        board(b, rng, (3.8, .24, .24), (0, .92, s * .62), 'wood_dark')
    for y in (1.36, 1.72):
        board(b, rng, (.16, .36, 1.9), (-2.0, y, 0))
    for x in (-1.25, 1.25):
        b.add(rod((x, .82, -1.2), (x, .82, 1.2), .12, 8), 'wood_dark')
    # The hood: canvas stripes over four hoops, open at the front, gathered at the rear.
    t = np.linspace(-.12, np.pi + .12, 15)
    def bow(r, h):
        return outline(np.column_stack([np.cos(t) * r, 1.95 + np.sin(t) * h]))
    for k in range(7):
        x = -2.1 + k * .6
        r = 1.1 + (.06 if k % 2 else 0)
        b.add(mf.Manifold.extrude(bow(r, 1.72 * r / 1.1) - bow(r - .13, 1.72 * r / 1.1 - .13), .64).rotate((0, 90, 0)).translate((x, 0, 0)), 'cloth_red' if k % 2 else 'linen')
    for x in (-2.14, 2.14):
        b.add(mf.Manifold.extrude(bow(1.2, 1.86) - bow(1.02, 1.66), .14).rotate((0, 90, 0)).translate((x - .07, 0, 0)), 'rope')
    b.add(mf.Manifold.extrude(bow(1.03, 1.66), .1).rotate((0, 90, 0)).translate((-1.4, 0, 0)), 'wood_dark')
    for k, (x, y, z) in enumerate(((1.2, 1.4, -.4), (.3, 1.4, .45), (.2, 1.4, -.5))):
        crate(b, (x, 1.18, z), .72, 8 * k)
    b.add(rod((1.0, 1.34, .55), (2.45, 1.38, .5), .2, 10), 'cloth_blue')
    b.add(rod((1.0, 1.68, .5), (2.4, 1.71, .42), .18, 10), 'cloth_green')
    tied_sack(b, (1.65, 1.18, -.1), .8)
    a.join(b.build_solid().rotate((0, 0, -4)).rotate((3, 0, 0)).translate((0, .04, 0)))
    for x, z in ((-1.25, 1.28), (-1.25, -1.24), (1.25, -1.24)):
        wheel(a, .84, .24, ((90, 20, 0), (x, .88, z)), 8)
    # The wheel that came off leans against the bed.
    wheel(a, .84, .24, [((90, 0, 0), (0, 0, 0)), ((-22, 0, 0), (1.5, .8, 1.62))], 8)
    for z in (-.55, .55):
        strut(a, rng, (1.9, .95, z), (3.3, .12, z * 1.1), .2, 'wood')
    board(a, rng, (.22, .2, 1.6), (3.1, .24, 0), 'wood_dark')
    a.add(block((.5, .44, .5), (1.25, .22, .8), .08), 'rock')
    return _grounded(a, 'wood_dark')


def spilled_handcart():
    """A two-wheeled handcart tipped on its nose (3.4 m long), its jars and cloth spilled out."""
    a, rng = Assembly(), random('spilled_handcart')
    b = part(a)
    planks(b, rng, 1.9, 1.2, .16, ((0, 0, 0), (0, .8, 0)), 4)
    for s in (-1, 1):
        board(b, rng, (1.9, .44, .14), (0, 1.04, s * .6), 'wood_dark')
        strut(b, rng, (-.7, .8, s * .46), (-2.2, .98, s * .5), .17)
    board(b, rng, (.14, .44, 1.2), (-.92, 1.04, 0), 'wood_dark')
    b.add(rod((0, .62, -.85), (0, .62, .85), .1, 8), 'wood_dark')
    a.join(b.build_solid().translate((0, -.62, 0)).rotate((0, 0, -24)).translate((-.2, .74, 0)))
    for s in (-1, 1):
        wheel(a, .72, .2, ((90, 10, 0), (-.2, .74, s * .84)), 6)
    def jar(at, turn, size, slot):
        body = lathe([(.24, 0), (.42, .3), (.42, .55), (.22, .86), (.2, .96), (.3, 1.04)], 14)
        a.add(body.scale((size,) * 3).rotate(turn).translate(at), slot)
        a.add(ring(.24, .44, .38, .5, 14).scale((size,) * 3).rotate(turn).translate(at), 'glaze' if slot != 'glaze' else 'linen')
    jar((.75, .34, .5), (0, 0, -84), .8, 'clay')
    jar((1.3, 0, -.45), (0, 0, 0), .9, 'clay_dark')
    jar((.7, .3, -.5), (78, 30, 0), .66, 'glaze')
    for z, y, slot in ((.1, .2, 'cloth_red'), (-.05, .52, 'cloth_blue')):
        a.add(framed(post(.2, -.7, .7, sides=10), ((90, 34, 0), (1.55 - y * .3, y, .75 + z))), slot)
        a.add(framed(ring(.05, .215, -.66, -.56, 10), ((90, 34, 0), (1.55 - y * .3, y, .75 + z))), 'trim')
    return _grounded(a, 'wood_dark')


def carpet_rolls():
    """The caravan's best carpets (2.7 m wide): four rolls stacked, one half unrolled across the floor."""
    a = Assembly()
    def roll(at, length, radius, slot, turn=0):
        frame = ((0, turn, 90), at)
        a.add(framed(post(radius, -length / 2, length / 2, sides=12), frame), slot)
        for s in (-1, 1):
            a.add(framed(ring(radius * .3, radius + .03, *sorted((s * (length / 2 - .06), s * (length / 2 - .22))), 12), frame), 'trim')
            a.add(framed(ring(radius * .34, radius * .55, *sorted((s * length / 2, s * (length / 2 + .025))), 12), frame), 'linen')
        for x in (-.42, .42):
            a.add(framed(torus(radius, .05, x, 12, 6), frame), 'rope')
    roll((0, .36, -.62), 2.5, .36, 'cloth_red', 2)
    roll((.05, .34, .1), 2.4, .34, 'cloth_blue', -3)
    roll((-.04, .95, -.27), 2.3, .34, 'cloth_green', 4)
    roll((.1, .3, .98), 2.1, .3, 'cloth_red')
    a.add(block((2.1, .09, 1.1), (.1, .045, 1.6), .02), 'trim')
    a.add(block((1.86, .12, 1.0), (.1, .055, 1.55), .02), 'cloth_red')
    for x in (-.5, .1, .7):
        a.add(framed(facade(star(4, .22, .1), .05), ((-90, 0, 0), (x, .09, 1.68))), 'linen')
    return _grounded(a, 'cloth_red')


def beast_bones():
    """The pack beast that did not make it (4.2 m long): a horned skull, a fat spine and a cage of ribs."""
    a, rng = Assembly(), random('beast_bones')
    spine = kit.spline([(-1.9, .2, 0), (-1.3, .8, .05), (-.5, 1.15, 0), (.4, 1.0, -.05), (1.0, .5, .05)], 9)
    for k, p in enumerate(spine):
        a.add(ball(tuple(p), (.19, .2, .2), 9), 'bone')
        a.add(ball(tuple(p + (0, .22, 0)), (.08, .16, .07), 7), 'bone')
    a.add(bend(spine, [.12] * len(spine), 7), 'bone')
    for k in range(5):
        x, y = -1.15 + k * .42, [.88, 1.08, 1.14, 1.1, .98][k]
        r = [.68, .82, .88, .82, .7][k]
        for s in (-1, 1):
            a.add(sweep([(x, y, 0), (x + .05, y - .02, s * r * .7), (x + .02, y * .5, s * r), (x - .08, .06, s * r * .78)], [.12, .13, .12, .07], 12, 7), 'bone')
    b = part(a)
    b.add(mf.Manifold.batch_hull([ball((0, .46, 0), (.42, .4, .4), 14), ball((.8, .26, 0), (.26, .22, .26), 12)]), 'bone')
    for s in (-1, 1):
        b.cut(ball((.18, .56, s * .38), (.15, .14, .14), 9), 'socket')
        b.cut(ball((1.03, .3, s * .1), (.08, .07, .06), 7), 'socket')
        horn(b, kit.spline([(-.06, .7, s * .26), (-.2, 1.0, s * .62), (.1, 1.3, s * .82), (.42, 1.34, s * .74)], 9), .15, 'wood_light')
        for x in (.5, .68, .86):
            b.add(block((.1, .16, .1), (x, .08, s * .15), .025), 'wax')
    a.join(b.build_solid().rotate((0, 16, 0)).translate((1.35, .04, .15)))
    for start, end in (((-1.7, .1, .7), (-.9, .1, 1.05)), ((-.3, .1, -1.0), (.5, .1, -1.15)), ((-2.1, .1, -.5), (-1.5, .1, -.9))):
        bone(a, start, end, .1)
    return _grounded(a, 'bone')


def sun_sail():
    """A striped awning still up on two of its poles (3.4 m wide, 3.2 m tall, back to the wall), a rug and goods beneath."""
    a, rng = Assembly(), random('sun_sail')
    corners = {(-1, 0): (-1.5, 3.05, .2), (1, 0): (1.5, 2.8, .2), (-1, 1): (-1.55, 2.45, 2.0), (1, 1): (1.5, 1.7, 2.1)}
    def at(u, v):
        p = ((1 - u) * (1 - v)) * np.array(corners[-1, 0]) + u * (1 - v) * np.array(corners[1, 0]) + (1 - u) * v * np.array(corners[-1, 1]) + u * v * np.array(corners[1, 1])
        return p - (0, .5 * np.sin(np.pi * u) * np.sin(np.pi * (.2 + .6 * v)), 0)
    for k in range(7):
        u0, u1 = k / 7, (k + 1) / 7
        for j in range(5):
            quad = np.array([at(u, v) for u in (u0, u1) for v in (j / 5, (j + 1) / 5)])
            a.add(kit.hull(np.vstack([quad, quad - (0, .09, 0)]), 'x'), 'cloth_red' if k % 2 else 'linen')
    for (s, v), p in corners.items():
        lean = (s * .12, 0, .1 if v else 0)
        strut(a, rng, (p[0] + lean[0], 0, p[2] + lean[2]), (p[0], p[1] + .22, p[2]), .19, 'wood')
        a.add(ball((p[0], p[1] + .02, p[2]), (.17, .12, .17), 8), 'rope')
    a.add(block((2.3, .08, 1.5), (0, .04, 1.05), .02), 'linen')
    a.add(block((2.0, .1, 1.24), (0, .06, 1.05), .02), 'cloth_blue')
    a.add(cushion((.8, .3, .62), (-.55, .24, .8), .6), 'cloth_red')
    a.add(cushion((.7, .28, .6), (.35, .22, 1.2), .6), 'cloth_green')
    keg(a, (.85, .42, .5), .34, .8)
    return _grounded(a, 'wood_dark')


def luggage_stack():
    """The travellers' trunks roped into a tower (1.9 m wide, 2.5 m tall)."""
    a, rng = Assembly(), random('luggage_stack')
    def trunk(at, size, turn, slot):
        w, h, d = size
        b = part(a)
        b.add(block((w, h * .66, d), (0, h * .33, 0), .04), slot)
        lid = mf.Manifold.batch_hull([block((w, h * .1, d), (0, h * .7, 0), .03), block((w, .06, d * .55), (0, h * .97, 0), .02)])
        b.add(lid, slot)
        for x in (-w * .34, w * .34):
            b.add(mf.Manifold.batch_hull([block((.16, h * .72, d + .07), (x, h * .37, 0), .03)]), 'leather')
            b.add(mf.Manifold.batch_hull([block((.16, h * .1, d + .07), (x, h * .7, 0), .03), block((.16, .06, d * .58), (x, h, 0), .02)]), 'leather')
        b.add(block((.24, .26, .1), (0, h * .66, d / 2 + .02), .03), 'gold')
        a.join(b.build_solid().rotate((0, turn, 0)).translate(at))
    trunk((0, 0, 0), (1.8, .95, 1.2), 0, 'wood')
    trunk((-.06, .95, .02), (1.45, .72, 1.0), 7, 'cloth_green')
    trunk((.1, 1.67, -.02), (1.05, .55, .8), -10, 'wood_light')
    for x in (-.2, .3):
        a.add(sweep([(x, .1, .66), (x, .95, .66), (x, 1.6, .56), (x, 2.25, .36), (x, 2.27, -.36), (x, 1.6, -.56), (x, .95, -.66), (x, .1, -.66)], [.06], 26, 6), 'rope')
    a.add(framed(post(.2, -.6, .6, sides=10), ((0, 10, 90), (0, 2.4, -.05))), 'cloth_red')
    return _grounded(a, 'wood_dark')


# ---------------------------------------------------------------------------- the hall of hours

GLASS = (1.62, 3.38)  # the middles of the great hourglass' two bulbs, which the game draws in real glass
BULB = .84


def great_hourglass():
    """An hourglass twice the hero's height (2.7 m wide, 5.2 m tall) in a black gothic frame, crimson sand running. Its two
    glass bulbs are the game's."""
    a = Assembly()
    a.add(lathe([(1.36, 0), (1.36, .24), (1.2, .32), (1.2, .5), (1.3, .56), (1.3, .72), (1.1, .78)], 8).rotate((0, 22.5, 0)), 'gothic')
    a.add(lathe([(1.1, 4.22), (1.3, 4.28), (1.3, 4.44), (1.16, 4.52), (.7, 4.86), (.2, 5.0)], 8).rotate((0, 22.5, 0)), 'gothic')
    for y in (.4, 4.36):
        a.add(ring(1.2, 1.38, y - .07, y + .07, 8).rotate((0, 22.5, 0)), 'trim')
    a.add(lathe([(.2, 4.9), (.3, 5.02), (.12, 5.16), (.02, 5.5)], 8), 'trim')
    for d in around(4, np.pi / 4):
        x, z = d[0] * 1.08, d[2] * 1.08
        turns = np.linspace(0, 1, 18)
        for phase in (0, np.pi):
            path = np.column_stack([x + np.cos(turns * 14 + phase) * .07, .7 + turns * 3.6, z + np.sin(turns * 14 + phase) * .07])
            a.add(bend(path, [.1] * 18, 7), 'gothic_rib' if phase else 'gothic_dark')
        for y in (.86, 2.5, 4.14):
            a.add(ball((x, y, z), (.2, .13, .2), 10), 'trim')
        a.add(lathe([(.2, 4.4), (.2, 4.6), (.12, 4.66), (.02, 5.05)], 4).rotate((0, 45, 0)).translate((x * 1.05, 0, z * 1.05)), 'gothic_rib')
    a.add(ring(.16, .34, 2.42, 2.58, 14), 'trim')
    low, high = GLASS
    sand = BULB - .07
    a.add(ball((0, low, 0), (sand,) * 3, 18).trim_by_plane((0, -1, 0), -(low - .12)), 'cloth_red')
    a.add(lathe([(sand * .97, low - .14), (.12, low + .36), (.03, low + .5)], 18), 'cloth_red')
    a.add(post(.035, low, high, sides=6), 'cloth_red')
    b = part(a)
    b.add(ball((0, high, 0), (sand,) * 3, 18).trim_by_plane((0, -1, 0), -(high + .08)), 'cloth_red')
    b.cut(lathe([(.02, high - .3), (sand * 1.05, high + .1), (sand * 1.05, high + .3)], 18), 'cloth_red')
    a.join(b.build_solid())
    return _grounded(a, 'gothic')


def hour_ring():
    """The clock face around the great hourglass, set in the floor (6 m across, .12 high, which the hourglass stands on): twelve gilt marks in black stone."""
    a = Assembly()
    top = .1
    a.add(post(2.1, 0, top, sides=48), 'gothic')
    a.add(ring(2.1, 3.0, 0, top, 48), 'gothic_figure')
    for r in (2.12, 2.92):
        a.add(ring(r - .07, r + .07, 0, top + .02, 48), 'copper')
    for k in range(12):
        big = k % 3 == 0
        mark = outline([(0, 2.24), (.17 if big else .09, 2.54), (0, 2.84), (-.17 if big else -.09, 2.54)])
        a.add(mf.Manifold.extrude(mark, top + .02).rotate((-90, 0, 0)).rotate((0, 30 * k, 0)), 'trim' if big else 'copper')
    return _grounded(a, 'gothic')


def tower_clock():
    """A clock built like a cathedral tower (1.8 m wide, 4.9 m tall), stopped, its pendulum behind bars of stone."""
    a = Assembly()
    a.add(block((1.8, .36, 1.3), (0, .18, .65), .06), 'gothic_dark')
    a.add(block((1.5, 2.2, 1.0), (0, 1.4, .6), .04), 'gothic')
    a.cut(facade(_pointed(.86, 1.6, .5, .62), .5, .82), 'gothic_dark')
    a.add(rod((0, 2.12, .86), (0, 1.12, .86), .06, 7), 'trim')
    a.add(ball((0, 1.02, .88), (.27, .27, .1), 14), 'gold')
    a.add(block((1.76, .22, 1.24), (0, 2.56, .62), .05), 'gothic_rib')
    a.add(block((1.56, 1.3, 1.06), (0, 3.26, .6), .04), 'gothic')
    a.add(framed(post(.58, 0, .14, sides=24), ((90, 0, 0), (0, 3.28, 1.08))), 'copper')
    a.add(framed(post(.48, 0, .18, sides=24), ((90, 0, 0), (0, 3.28, 1.08))), 'bone')
    for k in range(12):
        t = np.radians(30 * k)
        a.add(block((.05, .13, .04), (0, .38, 0), .01).rotate((0, 0, -30 * k)).translate((0, 3.28, 1.27)), 'iron_dark')
    for turn, length, w in ((-20, .32, .09), (70, .24, .11)):
        a.add(mf.Manifold.batch_hull([block((w, .04, .04), (0, 0, 0), .01), block((.02, .02, .04), (0, length, 0), .005)]).rotate((0, 0, turn)).translate((0, 3.28, 1.29)), 'iron_dark')
    a.add(ball((0, 3.28, 1.28), (.07, .07, .05), 8), 'gold')
    a.add(block((1.8, .2, 1.28), (0, 3.98, .62), .05), 'gothic_rib')
    a.add(mf.Manifold.batch_hull([block((1.5, .06, 1.04), (0, 4.06, .6), .01), block((.1, .06, .1), (0, 4.86, .6), .01)]), 'gothic')
    a.add(lathe([(.06, 4.8), (.14, 4.9), (.02, 5.2)], 6).translate((0, 0, .6)), 'trim')
    for x in (-.78, .78):
        for z in (.12, 1.1):
            a.add(block((.26, 4.0, .26), (x, 2.0, z), .04), 'gothic_dark')
            a.add(lathe([(.21, 3.98), (.21, 4.1), (.02, 4.62)], 4).rotate((0, 45, 0)).translate((x, 0, z)), 'gothic_rib')
    return _grounded(a, 'gothic_dark')


def spilled_hours():
    """A shattered hourglass in a drift of its own crimson sand (2.8 m wide)."""
    a, rng = Assembly(), random('spilled_hours')
    drift = [ball((0, 0, 0), (1.15, .34, .85), 16), ball((.75, 0, .3), (.7, .22, .6), 14), ball((-.7, 0, -.3), (.62, .2, .5), 14)]
    for k, shape in enumerate(drift):
        a.add(shape, 'cloth_red')
    b = part(a)
    for y in (0, 1.9):
        b.add(post(.6, y - .1, y + .1, sides=8), 'gothic')
        b.add(ring(.5, .66, y - .04, y + .04, 8), 'trim')
    for d in around(3)[:2]:
        b.add(rod(tuple(d * .48), tuple(d * .48 + (0, 1.9, 0)), .08, 7), 'gothic_rib')
    c = part(b)
    c.add(lathe([(.34, .1), (.46, .4), (.36, .72), (.08, .95), (.3, 1.2), (.44, 1.5), (.34, 1.8)], 14), 'stone_light')
    c.cut(jag(1.12, 2, 2, True, .1, 4) ^ block((3, .55, 3), (0, 1.3, 0), 0), 'stone_light')
    b.join(c.build_solid())
    a.join(b.build_solid().rotate((0, 0, -72)).rotate((0, 24, 0)).translate((-.7, .44, .1)))
    for x, z, s in ((.9, .7, .2), (1.15, .1, .15), (.4, .9, .16)):
        a.add(kit.hull(np.array([(0, 0, 0), (s, .05, 0), (.4 * s, .1, s * 1.2), (.5 * s, s * 1.1, .3 * s)]) + (x, .0, z), 'x'), 'stone_light')
    return _grounded(a, 'cloth_red')


def great_gear():
    """A bronze gear wheel from some greater clock, leaning on the wall (2.7 m across)."""
    a = Assembly()
    b = part(a)
    b.add(_gear(1.32, .3, 14), 'copper')
    b.cut(post(.86, -1, 1, sides=20), 'copper')
    for turn in (0, 60, 120):
        b.add(block((1.9, .22, .26), (0, 0, 0), .04).rotate((0, turn, 0)), 'copper')
    b.add(lathe([(.36, -.2), (.4, -.12), (.4, .12), (.36, .2)], 14), 'band')
    b.cut(post(.16, -1, 1, sides=6), 'iron_dark')
    for d in around(8, .2):
        b.add(ball(tuple(d * .98 + (0, .16, 0)), (.07, .05, .07), 7), 'bolt')
    a.join(b.build_solid().rotate((90, 0, 0)).rotate((0, 0, 9)).rotate((-15, 0, 0)).translate((0, 1.3, .56)))
    a.join(part(a).add(_gear(.5, .2, 9), 'gold').build_solid().rotate((0, 14, 0)).translate((1.05, .1, 1.1)))
    return _grounded(a, 'copper')


def hour_plinth():
    """A lesser hourglass on a black plinth (1.3 m wide, 3 m tall), pale sand in its glass."""
    a = Assembly()
    a.add(block((1.3, .24, 1.3), (0, .12, 0), .05), 'gothic_dark')
    a.add(lathe([(.62, .22), (.5, .34), (.5, .9), (.64, 1.0), (.64, 1.14)], 8).rotate((0, 22.5, 0)), 'gothic')
    y0 = 1.14
    for y in (y0 + .08, y0 + 1.76):
        a.add(post(.54, y - .08, y + .08, sides=8).rotate((0, 22.5, 0)), 'gothic_rib')
        a.add(ring(.46, .6, y - .035, y + .035, 8).rotate((0, 22.5, 0)), 'trim')
    for d in around(3):
        a.add(rod(tuple(d * .45 + (0, y0, 0)), tuple(d * .45 + (0, y0 + 1.76, 0)), .075, 7), 'gothic_dark')
    a.add(lathe([(.3, y0 + .14), (.38, y0 + .34), (.3, y0 + .56)], 14), 'sand')
    a.add(lathe([(.3, y0 + .56), (.07, y0 + .92), (.18, y0 + 1.1)], 14), 'stone_light')
    a.add(lathe([(.18, y0 + 1.1), (.32, y0 + 1.26)], 14), 'sand')
    a.add(lathe([(.32, y0 + 1.26), (.38, y0 + 1.5), (.3, y0 + 1.7)], 14), 'stone_light')
    return _grounded(a, 'gothic_dark')


# ---------------------------------------------------------------------------- the trophy hall

def beast_trophy():
    """The pride of the collection (4 m wide, 4.6 m tall): a horned beast's skull in a gilded round frame, on a stepped dais
    with a crimson runner."""
    a = Assembly()
    for k, (w, y) in enumerate(((3.9, .14), (3.1, .4), (2.3, .66))):
        a.add(block((w, .28, w * .86), (0, y, 0), .05), 'gothic_dark' if k % 2 else 'gothic')
    tread = [(1.76, 0), (1.76, .29), (1.41, .29), (1.41, .55), (1.07, .55), (1.07, .81), (.3, .81)]
    for w, lift, slot in ((1.3, .02, 'trim'), (1.08, .045, 'cloth_red')):
        for (z0, y0), (z1, y1) in zip(tread[:-1], tread[1:]):
            a.add(mf.Manifold.batch_hull([block((w, .06, .06), (0, y + lift, z + lift), .012) for z, y in ((z0, y0), (z1, y1))]), slot)
    for s in (-1, 1):
        a.add(sweep([(s * 1.0, .8, .3), (s * .86, 1.3, -.1), (s * .62, 1.7, -.3)], [.2, .17, .15], 9, 8), 'iron_dark')
        a.add(ball((s * 1.0, .86, .34), (.24, .14, .26), 10), 'iron_dark')
    a.add(block((1.2, 1.1, .4), (0, 1.3, -.42), .06), 'gothic')
    y = 2.9
    frame = ((90, 0, 0), (0, y, -.36))
    a.add(framed(post(1.32, -.14, .1, sides=28), frame), 'cloth_red')
    a.add(framed(torus(1.4, .19, 0, 28, 8), frame), 'gold')
    for d in around(12):
        a.add(ball((d[0] * 1.42, y + d[2] * 1.42, -.2), (.12, .12, .1), 8), 'trim')
    b = part(a)
    b.add(mf.Manifold.batch_hull([ball((0, .34, 0), (.62, .5, .5), 16), ball((0, -.62, .34), (.32, .26, .32), 12)]), 'bone')
    b.add(ball((0, .55, .36), (.42, .2, .2), 12), 'bone')
    for s in (-1, 1):
        b.cut(ball((s * .3, .2, .46), (.18, .17, .2), 10), 'socket')
        b.cut(ball((s * .11, -.62, .64), (.07, .1, .1), 8), 'socket')
        horn(b, kit.spline([(s * .5, .5, 0), (s * 1.05, .62, .1), (s * 1.42, 1.0, .25), (s * 1.3, 1.52, .42)], 10), .24, 'wood_light')
        b.add(torus(.24, .06, 0, 12, 6).rotate((0, 0, 82)).translate((s * .62, .52, .01)), 'gold')
        b.add(lathe([(.02, -.4), (.09, 0)], 7).translate((s * .2, -.72, .52)), 'wax')
    a.join(b.build_solid().translate((0, y - .02, -.02)))
    return _grounded(a, 'gothic')


def _prize_helm(a, y):
    great_helm(a, y, 'gold', 'trim', None)
    _crown(a, (0, y + .74, 0), .5, ((0, 10, 5), (0, 0, 0)), slot='trim')


def _prize_lock(a, y):
    b = part(a)
    padlock(b, 0, 0, 0, 2.0)
    a.join(b.build_solid().rotate((-14, 14, 0)).translate((0, y + 1.36, .02)))
    path = kit.spline([(-.5, y + .1, .3), (-.3, y + .1, .5), (.3, y + .12, .52), (.54, y - .1, .56), (.56, y - .5, .62)], 7)
    for k, p in enumerate(path):
        link = loop((0, 0, 0), (.1, .15), .045, 10).rotate((0, 90 * (k % 2), 70 if k < 5 else 0))
        a.add(link.translate(tuple(p)), 'iron')


def _prize_jelly(a, y):
    """A cut of the Sewer's great cube, with a bone and a blade it never finished digesting."""
    b = part(a)
    b.add(block((.98, .86, .98), (0, .44, 0), .16), 'slime')
    for x, z, r in ((.5, .3, .13), (-.42, .5, .1), (.3, -.5, .12)):
        b.add(ball((x, .08, z), (r * 1.7, r, r * 1.7), 9), 'slime')
    a.join(b.build_solid().rotate((0, 14, 0)).translate((0, y, 0)))
    bone(a, (-.62, y + .5, .2), (-.2, y + .62, .26), .09)
    a.add(block((.17, .74, .06), (.17, y + 1.1, -.1), .02).rotate((0, 0, 0)), 'steel')
    a.add(block((.5, .12, .15), (.17, y + 1.48, -.1), .03), 'gold')
    a.add(rod((.17, y + 1.46, -.1), (.17, y + 1.74, -.1), .06, 7), 'leather')
    a.add(ball((.17, y + 1.78, -.1), (.1, .1, .1), 8), 'gold')


def _prize_crystal(a, y):
    for d in around(4, np.pi / 4):
        a.add(sweep([tuple(d * .46 + (0, y - .02, 0)), tuple(d * .5 + (0, y + .3, 0)), tuple(d * .27 + (0, y + .56, 0))], [.1, .09, .05], 8, 7), 'gold')
    a.add(lathe([(.04, y + .06), (.34, y + .5), (.36, y + 1.0), (.2, y + 1.36), (.02, y + 1.6)], 6), 'amethyst')


def _prize_rose(a, y):
    a.add(ring(.56, .68, y - .03, y + .1, 20), 'gold')
    a.add(bend(kit.spline([(0, y, 0), (.08, y + .3, .02), (-.03, y + .6, .02), (0, y + .78, .05)], 8), [.06] * 9, 7), 'moss')
    for h, turn in ((.32, 30), (.5, 200)):
        d = np.array([np.cos(np.radians(turn)), .4, np.sin(np.radians(turn))])
        p, side = np.array([.03, y + h, .02]), np.cross(d, (0, 1, 0))
        a.add(kit.hull(np.array([p, p + d * .34, p + d * .18 + side * .12, p + d * .18 - side * .12, p + d * .18 - (0, .03, 0)]), 'x'), 'leaf')
    rose(a, np.array([0, y + .8, .06]), (.05, 1, .5), .29)
    a.add(ball((.26, y + .02, .22), (.12, .05, .09), 7), 'rose')


PRIZES = {'helm': _prize_helm, 'lock': _prize_lock, 'jelly': _prize_jelly, 'crystal': _prize_crystal, 'rose': _prize_rose}
PRIZE_FOOT = 1.72  # where a prize rests on its cushion; the rose's glass bell stands there


def trophy_plinth(prize):
    """One prize from a realm above on a crimson cushion, on a black gothic plinth (1.5 m wide)."""
    a = Assembly()
    a.add(block((1.5, .26, 1.5), (0, .13, 0), .05), 'gothic_dark')
    a.add(block((1.1, 1.0, 1.1), (0, .74, 0), .04), 'gothic')
    for turn in (0, 90, 180, 270):
        a.cut(facade(_pointed(.62, .72, .34, .4), .3, .5).rotate((0, turn, 0)), 'gothic_dark')
    a.add(block((1.44, .2, 1.44), (0, 1.32, 0), .05), 'gothic_rib')
    a.add(cushion((1.34, .34, 1.34), (0, 1.56, 0), .55), 'cloth_red')
    for x in (-1, 1):
        for z in (-1, 1):
            a.add(ball((x * .56, 1.52, z * .56), (.13, .12, .13), 8), 'trim')
    PRIZES[prize](a, PRIZE_FOOT)
    return _grounded(a, 'gothic_dark')


def captured_banners():
    """The standards of four beaten armies in a black rack (3.2 m wide, 3.3 m tall)."""
    a, rng = Assembly(), random('captured_banners')
    for x in (-1.45, 1.45):
        a.add(block((.4, .3, 1.2), (x, .15, .6), .05), 'gothic_dark')
        a.add(block((.28, 1.3, .28), (x, .8, .6), .04), 'gothic')
        a.add(ball((x, 1.52, .6), (.17, .17, .17), 10), 'gold')
    for y in (.5, 1.2):
        a.add(block((2.9, .2, .34), (0, y, .6), .04), 'gothic_rib')
    for k, (x, slot) in enumerate(((-1.02, 'cloth_red'), (-.34, 'cloth_blue'), (.34, 'cloth_green'), (1.02, 'linen'))):
        b = part(a)
        b.add(rod((0, .1, 0), (0, 3.1, 0), .075, 7), 'wood')
        b.add(ball((0, 3.18, 0), (.12, .16, .12), 8), 'gold')
        b.add(rod((-.32, 2.92, .05), (.32, 2.92, .05), .06, 7), 'wood_dark')
        cloth = part(b)
        cloth.add(facade(rect(.58, 1.5, (0, 2.2)), .09, .07), slot)
        cloth.cut(jag(1.55 + .1 * (k % 2), 1.0, 1.0, False, .12, 3).translate((.05 * k, 0, 0)), slot)
        cloth.add(facade(star(4 + k % 2, .17, .08, (0, 2.3)), .05, .15), 'trim')
        b.join(cloth.build_solid())
        a.join(b.build_solid().rotate((-3, 0, rng.uniform(-4, 4))).translate((x, 0, .6)))
    return _grounded(a, 'gothic_dark')


def rope_barrier():
    """A crimson rope between two gilded posts (2.2 m wide)."""
    a = Assembly()
    for x in (-.95, .95):
        a.add(lathe([(.3, 0), (.3, .08), (.12, .18), (.09, .3), (.09, 1.06), (.14, 1.12)], 14).translate((x, 0, 0)), 'gold')
        a.add(ball((x, 1.24, 0), (.18, .18, .18), 12), 'trim')
        a.add(torus(.12, .05, .98, 12, 6).translate((x, 0, 0)), 'trim')
    a.add(sweep([(-.9, .98, 0), (-.5, .66, 0), (0, .54, 0), (.5, .66, 0), (.9, .98, 0)], [.1], 18, 8), 'cloth_red')
    return _grounded(a, 'gold')


KINDS = {f.__name__: f for f in (
    king_tomb, crown_pedestal, crossed_swords, shield_niche, royal_banner,
    rose_tree, rose_arch, rose_trellis, rose_planter, garden_bench, rose_pot,
    copper_still, column_still, carboy_rack,
    marble_colossus, marble_hand, marble_colonnade, fallen_pediment, snapped_obelisk,
    giant_geode, geode_bowl, geode_small, gem_crate,
    covered_wagon, spilled_handcart, carpet_rolls, beast_bones, sun_sail, luggage_stack,
    great_hourglass, hour_ring, tower_clock, spilled_hours, great_gear, hour_plinth,
    beast_trophy, trophy_plinth, captured_banners, rope_barrier)}
