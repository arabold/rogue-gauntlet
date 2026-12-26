"""The level's stairs in each realm's masonry: rough rock and timber in the Mines, black gothic stone in the Cathedral and
the Sanctum, mossy blocks and iron pipe in the Sewer. The Garrison and the Prison keep the pack's own.

A flight keeps the pack stairs' shape, because the game walks its own collider: eight steps of 0.5 m over 8 m, 3.5 m wide
between parapets that end 2.5 m from the middle. `*_up` stands against a wall, climbing to 4 m toward -Z. `*_down` sinks to
-4 m toward -Z through a 4 x 8 m opening with a railing on three sides and an open way out at the foot. The origin is the middle of
the footprint at floor level.
"""

import numpy as np
from items.furnishing_kit import block, board, cushion, facade, framed, lathe, outline, random, ring, rod, sweep
from items.solid import Assembly

STEPS, LENGTH, RISE, HALF = 8, 8.0, .5, 1.8
UP = ((0, 0, 0), (0, 0, -4))
DOWN = ((0, 180, 0), (0, -4, 4))


def _side(points, x0, x1):
    """A slab from x0 to x1 whose outline is drawn from the side, as (z, y)."""
    return facade(outline(points), x1 - x0).rotate((0, -90, 0)).translate((x1, 0, 0))


def _slope(lift, z):
    """Height of a line `lift` above the flight's pitch at `z` from its top."""
    return 4 + lift - RISE * z


def _walk(a, frame, slot):
    """The flight's core, just under the treads, so no gap between steps shows through."""
    line = [(0, 0)] + [p for k in range(STEPS) for p in ((k, 3.92 - RISE * k), (k + .96, 3.92 - RISE * k))] + [(7.96, 0)]
    a.add(framed(_side(line, -HALF, HALF), frame), slot)


# ---------------------------------------------------------------------------- the Mines

def _rock_flight(a, rng, frame):
    _walk(a, frame, 'rock_dark')
    for k in range(STEPS):
        top = 4 - RISE * k
        edges = np.r_[-HALF, np.sort(rng.uniform(-.25, .25, 2) + (-.6, .6)), HALF]
        for x0, x1 in zip(edges[:-1], edges[1:]):
            board(a, rng, (x1 - x0 + .01, .44, .82), ((x0 + x1) / 2, top - .22 + rng.uniform(-.02, .02), k + .46), 'rock', frame, 1, .8, 'rock', False)
        board(a, rng, (3.56, .24, .26), (0, top - .1, k + .87), 'wood' if k % 3 else 'wood_dark', frame, 1, .6)


def _courses(a, rng, frame, x, height, z0, z1, rows, thick, slot, dark, base=0.0):
    """Rough blocks laid in courses along Z at `x`, each course ending where `height(z)` leaves less than half a block."""
    tall = (height(z0) - base) / rows
    for row in range(rows):
        y, z = base + row * tall, z0 + (.0 if row % 2 else -.35)
        while z < z1 - .05:
            deep = rng.uniform(.85, 1.25)
            lo, hi = max(z, z0), min(z + deep, z1)
            z += deep
            top = min(tall, height(hi) - y)
            if hi - lo < .2 or top < tall * .35:
                continue
            w = thick + rng.uniform(-.05, .03)
            a.add(framed(block((w, top + .02, hi - lo - .03), (x, y + top / 2, (lo + hi) / 2), .07), frame), dark if rng.random() < .28 else slot)


def mine_stairs_up():
    """Rock steps edged with timber between parapets of rough blocks under a heavy timber rail."""
    a, rng = Assembly(), random('mine_stairs_up')
    _rock_flight(a, rng, UP)
    for s in (-1, 1):
        a.add(framed(_side([(0, 0), (0, _slope(.7, 0)), (7.9, _slope(.7, 7.9)), (7.9, 0)], *sorted((s * 1.8, s * 2.32))), UP), 'rock_dark')
        _courses(a, rng, UP, s * 2.12, lambda z: _slope(.8, z), 0, 7.95, 9, .66, 'rock', 'rock_dark')
        cap = [(0, _slope(1.05, 0)), (3.96, _slope(1.05, 3.96)), (7.98, _slope(1.05, 7.98))]
        for (z0, y0), (z1, y1) in zip(cap[:-1], cap[1:]):
            a.add(framed(_side([(z0 + .02, y0), (z1 - .02, y1), (z1 - .02, y1 - .34), (z0 + .02, y0 - .34)], *sorted((s * 1.78, s * 2.48))), UP), 'wood')
        for z in (.35, 3.96, 7.6):
            a.add(framed(block((.76, .16, .3), (0, 0, 0), .03).rotate((26.6, 0, 0)).translate((s * 2.12, _slope(1.06, z), z)), UP), 'wood_dark')
    return a.build(loose=True)


def _shaft(a, rng, slot, dark, rough):
    """The walls of the opening below the floor, laid in blocks, with the way out open at the foot of the steps."""
    for s in (-1, 1):
        a.add(block((.3, 4.0, 8.2), (s * 2.12, -2.06, 0), 0), dark)
        for row in range(5):
            z = -4.0 - (.5 if row % 2 else 0)
            while z < 4:
                deep = rng.uniform(1.1, 1.6)
                lo, hi = max(z, -4), min(z + deep, 4)
                z += deep
                if hi - lo > .2:
                    a.add(block((.3 + rng.uniform(0, rough), .8, hi - lo - .03), (s * 1.98, -.48 - row * .8, (lo + hi) / 2), .05),
                          dark if rng.random() < .25 else slot)
    a.add(block((4.2, .7, .5), (0, -.36, -4.1), .06), slot)
    for s in (-1, 1):
        for row in range(4):
            a.add(block((.5 + rng.uniform(0, rough), .8, .5), (s * 1.95, -1.1 - row * .8, -4.1), .05), dark if rng.random() < .25 else slot)


def _curb(a, rng, slot, dark, height=.16):
    """A low rim of slabs around the opening, on the floor, open where the flight begins."""
    for s in (-1, 1):
        for z in np.arange(-4, 4, 1.0):
            a.add(block((.62, height + .2 + rng.uniform(-.02, .03), .97), (s * 2.08, height / 2 - .1, z + .5), .05), dark if rng.random() < .3 else slot)
    for x in np.arange(-2.4, 2.4, .96):
        a.add(block((.93, height + .2 + rng.uniform(-.02, .03), .62), (x + .48, height / 2 - .1, -4.08), .05), dark if rng.random() < .3 else slot)


POSTS = [(-2.08, 3.7), (-2.08, -.2), (-2.08, -4.08), (2.08, -4.08), (2.08, -.2), (2.08, 3.7)]


def _spans():
    """Each run of railing between neighbouring posts: (start, end) in x, z."""
    return list(zip(POSTS[:-1], POSTS[1:]))


def mine_stairs_down():
    """The same steps sinking into a rock shaft, behind a roped timber fence."""
    a, rng = Assembly(), random('mine_stairs_down')
    _rock_flight(a, rng, DOWN)
    _shaft(a, rng, 'rock', 'rock_dark', .12)
    _curb(a, rng, 'rock', 'rock_dark')
    for x, z in POSTS:
        board(a, rng, (.44, 1.45, .44), (x, .72, z), 'wood', None, 1, 1.0)
        for y in (1.0, 1.09, 1.18):
            a.add(ring(.26, .34, y - .05, y + .05, 8).rotate((0, 22.5, 0)).translate((x, 0, z)), 'rope')
    for (x0, z0), (x1, z1) in _spans():
        long, middle = float(np.hypot(x1 - x0, z1 - z0)), ((x0 + x1) / 2, (z0 + z1) / 2)
        turn = [((0, 90 if x0 == x1 else 0, 0), (middle[0], 0, middle[1]))]
        for y, size in ((.5, .2), (.98, .26)):
            board(a, rng, (long - .3, size, .2), (0, y, 0), 'wood' if y > .6 else 'wood_dark', turn, 1, .8)
    return a.build(loose=True)


# ---------------------------------------------------------------------------- the Cathedral

def _gothic_flight(a, frame):
    _walk(a, frame, 'gothic_dark')
    for k in range(STEPS):
        top = 4 - RISE * k
        a.add(framed(block((3.62, .4, .93), (0, top - .2, k + .47), .03), frame), 'gothic')
        a.add(framed(block((3.58, .13, .18), (0, top - .06, k + .91), .03), frame), 'gothic_rib')


def _lancet(half, spring, rise):
    """A pointed arch's outline from the floor line up, as (across, up)."""
    u = np.linspace(0, 1, 5)
    right = [(half * (1 - t ** 1.7), spring + rise * t) for t in u]
    return [(-half, 0), (half, 0)] + right + [(-x, y) for x, y in right[-2::-1]]


def _arches(a, frame, x, face, centers, foot, half, spring, rise):
    """Blind pointed arches standing proud of a panel's `face` side at `x`, one at each z of `centers` on `foot(z)`."""
    for z in centers:
        shape = facade(outline(_lancet(half, spring, rise)), .07) - facade(outline([(p * (1 - .085 / half), max(y - .02, .07) if y == 0 else y - .07) for p, y in _lancet(half, spring, rise)]), .3, -.1)
        a.add(framed(shape.rotate((0, 90 * face, 0)).translate((x, foot(z), z)), frame), 'gothic_rib')


def _spire(a, frame, x, z, y0, y1, size):
    """A square newel with a stepped foot, a collar and a pale pyramid on top."""
    a.add(framed(block((size, .3, size), (x, y0 + .15, z), .04), frame), 'gothic_dark')
    a.add(framed(block((size * .82, y1 - y0, size * .82), (x, (y0 + y1) / 2, z), .04), frame), 'gothic')
    a.add(framed(block((size, .16, size), (x, y1, z), .03), frame), 'gothic')
    a.add(framed(lathe([(size * .56, 0), (.02, size * .52)], 4).rotate((0, 45, 0)).translate((x, y1 + .07, z)), frame), 'gothic_rib')


def gothic_stairs_up():
    """Black steps with pale nosings between parapets of blind arches, a newel at every corner."""
    a = Assembly()
    _gothic_flight(a, UP)
    for s in (-1, 1):
        a.add(framed(_side([(0, 0), (0, _slope(.95, 0)), (7.7, _slope(.95, 7.7)), (7.7, 0)], *sorted((s * 1.86, s * 2.32))), UP), 'gothic')
        a.add(framed(_side([(0, 0), (0, .3), (7.8, .3), (7.8, 0)], *sorted((s * 1.8, s * 2.42))), UP), 'gothic_dark')
        a.add(framed(_side([(0, _slope(1.1, 0)), (7.7, _slope(1.1, 7.7)), (7.7, _slope(.88, 7.7)), (0, _slope(.88, 0))], *sorted((s * 1.78, s * 2.42))), UP), 'gothic_dark')
        centers = np.arange(1.15, 7.0, .92)
        _arches(a, UP, s * 2.31, s, centers, lambda z: _slope(-.34, z), .34, .42, .44)
        _arches(a, UP, s * 1.87, -s, centers, lambda z: _slope(.08, z), .3, .2, .36)
        _spire(a, UP, s * 2.1, .42, 0, 5.0, .78)
        _spire(a, UP, s * 2.1, 7.58, 0, 1.3, .78)
    return a.build(loose=True)


def gothic_stairs_down():
    """The same steps sinking behind a balustrade of blind arches with a newel at every corner."""
    a = Assembly()
    _gothic_flight(a, DOWN)
    for s in (-1, 1):
        a.add(block((.4, 4.1, 8.2), (s * 2.04, -2.0, 0), 0), 'gothic_dark')
        for z in np.arange(-3, 4, 2.0):
            a.add(block((.12, 3.9, .26), (s * 1.8, -2.1, z), .03), 'gothic')
        a.add(block((.62, .24, 8.0), (s * 2.1, .1, -.1), .04), 'gothic_dark')
        a.add(block((.4, .9, 7.8), (s * 2.1, .5, -.1), .03), 'gothic')
        a.add(block((.6, .18, 7.8), (s * 2.1, 1.0, -.1), .04), 'gothic_dark')
        centers = np.arange(-3.2, 3.2, .9)
        for face in (-1, 1):
            _arches(a, None, s * 2.1 + face * .19, face, centers, lambda z: .2, .33, .3, .34)
        _spire(a, None, s * 2.1, 3.65, 0, 1.2, .74)
        _spire(a, None, s * 2.1, -4.05, 0, 1.2, .74)
    a.add(block((4.2, .75, .5), (0, -.37, -4.1), .04), 'gothic_dark')
    for s in (-1, 1):
        a.add(block((.5, 4.0, .5), (s * 1.95, -2.05, -4.1), .04), 'gothic')
    a.add(block((4.0, .24, .62), (0, .1, -4.05), .04), 'gothic_dark')
    a.add(block((4.0, .9, .4), (0, .5, -4.05), .03), 'gothic')
    a.add(block((4.0, .18, .6), (0, 1.0, -4.05), .04), 'gothic_dark')
    for face, turn in ((1, 90), (-1, 90)):
        _arches(a, ((0, 90, 0), (0, 0, -4.05)), face * .19, face, np.arange(-1.35, 1.4, .9), lambda z: .2, .33, .3, .34)
    return a.build(loose=True)


# ---------------------------------------------------------------------------- the Sewer

def _worn_flight(a, rng, frame):
    _walk(a, frame, 'stone_dark')
    for k in range(STEPS):
        top, split = 4 - RISE * k, rng.uniform(-.9, .9)
        for x0, x1 in ((-HALF, split), (split, HALF)):
            board(a, rng, (x1 - x0 - .02, .46, .95), ((x0 + x1) / 2, top - .23 + rng.uniform(-.015, .01), k + .5), 'stone', frame, 2, .5, 'stone_cut')


def _moss(a, rng, frame, spots):
    """Low cushions of moss in the corners of the steps: rows of (x, y, z, size)."""
    for x, y, z, s in spots:
        a.add(framed(cushion((s * 1.3, s * .34, s), (0, 0, 0), .45).rotate((0, float(rng.uniform(-40, 40)), 0)).translate((x, y + s * .06, z)), frame), 'moss')


def _trickle(a, frame, x, first, last):
    """Slime creeping down the flight along one parapet, over every nosing from step `first` to `last`."""
    path = []
    for k in range(first, last):
        top = 4 - RISE * k + .03
        path += [(x + .1 * np.sin(k * 2.1), top, k + .2), (x + .12 * np.sin(k * 2.1 + 1), top, k + .9), (x + .1 * np.sin(k * 2.1 + 1.6), top - .3, k + 1.03)]
    widths = [.1 + .035 * np.sin(k * 1.7) for k in range(len(path))]
    a.add(framed(sweep(path, widths, len(path) * 2, 7), frame), 'slime')


def sewer_stairs_up():
    """Worn blue-grey steps with moss in their corners, slime trickling down one side and a drain in the parapet."""
    a, rng = Assembly(), random('sewer_stairs_up')
    _worn_flight(a, rng, UP)
    for s in (-1, 1):
        a.add(framed(_side([(0, 0), (0, _slope(.7, 0)), (7.9, _slope(.7, 7.9)), (7.9, 0)], *sorted((s * 1.8, s * 2.3))), UP), 'stone_dark')
        _courses(a, rng, UP, s * 2.08, lambda z: _slope(.82, z), 0, 7.95, 8, .56, 'stone', 'stone_dark')
        for k in range(4):
            z0, z1 = k * 1.99 + .01, (k + 1) * 1.99 - .02
            a.add(framed(_side([(z0, _slope(1.08, z0)), (z1, _slope(1.08, z1)), (z1, _slope(.74, z1)), (z0, _slope(.74, z0))], *sorted((s * 1.78, s * 2.44))), UP), 'stone')
        drain = ring(.34, .52, 0, .22, 12).rotate((0, 0, -90 * s)).translate((s * 2.28, 1.5, 2.2))
        a.add(framed(drain, UP), 'iron_dark')
        a.add(framed(block((.1, .74, .74), (s * 2.36, 1.5, 2.2), 0), UP), 'pipe_bolt')
        for dz in (-.18, 0, .18):
            a.add(framed(rod((s * 2.43, 1.16, 2.2 + dz), (s * 2.43, 1.84, 2.2 + dz), .045, 6), UP), 'iron_dark')
    _trickle(a, UP, 1.45, 2, 7)
    _moss(a, rng, UP, [(-1.55, 3.0, 2.2, .5), (1.6, 2.5, 3.2, .42), (-1.5, 1.5, 5.25, .55), (1.5, .5, 7.2, .5), (-2.1, 1.75, 6.65, .5), (-1.6, 0, 7.9, .4)])
    return a.build(loose=True)


def sewer_stairs_down():
    """The same steps sinking into a brick shaft behind a railing of iron pipe on stone posts."""
    a, rng = Assembly(), random('sewer_stairs_down')
    _worn_flight(a, rng, DOWN)
    _shaft(a, rng, 'stone', 'stone_dark', .05)
    _curb(a, rng, 'stone', 'stone_dark')
    for x, z in POSTS:
        board(a, rng, (.5, 1.1, .5), (x, .5, z), 'stone', None, 1, .4, 'stone_cut')
        board(a, rng, (.64, .2, .64), (x, 1.1, z), 'stone', None, 1, .4, 'stone_cut')
    for (x0, z0), (x1, z1) in _spans():
        a.add(rod((x0, .74, z0), (x1, .74, z1), .13, 10), 'iron_dark')
        at, along = np.array([x0, .74, z0]), np.array([x1 - x0, 0, z1 - z0])
        for t in (.12, .5, .88):
            d = along / np.linalg.norm(along) * .07
            a.add(rod(tuple(at + along * t - d), tuple(at + along * t + d), .2, 10), 'iron_dark')
    _trickle(a, DOWN, -1.45, 1, 7)
    _moss(a, rng, DOWN, [(1.55, 3.5, 1.2, .5), (-1.5, 3.0, 2.2, .45), (1.5, 2.0, 4.2, .5)])
    _moss(a, rng, None, [(-2.3, .1, 1.4, .45), (2.2, .1, -3.2, .5), (1.2, .1, -4.2, .4)])
    return a.build(loose=True)


KINDS = {f.__name__: f for f in (
    mine_stairs_up, mine_stairs_down, gothic_stairs_up, gothic_stairs_down, sewer_stairs_up, sewer_stairs_down)}
