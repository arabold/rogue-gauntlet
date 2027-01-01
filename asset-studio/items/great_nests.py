"""The great nests of the rat, bat and slime dens and the props that fill their rooms.

Each nest comes in parts on one origin, standing on y = 0 with its best side toward +Z: a `_base` that stays once it is
destroyed, hidden under what the game swells, shakes and breaks, and small pieces the game moves by themselves (a tail, a
sleeping bat), modelled about the point they turn around.
"""

import numpy as np
from manifold3d import CrossSection
from core import kit
from items.furnishing_kit import (ball, block, bone, cushion, floored, framed, loft, part, post, random,
                                  rod, skull, solid, sweep, torus)
from items.mining import _rock_chunk
from items.solid import Assembly, lathe


# ---------------------------------------------------------------------------- the rats' burrow

def _wonky(shape, rng, amount=.09, dip=.0):
    """A turned shape made uneven, its front sinking by `dip` so a camera above it looks into it."""
    p, q = rng.uniform(0, 6, 2)

    def bend_in(v):
        x, y, z = v
        t = np.arctan2(z, x)
        grow = 1 + amount * np.sin(3 * t + p) + amount * .6 * np.sin(5 * t + q)
        return x * grow, y * (1 - dip * z), z * grow
    return shape.warp(bend_in)


def _straw(a, rng, at, heading, count=12, length=.8, spread=.35):
    """A tuft of thick straws standing out of `at` along `heading`."""
    at, heading = np.asarray(at, float), np.asarray(heading, float)
    for k in range(count):
        way = heading + rng.uniform(-spread, spread, 3)
        way /= np.linalg.norm(way)
        start = at + rng.uniform(-.12, .12, 3)
        a.add(rod(tuple(start - way * .15), tuple(start + way * length * rng.uniform(.7, 1.15)), .042, 5), 'hay' if k % 3 else 'straw_dark')


def rat_burrow_heap():
    """The burrow's earth (4 m across, 1.1 m tall): a trampled crater falling away into a black hole the camera looks down
    into."""
    a, rng = Assembly(), random('rat_burrow_heap')
    a.add(_wonky(lathe([(2.05, -.1), (1.98, .22), (1.66, .78), (1.34, 1.08), (1.12, 1.12), (.9, .98), (.9, -.1)], 18), rng, .05, .14), 'soil')
    a.cut(_wonky(lathe([(.001, .02), (.86, .04), (.98, .5), (1.0, 1.02), (1.06, 1.4), (.001, 1.4)], 18), rng, .04, .12), 'socket')
    a.add(post(1.1, 0, .06, sides=18), 'socket')
    return floored(a, 'soil')


def rat_burrow_rib():
    """One of the ribs that stand round the burrow (2.3 m tall), its foot at the origin, curving over toward -Z."""
    a = Assembly()
    a.add(sweep([(0, -.2, -.3), (0, 1.1, .1), (0, 1.9, -.06), (0, 2.3, -.5)], [.16, .16, .13, .06], 12, 7), 'bone')
    return a.build()


def rat_burrow_bones():
    """What the rats have dragged up onto the burrow's rim: skulls, long bones, straw and rags."""
    a, rng = Assembly(), random('rat_burrow_heap')
    for degrees, reach, y, size, tilt in ((122, 1.72, .32, 1.7, -14), (28, 1.8, .22, 1.35, -8), (-108, 1.34, .92, 1.5, -10)):
        t = np.radians(degrees)
        skull(a, np.cos(t) * reach, np.sin(t) * reach, 90 - degrees if degrees > 0 else 12, y, tilt=tilt, size=size)
    for start, end, r in (((-.7, .16, 2.0), (.7, .3, 1.82), .13), ((1.25, .5, 1.2), (2.1, .16, .5), .12), ((-2.1, .2, .7), (-1.5, .75, .0), .12), ((1.9, .34, -.5), (1.5, .3, -1.3), .11), ((.9, 1.06, .52), (1.28, .92, -.3), .09)):
        bone(a, start, end, r)
    for degrees, count in ((62, 13), (158, 12), (-28, 10), (-135, 10), (92, 7), (-85, 9)):
        t = np.radians(degrees)
        d = np.array([np.cos(t), 0, np.sin(t)])
        _straw(a, rng, d * 1.55 + (0, .72, 0), d * .9 + (0, .5, 0), count)
    a.add(cushion((.95, .14, .7), (0, 0, 0), .5).rotate((26, 0, 0)).rotate((0, 66, 0)).translate((1.52, .84, .5)), 'cloth_red')
    a.add(cushion((.8, .14, .66), (0, 0, 0), .5).rotate((30, 0, 0)).rotate((0, -60, 0)).translate((-1.5, .82, .62)), 'linen')
    return a.build(loose=True)


def rat_burrow_eyes():
    """One pair of eyes in the dark, about the point between them; the game sets several in the hole, each blinking."""
    a = Assembly()
    for side in (-.13, .13):
        a.add(ball((side, 0, 0), (.088, .078, .07), 9), 'burrow_eye')
    return a.build(loose=True)


def rat_burrow_tail():
    """A rat's thin tail over the rim and down the heap, about the point where it leaves the hole. It lies straight:
    `rat_tail.gdshader` waves and rings it."""
    a = Assembly()
    a.add(sweep([(0, -.25, -.4), (0, .05, -.06), (0, .05, .3), (0, -.28, .74), (0, -.6, 1.1), (0, -.78, 1.42), (0, -.88, 1.75)],
                [.1, .1, .092, .078, .06, .042, .016], 40, 8), 'tail')
    return a.build()


def rat_burrow_base():
    """The trampled ring the burrow leaves behind (4 m across, .35 m tall), its hole fallen in."""
    a, rng = Assembly(), random('rat_burrow_base')
    b = part(a)
    b.add(_wonky(lathe([(1.95, -.1), (1.84, .12), (1.4, .34), (.95, .32), (.55, .16), (.001, .12)], 16), rng, .06), 'soil')
    a.join(b.build_solid())
    for at, size in (((.3, .2, .1), (.7, .4, .6)), ((-.35, .18, -.2), (.6, .34, .5)), ((.05, .16, -.5), (.5, .3, .46))):
        a.add(ball(at, tuple(s * .6 for s in size), 7), 'soil')
    for degrees in (40, 165, -60):
        t = np.radians(degrees)
        d = np.array([np.cos(t), 0, np.sin(t)])
        _straw(a, rng, d * 1.3 + (0, .24, 0), d + (0, .22, 0), 7, .6)
    bone(a, (-.9, .34, .9), (-.1, .3, 1.3), .1)
    return floored(a, 'soil')


def rat_litter():
    """A rats' bed (1.7 m across): a ring of heaped straw with five blind pink pups asleep in a pile."""
    a, rng = Assembly(), random('rat_litter')
    a.add(torus(.62, .22, .14, 18, 8), 'hay')
    a.add(post(.6, 0, .16, sides=16), 'straw_dark')
    for k in range(26):
        t = 2 * np.pi * k / 26 + rng.uniform(-.1, .1)
        d, side = np.array([np.cos(t), 0, np.sin(t)]), np.array([-np.sin(t), 0, np.cos(t)])
        c = d * rng.uniform(.52, .8) + (0, .28 + rng.uniform(-.06, .06), 0)
        span = side * .3 + d * rng.uniform(-.1, .25) + (0, rng.uniform(-.1, .1), 0)
        a.add(rod(tuple(c - span), tuple(c + span), .042, 5), 'hay' if k % 3 else 'straw_dark')
    for x, y, z, turn in ((-.24, .26, .12, 30), (.2, .26, .2, -50), (.0, .26, -.24, 100), (.26, .28, -.16, 170), (0, .46, .02, 10)):
        pup = part(a)
        pup.add(ball((0, 0, 0), (.15, .14, .24), 10), 'pup')
        pup.add(ball((0, .02, .25), (.11, .1, .12), 9), 'pup')
        for s in (-1, 1):
            pup.add(ball((s * .09, .11, .22), (.05, .055, .025), 6), 'pup')
        pup.add(sweep([(0, 0, -.2), (.08, -.04, -.36), (.22, -.05, -.4)], [.035, .03, .015], 8, 5), 'pup')
        a.join(pup.build_solid().rotate((0, turn, 0)).translate((x, y, z)))
    return floored(a, 'hay')


# ---------------------------------------------------------------------------- the bats' crag

# The crag's spine: up from its foot and over into a hook, beside the camera's line of sight so what hangs under it shows.
SPINE = [(1.15, -.1, -.35), (1.2, 1.1, -.4), (1.02, 2.2, -.4), (.42, 3.15, -.34), (-.5, 3.6, -.22), (-1.35, 3.3, -.05), (-1.8, 2.5, .1), (-1.86, 2.02, .16)]
GIRTH = [1.3, 1.06, .86, .8, .72, .56, .34, .1]
CRAG_FOOT = (((1.0, .5, .5), (1.7, 1.3, 1.3)), ((-.05, .36, -.3), (1.5, .95, 1.4)), ((2.0, .4, -.5), (1.1, 1.1, 1.3)), ((.9, .45, -1.3), (1.6, 1.2, 1.0)))


def _guano(a, rng, spots):
    for x, z, r in spots:
        a.add(_wonky(lathe([(r, -.02), (r * .92, .05), (.001, .08)], 10), rng, .12).translate((x, 0, z)), 'guano')


def _guano_runs(a, rng, runs, swell, top):
    """Guano streaking down what stands so far, from above its `top`. Each run is x, z, its reach and how low it gets;
    it is widest `swell` above its end."""
    crust = a.build_solid().translate((0, .05, .035))
    for x, z, reach, low in runs:
        run = _wonky(lathe([(reach * .5, low), (reach, low + swell), (reach * .8, top)], 9), rng, .16).translate((x, 0, z))
        a.join(a.label(crust ^ run, 'guano'))


def bat_crag_rock():
    """The hooked crag (3.8 m wide, 4.3 m tall): faceted slate leaning over like a claw, streaked with guano."""
    a, rng = Assembly(), random('bat_crag_rock')
    path = kit.spline(SPINE, 9)
    girth = np.interp(np.linspace(0, 1, 10), np.linspace(0, 1, len(GIRTH)), GIRTH)
    along = np.gradient(path, axis=0)
    along /= np.linalg.norm(along, axis=1, keepdims=True)
    across = np.array([0, 0, 1.0])
    rows = []
    for k in range(10):
        up = np.cross(along[k], across)
        up /= np.linalg.norm(up)
        t = np.arange(7) * 2 * np.pi / 7 + (.45 if k % 2 else 0)
        r = girth[k] * rng.uniform(.86, 1.12, 7)
        rows.append(path[k] + (np.cos(t) * r)[:, None] * up + (np.sin(t) * r * .92)[:, None] * across)
    a.add(loft(rows), 'crag')
    for at, size in CRAG_FOOT:
        a.add(solid(_rock_chunk(at, size, rng, tilt_deg=rng.uniform(-10, 10))), 'crag')
    a.add(solid(_rock_chunk((.6, 1.35, .42), (.95, 1.1, .8), rng, tilt_deg=-12)), 'crag')
    # Guano lies on it as a skin that follows the rock, thickest on the crown.
    _guano_runs(a, rng, ((-.5, .1, .42, 3.2), (.3, .2, .34, 2.6), (1.15, .5, .3, 1.0), (-1.3, .2, .22, 2.9)), .5, 4.6)
    return floored(a, 'crag')


def bat_crag_base():
    """What stays of the crag: its broken foot (1 m tall) among boulders and old guano."""
    a, rng = Assembly(), random('bat_crag_base')
    for (x, y, z), (w, h, d) in CRAG_FOOT:
        a.add(solid(_rock_chunk((x, y * .62, z), (w * .86, h * .72, d * .86), rng, tilt_deg=rng.uniform(-8, 8))), 'crag')
    for at, size in (((-1.5, .2, .9), (.7, .5, .6)), ((-1.95, .16, -.4), (.6, .4, .6)), ((.3, .2, 1.45), (.7, .5, .56)), ((1.9, .2, .9), (.66, .5, .6)), ((-.8, .14, -1.3), (.56, .36, .5))):
        a.add(solid(_rock_chunk(at, size, rng, tilt_deg=rng.uniform(-14, 14))), 'crag')
    _guano(a, rng, ((-.9, .5, .72), (-.3, 1.05, .46), (-1.4, .1, .42), (1.2, 1.5, .4)))
    return floored(a, 'crag')


def _sleeper(a):
    """A bat wrapped in its wings, head down from the origin, as one solid."""
    b = part(a)
    b.add(lathe([(.001, 0), (.1, -.02), (.24, -.2), (.35, -.48), (.36, -.68), (.27, -.88), (.14, -.98), (.001, -1.0)], 12).scale((1.08, 1, .86)), 'bat_wing')
    # The edge of the outer wing across its front, and the fingers its skin is stretched on.
    for points in ([(-.1, -.08, .1), (-.24, -.34, .22), (.0, -.62, .335), (.2, -.86, .22)], [(.1, -.08, .1), (.3, -.36, .17), (.34, -.66, .1), (.2, -.9, .06)],
                   [(-.12, -.08, .02), (-.36, -.4, .08), (-.36, -.7, .04), (-.18, -.92, .04)]):
        b.add(sweep(points, [.03, .045, .045, .02], 14, 5), 'bat_finger')
    b.add(ball((0, -1.02, .05), (.2, .18, .19), 12), 'bat_fur')
    b.add(ball((0, -.99, .22), (.085, .07, .07), 8), 'bat_finger')
    for s in (-1, 1):
        b.add(lathe([(.1, 0), (.07, .14), (.001, .3)], 6).scale((1, 1, .5)).rotate((180, 0, s * 24)).translate((s * .12, -1.12, .04)), 'bat_wing')
        b.add(rod((s * .06, -.06, 0), (s * .07, .07, 0), .035, 6), 'bat_finger')
    return b.build_solid()


def folded_bat():
    """A bat asleep head down (1.4 m long), wrapped in its wings, about the claws it hangs by."""
    a = Assembly()
    a.join(_sleeper(a))
    for s in (-1, 1):
        a.add(ball((s * .085, -1.045, .215), (.05, .04, .035), 8), 'bat_eye')
    return a.build(loose=True)


def spread_bat():
    """A bat clinging to the rock with its wings spread (2.4 m across), facing +Z about its chest: the shape that says
    what lives here from the game's camera."""
    a = Assembly()
    for s in (-1, 1):
        rim = [(.0, .2), (.3, .3), (.62, .62), (1.2, .34), (1.02, .06), (.98, -.3), (.74, -.1), (.56, -.5), (.34, -.24), (.12, -.5), (.0, -.4)]
        web = CrossSection([[(s * x, y) for x, y in rim][::-s]]).extrude(.07).translate((0, 0, -.05))
        a.join(a.label(web.refine_to_length(.2).warp(lambda v: (v[0], v[1], v[2] - .16 * v[0] ** 2)), 'bat_skin'))
        bend = lambda x, y: (s * x, y, .03 - .16 * x * x)
        for points, thick in (([(.1, .18), (.34, .32), (.62, .62)], .06), ([(.62, .62), (.92, .52), (1.2, .34)], .045), ([(.62, .62), (.86, .2), (.98, -.3)], .035),
                              ([(.62, .62), (.62, .1), (.56, -.5)], .035)):
            a.add(sweep([bend(*p) for p in points], [thick, thick * .9, thick * .5], 10, 6), 'bat_finger')
        a.add(lathe([(.13, 0), (.1, .18), (.001, .4)], 6).scale((1, 1, .5)).rotate((0, 0, -s * 20)).translate((s * .15, .5, .1)), 'bat_fur')
        a.add(ball((s * .1, .46, .31), (.062, .055, .04), 9), 'bat_eye')
    a.add(ball((0, -.08, .06), (.25, .4, .2), 12), 'bat_fur')
    a.add(ball((0, .42, .12), (.25, .22, .21), 12), 'bat_fur')
    a.add(ball((0, .36, .31), (.1, .075, .08), 9), 'bat_finger')
    return a.build(loose=True)


def guano_heap():
    """A crusted heap of guano (1.5 m across) with small bones in it."""
    a, rng = Assembly(), random('guano_heap')
    a.add(_wonky(lathe([(.74, -.05), (.68, .12), (.46, .3), (.2, .52), (.001, .58)], 12), rng, .1), 'guano')
    a.add(_wonky(lathe([(.42, -.05), (.36, .12), (.001, .24)], 10), rng, .1).translate((.6, 0, .34)), 'guano')
    bone(a, (-.62, .16, .42), (-.12, .3, .62), .055)
    skull(a, .3, .3, 30, .24, size=.6)
    return floored(a, 'guano')


# ---------------------------------------------------------------------------- the slimes' muck mound

MUCK = [(2.5, -.1), (2.25, .18), (1.78, .55), (1.6, 1.1), (1.36, 1.75), (1.08, 2.35), (.86, 2.75)]
# Where slimes sit in the mound: degrees around it (90 faces front), height, the hole's radius. The game plugs each with
# a slime of its own (`muck_mound.tscn`), and one more in the crown.
MUCK_HOLES = ((90, 1.42, .6), (38, .86, .42), (146, 1.7, .42), (150, .72, .3), (14, 1.95, .36), (-70, 1.2, .45))
MUCK_CROWN = .56


def _muck_skin(degrees, y, off=0.0):
    """A point on the mound's flank, `off` metres above it, and the way out there."""
    t, r = np.radians(degrees), np.interp(y, [q[1] for q in MUCK], [q[0] for q in MUCK])
    way = np.array([np.cos(t), .42, np.sin(t)])
    way /= np.linalg.norm(way)
    return np.array([np.cos(t) * r, y, np.sin(t) * r]) + way * off, way


def muck_mound():
    """The slimes' mound of hardened sewer muck (4.6 m across, 2.9 m tall), hollowed out like a termite hill: thick-lipped
    holes at every height, goo running from them, and what the slimes could not digest sticking out."""
    a, rng = Assembly(), random('muck_mound')
    a.add(_wonky(lathe([*MUCK, (.6, 2.8), (.001, 2.8)], 15), rng, .05), 'soil')
    for degrees, r in ((55, .5), (118, .42), (-20, .55), (-120, .6), (180, .5), (-75, .4)):
        at, _ = _muck_skin(degrees, .12, .1)
        a.add(ball((at[0], .0, at[2]), (r, r * .62, r), 9), 'soil')
    crown = (0, 0, 0), (0, 2.78, 0)
    a.add(framed(torus(MUCK_CROWN + .16, .2, 0, 11, 6).scale((1, .8, 1)), crown), 'soil')
    frames = [(crown, MUCK_CROWN)]
    for degrees, y, r in MUCK_HOLES:
        at, way = _muck_skin(degrees, y)
        frame = [((np.degrees(np.arccos(way[1])), 0, 0), (0, 0, 0)), ((0, 90 - degrees, 0), tuple(at))]
        frames.append((frame, r))
        a.add(framed(torus(r + .08, .17, -.02, 10, 6), frame), 'soil')
    for frame, r in frames:
        a.cut(framed(lathe([(.001, -.6), (r * .8, -.5), (r, -.1), (r * 1.04, .7), (.001, .7)], 10), frame), 'socket')
    # Goo running from the holes down the flank, each run ending in a fat drop.
    for degrees, start, end, r in ((97, .92, .12, .2), (80, .86, .5, .13), (40, .5, .08, .15), (147, 1.3, 1.02, .14), (152, .42, .06, .12), (18, 1.6, .9, .13), (112, 2.62, 1.9, .16), (68, 2.62, 2.2, .13), (-70, .75, .2, .16)):
        points = [_muck_skin(degrees + 2 * np.sin(k * 2.1), y, .03)[0] for k, y in enumerate(np.linspace(start, end, 5))]
        a.add(sweep(points, [r * 1.15, r, r * .72, r * .8, r], 12, 8), 'slime')
        a.add(ball(tuple(points[-1]), (r * 1.3, r * 1.4, r * 1.3), 10), 'slime')
    for degrees, y, tip in ((25, .35, (2.75, .75, 1.15)), (166, .4, (-2.75, .85, .9)), (128, 2.3, (-1.35, 2.95, .95))):
        bone(a, _muck_skin(degrees, y, -.2)[0], tip, .11)
    for degrees, y, size, turn in ((62, 1.05, (.3, 1.0, .14), (30, 20, -28)), (172, 1.15, (.28, .9, .14), (0, 80, 48)), (118, .4, (.28, .8, .14), (40, -20, 30))):
        a.add(block(size, (0, 0, 0), .03).rotate(turn).translate(tuple(_muck_skin(degrees, y, .1)[0])), 'wood')
    # A boot, sole outward.
    boot = part(a)
    boot.add(rod((0, .1, 0), (0, .68, -.02), .19, 9), 'clay')
    boot.add(ball((0, .14, .2), (.19, .17, .34), 10), 'clay')
    boot.add(torus(.19, .055, .66, 10, 6), 'clay_dark')
    a.join(boot.build_solid().rotate((-20, -50, 10)).translate((-.95, .22, 2.1)))
    return floored(a, 'soil')


def muck_mound_base():
    """What stays of the mound (4.2 m across, .5 m tall): its slumped foot round a hollow, a bone and a plank in it."""
    a, rng = Assembly(), random('muck_mound_base')
    a.add(_wonky(lathe([(2.05, -.1), (1.95, .12), (1.6, .42), (1.25, .46), (.95, .16), (.001, .1)], 16), rng, .09), 'soil')
    for at, size in (((.35, .16, .3), (.42, .22, .36)), ((-.4, .14, -.25), (.36, .2, .34))):
        a.add(ball(at, size, 8), 'soil')
    bone(a, (-1.5, .4, .9), (-.7, .34, 1.4), .1)
    a.add(block((.26, .9, .13), (0, 0, 0), .03).rotate((70, 40, 0)).translate((1.2, .45, .9)), 'wood')
    return floored(a, 'soil')


KINDS = {f.__name__: f for f in (
    rat_burrow_heap, rat_burrow_rib, rat_burrow_bones, rat_burrow_eyes, rat_burrow_tail, rat_burrow_base,
    rat_litter, bat_crag_rock, bat_crag_base, folded_bat, spread_bat, guano_heap, muck_mound, muck_mound_base)}
