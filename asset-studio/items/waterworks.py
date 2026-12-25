"""Pieces for the Sewer's common rooms: the pump room, the settling basin, the slime pit, the root-choked chamber, the
smugglers' cache and the sunken colonnade.

Same rules as `sewer`: one oversized idea per piece, chunky beside the 2.2 m hero; no lever, crank, tap or hand wheel and
no face. Floor props stand on y = 0 facing +Z; back-to-wall props stay behind their own depth. Pipes entering the wall
reach `WALL_END`, the 0.35 of `Prop.WallReach` behind a prop's back at z = -0.55.
"""

import numpy as np
import manifold3d as mf
from core import kit
from items.foliage import lump
from items.furnishing_kit import (FACING, around, ball, bend, block, board, bone, crate, cushion, framed, jag, keg, part, planks,
                                  post, random, ring, rivet, rod, square_post, stones, strut, sweep, tied_sack, torus)
from items.sewer import _tooth_wheel
from items.solid import Assembly, lathe

WALL_END = -.9
TRUNK_CUT = 4.6  # where the trunk meets its upper stretch, which the game fades out toward the unseen ceiling


def _collar(a, at, turn, radius, bolts=8, slot='band', depth=.16):
    """A bolted pipe collar around local Y before `turn`, centred on `at`."""
    frame = (turn, at)
    a.add(framed(post(radius, -depth / 2, depth / 2, sides=16), frame), slot)
    for d in around(bolts, .2):
        a.add(framed(ball(tuple(d * (radius - .1) + (0, depth / 2, 0)), (.06, .045, .06), 7), frame), 'bolt')


def _melted(blobs, step=.07, melt=6):
    """Ellipsoids `(center, radii)` melted into one smooth body standing on the floor."""
    centers, radii = np.array([c for c, _ in blobs], float), np.array([r for _, r in blobs], float)

    def field(x, y, z):
        return float(np.log(max(np.exp(-melt * (((np.array([x, y, z]) - centers) / radii) ** 2).sum(1)).sum(), 1e-12)) / melt + 1)
    low, high = (centers - radii * 1.25).min(0), (centers + radii * 1.25).max(0)
    body = mf.Manifold.level_set(field, [*low, *high], step)
    return body.trim_by_plane((0, 1, 0), 0.0).simplify(.006)


# ---------------------------------------------------------------------------- pump room

def great_pump():
    """The waterworks' dead pump (3.6 m tall): a riveted iron drum banded in copper under a bolted dome, two meshing gears
    on its flank, and a fat pipe plunging into the floor on either side."""
    a = Assembly()
    a.add(lathe([(1.72, 0), (1.72, .22), (1.58, .32)], 8).rotate((0, 22.5, 0)), 'stone_dark')
    a.add(lathe([(1.2, .28), (1.24, 1.5), (1.2, 2.7)], 20), 'iron')
    for y, h in ((.46, .3), (2.56, .34)):
        a.add(ring(1.1, 1.36, y - h / 2, y + h / 2, 20), 'copper')
        for d in around(10, .16):
            a.add(ball(tuple(d * 1.35 + (0, y, 0)), (.09, .09, .09), 8), 'bolt')
    # Plate seams between the bands, a line of rivets on each.
    for d in around(6, .52):
        turn = -np.degrees(np.arctan2(d[2], d[0]))
        a.add(block((.09, 1.7, .26), (1.22, 1.5, 0), .025).rotate((0, turn, 0)), 'iron_dark')
        for y in (.86, 1.18, 1.5, 1.82, 2.14):
            a.add(ball(tuple(d * 1.27 + (0, y, 0)), (.055, .055, .055), 6), 'bolt')
    a.add(lathe([(1.3, 2.7), (1.22, 2.96), (.94, 3.24), (.5, 3.42), (.001, 3.46)], 20), 'band')
    for d in around(8):
        a.add(sweep([tuple(d * 1.26 + (0, 2.76, 0)), tuple(d * .98 + (0, 3.24, 0)), tuple(d * .4 + (0, 3.46, 0))], [.07, .07, .05], 8, 6), 'iron_dark')
    a.add(lathe([(.42, 3.36), (.42, 3.56), (.3, 3.64), (.001, 3.66)], 12), 'copper')
    for s in (-1, 1):
        path = [(s * 1.0, 1.72, .1), (s * 1.66, 1.72, .1), (s * 2.02, 1.5, .12), (s * 2.1, 1.0, .12), (s * 2.1, -.02, .12)]
        a.add(sweep(path, [.4], 16, 14), 'band')
        _collar(a, (s * 1.36, 1.72, .1), (0, 0, -s * 90), .54)
        _collar(a, (s * 2.1, .8, .12), (0, 0, 0), .52)
        _collar(a, (s * 2.1, .08, .12), (0, 0, 0), .6)
    for at, radius, teeth, turn in (((-.42, 1.42, 1.5), .66, 10, 0), ((.56, .86, 1.5), .46, 8, 14)):
        _tooth_wheel(a, radius, teeth, [((0, turn, 0), (0, 0, 0)), ((90, 0, 0), at)], 'band')
        a.add(rod((at[0], at[1], .9), (at[0], at[1], 1.6), .15, 10), 'iron_dark')
    return a.build()


def pipe_rack():
    """Spare pipes on a timber rack (3 m wide): two fat ones below, a third in the crook above, an elbow leaning by."""
    a, rng = Assembly(), random('pipe_rack_spares')
    for x in (-1.0, 1.0):
        for z in (-.62, .62):
            square_post(a, rng, .24, 0, 1.5, x, z, cap=.06)
        board(a, rng, (.26, .24, 1.5), (x, .3, 0), 'wood_dark')
        board(a, rng, (.2, .2, 1.4), (x, 1.24, 0), 'wood_dark')
    for y, z, x, r in ((.76, -.42, .06, .32), (.77, .42, -.1, .32), (1.58, .01, .02, .36)):
        b = part(a)
        b.add(rod((x - 1.44, y, z), (x + 1.44, y, z), r, 14), 'band')
        for s in (-1, 1):
            _collar(b, (x + s * 1.38, y, z), (0, 0, -s * 90), r + .1, 7, 'iron')
            b.cut(rod((x + s * 1.1, y, z), (x + s * 1.7, y, z), r * .74, 14), 'socket')
        a.join(b.build_solid())
    return a.build()


def pressure_drum():
    """A ribbed pressure drum (2.3 m tall) on three stub feet, its pipe turning down into the floor behind it."""
    a = Assembly()
    for d in around(3):
        a.add(post(.17, 0, .4, *(d * .5)[[0, 2]], 8), 'iron_dark')
    a.add(lathe([(.62, .28), (.76, .46), (.78, 1.6), (.62, 1.94), (.26, 2.1), (.001, 2.12)], 16), 'iron')
    for y in (.56, 1.04, 1.52):
        a.add(ring(.7, .87, y - .08, y + .08, 16), 'copper' if y == 1.04 else 'band')
        for d in around(8, .2):
            a.add(ball(tuple(d * .86 + (0, y, 0)), (.055, .055, .055), 6), 'bolt')
    a.add(lathe([(.24, 2.04), (.24, 2.2), (.14, 2.28), (.001, 2.3)], 10), 'copper')
    a.add(sweep([(0, 1.3, -.6), (0, 1.3, -.98), (0, 1.02, -1.12), (0, -.02, -1.12)], [.2], 12, 10), 'band')
    _collar(a, (0, .07, -1.12), (0, 0, 0), .34, 6)
    return a.build()


def gear_crate():
    """An open plank crate (1.4 m) with spare gears as big as shields heaped in straw."""
    a, rng = Assembly(), random('gear_crate')
    for s in (-1, 1):
        for y in (.24, .66):
            board(a, rng, (1.5, .38, .13), (0, y, s * .6), 'wood')
            board(a, rng, (.13, .38, 1.12), (s * .68, y, 0), 'wood')
        for t in (-1, 1):
            square_post(a, rng, .2, 0, .98, s * .68, t * .6, 'wood_dark')
    a.add(block((1.3, .5, 1.1), (0, .28, 0), .02), 'hay')
    a.add(cushion((1.3, .4, 1.1), (0, .56, 0), .5), 'hay')
    _tooth_wheel(a, .56, 9, [((74, 0, 0), (0, 0, 0)), ((0, 28, 0), (-.16, 1.02, -.2))], 'band')
    _tooth_wheel(a, .44, 8, [((58, 0, 0), (0, 0, 0)), ((0, -34, 0), (.3, .92, .16))], 'iron')
    _tooth_wheel(a, .3, 7, [((14, 0, 10), (-.34, .84, .36))], 'copper')
    return a.build()


# ---------------------------------------------------------------------------- settling basin

def dredge_heap():
    """What the basin gave up (2.8 m across): a slumped heap of silt with a fish's bones, a barrel's lid, a pipe end and an
    old boot sticking out of it."""
    a, r = Assembly(), random('dredge_heap')
    a.add(_melted([((0, 0, 0), (1.3, .72, .95)), ((.72, 0, .3), (.72, .42, .66)), ((-.76, 0, -.14), (.7, .5, .68)), ((-.2, .4, -.2), (.6, .5, .5))]), 'soil')
    # The fish: a spine out of the mud with ribs and a tail as wide as a hand is long.
    spine = np.array([(-.34, .56, .5), (-.6, .96, .62), (-.94, 1.2, .66), (-1.26, 1.26, .62)])
    a.add(sweep(spine, [.07, .07, .05], 9, 7), 'bone')
    for k, t in enumerate((.3, .5, .7)):
        c = spine[0] + (spine[-1] - spine[0]) * t + (0, .12, .03)
        for s in (-1, 1):
            a.add(bend([tuple(c), tuple(c + (.06, .04, s * (.3 - k * .05))), tuple(c + (.16, -.06, s * (.42 - k * .08)))], [.05, .045, .03], 6), 'bone')
    a.add(mf.Manifold.hull_points(np.array([(-1.2, 1.26, .58), (-1.2, 1.26, .68), (-1.6, 1.6, .6), (-1.6, 1.6, .68), (-1.44, 1.22, .6), (-1.44, 1.22, .68),
                                            (-1.66, .98, .6), (-1.66, .98, .68)], float)), 'bone')
    lid = [((0, 0, 0), (0, 0, 0)), ((62, 0, 0), (0, 0, 0)), ((0, -24, 0), (.58, .62, .48))]
    a.add(framed(post(.46, -.06, .06, sides=14), lid), 'wood')
    a.add(framed(ring(.42, .5, -.08, .08, 14), lid), 'band')
    for x in (-.14, .14):
        a.cut(framed(block((.03, .06, 1.2), (x, .07, 0), .004), lid), 'wood_dark')
    b = part(a)
    b.add(rod((.2, .5, -.3), (.62, 1.36, -.52), .24, 12), 'band')
    _collar(b, (.6, 1.32, -.51), (-14, 0, -26), .34, 6, 'iron')
    b.cut(rod((.45, 1.0, -.43), (.78, 1.7, -.61), .17, 12), 'socket')
    a.join(b.build_solid())
    a.add(lump(r, (-.9, .1, .7), (.3, .16, .24), 'moss'))
    return a.build()


def dredge_rack():
    """The basin keepers' long rakes and scoop (2.9 m tall) leaning in a stout timber frame."""
    a, rng = Assembly(), random('dredge_rack')
    for x in (-1.1, 1.1):
        square_post(a, rng, .26, 0, 2.1, x, -.3, cap=.06)
        board(a, rng, (.3, .2, 1.0), (x, .1, 0), 'wood_dark')
        strut(a, rng, (x, .2, .4), (x, 1.1, -.26), .18, 'wood_dark')
    for y, z in ((.56, .1), (1.8, -.08)):
        board(a, rng, (2.7, .24, .3), (0, y, z), 'wood')
    for x, top, kind in ((-.66, 2.9, 'rake'), (.02, 2.7, 'scoop'), (.68, 2.96, 'rake')):
        a.add(rod((x, .1, .34), (x, top, -.18), .075, 8), 'wood_light')
        if kind == 'rake':
            a.add(block((.62, .16, .16), (x, .16, .34), .03), 'iron')
            for k in (-1.5, -.5, .5, 1.5):
                a.add(bend([(x + k * .17, .16, .38), (x + k * .17, .12, .58), (x + k * .17, .0, .66)], [.055, .05, .03], 6), 'band')
        else:
            b = part(a)
            b.add(ball((x, .26, .42), (.34, .27, .3), 14), 'band')
            b.cut(ball((x, .34, .5), (.27, .24, .26), 14), 'iron_dark')
            a.join(b.build_solid())
    return a.build()


# ---------------------------------------------------------------------------- slime pit

def slime_mound():
    """A heap of living slime (1.9 m tall) that has eaten well: long bones and a dented helmet stand out of it, fat
    bubbles swell on its flanks and it runs out across the floor."""
    a = Assembly()
    a.add(_melted([((0, 0, 0), (1.0, 1.2, .95)), ((.1, .9, -.05), (.62, .72, .6)), ((.8, 0, .4), (.7, .36, .6)), ((-.8, 0, .3), (.72, .42, .6)),
                   ((.1, 0, .9), (.6, .3, .5)), ((-.3, 0, -.8), (.7, .4, .5)), ((1.3, 0, .6), (.4, .16, .3))]), 'slime')
    for at, r in (((.5, 1.16, .16), .2), ((-.52, .72, .62), .25), ((-.1, .5, .9), .16), ((-.74, .4, -.3), .2), ((.72, .4, -.4), .17), ((-.1, 1.4, .46), .13)):
        a.add(ball(at, (r, r, r), 12), 'slime')
    # Bones on one side only and the helmet low on the other, so the heap never reads as a body.
    bone(a, (-.2, 1.2, -.1), (-.62, 2.02, -.16), .1)
    bone(a, (-.44, .8, .2), (-1.02, 1.56, .34), .1)
    bone(a, (-.6, .3, .6), (-1.3, .44, 1.0), .085)
    b = part(a)
    b.add(lathe([(.4, 0), (.42, .16), (.34, .4), (.16, .54), (.001, .57)], 14), 'steel')
    b.add(ring(.34, .48, -.02, .12, 14), 'band')
    b.add(block((.1, .3, .16), (0, .02, .42), .03), 'band')
    b.add(block((.1, .2, .72), (0, .48, 0), .04), 'band')
    b.cut(post(.32, -.2, .2, sides=14), 'socket')
    a.join(b.build_solid().rotate((58, 0, -34)).rotate((0, 20, 0)).translate((.64, .5, .6)))
    return a.build()


def slime_eggs():
    """A clutch of glossy slime eggs (1.7 m across), stuck together in a puddle of their own."""
    a = Assembly()
    a.add(_melted([((0, 0, 0), (.95, .16, .8)), ((.6, 0, .3), (.5, .12, .4)), ((-.6, 0, .2), (.5, .13, .45))], .06), 'slime')
    for x, y, z, r in ((0, .3, 0, .38), (.56, .24, .12, .31), (-.52, .26, .1, .34), (.2, .22, .52, .28), (-.24, .2, .52, .24), (.28, .24, -.46, .3),
                       (-.32, .22, -.44, .27), (.16, .7, .08, .27), (-.22, .66, -.04, .23)):
        a.add(ball((x, y, z), (r, r * 1.06, r), 14), 'slime')
    return a.build()


def slime_outfall():
    """A drain mouth high in the wall (2.5 m up) pouring slime: a thick rope of it runs down into a spreading heap."""
    a = Assembly()
    y = 1.9
    b = part(a)
    b.add(rod((0, y, WALL_END), (0, y, .14), .5, 14), 'pipe')
    _collar(b, (0, y, -.62), (90, 0, 0), .68, 8, 'pipe')
    _collar(b, (0, y, .08), (90, 0, 0), .62, 8, 'pipe')
    b.cut(rod((0, y, -.4), (0, y, .3), .39, 14), 'socket')
    a.join(b.build_solid())
    a.add(sweep([(0, y - .22, -.36), (0, y - .2, .08), (0, y - .36, .34), (.02, 1.2, .42), (-.02, .6, .44), (0, .1, .46)], [.24, .27, .25, .2, .22, .3], 18, 12), 'slime')
    a.add(sweep([(.24, y - .26, -.2), (.25, y - .26, .14), (.27, y - .5, .24), (.28, 1.1, .24)], [.09, .1, .09, .06], 12, 8), 'slime')
    a.add(ball((.28, 1.04, .24), (.1, .14, .1), 9), 'slime')
    a.add(_melted([((0, 0, .5), (.7, .4, .55)), ((.6, 0, .7), (.55, .18, .42)), ((-.62, 0, .62), (.55, .2, .4)), ((0, 0, 1.0), (.5, .16, .36))]), 'slime')
    for at, r in (((.34, .26, .74), .13), ((-.36, .24, .72), .16), ((.02, .2, 1.0), .1)):
        a.add(ball(at, (r, r, r), 10), 'slime')
    return a.build()


# ---------------------------------------------------------------------------- root-choked chamber

def root_trunk(top=False):
    """A giant tree's taproot come down through the ceiling (trunk a metre thick, splayed 4.6 m wide): twisted strands
    grip the stump of a column and dive into the floor. `top` is the stretch above it, which fades out overhead."""
    a, r = Assembly(), random('root_trunk')
    line = np.array([(-.5, 0, -.2), (-.36, .8, -.16), (-.06, 1.8, -.06), (.16, 2.9, .04), (.1, 3.9, 0), (-.08, 4.9, -.06), (-.16, 6.4, -.1), (-.02, 8.2, 0), (0, 9.6, 0)])
    heights = np.linspace(TRUNK_CUT - .03 if top else 1.1, 9.4 if top else TRUNK_CUT, 26 if top else 18)
    core = np.column_stack([np.interp(heights, line[:, 1], line[:, 0]), heights, np.interp(heights, line[:, 1], line[:, 2])])
    a.add(bend(core, list(np.interp(heights, [0, 1.6, 3, 9.6], [.62, .52, .42, .36])), 9), 'bark')
    # Strands wind up the trunk; below, each becomes a root of its own.
    for k in range(6):
        phase = 2 * np.pi * k / 6 + r.uniform(-.2, .2)
        turn = phase + heights * .55
        reach = np.interp(heights, [0, 1.6, 3, 9.6], [.56, .46, .36, .3])
        strand = core + np.column_stack([np.cos(turn) * reach, np.zeros(len(turn)), np.sin(turn) * reach])
        if top:
            a.add(bend(strand, [.2] * len(strand), 7), 'bark')
            continue
        foot = strand[0]
        out = np.array([np.cos(turn[0] - .3), 0, np.sin(turn[0] - .3)])
        side = np.cross(out, (0, 1, 0)) * r.uniform(-.5, .5)
        length = r.uniform(1.5, 1.9)
        root = np.array([foot + out * length * u + side * np.sin(u * 3) * .8 + (0, -foot[1] + h, 0)
                         for u, h in ((.24, .62), (.46, .22), (.68, .26), (.88, .1), (1.05, -.16))])
        path = kit.spline(np.vstack([strand[3], strand[1], foot, root]), 20)
        a.add(bend(path, list(np.interp(np.linspace(0, 1, len(path)), [0, .4, 1], [.2, .25, .09])), 8), 'bark')
        a.add(bend([tuple(strand[j]) for j in range(1, len(strand))], [.2] * (len(strand) - 1), 7), 'bark')
    if top:
        return a.build()
    a.add(ball((-.34, .7, -.14), (.72, .8, .68), 14), 'bark')
    # The stump it holds.
    b = part(a)
    b.add(block((.95, .26, .95), (.86, .13, .92), .05), 'stone')
    b.add(post(.36, .2, 1.4, .86, .92, 10), 'stone')
    b.cut(jag(1.2, 2.0, 2.0).translate((.86, 0, .92)), 'stone')
    a.join(b.build_solid())
    a.add(sweep([(.06, 1.22, .22), (.62, 1.0, .5), (1.3, .7, .72), (1.36, .5, 1.24), (.8, .34, 1.4), (.3, .1, 1.5), (.0, -.12, 1.7)], [.2, .2, .17, .15, .14, .12, .08], 20, 8), 'bark')
    for at, radii in (((-.6, 1.4, .3), (.3, .14, .26)), ((.3, .52, -.9), (.3, .14, .26)), ((-1.1, .3, .5), (.34, .13, .28))):
        a.add(lump(r, at, radii, 'moss'))
    a.cut(block((9, 2, 9), (0, -1.0, 0), 0), 'bark')
    return a.build()


def root_breach():
    """Roots burst through the foot of the wall (3.2 m wide): fat coils humping over knocked-out blocks and snaking off
    across the floor, thinner ones tangled between them."""
    a, r = Assembly(), random('root_breach')
    a.add(ball((-.2, .5, -.62), (1.25, .95, .3), 14), 'bark')
    for path, radius in (
            ([(-.7, 1.3, WALL_END), (-.8, 1.36, -.36), (-1.1, .9, -.02), (-1.24, .24, .24), (-.96, .16, .62), (-.52, .42, .82), (-.2, .3, 1.16), (-.3, -.2, 1.5)], .3),
            ([(.0, 1.62, WALL_END), (.04, 1.7, -.4), (.3, 1.16, .02), (.18, .5, .32), (.44, .14, .66), (.98, .22, .8), (1.3, .3, 1.16), (1.1, -.2, 1.44)], .32),
            ([(.8, .86, WALL_END), (.94, .94, -.4), (1.3, .6, -.14), (1.5, .16, .16), (1.32, .12, .48), (1.6, -.2, .74)], .24),
            ([(-1.1, .5, WALL_END), (-1.4, .6, -.4), (-1.66, .2, -.12), (-1.56, .12, .4), (-1.76, -.2, .74)], .2),
            ([(-.3, .7, -.5), (-.24, .82, -.04), (-.5, .34, .3), (-.1, .1, .5), (.02, -.18, .8)], .18),
            ([(-1.3, .3, -.2), (-.6, .66, .1), (.1, .84, .2), (.9, .5, .16), (1.4, .1, .4), (1.7, -.18, .4)], .15)):
        a.add(sweep(path, [radius * .95, radius, radius * .9, radius * .72, radius * .4], 26, 9), 'bark')
    for at, size, turn in (((-.76, .2, .34), (.62, .42, .5), 24), ((.7, .17, .3), (.52, .36, .42), -30), ((.36, .14, 1.2), (.44, .3, .36), 12), ((-1.3, .16, .9), (.48, .34, .4), -38)):
        a.add(block(size, (0, 0, 0), .06).rotate((r.uniform(-9, 9), turn, r.uniform(-9, 9))).translate(at), 'stone_dark')
    for at, radii in (((-.86, 1.58, -.34), (.34, .13, .24)), ((.2, 1.72, -.18), (.34, .13, .26)), ((.96, .42, .82), (.26, .1, .2)), ((-.54, .66, .8), (.26, .1, .2))):
        a.add(lump(r, at, radii, 'moss'))
    a.cut(block((9, 2, 9), (0, -1.0, 0), 0), 'bark')
    return a.build(loose=True)


# ---------------------------------------------------------------------------- smugglers' cache

def tarp_cargo():
    """A mound of cargo (3.4 m long, 2 m tall) under roped canvas, one corner thrown back over crates and sacks."""
    a = Assembly()
    b = part(a)
    top = [(-.96, 1.86, -.6), (.3, 2.0, -.66), (1.02, 1.62, -.6), (-1.0, 1.8, .5), (.34, 1.94, .56), (1.0, 1.56, .5)]
    waist = [(s * 1.24, .8, t * .92) for s in (-1, 1) for t in (-1, 1)]
    b.add(mf.Manifold.hull_points(np.array(top + waist + [(s * 1.32, 0, t * 1.0) for s in (-1, 1) for t in (-1, 1)], float)), 'linen')
    # The skirt: pleats flaring to a wavering hem.
    rim = [(np.cos(t), np.sin(t)) for t in np.linspace(0, 2 * np.pi, 22, endpoint=False)]
    for k, (c, s) in enumerate(rim):
        square = 1 / max(abs(c), abs(s)) ** .72
        x, z, flare = c * square * 1.3, s * square * .98, 1.24 if k % 2 else 1.1
        b.add(mf.Manifold.batch_hull([ball((x * .93, .96, z * .93), (.1, .1, .1), 6), ball((x * flare, .05, z * flare), (.2, .06, .2), 7), ball((x * .9, .05, z * .9), (.2, .06, .2), 7)]), 'linen')
    b.cut(mf.Manifold.hull_points(np.array([(.1, -.1, .3), (2.2, -.1, .3), (.1, -.1, 2.2), (2.2, -.1, 2.2), (.4, 1.36, .5), (1.6, 1.36, .5), (.4, 1.36, 2.0), (1.6, 1.36, 2.0)], float)), 'leather')
    a.join(b.build_solid())
    # The turned-back flap, rolled over the opening.
    a.add(sweep([(.16, .5, 1.12), (.38, 1.2, 1.02), (.9, 1.5, .8), (1.4, 1.2, .5), (1.46, .5, .3)], [.13, .16, .17, .15, .12], 14, 8), 'linen')
    crate(a, (1.02, 0, .84), .78, 8)
    tied_sack(a, (.3, 0, 1.16), .9, 'clay', turn=20)
    tied_sack(a, (1.0, .74, .8), .62, 'linen', turn=-30)
    for x in (-.62, .1):
        a.add(sweep([(x - .1, .02, -1.24), (x - .04, .9, -1.04), (x, 1.9, -.64), (x + .02, 2.0, 0), (x, 1.92, .58), (x - .04, .9, 1.0), (x - .1, .02, 1.22)], [.07], 24, 7), 'rope')
    a.add(sweep([(-1.72, .02, .06), (-1.34, .9, .04), (-1.02, 1.86, 0), (-.2, 2.0, 0), (.4, 2.02, 0), (1.04, 1.62, -.06), (1.3, .9, -.1), (1.66, .02, -.12)], [.07], 26, 7), 'rope')
    for x in (-.61, .11):
        a.add(ball((x, 2.0, 0), (.16, .12, .16), 9), 'rope')
    for x, z in ((-1.74, .06), (1.68, -.12), (-.72, -1.27), (0, -1.27), (-.72, 1.25)):
        a.add(rod((x * .99, -.0, z * .99), (x * 1.03, .3, z * 1.03), .07, 7), 'wood_dark')
    # A patch, sewn on.
    a.add(block((.5, .44, .1), (0, 0, 0), .03).rotate((-19, 0, 6)).translate((-.36, 1.24, .82)), 'leather')
    return a.build()


def bale_stack():
    """Smuggled cloth (2.5 m wide): three roped bales piled two and one beside bright rolled bolts."""
    a = Assembly()
    for at, slot, turn in (((-.72, .4, -.05), 'linen', 4), ((.3, .4, .02), 'clay', -5), ((-.24, 1.14, -.04), 'linen', 9)):
        b = part(a)
        b.add(cushion((1.0, .8, .94), (0, 0, 0), .5), slot)
        for x in (-.24, .24):
            b.add(framed(mf.Manifold.extrude(mf.CrossSection.square((.98, .84), True).offset(.03) - mf.CrossSection.square((.9, .74), True), .1).translate((0, 0, -.05)), ((0, 90, 0), (x, 0, 0))), 'rope')
        b.add(ball((.24, .44, 0), (.12, .08, .12), 8), 'rope')
        a.join(b.build_solid().rotate((0, turn, 0)).translate(at))
    for x, y, slot in ((1.05, .24, 'cloth_red'), (1.5, .23, 'cloth_blue'), (1.28, .62, 'cloth_green')):
        a.add(rod((x, y, -.58), (x + .03, y, .6), .235, 14), slot)
        a.add(rod((x, y, -.68), (x + .03, y, .7), .08, 8), 'wood_light')
        a.add(torus(.235, .04, 0, 14, 6).rotate((90, 0, 0)).translate((x, y, .3)), 'linen')
        a.add(torus(.235, .04, 0, 14, 6).rotate((90, 0, 0)).translate((x, y, -.3)), 'linen')
    return a.build(loose=True)


def cargo_sled():
    """A wooden cargo sled (2.9 m long) on curled runners, three roped kegs on its deck."""
    a, rng = Assembly(), random('cargo_sled')
    for s in (-1, 1):
        a.add(sweep([(s * .74, .13, -1.3), (s * .74, .13, .2), (s * .74, .15, .95), (s * .74, .36, 1.36), (s * .74, .72, 1.46), (s * .74, .9, 1.28)], [.13, .13, .13, .12, .11, .1], 20, 8), 'wood_dark')
        for z in (-1.0, 0, .8):
            a.add(block((.2, .34, .22), (s * .74, .32, z), .03), 'wood')
    planks(a, rng, 1.86, 2.4, .16, ((0, 0, 0), (0, .52, -.1)), count=5)
    a.add(rod((-.8, .84, 1.3), (.8, .84, 1.3), .08, 8), 'wood_light')
    lying = ((90, 0, 0), (0, 0, 0))
    keg(a, (-.46, 1.02, -.22), .45, 1.16, lying)
    keg(a, (.46, 1.02, -.14), .45, 1.16, lying, 'wood_dark')
    keg(a, (0, 1.76, -.2), .42, 1.08, lying)
    for z in (-.5, .14):
        a.add(sweep([(-.92, .56, z), (-.95, 1.0, z), (-.82, 1.36, z), (-.4, 2.0, z), (0, 2.21, z), (.4, 2.0, z), (.82, 1.36, z), (.95, 1.0, z), (.92, .56, z)], [.06], 30, 7), 'rope')
    return a.build()


def bottle_crate():
    """An open crate (1.5 m wide) of contraband bottles bedded in straw."""
    a, rng = Assembly(), random('bottle_crate')
    for s in (-1, 1):
        board(a, rng, (1.6, .56, .13), (0, .34, s * .46), 'wood')
        board(a, rng, (.13, .56, .84), (s * .74, .34, 0), 'wood')
        for t in (-1, 1):
            square_post(a, rng, .18, 0, .74, s * .74, t * .46, 'wood_dark')
    a.add(block((1.42, .4, .86), (0, .24, 0), .02), 'hay')
    a.add(cushion((1.44, .34, .88), (0, .46, 0), .5), 'hay')
    for x, z, slot, lean in ((-.48, -.12, 'glaze', 8), (-.14, .16, 'clay', -10), (.18, -.14, 'herb', 6), (.5, .12, 'glaze', -12), (-.46, .24, 'clay', 14)):
        bottle = lathe([(.15, 0), (.17, .1), (.16, .34), (.06, .5), (.055, .66)], 10)
        a.add(bottle.rotate((lean, 0, -lean)).translate((x, .5, z)), slot)
        a.add(post(.075, .62, .74, sides=8).rotate((lean, 0, -lean)).translate((x, .5, z)), 'wood_light')
    return a.build()


# ---------------------------------------------------------------------------- sunken colonnade

def _fluted(radius, y0, y1, flutes=12):
    shaft = post(radius, y0, y1, sides=24, top=radius * .92)
    grooves = [post(radius * .13, y0 - 1, y1 + 1, *(d * radius * 1.02)[[0, 2]], 8) for d in around(flutes)]
    return shaft - mf.Manifold.batch_boolean(grooves, mf.OpType.Add)


def ancient_column(broken=False):
    """A column of the drowned city (4.9 m, taller than the walls; `broken`, 2.1 m): a fat fluted shaft on a stepped square
    foot, under a flared capital."""
    a, r = Assembly(), random('ancient_column')
    a.add(block((1.7, .26, 1.7), (0, .13, 0), .06), 'stone_dark')
    a.add(block((1.42, .24, 1.42), (0, .37, 0), .05), 'stone_light')
    a.add(torus(.58, .13, .56, 20, 8), 'stone_light')
    b = part(a)
    b.add(_fluted(.56, .5, 4.3), 'stone_light')
    if broken:
        b.cut(jag(1.9, 2.0, 2.0, amplitude=.16), 'stone_light')
        b.cut(jag(2.05, 2.0, 2.0, amplitude=.2, teeth=4).rotate((0, 90, 0)), 'stone_light')
    else:
        b.cut(block((.5, .34, .5), (.52, 2.5, .4), .05).rotate((0, 14, 12)), 'stone_light')
        a.add(torus(.55, .09, 4.12, 20, 8), 'stone_light')
        a.add(lathe([(.54, 4.16), (.62, 4.34), (.86, 4.56)], 20), 'stone_light')
        a.add(block((1.72, .32, 1.72), (0, 4.7, 0), .06), 'stone_light')
    a.join(b.build_solid())
    for x, z, size in ((.6, .5, .3), (-.66, .2, .26)):
        a.add(lump(r, (x, .5, z), (size, .1, size * .8), 'moss'))
    return a.build()


def column_drums():
    """A toppled column (3.6 m long) lying in fat drums, the last rolled askew."""
    a, r = Assembly(), random('column_drums')
    x = -1.8
    for length, turn, shift in ((1.16, 3, 0), (1.04, -7, .06), (.86, 38, .42)):
        b = part(a)
        b.add(_fluted(.56, -length / 2, length / 2), 'stone_light')
        b.add(post(.14, -length / 2 - .05, length / 2 + .05, sides=8), 'stone_dark')
        a.join(b.build_solid().rotate((0, 0, 90)).rotate((0, turn, 0)).translate((x + length / 2, .52, shift)))
        x += length + .14
    for at, size, turn in (((-.66, .13, .8), .34, 20), ((.9, .1, -.66), .26, 50), ((.52, .12, .84), .3, -16)):
        a.add(block((size, size * .7, size * .8), (0, 0, 0), .05).rotate((8, turn, 6)).translate(at), 'stone_light')
    a.add(lump(r, (-1.2, 1.04, .05), (.4, .1, .24), 'moss'))
    a.cut(block((9, 2, 9), (0, -1.0, 0), 0), 'stone_light')
    return a.build(loose=True)


def column_capital():
    """A fallen capital as wide as the hero is tall, sunk askew in the floor, ringed by fat curling leaves."""
    a, r = Assembly(), random('column_capital')
    b = part(a)
    b.add(_fluted(.56, -.7, .1), 'stone_light')
    b.add(torus(.56, .1, .1, 20, 8), 'stone_light')
    b.add(lathe([(.56, .1), (.66, .4), (.9, .74)], 16), 'stone_light')
    b.add(block((1.9, .3, 1.9), (0, .88, 0), .06), 'stone_light')
    for d in around(8, np.pi / 8):
        leaf = [tuple(d * out + (0, up, 0)) for out, up in ((.6, .06), (.68, .3), (.84, .54), (1.06, .6), (1.08, .44))]
        b.add(sweep(leaf, [.13, .18, .17, .14, .1], 12, 8), 'stone_light')
    a.join(b.build_solid().rotate((-28, 0, 20)).rotate((0, 30, 0)).translate((0, .34, 0)))
    a.add(lump(r, (-.5, 1.1, -.2), (.34, .1, .3), 'moss'))
    for at, size, turn in (((1.0, .13, .5), .36, 30), ((-.9, .11, .8), .3, -20)):
        a.add(block((size, size * .7, size * .8), (0, 0, 0), .05).rotate((0, turn, 6)).translate(at), 'stone_light')
    a.cut(block((9, 4, 9), (0, -2.0, 0), 0), 'stone_light')
    return a.build(loose=True)


KINDS = {
    'great_pump': great_pump, 'pipe_rack': pipe_rack, 'pressure_drum': pressure_drum, 'gear_crate': gear_crate,
    'dredge_heap': dredge_heap, 'dredge_rack': dredge_rack,
    'slime_mound': slime_mound, 'slime_eggs': slime_eggs, 'slime_outfall': slime_outfall,
    'root_trunk': root_trunk, 'root_breach': root_breach,
    'tarp_cargo': tarp_cargo, 'bale_stack': bale_stack, 'cargo_sled': cargo_sled, 'bottle_crate': bottle_crate,
    'ancient_column': ancient_column, 'column_drums': column_drums, 'column_capital': column_capital,
}
