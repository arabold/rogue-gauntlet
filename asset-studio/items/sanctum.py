"""Set pieces for the Sanctum's own rooms: the hall where the Anchor's chain runs, the summoning circle, the cages over the
lava and the melted chapel.

Black gothic stone and cast iron at the scale of something buried here, chunky beside the 2.2 m hero. With `lava` a design
builds only its lava, a separate model the game draws with the realm's own lava surface. No lever, crank or face: nothing
here can be used. Floor props stand on y = 0 facing +Z; wall props keep a flat back on z = 0.
"""

import numpy as np
import manifold3d as mf
from scipy.spatial import Voronoi
from core import kit
from items.furnishing_kit import (around, ball, bend, block, board, bone, chisel, coin_heap, facade, floored, framed, horn, jag,
                                  on_top, outline, padlock, part, post, random, ring, rod, skull, star, sweep)
from items.solid import Assembly, lathe

LAVA = 'blood'  # the liquid stand-in every flowing surface is built from
CHAIN_CUT = 5.4  # where the great chain meets its upper stretch, which the game fades out toward the unseen ceiling
CAGE_FOOT = 5.5  # where a hanging cage meets the ceiling chain


# ---------------------------------------------------------------------------- shared

def _link(width, straight, thick, sides=8, turns=20):
    """One chain link standing on local Y, flat in XY: two half rings joined by straight bars, eight-sided in section.
    `width` is from its middle to the middle of a bar."""
    section = mf.CrossSection.circle(thick, sides).rotate(180 / sides).translate((width, 0))
    half = mf.Manifold.revolve(section, turns, 180)
    bar = mf.Manifold.extrude(mf.CrossSection.circle(thick, sides).rotate(180 / sides), straight + .02).rotate((-90, 0, 0))
    parts = [half.translate((0, straight / 2, 0)), half.rotate((0, 0, 180)).translate((0, -straight / 2, 0))]
    parts += [bar.translate((s * width, -straight / 2 - .01, 0)) for s in (-1, 1)]
    return mf.Manifold.batch_boolean(parts, mf.OpType.Add)


def _smooth(points, count=40):
    return kit.spline(points, count)


def _pitch(width, straight, thick):
    """The distance between two links that hang in each other, their bars just pressed together."""
    return straight + 2 * width - 2 * thick + .04


def _chain_along(a, path, size, slot='chain', roll=0.0, sizes=(.5, .5, .19), coarse=False):
    """Links laid along a polyline in space, every other one turned a quarter about the chain. `coarse` halves their
    triangles, for chains of many links that a room repeats or that are seen from afar."""
    width, straight, thick = (size * v for v in sizes)
    points = np.asarray(path, float)
    steps = np.r_[0, np.cumsum(np.linalg.norm(np.diff(points, axis=0), axis=1))]
    pitch = _pitch(width, straight, thick)
    count = int(steps[-1] / pitch) + 1
    link = _link(width, straight, thick, *((4, 6) if coarse else (8, 14) if size > .5 else (5, 8)))
    for k in range(count):
        s = k * pitch + (steps[-1] - (count - 1) * pitch) / 2
        at = np.array([np.interp(s, steps, points[:, i]) for i in range(3)])
        ahead = np.array([np.interp(min(s + .05, steps[-1]), steps, points[:, i]) for i in range(3)])
        behind = np.array([np.interp(max(s - .05, 0), steps, points[:, i]) for i in range(3)])
        up = (ahead - behind) / np.linalg.norm(ahead - behind)
        side = np.cross(up, (0, 0, 1) if abs(up[2]) < .9 else (1, 0, 0))
        side /= np.linalg.norm(side)
        front = np.cross(side, up)
        turn = np.radians(roll + 90 * (k % 2))
        x = side * np.cos(turn) + front * np.sin(turn)
        z = np.cross(x, up)
        a.add(link.transform(np.column_stack([x, up, z, at])), slot)


def _plates(rng, radius, step, squash=1.0, hole=0.0):
    """Cracked ground as floor outlines: `(cells, whole)`, the plates between the cracks and the patch they came from."""
    n = int(radius / step) + 3
    seeds = [((i + .5 * (j % 2)) * step + rng.uniform(-.24, .24) * step, j * step * .87 + rng.uniform(-.24, .24) * step)
             for i in range(-n, n + 1) for j in range(-n, n + 1)]
    v, cells = Voronoi(seeds), []
    for seed, region in zip(seeds, v.point_region):
        corners = v.regions[region]
        reach = np.hypot(seed[0], seed[1] / squash)
        if -1 in corners or not corners or reach > radius * rng.uniform(.88, 1.04) or reach < hole:
            continue
        cells.append(outline(v.vertices[corners]))
    return cells, mf.CrossSection.batch_boolean([c.offset(.02) for c in cells], mf.OpType.Add)


def _slab(section, y0, y1, lean=(0, 0)):
    """A floor outline as a slab with a broad chamfer, optionally leaning about its own middle."""
    low, high = section.bounds()[:2], section.bounds()[2:]
    cx, cz = (low[0] + high[0]) / 2, (low[1] + high[1]) / 2
    foot = mf.Manifold.extrude(section, y1 - y0 - .05)
    top = mf.Manifold.extrude(section.offset(-.05), .02).translate((0, 0, y1 - y0 - .02))
    body = mf.Manifold.batch_hull([foot, top]).rotate((90, 0, 0)).translate((0, y1, 0))
    return body.translate((-cx, -y0, cz)).rotate((lean[0], 0, lean[1])).translate((cx, y0, -cz)).mirror((0, 0, 1))


def _floor(section, y0, y1):
    return mf.Manifold.extrude(section, y1 - y0).rotate((90, 0, 0)).translate((0, y1, 0)).mirror((0, 0, 1))


def _crater(a, lava, name, radius, at=(0, 0), rise=.3):
    """A hole broken through the floor: slabs heaved up around a disc of lava."""
    rng = random(name)
    x, z = at
    count = 9
    for k in range(count):
        t = 360 * k / count + rng.uniform(-9, 9)
        w = 2 * np.pi * radius / count * rng.uniform(.95, 1.25)
        slab = block((w, .2, rng.uniform(.5, .72)), (0, 0, 0), .05)
        slab = slab.rotate((rng.uniform(18, 34), 0, rng.uniform(-9, 9))).translate((0, rise * rng.uniform(.5, .9), radius + .08))
        a.add(slab.rotate((0, t, 0)).translate((x, 0, z)), 'gothic' if k % 3 else 'gothic_dark')
    for k in range(6):
        t, r, s = rng.uniform(0, 2 * np.pi), radius + rng.uniform(.4, .62), rng.uniform(.18, .32)
        a.add(block((s, s * .8, s * .9), (0, 0, 0), .05).rotate(tuple(rng.uniform(-30, 30, 3))).translate((x + np.cos(t) * r, s * .25, z + np.sin(t) * r)), 'gothic')
    lava.add(post(radius + .06, 0, .13, x, z, 18), LAVA)


# ---------------------------------------------------------------------------- the chain hall

def anchor_chain(lava=False):
    """The Anchor's chain where it passes through the hall: links as tall as the hero out of a glowing hole, straight up
    through the unseen ceiling. The upper stretch is `anchor_chain_top`."""
    a, glow = Assembly(), Assembly()
    _crater(a, glow, 'anchor_chain', 1.4)
    if lava:
        return glow.build()
    _hanging_links(a, 0, CHAIN_CUT, *ANCHOR)
    return a.build(loose=True)


def anchor_chain_top():
    a = Assembly()
    _hanging_links(a, CHAIN_CUT, 10.4, *ANCHOR)
    return a.build(loose=True)


ANCHOR = (.72, .8, .27), .25, range(8)  # its links' size, the height of the first and how many


def _hanging_links(a, low, high, size, foot, links, turns=20, slot='chain'):
    """A chain hanging straight down, cut to the stretch from `low` to `high`: `size` as in `_link`, link 0's middle at `foot`."""
    pitch, b = _pitch(*size), part(a)
    for k in links:
        b.add(_link(*size, turns=turns).rotate((0, 90 * (k % 2) + 22, 0)).translate((0, foot + pitch * k, 0)), slot)
    a.join(b.build_solid() ^ block((10, high - low, 10), (0, (high + low) / 2, 0), 0))


def chain_arch(lava=False):
    """A second length (6.4 m) breaking out of the floor and diving back, each end in its own glowing hole."""
    a, glow = Assembly(), Assembly()
    for s in (-1, 1):
        _crater(a, glow, f'chain_arch{s}', .74, (s * 2.35, 0), .24)
    if lava:
        return glow.build(loose=True)
    t = np.linspace(0, np.pi, 40)
    path = np.column_stack([-np.cos(t) * 2.35, np.sin(t) * 2.3 - .25, np.sin(2 * t) * .12])
    _chain_along(a, path, .84, roll=20)
    return floored(a, 'gothic_dark')


def broken_link():
    """A single link of the great chain torn open on the floor (2.2 m), a shard of it beside."""
    a, rng = Assembly(), random('broken_link')
    b = part(a)
    b.add(_link(.56, .6, .21), 'chain')
    b.cut(block((.62, .46, 1), (.56, .12, 0), 0).rotate((0, 0, 16)), 'iron_dark')
    a.join(b.build_solid().rotate((90, 0, 0)).rotate((0, 24, 4)).translate((0, .2, 0)))
    shard = _link(.56, .6, .21) ^ block((.7, .5, 1), (.56, .1, 0), 0)
    a.add(shard.rotate((90, 0, 0)).rotate((0, 70, 0)).translate((-.1, .2, 2.1)), 'chain')
    for x, z, s in ((1.15, -.3, .2), (.92, -.62, .14), (-.95, .85, .18)):
        a.add(block((s, s * .7, s * .9), (x, s * .3, z), .04).rotate((0, rng.uniform(-20, 20), 0)), 'gothic')
    return floored(a, 'gothic_dark')


def chain_block():
    """The block a chain was made fast to (1.8 m wide): a squat battered stone under an iron saddle, a fat ring in its
    top and the slack of a chain running off across the floor."""
    a = Assembly()
    a.add(block((1.9, .3, 1.6), (0, .15, 0), .06), 'gothic_dark')
    a.add(mf.Manifold.batch_hull([block((1.62, .1, 1.32), (0, .3, 0), .02), block((1.16, .1, .96), (0, 1.26, 0), .02)]), 'gothic')
    a.add(block((1.3, .2, 1.1), (0, 1.36, 0), .05), 'gothic_rib')
    for s in (-1, 1):
        a.add(framed(block((.3, 1.2, .1), (0, 0, 0), .025), ((-13, 0, 0), (s * .38, .8, .62))), 'band')
        for y in (.42, .82, 1.18):
            a.add(ball((s * .38, y, .73 - (y - .35) * .23), (.08, .08, .08), 7), 'bolt')
    a.add(_link(.36, .1, .13).rotate((0, 90, 0)).translate((0, 1.66, 0)), 'chain')
    path = [(0, 1.72, .1), (0, 1.74, .5), (.06, 1.2, .88), (.14, .5, 1.02), (.3, .16, 1.34), (.75, .15, 1.72), (1.4, .15, 1.62), (1.75, .15, 1.2)]
    _chain_along(a, _smooth(path), .42, 'chain', 30)
    return floored(a, 'gothic_dark')


def chain_swag():
    """Chain looped along a wall (3 m) between three bossed iron brackets."""
    a = Assembly()
    for x, y in ((-1.4, 2.95), (0, 2.8), (1.4, 2.95)):
        a.add(block((.46, .6, .12), (x, y, .06), .04), 'band')
        for v in (-.2, .2):
            a.add(ball((x, y + v, .13), (.06, .06, .05), 7), 'bolt')
        a.add(rod((x, y, .08), (x, y, .43), .1, 8), 'iron')
        a.add(block((.32, .32, .12), (x, y, .43), .04), 'iron')
    for x0, x1, y0, y1, drop in ((-1.4, 0, 2.93, 2.81, .93), (0, 1.4, 2.81, 2.93, .71)):
        u = np.linspace(0, 1, 30)
        path = np.column_stack([x0 + (x1 - x0) * u, y0 + (y1 - y0) * u - drop * (1 - (2 * u - 1) ** 2), np.full(30, .27)])
        _chain_along(a, path, .3, 'chain', 27, (.5, .45, .19), coarse=True)
    return a.build(loose=True)


def chain_coil():
    """Slack chain piled in a coil (1.9 m across) as it was paid out."""
    a = Assembly()
    for turns, radius, y in ((0, .72, .15), (.4, .52, .4), (1.1, .3, .62)):
        t = np.linspace(0, 2 * np.pi, 50) + turns
        path = np.column_stack([np.cos(t) * radius, y + .03 * np.sin(t * 3), np.sin(t) * radius])
        _chain_along(a, path, .42, 'chain', 35)
    _chain_along(a, _smooth([(.7, .15, .2), (1.0, .15, .55), (1.0, .15, 1.0), (.55, .15, 1.2)]), .42, 'chain', 35)
    a.add(post(.62, 0, .3, sides=12), 'iron_dark')
    return floored(a, 'gothic_dark')


# ---------------------------------------------------------------------------- the summoning circle

CIRCLE = .12  # how far the circle's flush stone stands above the floor's plane, just clear of the tiles


def _sigil():
    """The circle's burning lines as a floor outline: two rings and the star between them."""
    lines = mf.CrossSection.circle(2.3, 48) - mf.CrossSection.circle(2.16, 48)
    lines = lines + (mf.CrossSection.circle(1.12, 36) - mf.CrossSection.circle(1.0, 36))
    points = star(5, 2.24, 1.1)
    return lines + (points - points.offset(-.12, mf.JoinType.Miter)) - (mf.CrossSection.circle(1.0, 36))


def ritual_circle(lava=False):
    """The circle set flush in the floor (5.6 m across): wedge stones around a black disc, two rings and a star cut into
    it for the lava to run in. Walkable."""
    if lava:
        glow = Assembly()
        glow.add(_floor(_sigil().offset(-.012), .04, CIRCLE - .015), LAVA)
        return glow.build(loose=True)
    a, rng = Assembly(), random('ritual_circle')
    lines = _floor(_sigil(), .05, 1)
    a.add(post(2.42, 0, CIRCLE, sides=40) - lines, 'gothic')
    count = 20
    rim = (mf.CrossSection.circle(2.8, 40) - mf.CrossSection.circle(2.44, 40))
    for k in range(count):
        t = np.radians(360 * (k + .5) / count)
        half = np.pi / count * .94
        wedge = outline([(0, 0), (np.cos(t - half) * 3.2, np.sin(t - half) * 3.2), (np.cos(t + half) * 3.2, np.sin(t + half) * 3.2)])
        a.add(_floor(rim ^ wedge, 0, CIRCLE + rng.uniform(.0, .03)), 'gothic_rib' if k % 4 == 0 else 'gothic_figure')
    return a.build(loose=True)


RUNES = [  # invented signs, strokes on an obelisk's face, x across and y up: no letter or digit, nothing like a face
    [((-.19, 1.26), (.19, 1.26)), ((.19, 1.26), (0, .9)), ((0, .9), (-.19, 1.26)), ((0, .9), (0, .48)), ((-.12, .62), (.12, .62))],
    [((0, .66), (.18, .92)), ((.18, .92), (0, 1.18)), ((0, 1.18), (-.18, .92)), ((-.18, .92), (0, .66)), ((0, 1.18), (0, 1.38)), ((0, .66), (0, .44))],
]


def _face_strokes(rune, width):
    parts = []
    for p, q in rune:
        p, q = np.asarray(p), np.asarray(q)
        d = (q - p) / np.linalg.norm(q - p)
        n = np.array([-d[1], d[0]]) * width / 2
        parts.append(outline([p - d * width / 2 + n, p - d * width / 2 - n, q + d * width / 2 - n, q + d * width / 2 + n]))
    return mf.CrossSection.batch_boolean(parts, mf.OpType.Add)


def rune_obelisk(lava=False):
    """A squat black obelisk (2.6 m) on a stepped foot, a rune burning in each of two faces."""
    a, glow = Assembly(), Assembly()
    lean = np.degrees(np.arctan2(.13, 1.75))
    frames = [[((-lean, 0, 0), (0, .42, .42)), ((0, turn, 0), (0, 0, 0))] for turn in (0, 90, 180, 270)]
    if lava:
        for k, frame in enumerate(frames):
            glow.add(framed(facade(_face_strokes(RUNES[k % 2], .075), .06, -.07), frame), LAVA)
        return glow.build(loose=True)
    a.add(block((1.3, .24, 1.3), (0, .12, 0), .05), 'gothic_dark')
    a.add(block((1.06, .22, 1.06), (0, .33, 0), .05), 'gothic_rib')
    b = part(a)
    foot, top = block((.86, .06, .86), (0, .42, 0), .02), block((.58, .06, .58), (0, 2.14, 0), .02)
    b.add(mf.Manifold.batch_hull([foot, top]), 'gothic')
    b.add(mf.Manifold.batch_hull([top, block((.05, .04, .05), (0, 2.6, 0), .01)]), 'gothic')
    for k, frame in enumerate(frames):
        b.cut(framed(facade(_face_strokes(RUNES[k % 2], .1), .2, -.06), frame), 'gothic')
    a.join(b.build_solid())
    return a.build()


def chained_lectern():
    """A book too dangerous to leave open (1.7 m tall): a fat red volume chained shut on a black stone lectern."""
    a = Assembly()
    a.add(block((1.24, .22, 1.0), (0, .11, 0), .05), 'gothic_dark')
    a.add(mf.Manifold.batch_hull([block((.92, .06, .7), (0, .22, 0), .02), block((.62, .06, .5), (0, .72, 0), .02), ]), 'gothic')
    a.add(mf.Manifold.batch_hull([block((.62, .06, .5), (0, .7, 0), .02), block((1.0, .06, .74), (0, 1.12, 0), .02)]), 'gothic')
    top = ((24, 0, 0), (0, 1.26, 0))
    a.add(framed(block((1.3, .16, 1.04), (0, 0, 0), .04), top), 'gothic_rib')
    a.add(framed(block((1.3, .16, .12), (0, .1, .48), .03), top), 'gothic_rib')
    a.add(framed(block((1.02, .1, .8), (0, .13, -.03), .03), top), 'cloth_red')
    a.add(framed(block((.96, .18, .74), (0, .24, -.02), .02), top), 'parchment')
    a.add(framed(block((1.02, .1, .8), (0, .37, -.03), .03), top), 'cloth_red')
    a.add(framed(block((.12, .34, .8), (-.5, .25, -.03), .04), top), 'cloth_red')
    for x in (-.4, .4):
        for z in (-.33, .27):
            a.add(framed(block((.2, .06, .2), (x, .42, z), .02), top), 'gold')
    b = part(a)
    for path in ([(-.62, -.06, .3), (-.56, .47, .22), (0, .49, 0), (.56, .47, -.24), (.62, -.06, -.32)],
                 [(-.62, -.06, -.32), (-.56, .47, -.24), (0, .52, .02), (.56, .47, .22), (.62, -.06, .3)]):
        _chain_along(b, _smooth(path), .17, 'chain', 30, (.5, .5, .22))
    b.add(ball((0, .5, 0), (.19, .1, .19), 8), 'iron')
    a.join(framed(b.build_solid(), top))
    return a.build(loose=True)


def horn_rack():
    """An iron rack (2.2 m wide) hung with trophies of the pit: great curling horns and a heavy hook."""
    a = Assembly()
    for s in (-1, 1):
        a.add(block((.24, .18, 1.0), (s * 1.0, .09, 0), .04), 'iron_dark')
        a.add(rod((s * 1.0, .1, 0), (s * 1.0, 2.3, 0), .11, 8), 'iron')
        a.add(ball((s * 1.0, 2.42, 0), (.17, .17, .17), 8), 'iron')
        for z in (-1, 1):
            a.add(rod((s * 1.0, .14, z * .42), (s * 1.0, .85, 0), .07, 6), 'iron')
    a.add(rod((-1.12, 2.16, 0), (1.12, 2.16, 0), .1, 8), 'iron')
    for x, size, side, slot in ((-.6, 1.0, 1, 'bone'), (.05, 1.18, -1, 'gothic_rib'), (.66, .92, 1, 'bone')):
        a.add(rod((x, 2.2, 0), (x, 1.78, 0), .05, 6), 'rope')
        root = np.array((x, 1.8, 0))
        b = part(a)
        horn(b, [tuple(p) for p in _smooth([root, root + np.array((side * -.06, -.4, .05)) * size, root + np.array((side * .08, -.82, .08)) * size,
                                               root + np.array((side * .42, -.98, .06)) * size, root + np.array((side * .62, -.72, .02)) * size], 14)], .2 * size, slot)
        b.add(ball(tuple(root), (.21 * size, .13, .21 * size), 10), 'band')
        a.join(b.build_solid())
    return a.build()


def offering_heap():
    """Offerings heaped on the floor (2 m wide): gold cups and coins, bones, a horn and a wine jar."""
    a, rng = Assembly(), random('offering_heap')
    coin_heap(a, rng, (0, 0, 0), .72, .34, 16)
    for x, z, tilt, turn, size in ((-.2, .1, 12, 0, 1.1), (.62, .52, 84, 40, .95), (-.72, .5, 84, -30, .95)):
        cup = lathe([(.17, 0), (.17, .05), (.05, .1), (.05, .26), (.2, .36), (.25, .6), (.2, .6), (.15, .4), (.001, .36)], 12).scale((size,) * 3)
        a.add(cup.rotate((tilt, 0, 0)).rotate((0, turn, 0)).translate((x, .3 if tilt < 40 else .2, z)), 'gold')
    skull(a, .3, -.12, 20, .3, size=1.05)
    skull(a, -.62, -.42, -35, 0, size=.95)
    bone(a, (-.98, .09, -.06), (-.35, .09, .82), .075)
    bone(a, (.35, .09, .86), (1.0, .09, .42), .075)
    horn(a, _smooth([(.5, .12, -.5), (.86, .2, -.42), (1.04, .5, -.36), (.9, .82, -.34)], 12), .17, 'gothic_rib')
    a.add(lathe([(.2, 0), (.26, .16), (.24, .4), (.09, .58), (.09, .74), (.13, .8)], 10).translate((-.14, .02, -.68)), 'clay')
    return floored(a, 'gothic_dark')


def horned_altar():
    """A black altar (2.8 m wide) on two squat blocks, great horns curling up from either end of its cracked slab."""
    a = Assembly()
    a.add(block((2.5, .24, 1.5), (0, .12, 0), .06), 'gothic_dark')
    for s in (-1, 1):
        a.add(mf.Manifold.batch_hull([block((.72, .06, 1.08), (s * .72, .24, 0), .02), block((.54, .06, .9), (s * .68, .9, 0), .02)]), 'gothic')
    b = part(a)
    b.add(block((2.36, .34, 1.32), (0, 1.06, 0), .07), 'gothic_rib')
    zig = [(-.2, -.66), (-.02, -.3), (-.16, 0), (.08, .32), (-.02, .66)]
    for p, q in zip(zig[:-1], zig[1:]):
        b.cut(on_top(chisel(p, q, .11)).translate((0, 1.23, 0)), 'gothic_rib')
    a.join(b.build_solid())
    for s in (-1, 1):
        horn(a, _smooth([(s * 1.02, 1.0, 0), (s * 1.42, 1.18, 0), (s * 1.62, 1.62, 0), (s * 1.42, 2.08, 0), (s * 1.12, 2.2, 0)], 14), .27, 'gothic_rib')
        a.add(ring(.2, .31, -.09, .09, 10).rotate((0, 0, 90)).rotate((0, 0, s * 22)).translate((s * 1.24, 1.08, 0)), 'band')
    return a.build()


def crimson_candles():
    """Fat blood-red candles (1.2 m) run together in a pool of their own wax."""
    a = Assembly()
    wax = 'cloth_red@wax'
    a.add(ball((0, 0, 0), (.62, .13, .54), 14).trim_by_plane((0, 1, 0), 0), wax)
    for k, (x, z, h, r) in enumerate(((0, -.12, 1.14, .21), (-.32, .1, .74, .19), (.31, .04, .86, .18), (.02, .3, .5, .17), (-.36, -.3, .46, .15), (.4, -.3, .4, .15))):
        a.add(lathe([(r * 1.2, 0), (r * 1.05, .08), (r, h - .06), (r * 1.05, h - .02), (r * .8, h)], 10).translate((x, 0, z)), wax)
        for i in range(3):
            t, run = k * 2.4 + i * 2.1, r * (1.3 + .8 * (i % 2))
            a.add(ball((x + np.cos(t) * r * .93, h - .03 - run * .55, z + np.sin(t) * r * .93), (r * .32, run * .6, r * .32), 7), wax)
        a.add(post(r * .15, h - .03, h + .08, x, z, 5), 'wick')
    return a.build(loose=True)


# ---------------------------------------------------------------------------- the cages over the lava

def pit_cage(open_door=False, prisoner=False):
    """A round domed cage (1.7 m across) hanging from the ceiling chain, its door swung `open_door` or a `prisoner`'s
    bones on its floor."""
    a = Assembly()
    y0, y1, r = 1.7, 3.7, .78
    apex = CAGE_FOOT - .62
    for turn in (0, 45, 90, 135):
        t = np.radians(turn + 22.5)
        path = [(np.cos(t) * r * np.cos(s), y1 + (apex - y1) * np.sin(s), np.sin(t) * r * np.cos(s)) for s in np.linspace(0, np.pi, 11)]
        a.add(bend(path, [.075] * 11, 6), 'iron')
    a.add(lathe([(.1, apex - .14), (.26, apex - .04), (.22, apex + .12), (.1, apex + .34)], 8), 'iron_dark')
    a.add(_link(.17, .06, .08).translate((0, CAGE_FOOT - .16, 0)), 'iron')
    a.add(lathe([(r - .14, y0 - .3), (r + .12, y0 - .14), (r + .12, y0 + .04)], 16), 'iron_dark')
    bars = around(8, np.pi / 8)
    for y in ((y0 + y1) / 2, y1):
        hoop = ring(r - .08, r + .09, y - .1, y + .1, 16)
        if open_door and y < y1:
            hoop = hoop - block((.62, 1, 1), (0, y, r), 0)
        a.add(hoop, 'band')
    for d in bars:
        a.add(rod(tuple(d * r + (0, y0, 0)), tuple(d * r + (0, y1, 0)), .075, 6), 'iron')
    if open_door:
        door = part(a)
        for x in (.0, .29, .58):
            door.add(rod((x, y0 + .12, 0), (x, y1 - .14, 0), .06, 6), 'iron')
        for y in (y0 + .16, (y0 + y1) / 2, y1 - .18):
            door.add(block((.7, .14, .12), (.29, y, 0), .03), 'band')
        hinge = bars[0] * r
        a.join(door.build_solid().rotate((0, -78, 0)).translate((abs(hinge[0]), 0, hinge[2] + .03)))
    else:
        a.add(block((.3, .3, .16), (0, 2.72, r + .06), .03), 'iron_dark')
        padlock(a, 0, 2.78, r + .15, .9)
    if prisoner:
        skull(a, .18, .22, 24, y0 - .02, size=1.1)
        bone(a, (-.42, y0 + .13, -.2), (.1, y0 + .13, -.36), .075)
        bone(a, (-.36, y0 + .13, .32), (-.14, y0 + .15, -.1), .075)
    return a.build()


def gantry_arm():
    """The iron arm that swung the cages out (4 m tall, 4.4 m long): a beam on a stone pier, a counterweight at its tail
    and a hook on a chain at its head."""
    a = Assembly()
    a.add(block((1.6, .3, 1.6), (0, .15, 0), .06), 'gothic_dark')
    a.add(block((1.26, .3, 1.26), (0, .43, 0), .06), 'gothic_rib')
    a.add(mf.Manifold.batch_hull([block((.98, .06, .98), (0, .56, 0), .02), block((.7, .06, .7), (0, 2.7, 0), .02)]), 'gothic')
    a.add(block((.96, .24, .96), (0, 2.8, 0), .05), 'gothic_rib')
    for s in (-1, 1):
        a.add(block((.16, .84, .5), (s * .3, 3.2, 0), .04), 'iron_dark')
    a.add(rod((-.5, 3.3, 0), (.5, 3.3, 0), .14, 8), 'bolt')
    lean = ((-7, 0, 0), (0, 3.3, 0))
    a.add(framed(block((.36, .4, 4.3), (0, .02, .62), .06), lean), 'iron')
    for z in (-1.2, -.4, .5, 1.4, 2.3):
        a.add(framed(block((.46, .5, .18), (0, .02, z), .04), lean), 'band')
    a.add(framed(block((.9, .95, .8), (0, -.5, -1.36), .07), lean), 'gothic_dark')
    a.add(framed(block((.98, .16, .88), (0, -.42, -1.36), .04), lean), 'band')
    head = np.array((0, 3.42, 2.6))
    _chain_along(a, [head, head - (0, 1.5, 0)], .3, 'chain', 0, (.5, .5, .2))
    a.add(ball(tuple(head - (0, 1.5, 0)), (.17, .2, .17), 8), 'iron_dark')
    a.add(sweep([tuple(head + p) for p in ((0, -1.55, 0), (0, -1.86, .02), (0, -2.12, .22), (0, -2.1, .48), (0, -1.84, .56))], [.1, .1, .11, .09, .03], 16, 8), 'iron')
    return a.build(loose=True)


def iron_cage():
    """A square standing cage (1.7 m wide, 2 m tall) on short legs, padlocked."""
    a, w, y0, y1 = Assembly(), .74, .22, 1.9
    a.add(block((w * 2 + .22, .16, w * 2 + .22), (0, y0, 0), .04), 'iron_dark')
    a.add(block((w * 2 + .22, .16, w * 2 + .22), (0, y1, 0), .04) - block((w * 2 - .16, 1, w * 2 - .16), (0, y1, 0), 0), 'band')
    for x in (-1, 1):
        for z in (-1, 1):
            a.add(block((.22, y1 + .08, .22), (x * w, (y1 + .08) / 2, z * w), .04), 'iron')
            a.add(ball((x * w, y1 + .14, z * w), (.13, .13, .13), 8), 'bolt')
    for u in (-.37, 0, .37):
        for s in (-1, 1):
            a.add(rod((u, y0, s * w), (u, y1, s * w), .065, 6), 'iron')
            a.add(rod((s * w, y0, u), (s * w, y1, u), .065, 6), 'iron')
        a.add(rod((u, y1, -w), (u, y1, w), .065, 6), 'iron')
    for s in (-1, 1):
        a.add(block((w * 2, .14, .13), (0, 1.06, s * w), .03), 'band')
        a.add(block((.13, .14, w * 2), (s * w, 1.06, 0), .03), 'band')
    a.add(block((.3, .3, .14), (.2, 1.06, w + .08), .03), 'iron_dark')
    padlock(a, .2, 1.12, w + .15, .85)
    return a.build()


def cage_wreck():
    """A cage that fell (2.6 m long): crushed on its side, its ribs sprung and its lid torn off beside it."""
    a = Assembly()
    b = part(a)
    r = .8
    for x, radius in ((-.85, 1.0), (0, .92), (.8, .86)):
        b.add(ring(r * radius - .08, r * radius + .09, -.1, .1, 16).rotate((0, 0, 90)).translate((x, 0, 0)), 'band')
    for k, d in enumerate(around(9, .3)):
        y, z = d[2] * r, d[0] * r
        if k in (2, 3):
            b.add(sweep([(-.85, y, z), (-.2, y * 1.05, z * 1.05), (.3, y * 1.3, z * 1.3), (.62, y * 1.75, z * 1.6)], [.075, .075, .07, .06], 12, 6), 'iron')
        else:
            b.add(sweep([(-.9, y, z), (0, y * .95, z * .95), (.86, y * .88, z * .88)], [.075], 9, 6), 'iron')
    b.add(post(r, -.08, .08, sides=16).rotate((0, 0, 90)).translate((-.92, 0, 0)), 'iron_dark')
    a.join(b.build_solid().scale((1, .86, 1.06)).rotate((14, 0, 5)).rotate((0, 16, 0)).translate((-.35, .68, 0)))
    c = part(a)
    for turn in (0, 60, 120):
        t = np.radians(turn)
        c.add(bend([(np.cos(t) * .7 * np.cos(s), .62 * np.sin(s), np.sin(t) * .7 * np.cos(s)) for s in np.linspace(0, np.pi, 11)], [.07] * 11, 6), 'iron')
    c.add(ring(.62, .8, -.09, .09, 16), 'band')
    c.add(ball((0, .64, 0), (.2, .15, .2), 8), 'iron_dark')
    a.join(c.build_solid().rotate((26, 0, -18)).translate((1.05, .3, .75)))
    a.add(sweep([(-.6, .08, 1.15), (-.1, .08, 1.3), (.3, .08, 1.12)], [.07], 8, 6), 'iron')
    a.add(sweep([(.9, .08, -.7), (1.3, .08, -.45), (1.5, .08, 0)], [.07], 8, 6), 'iron')
    return floored(a, 'gothic_dark')


# ---------------------------------------------------------------------------- the melted chapel

def _crust(a, glow, name, radius, step, squash=1.0, rise=.2, hole=0.0):
    """A low mound of cooled crust, its plates parted over glowing lava."""
    rng = random(name)
    cells, whole = _plates(rng, radius, step, squash)
    for cell in cells:
        low, high = np.array(cell.bounds()[:2]), np.array(cell.bounds()[2:])
        mid = (low + high) / 2
        reach = min(1, np.hypot(mid[0], mid[1] / squash) / radius)
        top = .15 + rise * (1 - reach ** 2) + rng.uniform(-.02, .03)
        a.add(_slab(cell.offset(-rng.uniform(.035, .06)), 0, top), 'gothic_dark')
    # The lava follows the mound in three steps, always a little below the plates around it.
    for reach, level in ((1.0, .1), (.72, .1 + rise * .42), (.42, .1 + rise * .78)):
        inner = whole.offset(-.07) ^ mf.CrossSection.circle(radius * reach * (1.2 if reach == 1 else 1), 32).scale((1, squash))
        glow.add(_floor(inner, 0, level), LAVA)


def sunken_altar(lava=False):
    """The chapel's altar going under (4 m of crust): it tips into a mound of cracked, glowing lava, its cloth charred."""
    a, glow = Assembly(), Assembly()
    _crust(a, glow, 'sunken_altar', 2.0, .62, .84, .24)
    if lava:
        return glow.build(loose=True)
    b = part(a)
    b.add(block((2.1, 1.3, 1.1), (0, .2, 0), .06), 'gothic')
    for x in (-.68, 0, .68):
        b.cut(facade(outline([(x - .2, -.3), (x + .2, -.3), (x + .2, .42), (x, .68), (x - .2, .42)]), .2, .47), 'gothic')
    b.add(block((2.5, .3, 1.46), (0, .98, 0), .07), 'gothic_rib')
    b.add(block((.86, .05, 1.52), (0, 1.14, 0), .015), 'cloth_red')
    b.add(facade(outline([(-.43, 1.16), (-.43, .62), (-.24, .42), (-.1, .66), (.08, .36), (.26, .6), (.43, .5), (.43, 1.16)]), .06, .72), 'cloth_red')
    b.cut(block((.8, .5, .6), (1.2, 1.2, .72), .05).rotate((0, 24, 8)), 'gothic_rib')
    a.join(b.build_solid().rotate((9, 0, -13)).rotate((0, 12, 0)).translate((0, .42, 0)))
    return floored(a, 'gothic_dark')


def melted_column(stub=False):
    """A gothic pillar the heat ran down (4.8 m, taller than the walls; `stub`, 2.3 m): its stone slumped into fat drips
    around a spreading foot."""
    a, rng = Assembly(), random('melted_stub' if stub else 'melted_column')
    top = 2.0 if stub else 4.4
    a.add(block((1.6, .26, 1.6), (0, .13, 0), .06), 'gothic_dark')
    body = [(.92, .2), (.78, .34), (.56, .7), (.47, 1.2), (.46, top - .5), (.5, top)]
    a.add(lathe(body, 14), 'gothic_rib')
    if stub:
        a.add(lathe([(.5, top - .05), (.52, top + .06), (.4, top + .2), (.2, top + .28), (.001, top + .26)], 14).scale((1, 1, 1)), 'gothic_rib')
    else:
        a.add(lathe([(.48, top - .1), (.72, top + .1), (.78, top + .2), (.6, top + .3), (.001, top + .34)], 14), 'gothic_rib')
    count = 11
    for k in range(count):
        t = 2 * np.pi * k / count + rng.uniform(-.14, .14)
        start = top + rng.uniform(-.1, .1) if k % 2 else rng.uniform(.9, top * .7)
        run = rng.uniform(.6, 1.3) if k % 2 else rng.uniform(.5, .9)
        end = max(.42, start - run)
        out = lambda y: np.interp(y, [.2, .34, .7, 1.2, 9], [.92, .78, .56, .47, .48]) + (.2 if (not stub and y > top - .02) else 0)
        ys = np.linspace(start, end, 7)
        path = [(np.cos(t) * (out(y) - .02), y, np.sin(t) * (out(y) - .02)) for y in ys]
        a.add(bend(path, [.07, .1, .1, .1, .11, .15, .1], 8), 'gothic_rib')
        a.add(ball(path[-1], (.15, .2, .15), 8), 'gothic_rib')
    for k, d in enumerate(around(7, .5)):
        s = rng.uniform(.26, .42)
        a.add(ball(tuple(d * rng.uniform(.66, .84) + (0, .2, 0)), (s * 1.15, s * .5, s * 1.15), 11), 'gothic_rib')
    return floored(a, 'gothic_dark')


def sunken_pew():
    """A pew half swallowed by the floor (2.8 m long): one end under, the other charred and split."""
    a, rng = Assembly(), random('sunken_pew')
    tilt = [((0, 0, 9), (0, -.12, 0)), ((-6, 0, 0), (0, 0, 0))]
    board(a, rng, (2.8, .16, .7), (0, .62, .05), 'wood', tilt, chips=3)
    board(a, rng, (2.8, .5, .15), (0, 1.12, -.3), 'wood', tilt, chips=3)
    board(a, rng, (2.7, .24, .13), (0, 1.5, -.33), 'wood_dark', tilt, chips=2)
    for x in (-1.2, 1.2):
        board(a, rng, (.2, 1.7, .86), (x, .72, -.03), 'wood_dark', tilt, chips=2)
    a.cut(framed(facade(outline([(1.6, 2.2), (1.02, 2.2), (.92, 1.62), (1.08, 1.44), (.98, 1.24), (1.6, 1.0)]), 2, -1.4), tilt), 'coal')
    rng2 = random('sunken_pew_crust')
    for x, z, s in ((-1.25, .42, .62), (-1.35, -.35, .58), (-.75, .1, .5), (-.6, -.42, .36), (-.7, .55, .34)):
        a.add(block((s, .24, s * .85), (0, 0, 0), .06).rotate((rng2.uniform(-10, 10), rng2.uniform(0, 80), rng2.uniform(-10, 10))).translate((x, .09, z)), 'gothic_dark')
    return floored(a, 'gothic_dark')


def broken_arch():
    """A pointed arch left standing (4.4 m): one side whole, the other broken off above its springing, the stones it lost
    lying below."""
    a, rng = Assembly(), random('broken_arch')
    for x in (-1.5, 1.5):
        a.add(block((.98, .3, 1.0), (x, .15, 0), .06), 'gothic_dark')
        a.add(block((.78, .22, .8), (x, .4, 0), .05), 'gothic_rib')
    a.add(block((.56, 1.9, .56), (-1.5, 1.42, 0), .06), 'gothic')
    a.add(block((.8, .24, .8), (-1.5, 2.42, 0), .05), 'gothic_rib')
    b = part(a)
    b.add(block((.56, 1.3, .56), (1.5, 1.1, 0), .06), 'gothic')
    b.cut(jag(1.55, 1.4, 1.4, amplitude=.12, teeth=3).translate((1.5, 0, 0)), 'gothic')
    a.join(b.build_solid())
    # The arc springs about the far pier, as a pointed arch does: wedge stones, the last ones gone.
    for k in range(6):
        t = np.radians(180 - 11 * k - 4)
        center = np.array((1.0 + np.cos(t) * 2.5, 2.5 + np.sin(t) * 2.5, 0))
        stone = block((.56, .5, .6 + .02 * (k % 2)), (0, 0, 0), .055).rotate((0, 0, float(np.degrees(t) - 180)))
        a.add(stone.translate(tuple(center)), 'gothic_rib' if k % 2 else 'gothic_figure')
    for x, z, s, turn in ((1.0, .75, .52, 20), (.35, 1.0, .46, -35), (.75, -.72, .5, 50), (1.75, .95, .4, 10), (.1, -.6, .34, 70)):
        a.add(block((s * 1.15, s, s), (0, 0, 0), .055).rotate((rng.uniform(-12, 12), turn, rng.uniform(-12, 12))).translate((x, s * .42, z)), 'gothic_figure')
    return floored(a, 'gothic_dark')


def giant_candle():
    """An altar candle taller than the hero (2.5 m) on a stone block, melted over its sides in a thick skirt of wax."""
    a, rng = Assembly(), random('giant_candle')
    a.add(block((1.3, .24, 1.3), (0, .12, 0), .05), 'gothic_dark')
    a.add(block((1.06, .5, 1.06), (0, .45, 0), .06), 'gothic')
    a.add(lathe([(.8, .46), (.79, .66), (.7, .82), (.48, 1.0), (.41, 1.24), (.39, 2.2), (.44, 2.3), (.34, 2.36), (.1, 2.3), (.001, 2.3)], 14), 'wax')
    for k in range(9):
        t = 2 * np.pi * k / 9 + rng.uniform(-.15, .15)
        d = np.array((np.cos(t), 0, np.sin(t)))
        # The skirt hangs over the block in lobes of uneven length.
        a.add(ball(tuple(d * .7 + (0, .48 - rng.uniform(0, .14), 0)), (.24, .3, .24), 10), 'wax')
        top = 2.28 - rng.uniform(0, .08)
        a.add(bend([tuple(d * .4 + (0, y, 0)) for y in np.linspace(top, top - rng.uniform(.35, .95), 5)], [.07, .08, .075, .08, .09], 7), 'wax')
    a.add(post(.05, 2.24, 2.46, sides=6), 'wick')
    return a.build(loose=True)


KINDS = {
    'anchor_chain': anchor_chain, 'anchor_chain_top': anchor_chain_top, 'chain_arch': chain_arch, 'broken_link': broken_link,
    'chain_block': chain_block, 'chain_swag': chain_swag, 'chain_coil': chain_coil,
    'ritual_circle': ritual_circle, 'rune_obelisk': rune_obelisk, 'chained_lectern': chained_lectern, 'horn_rack': horn_rack,
    'offering_heap': offering_heap, 'horned_altar': horned_altar, 'crimson_candles': crimson_candles,
    'pit_cage': pit_cage, 'gantry_arm': gantry_arm, 'iron_cage': iron_cage, 'cage_wreck': cage_wreck,
    'sunken_altar': sunken_altar, 'melted_column': melted_column, 'sunken_pew': sunken_pew, 'broken_arch': broken_arch,
    'giant_candle': giant_candle,
}
