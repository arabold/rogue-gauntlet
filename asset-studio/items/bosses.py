"""Set pieces for the six gatekeepers' rooms: the Warden's court, the Minotaur's bull ring, the great cistern, the golem
quarry, the Overlord's throne room and the Anchor Sanctum.

One landmark per room, standing against its far wall and rising above it, and the cover its fight is built around: fat,
solid and free on every side. Nothing here can be used (no lever, crank or tap) and nothing wears a face. Floor props stand
on y = 0 facing +Z; pieces for a wall keep their back near z = 0.
"""

import numpy as np
import manifold3d as mf
from core import kit
from items.furnishing_kit import (around, ball, bend, block, board, bone, candle, chain, cushion, disc, facade, framed, horn, jag, lit,
                                  outline, part, planks, post, random, rect, ring, rivet, rod, skull, strut, sweep, tied_sack, torus)
from items.mining import _crystal_spire, _rock_chunk
from items.rarities import _grounded, _pointed
from items.sanctum import RUNES, _chain_along, _face_strokes, _link, _pitch
from items.solid import Assembly, lathe, loop

ANCHOR_CUT = 8.0  # where the Anchor's chain meets its upper stretch, which the game fades out toward the unseen ceiling


def _steps(a, widths, depth, height, slots, z=0.0):
    """A dais of steps against the wall, each narrower and shallower than the one below. Returns its top."""
    for k, width in enumerate(widths):
        d = depth - k * .62
        a.add(block((width, height + .02, d), (0, height * (k + .5), z + d / 2), .05), slots[k % len(slots)])
    return height * len(widths)


# ---------------------------------------------------------------------------- the Warden's court

def _giant_key(a, at, size, tilt=0.0):
    b = part(a)
    b.add(loop((0, 0, 0), (.3, .3), .11, 12, .13), 'gold')
    b.add(block((.13, 1.0, .13), (0, -.74, 0), .02), 'gold')
    for y in (-1.0, -1.18):
        b.add(block((.34, .12, .11), (.2, y, 0), .02), 'gold')
    a.join(b.build_solid().scale((size,) * 3).rotate((0, 0, tilt)).translate(at))


def warden_seat():
    """The Warden's high seat (6.4 m wide, 6 m tall): iron-bound oak on a stepped stone dais, a ring of giant keys at its
    arm, crossed bars and two spiked posts behind it."""
    a, rng = Assembly(), random('warden_seat')
    top = _steps(a, (6.4, 5.0, 3.7), 4.2, .3, ('stone_dark', 'stone', 'stone_dark'))
    z = 1.35
    a.add(block((2.5, 1.0, 1.7), (0, top + .5, z), .08), 'wood_dark')
    planks(a, rng, 4.3, 2.5, .3, ((90, 0, 90), (0, top + 2.1, .62)), 4, 'wood')
    for y in (top + 1.5, top + 3.3):
        a.add(block((2.72, .3, .5), (0, y, .62), .05), 'band')
        for x in (-1.1, -.4, .4, 1.1):
            a.add(rivet((x, y, .88), .09), 'bolt')
    for s in (-1, 1):
        a.add(block((.46, 4.9, .5), (s * 1.42, top + 2.4, .62), .06), 'wood_dark')
        a.add(lathe([(.34, 0), (.38, .2), (.24, .34), (.02, 1.0)], 8).translate((s * 1.42, top + 4.8, .62)), 'iron')
        a.add(block((.5, .34, 1.9), (s * 1.24, top + 1.62, 1.5), .06), 'wood')
        a.add(block((.4, .8, .4), (s * 1.24, top + 1.1, 2.2), .05), 'wood_dark')
        a.add(block((.6, .42, .34), (s * 1.24, top + 1.62, 2.38), .05), 'band')
        a.add(rivet((s * 1.24, top + 1.62, 2.57), .11), 'bolt')
    a.add(cushion((1.9, .34, 1.3), (0, top + 1.1, 1.6), .5), 'cloth_blue')
    # A barred window of iron over the back, and the keys.
    for x in (-.62, 0, .62):
        a.add(rod((x, top + 4.1, .62), (x, top + 5.15, .62), .1, 7), 'iron')
    a.add(block((2.6, .28, .4), (0, top + 5.1, .62), .05), 'iron')
    a.add(block((.2, .2, .7), (1.75, top + 2.8, .9), .03), 'iron')
    a.add(loop((0, 0, 0), (.52, .52), .12, 16).translate((1.78, top + 2.4, 1.18)), 'iron')
    for k, tilt in enumerate((-22, 0, 24)):
        _giant_key(a, (1.78 + (k - 1) * .3, top + 1.86, 1.22 + .15 * (k % 2)), .95, tilt)
    return _grounded(a, 'stone_dark')


def _shackle(a, start, end, turn):
    """A slack chain from a pillar to the open shackle lying at its end."""
    start, end = np.asarray(start, float), np.asarray(end, float)
    mid = (start + end) / 2 + (0, -.35 * start[1], 0)
    _chain_along(a, kit.spline([tuple(start), tuple(mid), tuple(end)], 24), .42, 'iron')
    b = part(a)
    b.add(ring(.26, .42, -.12, .12, 12), 'iron')
    b.cut(block((.34, .5, .5), (0, 0, .4), 0), 'iron')
    a.join(b.build_solid().rotate((0, turn, 0)).translate(tuple(end + (0, .02, 0))))


def shackle_pillar():
    """A square pillar (2.1 m wide, 5.4 m tall) thick enough to hide behind, wound with chain, open shackles at its foot."""
    a = Assembly()
    a.add(block((2.1, .5, 2.1), (0, .25, 0), .08), 'stone_dark')
    a.add(block((1.8, .3, 1.8), (0, .64, 0), .07), 'stone')
    for k, turn in enumerate((3, -4, 2, -2)):
        a.add(block((1.5, 1.02, 1.5), (0, 1.26 + k * .98, 0), .09).rotate((0, turn, 0)), 'stone_dark' if k % 2 else 'stone')
    a.add(block((1.8, .34, 1.8), (0, 4.84, 0), .07), 'stone')
    a.add(block((2.0, .4, 2.0), (0, 5.2, 0), .08), 'stone_dark')
    for y, tilt in ((2.2, 5), (2.62, -6)):
        path = [(d[0] * r, y + d[0] * np.tan(np.radians(tilt)), d[2] * r) for d, r in
                ((d, .87 / max(abs(d[0]), abs(d[2]))) for d in around(12))]
        _chain_along(a, kit.spline(path + path[:1], 60), .4, 'iron')
    _shackle(a, (.8, 2.0, .8), (1.0, .16, 1.24), 30)
    _shackle(a, (-.8, 2.0, .8), (-1.22, .16, 1.0), -60)
    return _grounded(a, 'stone_dark')


def cell_mouth(bones=False):
    """The mouth of a cell (3.4 m wide, 3.5 m tall) in a heavy stone arch, its barred door hanging open over spilled straw."""
    a, rng = Assembly(), random(f'cell_mouth{bones}')
    b = part(a)
    b.add(facade(_round(3.3, 1.95), .62), 'stone')
    b.cut(facade(_round(2.1, 1.75, -.1), 1, -.2), 'stone_cut')
    a.join(b.build_solid())
    for s in (-1, 1):
        a.add(block((.72, .46, .84), (s * 1.36, .23, .42), .06), 'stone_dark')
        a.add(block((.66, .3, .76), (s * 1.36, 1.9, .38), .05), 'stone_dark')
    a.add(block((.6, .74, .8), (0, 3.3, .4), .07), 'stone_dark')
    a.add(facade(_round(2.12, 1.76), .08), 'rock_dark')
    # The door, swung out on its left hinge.
    d = part(a)
    for x in np.linspace(.1, 1.76, 5):
        d.add(rod((x, .06, 0), (x, 2.3 - abs(x - .93) * .5, 0), .085, 7), 'iron')
    for y in (.3, 1.2, 2.0):
        d.add(block((1.84, .2, .2), (.93, y, 0), .03), 'band')
    d.add(block((.34, .4, .28), (1.62, 1.2, .02), .04), 'iron_dark')
    a.join(d.build_solid().rotate((0, -64, 0)).translate((-.98, .06, .64)))
    for k in range(16):
        t, r = rng.uniform(0, 2 * np.pi), rng.uniform(0, .75)
        a.add(block((.1, .07, .7), (0, 0, 0), .01).rotate((0, rng.uniform(0, 180), 0)).translate((.2 + np.cos(t) * r, .07, .75 + np.sin(t) * r * .7)),
              'straw')
    if bones:
        skull(a, .72, .95, 24, .02, size=1.1)
        bone(a, (-.1, .14, 1.15), (.5, .14, 1.4), .075)
    return _grounded(a, 'stone_dark')


def _round(width, spring, lift=0.0):
    t = np.linspace(0, np.pi, 11)
    return outline([(-width / 2, lift), (width / 2, lift), *zip(np.cos(t) * width / 2, spring + np.sin(t) * width / 2)])


# ---------------------------------------------------------------------------- the bull ring

def ring_post(horned=False):
    """A stone post (2 m across, 3.4 m tall) banded with iron and split by charges, a horn's tip still stuck in one."""
    a, rng = Assembly(), random(f'ring_post{horned}')
    b = part(a)
    b.add(lathe([(1.0, 0), (1.0, .36), (.84, .5), (.8, 1.7), (.84, 2.86), (.98, 3.0), (.98, 3.26), (.86, 3.4)], 10), 'stone')
    for k in range(5):
        t = rng.uniform(0, 2 * np.pi)
        y = rng.uniform(1.0, 2.5)
        b.cut(block((.5, .16, .5), (0, 0, 0), .02).rotate((rng.uniform(-30, 30), 0, rng.uniform(-50, 50))).translate((np.cos(t) * 1.0, y, np.sin(t) * 1.0)), 'stone_cut')
    b.cut(block((.8, .6, .8), (.86, 3.4, .5), .02).rotate((12, 20, 24)), 'stone_cut')
    a.join(b.build_solid())
    for y in (.76, 2.62):
        a.add(ring(.7, .97, y - .17, y + .17, 10), 'iron')
        for d in around(8, .39):
            a.add(ball(tuple(d * .95 + (0, y, 0)), (.12, .12, .12), 7), 'bolt')
    for k, turn in enumerate((0, 140, 230)):
        if k == 0 and horned:
            horn(a, kit.spline([(0, 1.62, .55), (.06, 1.66, 1.0), (.2, 1.86, 1.34), (.26, 2.16, 1.4)], 9), .2, 'bone')
            continue
        c = part(a)
        c.add(facade(outline([(-.2, 0), (.2, 0), (.24, -.8), (.1, -.66), (0, -1.0), (-.12, -.7), (-.22, -.86)]), .09, .82), 'cloth_red')
        a.join(c.build_solid().rotate((0, turn, 0)).translate((0, 2.5, 0)))
    return _grounded(a, 'stone')


def _maze(size, bar):
    """The labyrinth's sign: square paths winding inward, as strokes of a carving `size` wide around the origin."""
    h, parts = size / 2, []
    for k in range(3):
        r = h - k * bar * 2.1
        gap = -1 if k % 2 else 1
        parts += [rect(2 * r, bar, (0, r - bar / 2)), rect(bar, 2 * r, (-r + bar / 2, 0)), rect(bar, 2 * r, (r - bar / 2, 0)),
                  rect(2 * r - bar * 2.2, bar, (-gap * bar * 1.1, -r + bar / 2))]
    parts.append(rect(bar * 1.4, bar * 1.4))
    return mf.CrossSection.batch_boolean(parts, mf.OpType.Add)


def labyrinth_gate():
    """The labyrinth's old gate, walled up (7 m wide, 9 m tall): battered stone jambs, the maze carved over the door and two
    colossal horns on its shoulders."""
    a, rng = Assembly(), random('labyrinth_gate')
    b = part(a)
    b.add(facade(outline([(-3.1, 0), (3.1, 0), (2.5, 5.7), (-2.5, 5.7)]), 1.5), 'stone')
    b.cut(facade(outline([(-1.35, -.1), (1.35, -.1), (1.1, 2.7), (-1.1, 2.7)]), 2, .5), 'stone_cut')
    b.cut(facade(_maze(2.3, .17).translate((0, 4.25)), .4, 1.36), 'stone_cut')
    a.join(b.build_solid())
    for s in (-1, 1):
        a.add(block((1.0, .6, 2.0), (s * 2.6, .3, 1.0), .08), 'stone_dark')
        for y in (1.5, 2.9):
            a.add(block((.34, .26, 1.62), (s * (2.74 - y * .1), y, .82), .05), 'stone_dark')
        a.add(ring(.6, .92, -.3, .3, 12).rotate((0, 0, 90)).rotate((0, 0, s * 20)).translate((s * 2.72, 5.4, .75)), 'iron')
        horn(a, kit.spline([(s * 2.1, 5.3, .75), (s * 3.3, 5.6, .8), (s * 4.2, 6.6, .95), (s * 4.1, 8.0, 1.1), (s * 3.3, 9.0, 1.2)], 18), .82, 'bone')
    a.add(block((5.6, .56, 1.9), (0, 5.85, .85), .08), 'stone_dark')
    a.add(block((3.0, .42, 1.8), (0, 2.95, .86), .06), 'stone_dark')
    # Boards nailed over the dead gate.
    planks(a, rng, 2.7, 2.5, .2, ((90, 0, 90), (0, 1.36, .62)), 4, 'wood_dark')
    for start, end in (((-1.5, .7, .84), (1.5, 2.1, .84)), ((-1.5, 2.2, .86), (1.5, 1.0, .86))):
        strut(a, rng, start, end, .34, 'wood')
    for s, turn in ((-1, 20), (1, -30)):
        skull(a, s * 2.6, 1.6, turn, .58, size=1.5)
    return _grounded(a, 'stone_dark')


def bull_sand():
    """The ring's sand (20 m by 15 m), scored by hoofs: lies under everything that stands in the ring."""
    a, rng = Assembly(), random('bull_sand')
    t = np.linspace(0, 2 * np.pi, 56, endpoint=False)
    wobble = 1 + .012 * np.sin(5 * t + .4) + .006 * np.sin(9 * t)
    shape = outline(np.column_stack([np.cos(t) * 7.4 * wobble, np.sin(t) * 9.8 * wobble]))
    b = part(a)
    top = mf.Manifold.extrude(shape.offset(-.3), .02).translate((0, 0, .1))
    b.add(mf.Manifold.batch_hull([mf.Manifold.extrude(shape, .02), top]).rotate((-90, 0, 0)), 'sand')
    for k in range(9):
        x, z, turn = rng.uniform(-4.6, 4.6), rng.uniform(-6, 6), rng.uniform(-22, 22)
        for side in (-.2, .2):
            b.cut(ball((0, 0, 0), (.13, .055, rng.uniform(1.2, 2.2)), 10).rotate((0, turn, 0)).translate((x + side, .12, z)), 'sand')
    a.join(b.build_solid())
    a.cut(block((40, 4, 40), (0, -2, 0), 0), 'sand')
    return a.build(loose=True)


# ---------------------------------------------------------------------------- the great cistern

def great_drain():
    """The old waterworks' main (4.6 m wide, 8.6 m tall): a riveted iron column fat as a tower, slime welling over its
    flanges and out of the mouth at its foot."""
    a, rng = Assembly(), random('great_drain')
    z = 1.9
    a.add(block((4.6, .5, 3.9), (0, .25, 1.95), .08), 'stone_dark')
    b = part(a)
    b.add(lathe([(1.7, .4), (1.7, .9), (1.32, 1.1), (1.32, 7.6), (1.62, 7.8), (1.62, 8.3)], 16).translate((0, 0, z)), 'iron')
    b.cut(post(1.24, 7.9, 8.6, 0, z, 16), 'iron_dark')
    b.cut(framed(post(.78, 0, 2.4, sides=14), ((90, 0, 0), (0, 1.85, z))), 'iron_dark')
    a.join(b.build_solid())
    for y in (3.3, 5.5):
        a.add(ring(1.2, 1.66, y - .3, y - .05, 16).translate((0, 0, z)), 'iron_dark')
        a.add(ring(1.2, 1.66, y + .05, y + .3, 16).translate((0, 0, z)), 'iron')
    for y, r in ((.68, 1.72), (3.12, 1.68), (5.66, 1.68), (8.06, 1.64)):
        for d in around(12, .13):
            a.add(ball(tuple(d * r + (0, y, z)), (.13, .13, .13), 7), 'bolt')
    a.add(framed(ring(.74, 1.06, 0, .5, 14), ((90, 0, 0), (0, 1.85, z + 1.02))), 'iron_dark')
    a.add(post(1.26, 8.0, 8.24, 0, z, 16), 'slime')
    for t, length, r in ((.5, 2.4, .3), (1.5, 1.2, .24), (2.5, 3.0, .32), (3.6, 1.6, .24)):
        x, d = np.cos(t), np.sin(t)
        a.add(sweep([(x * 1.2, 8.2, z + d * 1.2), (x * 1.68, 8.3, z + d * 1.68), (x * 1.66, 8.2 - length * .5, z + d * 1.66), (x * 1.6, 8.2 - length, z + d * 1.6)],
                    [r, r, r * .7, r * 1.1], 12, 8), 'slime')
    a.add(sweep([(0, 1.8, z + .6), (0, 1.74, z + 1.5), (0, 1.0, z + 2.0), (0, .2, z + 2.2)], [.62, .6, .55, .7], 12, 10), 'slime')
    for x, d, r in ((0, 2.3, 1.0), (-.8, 2.1, .6), (.9, 2.2, .7)):
        a.add(ball((x, .5, z + d * .72), (r, .17, r * .7), 12), 'slime')
    for s in (-1, 1):
        a.add(sweep([(s * 1.2, 6.6, z), (s * 2.0, 6.7, z - .1), (s * 2.3, 6.2, z - .2), (s * 2.3, .3, z - .2)], [.36] * 4, 16, 10), 'pipe')
        for y in (1.2, 4.4):
            a.add(ring(.3, .52, y - .13, y + .13, 10).translate((s * 2.3, 0, z - .2)), 'pipe_bolt')
    return _grounded(a, 'stone_dark')


def jelly_lump(meal='sword'):
    """What the cube leaves behind (2.2 m wide): a quaking heap of its jelly around something it could not finish."""
    a, rng = Assembly(), random(f'jelly_{meal}')
    if meal == 'sword':
        blade = part(a)
        blade.add(block((.36, 2.4, .13), (0, 1.0, 0), .04), 'steel')
        blade.add(block((1.1, .24, .28), (0, 2.26, 0), .05), 'gold')
        blade.add(rod((0, 2.3, 0), (0, 2.9, 0), .11, 8), 'leather')
        blade.add(ball((0, 3.0, 0), (.2, .2, .2), 9), 'gold')
        a.join(blade.build_solid().rotate((8, 20, -16)).translate((-.2, .1, 0)))
    elif meal == 'shield':
        plate = part(a)
        plate.add(post(1.0, 0, .2, sides=18), 'wood')
        plate.add(ring(.86, 1.08, -.05, .26, 18), 'band')
        plate.add(ball((0, .2, 0), (.34, .2, .34), 12), 'band')
        a.join(plate.build_solid().rotate((72, 0, 0)).rotate((0, 24, 0)).translate((0, 1.1, .1)))
    else:
        skull(a, 0, .1, 14, .5, size=2.6)
        bone(a, (-.9, .3, .3), (-.7, 1.7, .1), .14)
    for x, z, w, h, d in ((0, 0, 1.12, .82, 1.0), (.62, .4, .6, .44, .56), (-.68, .34, .56, .5, .6), (-.3, -.5, .7, .6, .5)):
        a.add(cushion((w * 2, h * 1.5, d * 2), (x, h * .5, z), .62), 'slime')
    for k in range(7):
        t = 2 * np.pi * k / 7 + rng.uniform(-.2, .2)
        r = rng.uniform(1.15, 1.4)
        a.add(ball((np.cos(t) * r, .04, np.sin(t) * r * .9), (rng.uniform(.2, .36), .12, rng.uniform(.18, .3)), 8), 'slime')
    return _grounded(a, 'slime')


# ---------------------------------------------------------------------------- the golem quarry

GOLEM = [(-.95, -.1), (-1.1, 1.6), (-.85, 2.5), (-1.35, 2.3), (-1.75, 1.7), (-2.3, 2.0), (-2.2, 3.2), (-1.75, 4.5), (-.75, 4.9), (-.62, 5.2),
         (-.68, 5.75), (-.35, 6.2), (.35, 6.2), (.68, 5.75), (.62, 5.2), (.75, 4.9), (1.75, 4.5), (2.2, 3.2), (2.3, 2.0), (1.75, 1.7),
         (1.35, 2.3), (.85, 2.5), (1.1, 1.6), (.95, -.1), (.22, -.1), (.12, 1.4), (-.12, 1.4), (-.22, -.1)]


def golem_cradle():
    """The hollow the golem stepped out of (9 m wide, 8 m tall): its whole shape missing from a cliff, blue crystal grown
    along the edges."""
    a, rng = Assembly(), random('golem_cradle')
    b = part(a)
    cliff = [(-4.3, 0), (4.3, 0), (4.1, 3.4), (3.4, 5.0), (3.2, 6.6), (1.9, 7.3), (.6, 8.0), (-1.0, 7.7), (-2.3, 7.2), (-3.0, 5.8), (-3.9, 4.4), (-4.2, 2.0)]
    b.add(facade(outline(cliff), 1.7), 'rock_dark')
    for x, y, w, h, d in ((-3.9, 1.4, 2.2, 3.4, 2.7), (3.9, 1.6, 2.2, 3.8, 2.7), (-3.6, 3.9, 1.9, 2.8, 2.4), (3.5, 4.6, 1.9, 2.8, 2.4), (-2.2, 6.2, 2.4, 2.0, 2.3),
                          (1.7, 6.8, 2.6, 1.9, 2.4), (-.2, 7.5, 2.4, 1.5, 2.3), (-4.1, .6, 1.8, 1.6, 3.6), (4.1, .7, 1.9, 1.7, 3.6)):
        b.add(_rock_chunk((x, y, .8), (w * 1.25, h * 1.2, d * 1.1), rng, 7, rng.uniform(-10, 10), (0, 0, 1), .42), 'rock')
    b.cut(facade(outline(GOLEM).offset(.22), 6, 1.5), 'rock')
    b.cut(facade(outline(GOLEM), 6, .4), 'gothic_dark')
    a.join(b.build_solid())
    marks = [GOLEM[k] for k in (2, 5, 7, 8, 10, 13, 15, 16, 18, 21)]
    for k, (x, y) in enumerate(marks):
        out = np.array([x, y - 3.2]) / max(np.hypot(x, y - 3.2), .1)
        tilt = np.degrees(np.arctan2(-out[0], out[1]))
        for j in range(2):
            height = rng.uniform(.45, .85)
            a.add(_crystal_spire(.2 * height + .06, height, (rng.uniform(30, 62), 0, tilt * .55 + rng.uniform(-28, 28)),
                                 tuple(np.array((x, y, 1.7)) + (out[0] * .42 + rng.uniform(-.15, .15), out[1] * .42 + rng.uniform(-.15, .15), 0))), 'ore_crystal' if (j + k) % 2 else 'ore_crystal_blue')
    for k in range(9):
        x = rng.uniform(-2.6, 2.6)
        s = rng.uniform(.3, .6)
        a.add(_rock_chunk((x, s * .3, rng.uniform(2.4, 3.3)), (s * 1.3, s, s * 1.2), rng), 'rock')
    return _grounded(a, 'rock_dark')


def quarry_block(cracked=False):
    """A rough-cut block (2.7 m cube) with a vein of blue crystal and a mason's mark, tall enough to hide behind."""
    a, rng = Assembly(), random(f'quarry_block{cracked}')
    b = part(a)
    b.add(block((2.7, 2.7, 2.7), (0, 1.35, 0), .16).rotate((0, 4, 0)), 'stone')
    for k in range(6):
        t = np.radians(rng.uniform(0, 360))
        corner = np.array([np.sign(np.cos(t)) * 1.35, rng.choice([.2, 2.6]), np.sign(np.sin(t)) * 1.35])
        b.cut(block((1.0, 1.0, 1.0), (0, 0, 0), 0).rotate(tuple(rng.uniform(20, 70, 3))).translate(tuple(corner * 1.12)), 'stone_cut')
    for turn, rune in ((0, 0), (90, 1), (180, 1), (270, 0)):
        strokes = _face_strokes(RUNES[rune], .13).scale((1.5, 1.5)).translate((0, -.05))
        b.cut(facade(strokes, .4, 1.24).rotate((0, turn + 4, 0)), 'stone_cut')
    a.join(b.build_solid())
    for k in range(4):
        d = around(4, .7 + .3 * cracked)[k]
        for j in range(3):
            h = rng.uniform(.5, 1.0)
            a.add(_crystal_spire(.18 * h + .05, h, (d[2] * 50 + rng.uniform(-18, 18), 0, -d[0] * 50 + rng.uniform(-18, 18)),
                                 tuple(d * 1.5 + (rng.uniform(-.25, .25), .1, rng.uniform(-.25, .25)))), 'ore_crystal_blue' if j % 2 else 'ore_crystal')
    for k in range(5):
        t, s = rng.uniform(0, 2 * np.pi), rng.uniform(.25, .5)
        a.add(_rock_chunk((np.cos(t) * 1.75, s * .25, np.sin(t) * 1.75), (s * 1.3, s, s), rng, slot='stone'), 'stone')
    return _grounded(a, 'stone')


def stone_fist():
    """An unfinished giant's arm (3 m wide, 5.2 m tall): a clenched fist rising out of the uncut block."""
    a, rng = Assembly(), random('stone_fist')
    a.add(_rock_chunk((0, .7, 1.5), (3.7, 2.2, 3.3), rng, 8, slot='rock'), 'rock')
    a.add(mf.Manifold.batch_hull([block((1.5, .1, 1.4), (0, .9, 1.5), .02), block((1.8, .1, 1.6), (0, 2.9, 1.5), .02)]), 'stone')
    a.add(block((1.96, .34, 1.8), (0, 2.96, 1.5), .08), 'stone_dark')
    a.add(block((2.3, 1.5, 1.7), (0, 3.95, 1.45), .25), 'stone')
    for k in range(4):
        x = -.86 + k * .575
        a.add(block((.54, 1.2, .8), (x, 4.12, 2.35), .16), 'stone')
        a.add(block((.54, .7, 1.1), (x, 4.86, 1.75), .16), 'stone')
    a.add(block((1.5, .56, .6), (.3, 3.4, 2.68), .18).rotate((0, 0, 0)), 'stone')
    return _grounded(a, 'rock')


def stone_foot():
    """An unfinished giant's foot (2.8 m wide, 4.4 m tall), broken off above the ankle on its plinth."""
    a, rng = Assembly(), random('stone_foot')
    a.add(block((3.0, .8, 4.0), (0, .4, 2.0), .1), 'rock')
    b = part(a)
    b.add(mf.Manifold.batch_hull([block((1.7, .5, 1.6), (0, 1.0, 1.1), .1), block((2.3, .5, 1.0), (0, 1.0, 3.1), .1), block((1.3, .5, 1.2), (0, 2.2, 1.0), .1)]), 'stone')
    b.add(lathe([(.86, 1.6), (.84, 3.0), (.96, 4.5)], 10).translate((0, 0, 1.05)), 'stone')
    b.cut(jag(4.0, 4, 4, amplitude=.25).translate((0, 0, 1.05)), 'stone_cut')
    a.join(b.build_solid())
    for k, (w, d) in enumerate(((.62, .8), (.46, .68), (.42, .6), (.38, .52), (.34, .44))):
        x = -.86 + (0, .56, .99, 1.38, 1.73)[k]
        a.add(cushion((w, .5 + w * .4, d), (x, 1.02 + w * .1, 3.62 + d * .12), .5), 'stone')
    return _grounded(a, 'rock')


def quarry_hoist():
    """The masons' hoist (3.6 m wide, 5.4 m tall): a fat timber A-frame with a cut block still hanging in its ropes."""
    a, rng = Assembly(), random('quarry_hoist')
    for s in (-1, 1):
        for z in (.35, 2.5):
            strut(a, rng, (s * 1.62, .05, z), (s * 1.3, 4.9, 1.42), .4, 'wood')
        a.add(block((.62, .42, .62), (s * 1.3, 4.9, 1.42), .05), 'band')
        strut(a, rng, (s * 1.52, 1.5, .62), (s * 1.52, 1.5, 2.2), .3, 'wood_dark')
    strut(a, rng, (-1.8, 5.16, 1.42), (1.8, 5.16, 1.42), .46, 'wood')
    for z in (-.12, .12):
        a.add(rod((0, 5.2, 1.42 + z), (0, 3.1, 1.42 + z), .085, 7), 'rope')
    for x in (-.14, 0, .14):
        a.add(torus(.34, .085, 0, 12, 6).rotate((0, 0, 90)).translate((x, 5.16, 1.42)), 'rope')
    a.add(ball((0, 3.1, 1.42), (.24, .2, .28), 9), 'rope')
    a.add(block((1.7, 1.3, 1.5), (0, 2.1, 1.42), .12).rotate((0, 0, 0)), 'stone')
    for x in (-.45, .45):
        a.add(block((.17, 1.44, 1.64), (x, 2.1, 1.42), .04), 'rope')
        a.add(rod((x, 2.78, 1.42), (0, 3.12, 1.42), .08, 7), 'rope')
    return _grounded(a, 'wood_dark')


# ---------------------------------------------------------------------------- the Overlord's throne room

def _wing(a, s):
    """One stone bat wing, half folded behind the throne."""
    sail = [(.2, 1.4), (.9, 3.2), (1.3, 5.4), (2.2, 6.6), (3.2, 6.2), (3.7, 4.9), (3.45, 3.5), (2.95, 4.1), (2.6, 2.6), (2.0, 3.2), (1.7, 1.6), (1.0, 2.1)]
    b = part(a)
    b.add(facade(outline([(s * x, y) for x, y in sail]), .26, 0), 'gothic')
    for path in ([(.3, 1.5), (1.0, 3.4), (1.35, 5.5), (2.2, 6.75)], [(2.2, 6.7), (3.3, 6.2), (3.75, 4.8), (3.45, 3.4)],
                 [(2.2, 6.6), (2.85, 5.2), (2.6, 2.5)], [(2.1, 6.5), (1.95, 4.4), (1.7, 1.5)]):
        b.add(bend(kit.spline([(s * x, y, .22) for x, y in path], 10), [.19] * 6 + [.16, .13, .1, .07, .04], 7), 'gothic_dark')
    b.add(lathe([(.17, 0), (.02, .8)], 7).rotate((0, 0, s * -16)).translate((s * 2.2, 6.6, .2)), 'gothic_rib')
    a.join(b.build_solid().rotate((0, s * -16, 0)))


def overlord_throne():
    """The Overlord's throne (9 m wide, 9.4 m tall): a crimson seat between folded stone wings, under a rose window in a
    spired gable, on a broad black dais."""
    a = Assembly()
    top = _steps(a, (9.0, 7.4, 5.8), 4.8, .3, ('gothic_dark', 'gothic', 'gothic_dark'))
    # The gable behind, its rose window and lancets of red glass.
    b = part(a)
    b.add(facade(outline([(-2.5, 0), (2.5, 0), (2.5, 6.2), (0, 9.0), (-2.5, 6.2)]), .7), 'gothic')
    b.cut(facade(disc(1.42, (0, 5.9), 28), 1, .42), 'cloth_red')
    a.join(b.build_solid())
    rose = ((90, 0, 0), (0, 5.9, .62))
    a.add(framed(torus(1.5, .2, 0, 28, 8), rose), 'gothic_rib')
    a.add(framed(torus(.5, .12, 0, 16, 7), rose), 'gothic_rib')
    for k in range(8):
        a.add(block((.13, 1.0, .2), (0, .96, 0), .02).rotate((0, 0, 45 * k)).translate((0, 5.9, .56)), 'gothic_rib')
    for s in (-1, 1):
        for x, h in ((2.5, 7.2), (4.0, 5.6)):
            a.add(block((.7, h, .8), (s * x, h / 2, .45), .06), 'gothic_dark')
            a.add(block((.9, .26, 1.0), (s * x, h, .5), .05), 'gothic_rib')
            a.add(lathe([(.42, 0), (.3, .5), (.02, 1.9)], 4).rotate((0, 45, 0)).translate((s * x, h + .1, .45)), 'gothic')
        c = part(a)
        c.add(facade(_pointed(1.0, 3.9, .9, .9), .34), 'gothic')
        c.cut(facade(_pointed(.74, 3.9, .7, 1.1), 1, .16), 'cloth_red')
        a.join(c.build_solid().translate((s * 3.25, 0, .1)))
        strip = rod((s * 3.25, 1.0, .32), (s * 3.25, 4.6, .32), .07, 6)
        a.add(strip, 'gothic_rib')
        _wing_at = part(a)
        _wing(_wing_at, s)
        a.join(_wing_at.build_solid().scale((.74, .74, 1)).translate((s * .55, top - .35, 1.0)))
    a.add(lathe([(.2, 0), (.3, .22), (.16, .4), (.02, 1.0)], 8).translate((0, 8.6, .4)), 'gold')
    # The seat itself.
    a.add(block((2.1, .95, 1.6), (0, top + .47, 2.0), .07), 'gothic_dark')
    d = part(a)
    d.add(facade(_pointed(2.1, 2.9, 1.2, 0), .5), 'gothic_dark')
    d.cut(facade(_pointed(1.5, 2.75, .9, .8), 1, .34), 'cloth_red')
    a.join(d.build_solid().translate((0, top, 1.05)))
    for y in (1.5, 2.2, 2.9):
        for x in (-.4, 0, .4):
            a.add(rivet((x, top + y, 1.42), .08), 'gold')
    a.add(cushion((1.6, .3, 1.35), (0, top + 1.0, 2.1), .5), 'cloth_red')
    for s in (-1, 1):
        a.add(block((.42, .34, 1.7), (s * 1.0, top + 1.5, 2.05), .06), 'gothic_rib')
        a.add(block((.34, .7, .34), (s * 1.0, top + 1.05, 2.7), .05), 'gothic')
        a.add(ball((s * 1.0, top + 1.56, 2.96), (.26, .26, .22), 10), 'gold')
        a.add(lathe([(.14, 0), (.2, .16), (.02, .7)], 6).translate((s * 1.05, top + 2.9, 1.3)), 'gold')
    for z0, z1, y0, y1 in ((4.83, 4.21, .3, .3), (4.21, 3.59, .6, .6), (3.59, 2.7, .9, .9)):
        a.add(block((1.7, .05, z0 - z1 + .02), (0, y0 + .015, (z0 + z1) / 2), .01), 'cloth_red')
        a.add(block((1.7, .32, .05), (0, y0 - .14, z0 - .01), .01), 'cloth_red')
    return _grounded(a, 'gothic_dark')


def gothic_column(flames=False):
    """A clustered black column (2 m across, 5.6 m tall) on a spiked star foot, a crown of candles round its waist."""
    a, tips = Assembly(), []
    a.add(mf.Manifold.extrude(_star8(1.06, .8), .3).rotate((-90, 0, 0)), 'gothic_dark')
    a.add(post(.86, .28, .56, sides=8), 'gothic_rib')
    a.add(block((.92, 4.4, .92), (0, 2.7, 0), .08), 'gothic')
    for d in around(4):
        a.add(rod(tuple(d * .5 + (0, .5, 0)), tuple(d * .5 + (0, 4.8, 0)), .24, 8), 'gothic_dark')
    a.add(ring(.5, .82, 1.36, 1.56, 12), 'iron')
    for k, d in enumerate(around(8, .39)):
        candle(a, tips, d[0] * .72, d[2] * .72, 1.54, .3 + .14 * (k % 3), .1, 1, k)
    a.add(post(.72, 4.7, 4.95, sides=8), 'gothic_rib')
    a.add(block((1.6, .34, 1.6), (0, 5.1, 0), .06), 'gothic_dark')
    a.add(block((1.3, .3, 1.3), (0, 5.4, 0), .06), 'gothic')
    return lit(a, tips, flames)


def _star8(outer, inner):
    t = np.arange(16) * np.pi / 8 + np.pi / 8
    r = np.where(np.arange(16) % 2, inner, outer)
    return outline(np.column_stack([np.cos(t) * r, np.sin(t) * r]))


def standing_coffin():
    """An open coffin stood against the wall (1.9 m wide, 3.5 m tall), lined in crimson, its lid leaning beside it."""
    a = Assembly()
    shape = [(-.55, .3), (.55, .3), (.9, 2.4), (.5, 3.4), (-.5, 3.4), (-.9, 2.4)]
    a.add(block((2.1, .32, 1.2), (0, .16, .6), .06), 'gothic_dark')
    b = part(a)
    b.add(facade(outline(shape), .85, .08), 'gothic')
    b.cut(facade(outline(shape).offset(-.16), 1, .3), 'cloth_red')
    a.join(b.build_solid())
    rim = part(a)
    rim.add(facade(outline(shape).offset(.05), .14, .8), 'gothic_dark')
    rim.cut(facade(outline(shape).offset(-.14), 1, .6), 'gothic_dark')
    a.join(rim.build_solid())
    a.add(cushion((.7, .44, .28), (0, 2.8, .4), .55), 'linen')
    lid = part(a)
    lid.add(facade(outline(shape), .2), 'gothic')
    lid.add(facade(outline(shape).offset(-.14), .12, .16), 'gothic_dark')
    lid.add(facade(outline([(-.13, 1.0), (.13, 1.0), (.13, 2.9), (0, 3.1), (-.13, 2.9)]), .1, .24), 'gold')
    lid.add(facade(rect(.8, .24, (0, 2.4)), .1, .24), 'gold')
    a.join(lid.build_solid().rotate((-12, 0, 0)).rotate((0, 0, 7)).translate((1.45, -.24, .72)))
    return _grounded(a, 'gothic_dark')


def night_organ():
    """A black organ (4 m wide, 5.8 m tall): fat gilded pipes in stepped rows over a shut keyboard."""
    a = Assembly()
    a.add(block((4.0, .4, 1.9), (0, .2, .95), .06), 'gothic_dark')
    a.add(block((3.6, 1.5, 1.2), (0, 1.1, .7), .06), 'gothic')
    a.add(block((3.8, .24, 1.5), (0, 1.9, .82), .05), 'gothic_rib')
    a.add(mf.Manifold.batch_hull([block((2.2, .1, .1), (0, 1.62, 1.72), .02), block((2.2, .3, .1), (0, 1.5, 1.2), .02)]), 'wood_dark')
    for k in range(9):
        x = (k - 4) * .4
        h = 3.3 - .34 * abs(k - 4) + (.2 if k % 2 else 0)
        b = part(a)
        b.add(lathe([(.07, 0), (.19, .4), (.19, h), (.15, h + .03)], 10), 'gold')
        b.cut(block((.2, .15, .2), (0, .62, .2), .02), 'gold')
        a.join(b.build_solid().translate((x, 1.98, .72)))
    a.add(block((3.7, .22, .3), (0, 3.4, .52), .04), 'gothic_dark')
    for s in (-1, 1):
        a.add(block((.36, 4.6, .8), (s * 1.9, 2.4, .5), .06), 'gothic_dark')
        a.add(lathe([(.28, 0), (.02, 1.1)], 4).rotate((0, 45, 0)).translate((s * 1.9, 4.68, .5)), 'gothic_rib')
    return _grounded(a, 'gothic_dark')


# ---------------------------------------------------------------------------- the Anchor Sanctum

def _world_links(a, low, high):
    width, straight, thick = 1.5, 1.7, .52
    pitch = _pitch(width, straight, thick)
    b = part(a)
    for k in range(-1, 6):
        b.add(_link(width, straight, thick, 8, 14).rotate((0, 90 * (k % 2) + 22, 0)).translate((0, 1.0 + pitch * k, 0)), 'chain')
    a.join(b.build_solid() ^ block((10, high - low, 10), (0, (high + low) / 2, 0), 0))


def world_anchor(part_name='low'):
    """The World-Anchor's own chain where it plunges into the molten shaft: links nearly three times the hero's height.
    `glow` is the white-hot stretch at the lava, `top` the upper one the game fades out toward the unseen ceiling."""
    a = Assembly()
    if part_name == 'top':
        _world_links(a, ANCHOR_CUT, 15.0)
    elif part_name == 'glow':
        b = part(a)
        _world_links(b, -.9, .55)
        shape = b.build_solid()
        for solid, _ in [(shape, 0)]:
            a.join(solid)
        piece = a.build(loose=True)
        piece.slots[:] = 'flame'
        return piece
    else:
        _world_links(a, .55, ANCHOR_CUT)
    return a.build(loose=True)


def anchor_stays():
    """Four chains holding the Anchor: from its links high over the shaft down to iron claws sunk in the corner pools."""
    a = Assembly()
    for turn in (45, 135, 225, 315):
        b = part(a)
        # Laid at a third of the size, where the chain builds coarse links: these are only seen from afar.
        path = kit.spline([(0, 2.4, .4), (0, 1.8, 2.0), (0, 1.57, 3.83), (0, 1.67, 5.87)], 40)
        links = part(b)
        _chain_along(links, path, .46, 'chain', 20)
        b.join(links.build_solid().scale((3, 3, 3)))
        b.add(mf.Manifold.batch_hull([block((2.4, .3, 2.4), (0, -.4, 18.6), .05), block((1.5, .3, 1.5), (0, 4.0, 18.9), .05)]), 'gothic')
        b.add(block((2.0, .5, 2.0), (0, 4.2, 18.9), .08), 'iron')
        for s in (-1, 0, 1):
            horn(b, kit.spline([(s * .7, 4.0, 19.6), (s * .8, 5.6, 19.5), (s * .6, 6.3, 18.6), (s * .35, 5.6, 17.8)], 12), .36, 'iron')
        a.join(b.build_solid().rotate((0, turn, 0)))
    return a.build(loose=True)


def demon_gate():
    """The Demon's gate (9 m wide, 10 m tall): two colossal black horns arching over a cracked molten threshold."""
    a, rng = Assembly(), random('demon_gate')
    for s in (-1, 1):
        a.add(block((2.3, .7, 2.5), (s * 3.2, .35, 1.25), .1), 'gothic_dark')
        b = part(a)
        b.add(mf.Manifold.batch_hull([block((1.8, .1, 1.9), (s * 3.2, .7, 1.2), .03), block((1.3, .1, 1.4), (s * 3.2, 4.3, 1.1), .03)]), 'gothic')
        zig = [(-.1, 1.1), (.22, 1.7), (-.18, 2.3), (.2, 2.9), (-.06, 3.6)]
        for (x0, y0), (x1, y1) in zip(zig[:-1], zig[1:]):
            b.cut(mf.Manifold.batch_hull([ball((s * 3.2 + x, y, 2.05), (.12, .12, .55), 6) for x, y in ((x0, y0), (x1, y1))]), 'flame')
        a.join(b.build_solid())
        a.add(block((1.9, .5, 1.9), (s * 3.2, 4.4, 1.1), .08), 'gothic_rib')
        path = kit.spline([(s * 3.2, 4.3, 1.1), (s * 4.1, 5.9, 1.1), (s * 3.9, 7.9, 1.15), (s * 2.6, 9.5, 1.2), (s * .75, 9.9, 1.25)], 20)
        horn(a, path, .98, 'gothic')
        for k in (2, 5, 8, 11):
            r = .98 * (1 - .92 * k / 20)
            p, q = np.asarray(path[k]), np.asarray(path[k + 1])
            d = (q - p) / np.linalg.norm(q - p)
            a.add(bend([tuple(p - d * .16), tuple(p + d * .16)], [r * 1.12, r * 1.08], 10), 'flame' if k == 5 else 'gothic_dark')
    a.add(facade(outline([(-2.1, 0), (2.1, 0), (1.8, 2.4), (.7, 3.6), (-.5, 3.2), (-1.6, 3.9), (-2.0, 2.2)]), .5), 'rock_dark')
    for path in ([(-.2, .1), (.3, 1.0), (-.3, 1.8), (.2, 3.0)], [(.3, 1.0), (1.2, 1.6), (1.4, 2.4)], [(-.3, 1.8), (-1.2, 2.2), (-1.4, 3.2)]):
        a.add(bend(kit.spline([(x, y, .5) for x, y in path], 9), [.17, .16, .15, .14, .12, .1, .08, .06, .04, .03], 6), 'flame')
    for k in range(9):
        s = rng.uniform(.4, .9)
        a.add(_rock_chunk((rng.uniform(-2.2, 2.2), s * .3, rng.uniform(.8, 2.1)), (s * 1.3, s, s), rng, slot='rock_dark'), 'rock_dark')
    skull(a, 3.3, 2.7, -22, 0, size=1.7)
    return _grounded(a, 'gothic_dark')


def ward_stone(lava=False):
    """A ward stone of the Anchor (2 m wide, 4.8 m tall): a black obelisk broad enough to stop a falling star, its runes
    alight."""
    a = Assembly()
    a.add(block((2.1, .4, 2.1), (0, .2, 0), .08), 'gothic_dark')
    a.add(block((1.8, .34, 1.8), (0, .54, 0), .07), 'gothic_rib')
    lean = np.degrees(np.arctan2(.22, 3.2))
    b = part(a)
    foot, top = block((1.5, .06, 1.5), (0, .7, 0), .03), block((1.06, .06, 1.06), (0, 3.9, 0), .03)
    b.add(mf.Manifold.batch_hull([foot, top]), 'gothic')
    b.add(mf.Manifold.batch_hull([top, block((.06, .04, .06), (0, 4.8, 0), .01)]), 'gothic')
    for k, turn in enumerate((0, 90, 180, 270)):
        strokes = _face_strokes(RUNES[k % 2], .1).scale((1.75, 1.75))
        b.cut(framed(facade(strokes, .3, -.09), [((-lean, 0, 0), (0, .7, .74)), ((0, turn, 0), (0, 0, 0))]), 'flame')
    a.join(b.build_solid())
    a.add(ring(.66, 1.0, 3.62, 3.86, 4).rotate((0, 45, 0)), 'iron')
    return a.build()


def drowned_spire():
    """The top of a cathedral spire sunk in the lava (2.6 m wide, 4.6 m tall), leaning."""
    a = Assembly()
    b = part(a)
    b.add(block((2.1, 2.4, 2.1), (0, .6, 0), .08), 'gothic')
    for turn in (0, 90, 180, 270):
        b.cut(facade(_pointed(.9, 1.0, .5, .1), .5, .82).rotate((0, turn, 0)), 'gothic_dark')
    b.add(block((2.5, .3, 2.5), (0, 1.85, 0), .06), 'gothic_rib')
    b.add(mf.Manifold.batch_hull([block((2.1, .08, 2.1), (0, 1.98, 0), .02), block((.12, .08, .12), (0, 5.2, 0), .02)]), 'gothic_dark')
    b.add(lathe([(.09, 5.1), (.2, 5.25), (.02, 5.8)], 6), 'gold')
    for x in (-1.05, 1.05):
        for z in (-1.05, 1.05):
            b.add(lathe([(.24, 1.95), (.02, 3.0)], 4).rotate((0, 45, 0)).translate((x, 0, z)), 'gothic_rib')
    a.join(b.build_solid().rotate((11, 24, -9)).translate((0, -.9, 0)))
    a.cut(block((40, 4, 40), (0, -2.6, 0), 0), 'gothic')
    return a.build(loose=True)


# ---------------------------------------------------------------------------- what the gatekeepers throw

def jailers_chain():
    """The Warden's thrown chain (14 m), laid along -Z behind the shackle at the origin; the game shows as much of it as
    has flown."""
    a = Assembly()
    _chain_along(a, [(0, 0, -14), (0, 0, -.3)], .44, 'iron')
    return a.build(loose=True)


def jailers_shackle():
    """The open shackle at the head of the Warden's chain (1 m across), its mouth toward +Z."""
    a = Assembly()
    b = part(a)
    b.add(ring(.36, .56, -.16, .16, 14), 'iron')
    b.cut(block((.46, .6, .8), (0, 0, .5), 0), 'iron')
    a.join(b.build_solid())
    for s in (-1, 1):
        a.add(bend([(s * .3, 0, .34), (s * .26, 0, .62)], [.13, .02], 5), 'steel')
        a.add(rivet((s * .47, 0, 0), .12, (1, 0, 0)), 'bolt')
    a.add(block((.3, .4, .3), (0, 0, -.52), .05), 'band')
    return a.build(loose=True)


def hurled_boulder():
    """The rock the golem tears up (1.6 m), a seam of blue crystal broken open in it."""
    a, rng = Assembly(), random('hurled_boulder')
    a.add(_rock_chunk((0, 0, 0), (1.6, 1.5, 1.6), rng, 8, 12, top_scale=.42), 'rock')
    a.add(_rock_chunk((.3, .1, -.2), (1.2, 1.2, 1.3), rng, 7, -20, top_scale=.42), 'rock_dark')
    for tilt, at, h in (((60, 0, 20), (.1, .2, .4), .7), ((30, 0, -60), (.4, .3, .1), .6), ((-70, 0, 10), (0, 0, -.4), .6)):
        a.add(_crystal_spire(.17, h, tilt, at), 'ore_crystal_blue')
    return a.build(loose=True)


KINDS = {f.__name__: f for f in (
    warden_seat, shackle_pillar, cell_mouth, ring_post, labyrinth_gate, bull_sand, great_drain, jelly_lump,
    golem_cradle, quarry_block, stone_fist, stone_foot, quarry_hoist, overlord_throne, gothic_column, standing_coffin, night_organ,
    world_anchor, anchor_stays, demon_gate, ward_stone, drowned_spire,
    jailers_chain, jailers_shackle, hurled_boulder)}
