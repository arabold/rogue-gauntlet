"""The few pieces of a neighbouring realm that stand in the stairs rooms at a border: sewer pipes and fallen brick, the mine's
shoring and pit props, and what the pilgrims on their way to the cathedral left behind.

Chunky beside the 2.2 m hero, nothing to pull. Floor props stand on y = 0 facing +Z; pieces that stand against a wall keep a
flat back on z = 0.
"""

import numpy as np
from items.furnishing_kit import (around, ball, bend, block, board, cushion, facade, framed, jag, lathe, outline, part, post,
                                  random, ring, rod, strut, sweep)
from items.mining import _rock_chunk
from items.solid import Assembly


def _floor(a, slot):
    """Everything stands on, or grows out of, the floor plane."""
    a.cut(block((40, 4, 40), (0, -2, 0), 0), slot)


def _back(a):
    """The assembly cut off flat at the wall, z = 0."""
    return part(a).join(a.build_solid().trim_by_plane((0, 0, 1), 0.0)).build(loose=True)


def _boulders(a, rng, rows):
    """Faceted rocks: rows of (center, size), light and dark in turn."""
    for k, (at, size) in enumerate(rows):
        slot = 'rock_dark' if k % 3 == 1 else 'rock'
        a.add(_rock_chunk(at, size, rng, tilt_deg=rng.uniform(-14, 14), slot=slot), slot)


def _pointed(width, spring, rise, lift=0.0):
    """A pointed arch's outline standing on y = `lift`: straight to `spring`, then two arcs meeting `rise` higher."""
    u = np.linspace(0, 1, 7)
    right = [(width / 2 * (1 - s ** 1.7), spring + rise * s) for s in u]
    return outline([(-width / 2, lift), (width / 2, lift)] + right + [(-x, y) for x, y in right[-2::-1]])


def timber_shoring():
    """Raking shores against a cracked wall (3.4 m wide, 3.7 m tall): two posts, a wale across them and fat struts to the floor."""
    a, rng = Assembly(), random('timber_shoring')
    for x in (-1.15, 1.15):
        board(a, rng, (.42, 3.5, .36), (x, 1.75, .2), 'wood')
        strut(a, rng, (x, .12, 1.75), (x, 2.75, .3), .34, 'wood')
        board(a, rng, (.62, .24, .72), (x, .12, 1.72), 'wood_dark')
        a.add(block((.2, .3, .5), (x + .28, .24, 1.7), .04), 'wood_light')
        a.add(ball((x, 2.95, .42), (.11, .11, .07), 8), 'bolt')
    board(a, rng, (3.4, .46, .34), (0, 2.95, .26), 'wood_dark', [((0, 0, 1.5), (0, 0, 0))])
    board(a, rng, (3.0, .3, .3), (0, 1.35, .24), 'wood_dark', [((0, 0, -2), (0, 0, 0))])
    _floor(a, 'wood_dark')
    return _back(a)


def pit_prop_stack():
    """Six fat pit props (2.8 m) stacked in a pyramid between stakes, tied with rope."""
    a, rng = Assembly(), random('pit_prop_stack')
    radius = .33
    for row, count in enumerate((3, 2, 1)):
        for k in range(count):
            z, y = (k - (count - 1) / 2) * radius * 1.96, radius * .97 + row * radius * 1.7
            r, shift = radius * rng.uniform(.98, 1.05), rng.uniform(-.14, .14)
            turn = [((0, rng.uniform(0, 40), 90), (shift, y, z))]
            a.add(framed(post(r, -1.35, 1.35, sides=9), turn), 'wood' if (row + k) % 2 else 'wood_dark')
            a.add(framed(post(r * .78, -1.39, 1.39, sides=9), turn), 'endgrain')
    for x in (-.75, .8):
        path = [(x, .25, -.98), (x, .5, -.93), (x, 1.05, -.61), (x, 1.62, -.27), (x, 1.79, 0), (x, 1.62, .27), (x, 1.05, .61), (x, .5, .93), (x, .25, .98)]
        a.add(sweep(path, [.085], 22, 7), 'rope')
    for x in (-1.05, 1.1):
        for s in (-1, 1):
            a.add(block((.2, 1.1, .2), (x, .5, s * 1.08), .04).rotate((s * 5, 0, 0)), 'wood_dark')
    _floor(a, 'wood_dark')
    return a.build(loose=True)


def brick_spill():
    """A heap of the sewer's own bricks and the rock that pushed them in (2.2 m across, 1.1 m high)."""
    a, rng = Assembly(), random('brick_spill')
    _boulders(a, rng, [((0, .36, 0), (1.5, 1.0, 1.3)), ((.7, .28, .3), (.9, .7, .8)), ((-.65, .26, -.3), (.9, .66, .9))])
    for x, y, z, s, turn in ((-.1, .86, .1, .5, 20), (.5, .62, -.42, .46, -40), (-.62, .5, .5, .5, 65), (.95, .22, -.3, .44, 15),
                             (-1.0, .2, .35, .42, -20), (.2, .24, .95, .46, 35), (-.3, .2, -.95, .42, -60)):
        a.add(block((s * 1.55, s * .85, s), (0, 0, 0), .06).rotate((rng.uniform(-24, 24), turn, rng.uniform(-24, 24))).translate((x, y, z)),
              'stone' if rng.random() < .65 else 'stone_dark')
    _floor(a, 'rock_dark')
    return a.build(loose=True)


def broken_pipe():
    """A cast-iron main snapped in two (2.9 m long): a flanged length on its cradle, the broken end pointing at the floor."""
    a = Assembly()
    def length(at, turn, size):
        b = part(a)
        b.add(post(.42, 0, size, sides=12), 'pipe')
        b.add(post(.62, 0, .2, sides=12), 'pipe')
        for d in around(6):
            b.add(ball(tuple(d * .52 + (0, .21, 0)), (.08, .06, .08), 6), 'pipe_bolt')
        b.cut(post(.29, -.1, size + .5, sides=12), 'iron_dark')
        b.cut(jag(size - .2, 1.2, 1.2, amplitude=.13, teeth=3), 'iron_dark')
        a.join(framed(b.build_solid(), [(turn, (0, 0, 0)), ((0, 0, 0), at)]))
    length((-1.45, .72, 0), (0, 8, -90), 1.9)
    length((1.4, .4, .35), (0, -28, 97), 1.05)
    for x in (-1.0, -.1):
        a.add(block((.34, .5, .95), (x, .22, 0), .06), 'stone_dark')
    _floor(a, 'stone_dark')
    return a.build(loose=True)


def leaning_grate():
    """A drain's great iron grate, torn out and leaned on the wall (2.3 m wide, 2.7 m tall), two bars bent."""
    a = Assembly()
    b = part(a)
    u = np.linspace(0, np.pi, 11)
    outer = outline([(-1.15, 0), (1.15, 0)] + [(np.cos(t) * 1.15, 1.5 + np.sin(t) * 1.15) for t in u])
    inner = outline([(-.9, .25), (.9, .25)] + [(np.cos(t) * .9, 1.5 + np.sin(t) * .9) for t in u])
    b.add(facade(outer - inner, .24, -.12), 'band')
    for x in (-.55, .55):
        b.add(rod((x, .15, 0), (x, 2.3, 0), .085, 6), 'iron')
    b.add(sweep([(0, .15, 0), (.02, .9, .1), (.2, 1.5, .34), (.04, 2.5, 0)], [.085], 12, 6), 'iron')
    for y in (.85, 1.55):
        b.add(rod((-1.05, y, -.02), (1.05, y, -.02), .08, 6), 'iron')
    for x, y in ((-1.02, .13), (1.02, .13), (-1.02, 1.45), (1.02, 1.45), (0, 2.52)):
        b.add(ball((x, y, .13), (.09, .09, .06), 7), 'bolt')
    a.join(b.build_solid().rotate((-13, 0, 0)).translate((0, .02, .78)))
    a.add(block((.5, .3, .4), (-.95, .14, 1.0), .05).rotate((0, 20, 0)), 'stone')
    a.add(block((.44, .3, .36), (.98, .14, 1.02), .05).rotate((0, -30, 0)), 'stone_dark')
    _floor(a, 'iron')
    return _back(a)


def _pinnacle(a, x, z, y, size, slot='gothic_rib'):
    """A squat gothic spire: a collar, four gables and a fat four-sided point."""
    a.add(block((size * 1.5, size * .4, size * 1.5), (x, y + size * .2, z), .05), slot)
    a.add(block((size * 1.05, size * .9, size * 1.05), (x, y + size * .8, z), .05), 'gothic')
    a.add(block((size * 1.4, size * .3, size * 1.4), (x, y + size * 1.3, z), .05), slot)
    a.add(lathe([(size * .86, 0), (size * .12, size * 2.0), (.001, size * 2.05)], 4).rotate((0, 45, 0)).translate((x, y + size * 1.4, z)), 'gothic')
    a.add(ball((x, y + size * 3.4, z), (size * .24,) * 3, 8), slot)


def pilgrim_staffs():
    """Walking staffs the pilgrims left (2.9 m tall): six knobbed poles with crimson ribbons in a ring of stones."""
    a, rng = Assembly(), random('pilgrim_staffs')
    a.add(ring(.34, .72, 0, .5, 10), 'gothic')
    a.add(ring(.3, .8, .42, .62, 10), 'gothic_rib')
    a.add(post(.4, 0, .4, sides=10), 'rock_dark')
    for k, d in enumerate(around(6, .3)):
        top = d * rng.uniform(.62, .8) + (0, rng.uniform(2.35, 2.8), 0)
        foot = -d * .12 + (0, .2, 0)
        a.add(rod(tuple(foot), tuple(top), .085, 7), 'wood' if k % 2 else 'wood_dark')
        a.add(ball(tuple(top), (.17, .19, .17), 8), 'wood_light' if k % 3 else 'gold')
        at = foot + (top - foot) * .8
        a.add(ball(tuple(at), (.15, .11, .15), 8), 'cloth_red')
        side = np.cross(d, (0, 1, 0))
        a.add(bend([tuple(at), tuple(at + d * .16 + side * .06 - (0, .25, 0)), tuple(at + d * .12 + side * .12 - (0, .62, 0))], [.05, .09, .1], 4), 'cloth_red')
    return a.build(loose=True)


def traveller_packs():
    """The packs of pilgrims who went no farther (2.2 m wide): fat rucksacks, rolled blankets and a gourd in a heap."""
    a = Assembly()
    def pack(at, turn, lean, size, slot):
        b = part(a)
        b.add(cushion((1.0, 1.05, .62), (0, .52, 0), .3), slot)
        b.add(cushion((1.06, .46, .7), (0, .92, .03), .35), 'wood_dark')
        for x in (-.28, .28):
            b.add(block((.14, .62, .08), (x, .72, .34), .02), 'leather' if slot != 'leather' else 'wood_light')
            b.add(block((.2, .16, .1), (x, .6, .37), .03), 'gold')
        b.add(framed(post(.24, -.62, .62, sides=10), [((0, 0, 90), (0, 1.26, 0))]), 'cloth_red' if slot == 'linen' else 'linen')
        for x in (-.34, .34):
            b.add(framed(ring(.16, .28, -.05, .05, 10), [((0, 0, 90), (x, 1.26, 0))]), 'rope')
        a.join(b.build_solid().scale((size,) * 3).rotate((lean, turn, 0)).translate(at))
    pack((-.55, 0, -.1), 14, -8, 1.05, 'linen')
    pack((.6, 0, -.05), -18, -6, .92, 'leather')
    a.add(framed(post(.27, -.75, .75, sides=10), [((0, 0, 90), (0, 0, 0)), ((0, 12, 0), (.05, .26, .72))]), 'linen')
    for x in (-.4, .45):
        a.add(framed(ring(.2, .32, -.06, .06, 10), [((0, 0, 90), (x, 0, 0)), ((0, 12, 0), (.05, .26, .72))]), 'rope')
    a.add(lathe([(.14, 0), (.27, .1), (.28, .26), (.12, .42), (.16, .54), (.08, .66), (.05, .74)], 10).translate((1.05, 0, .62)), 'wood_light')
    a.add(post(.07, .7, .82, 1.05, .62, 7), 'wood_dark')
    _floor(a, 'leather')
    return a.build(loose=True)


def leaning_pinnacle():
    """A black pinnacle of the buried temple pushed up through the ground (3.9 m tall), leaning, the rock heaved round it."""
    a, rng = Assembly(), random('leaning_pinnacle')
    b = part(a)
    b.add(block((1.15, 2.2, 1.15), (0, .7, 0), .07), 'gothic')
    for turn in range(4):
        b.add(facade(_pointed(.7, 1.0, .5, .2), .14, .5).rotate((0, 90 * turn, 0)), 'gothic_rib')
        b.cut(facade(_pointed(.44, 1.0, .34, .32), .2, .58).rotate((0, 90 * turn, 0)), 'gothic')
    _pinnacle(b, 0, 0, 1.75, .72)
    a.join(b.build_solid().rotate((7, 20, -12)))
    for k, d in enumerate(around(7, .2)):
        s = rng.uniform(.7, 1.05)
        slot = 'rock_dark' if k % 2 else 'rock'
        a.add(_rock_chunk(tuple(d * rng.uniform(.85, 1.05) + (0, .18, 0)), (s, s * .75, s * .9), rng, tilt_deg=rng.uniform(-20, 20), slot=slot), slot)
    _floor(a, 'rock_dark')
    return a.build(loose=True)


KINDS = {f.__name__: f for f in (
    timber_shoring, pit_prop_stack, brick_spill, broken_pipe, leaning_grate, pilgrim_staffs, traveller_packs, leaning_pinnacle)}
