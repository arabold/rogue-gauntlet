"""The gatekeepers' way out: a two-storey double door per realm, each a frame, one leaf and a seal.

All of them fit one doorway. The frame stands in a wall tile's 4 m gap and rises free above the 4 m walls, its front toward
+Z, the gatekeeper's room. The leaf hangs on the Y axis, its hinge, and reaches `LEAF` along +X; both its faces are alike,
so the game hangs the same leaf turned half around on the other side. The seal is drawn around the middle of the seam, its
back on z = 0, so that it can burst from there.
"""

import numpy as np
import manifold3d as mf
from core import kit
from items.furnishing_kit import (arched, ball, bend, block, cushion, disc, facade, framed, floored, horn, lancet, outline,
                                  part, planks, post, random, rect, ring, rivet, rod, sweep, torus)
from items.mining import _crystal_spire, _rock_chunk
from items.sanctum import RUNES, _chain_along, _face_strokes
from items.solid import Assembly, lathe

LEAF = 1.2      # a leaf's width: half the opening
HEIGHT = 5.4    # the opening's height at its middle
DEPTH = 1.1     # the frame's, just proud of the wall tiles
FACE = DEPTH / 2


def _both(a, build):
    """What `build` adds on +Z, on the back as well."""
    b = part(a)
    build(b)
    side = b.build_solid()
    a.join(side)
    a.join(side.mirror((0, 0, 1)))


def _slab(section, opening, a, slot, cut):
    """A frame cut from one slab: `section` with the `opening` taken out."""
    b = part(a)
    b.add(facade(section, DEPTH, -FACE), slot)
    b.cut(facade(opening, 4, -2), cut)
    a.join(b.build_solid())


def _leaf_section(opening):
    """The left half of an opening's outline, moved to the hinge, with a hair of a gap at the seam and the threshold."""
    return opening.translate((LEAF, 0)) ^ rect(LEAF - .015, 12, ((LEAF - .015) / 2, 6.03))


def _straps(a, heights, slot='band', bolt='bolt', length=LEAF - .06, height=.3, count=4):
    """Iron straps across both faces of a leaf."""
    for y in heights:
        a.add(block((length, height, .36), (length / 2 + .02, y, 0), .04), slot)
        _both(a, lambda b, y=y: [b.add(rivet((x, y, .185), .085), bolt) for x in np.linspace(.16, length - .12, count)])


def _spiral(size, bar):
    """One turn and a half of a square path winding inward: the labyrinth's mark on a stone."""
    h = size / 2 - bar / 2
    path = [(-h, -h), (-h, h), (h, h), (h, -h * .75), (-h * .35, -h * .75), (-h * .35, h * .35), (h * .3, h * .35)]
    return mf.CrossSection.batch_boolean([rect(abs(q[0] - p[0]) + bar, abs(q[1] - p[1]) + bar, ((p[0] + q[0]) / 2, (p[1] + q[1]) / 2))
                                          for p, q in zip(path[:-1], path[1:])], mf.OpType.Add)


# ---------------------------------------------------------------------------- frames

def _jail_frame():
    """Big dressed blocks, a stepped lintel and blunt iron spikes along the top."""
    a = Assembly()
    for s in (-1, 1):
        a.add(block((.94, .9, DEPTH + .3), (s * 1.6, .45, 0), .08), 'stone_dark')
        y = .88
        for k, h in enumerate((.98, .88, .98, .88, .9)):
            w = .8 + .06 * (k % 2)
            a.add(block((w, h, DEPTH + .1 * (k % 2)), (s * (1.2 + w / 2), y + h / 2, 0), .07), 'stone')
            y += h - .02
    a.add(block((3.96, .86, DEPTH + .06), (0, HEIGHT + .42, 0), .07), 'stone')
    for x in (-1.0, 0, 1.0):
        a.add(block((.62, .92, DEPTH + .2), (x, HEIGHT + .44, 0), .06), 'stone_dark')
    a.add(block((4.3, .4, DEPTH + .36), (0, HEIGHT + 1.02, 0), .08), 'stone_dark')
    a.add(block((4.6, .46, DEPTH + .6), (0, HEIGHT + 1.42, 0), .1), 'stone')
    for x in np.linspace(-1.92, 1.92, 6):
        for z in (-.45, .45):
            a.add(lathe([(.24, 0), (.2, .12), (.03, .72)], 4).rotate((0, 45, 0)).translate((x, HEIGHT + 1.6, z)), 'chain')
    return floored(a, 'stone_dark')


def _labyrinth_frame():
    """Square stones each carved with the labyrinth's winding path, and a bull's horns lying across the top."""
    a = Assembly()
    b = part(a)
    size, marks = .96, []
    for s in (-1, 1):
        b.add(block((.96, .7, DEPTH + .26), (s * 1.62, .35, 0), .07), 'stone_dark')
        for k in range(5):
            marks.append((s * 1.6, .68 + size * (k + .5), .8))
    for k in range(4):
        marks.append((-1.47 + k * .98, HEIGHT + .58, .96))
    for x, y, w in marks:
        b.add(block((w, size if y < HEIGHT else 1.2, DEPTH), (x, y, 0), .05), 'stone')
    b.add(block((3.9, 6.4, DEPTH - .16), (0, 3.2, 0), .02), 'stone')
    b.cut(block((2 * LEAF, 2 * HEIGHT, 4), (0, 0, 0), 0), 'stone_cut')
    for x, y, w in marks:
        for z in (FACE - .09, -FACE - .2):
            b.cut(facade(_spiral(.68 if w < .9 else .74, .1), .29, z).translate((x, y, 0)), 'stone_cut')
    a.join(b.build_solid())
    top = HEIGHT + 1.18
    a.add(block((4.24, .3, DEPTH + .3), (0, top + .1, 0), .07), 'stone_dark')
    for s in (-1, 1):
        horn(a, kit.spline([(s * .2, top + .62, 0), (s * 1.5, top + .56, 0), (s * 2.6, top + .95, .05), (s * 2.95, top + 1.9, .1), (s * 2.35, top + 3.0, .15)], 18), .52, 'bone')
    a.add(framed(ring(.3, .68, -.62, .62, 8), ((0, 0, 90), (0, top + .62, 0))), 'stone_dark')
    for s in (-1, 1):
        a.add(framed(ring(.3, .74, -.1, .1, 8), ((0, 0, 90), (s * .56, top + .62, 0))), 'iron')
    return floored(a, 'stone_dark')


def _sluice_frame():
    """A plain sewer slab with a fat riveted main running up one side, over the arch and down the other."""
    a = Assembly()
    _slab(outline([(-1.98, 0), (1.98, 0), (1.98, 7.0), (-1.98, 7.3)]), arched(2 * LEAF, HEIGHT - LEAF), a, 'stone', 'stone_dark')
    for s in (-1, 1):
        a.add(block((.86, .5, DEPTH + .34), (s * 1.6, .25, 0), .07), 'stone_dark')
    a.add(framed(block((4.2, .44, DEPTH + .28), (0, 0, 0), .08), ((0, 0, -4.3), (0, 7.2, 0))), 'stone_dark')

    def main(b):
        spring, r, z = HEIGHT - LEAF, LEAF + .36, FACE + .1
        path = [(-r, .1, z), (-r, spring / 2, z)] + [(-np.cos(t) * r, spring + np.sin(t) * r, z) for t in np.linspace(0, np.pi, 9)] + [(r, spring / 2, z), (r, .1, z)]
        b.add(sweep(path, [.27] * len(path), 44, 10), 'pipe')
        for y in (.62, 1.9, 3.2):
            for s in (-1, 1):
                b.add(post(.37, y - .13, y + .13, s * r, z, 10), 'pipe_bolt')
        for t in (20, 90, 160):
            turn = np.radians(t)
            b.add(framed(post(.37, -.13, .13, sides=10), ((0, 0, -t + 180), (-np.cos(turn) * r, spring + np.sin(turn) * r, z))), 'pipe_bolt')
    _both(a, main)
    return floored(a, 'stone_dark')


def _quarry_frame():
    """Two leaning uprights of raw slate under one enormous lintel, braced by the miners' timbers."""
    a, rng = Assembly(), random('quarry_frame')
    for s in (-1, 1):
        for y, h, w, lean in ((.6, 1.3, 1.0, 0), (2.5, 2.9, .84, s * 1.5), (4.9, 2.4, .82, s * -1.5)):
            a.add(framed(block((w, h, DEPTH + .1), (0, 0, 0), .17), ((0, rng.uniform(-3, 3), lean), (s * 1.63, y, 0))), 'rock' if h > 2.5 else 'rock_dark')
    b = part(a)
    b.add(framed(block((4.8, 1.3, DEPTH + .5), (0, 0, 0), .2), ((0, 0, 2.5), (0, 6.42, 0))), 'rock')
    for x, y, turn in ((-2.3, 7.0, 30), (2.35, 7.1, -34), (.6, 7.2, 12), (-1.2, 5.75, 24)):
        b.cut(framed(block((1.3, .5, 2.6), (0, .26 if y > 6 else -.3, 0), 0), ((0, turn * .4, turn), (x, y, 0))), 'rock')
    a.join(b.build_solid())
    a.add(block((2 * LEAF + .2, .5, .8), (0, HEIGHT + .22, 0), .04), 'rock_dark')

    def timbers(b):
        z = FACE + .16
        for s in (-1, 1):
            b.add(block((.34, 1.5, .26), (s * 1.62, 5.4, z), .04), 'wood')
            b.add(framed(block((.3, 1.5, .24), (0, 0, 0), .04), ((0, 0, s * 42), (s * 1.16, 5.02, z - .02))), 'wood_dark')
            b.add(block((1.1, .32, .3), (s * 1.7, 4.55, z + .02), .04), 'wood')
            for y in (4.55, 5.9):
                b.add(rivet((s * 1.62, y, z + .2 if y < 5 else z + .14), .11), 'bolt')
    _both(a, timbers)
    for s, x, z in ((-1, 2.0, .75), (1, 1.9, .8), (1, 2.3, .5)):
        a.add(_rock_chunk((s * x, .16, z), (.55, .5, .5), rng), 'rock')
    return floored(a, 'rock_dark')


def _portal_frame():
    """A pointed gable between clustered columns and spiked pinnacles, a small rose of crimson glass over the leaves."""
    a = Assembly()
    opening = _portal_opening()
    _slab(outline([(-1.98, 0), (1.98, 0), (1.98, 5.9), (0, 8.3), (-1.98, 5.9)]), opening, a, 'gothic', 'gothic_dark')

    def front(b):
        edge = part(b)
        edge.add(facade(lancet(3.0, 5.2, 2.35), .16, FACE - .02), 'gothic_dark')
        edge.cut(facade(lancet(2.66, 5.2, 2.05, -.2), 1, FACE - .3), 'gothic_dark')
        b.join(edge.build_solid())
        for s in (-1, 1):
            b.add(framed(block((3.2, .3, .34), (0, 0, 0), .05), ((0, 0, s * -50.5), (s * 1.02, 7.25, FACE - .02))), 'gothic_rib')
            for x, r in ((1.42, .13), (1.68, .17), (1.94, .13)):
                b.add(rod((s * x, .5, FACE + .06), (s * x, 5.5, FACE + .06), r, 8), 'gothic_dark')
            for y in (.3, 2.9, 5.5):
                b.add(block((.96, .6 if y < 1 else .26, .5), (s * 1.68, y, FACE), .06), 'gothic_rib' if y > 1 else 'gothic_dark')
        rose = ((90, 0, 0), (0, 6.35, FACE + .02))
        b.add(framed(post(.5, -.04, .06, sides=20), rose), 'cloth_red')
        b.add(framed(torus(.54, .11, 0, 20, 7), rose), 'gothic_rib')
        b.add(framed(torus(.17, .06, .05, 12, 6), rose), 'gothic_rib')
        for k in range(8):
            b.add(block((.06, .36, .12), (0, .33, 0), .01).rotate((0, 0, 45 * k)).translate((0, 6.35, FACE + .06)), 'gothic_rib')
    _both(a, front)
    for s in (-1, 1):
        a.add(block((.9, .8, DEPTH + .2), (s * 1.7, 6.0, 0), .06), 'gothic')
        a.add(block((1.06, .24, DEPTH + .36), (s * 1.7, 6.42, 0), .05), 'gothic_rib')
        a.add(lathe([(.62, 0), (.36, .7), (.03, 2.5)], 4).rotate((0, 45, 0)).translate((s * 1.7, 6.5, 0)), 'gothic_dark')
        for y, r in ((.75, .42), (1.35, .27)):
            for d in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                a.add(ball((s * 1.7 + d[0] * r, 6.5 + y, d[1] * r), (.13, .16, .13), 6), 'gothic_rib')
    a.add(lathe([(.2, 0), (.28, .18), (.12, .4), (.02, 1.0)], 6).translate((0, 8.15, 0)), 'gothic_rib')
    return floored(a, 'gothic_dark')


def _demon_frame():
    """A black arch with two horns of the same stone growing from its shoulders, molten cracks running up them."""
    a = Assembly()
    opening = lancet(2 * LEAF, HEIGHT - 1.3, 1.3)
    b = part(a)
    b.add(facade(outline([(-1.98, 0), (1.98, 0), (1.98, 4.9), (1.2, 6.2), (0, 6.75), (-1.2, 6.2), (-1.98, 4.9)]), DEPTH, -FACE), 'gothic')
    b.cut(facade(opening, 4, -2), 'gothic_dark')
    a.join(b.build_solid())

    def front(b):
        edge = part(b)
        edge.add(facade(lancet(2 * LEAF + .72, HEIGHT - 1.3, 1.62), .2, FACE - .02), 'gothic_dark')
        edge.cut(facade(lancet(2 * LEAF + .04, HEIGHT - 1.3, 1.32, -.2), 1, FACE - .3), 'gothic_dark')
        b.join(edge.build_solid())
        for s in (-1, 1):
            b.add(block((.84, .7, .5), (s * 1.62, .35, FACE), .07), 'gothic_dark')
            b.add(block((.78, .34, .44), (s * 1.64, 3.9, FACE), .06), 'gothic')
    _both(a, front)
    a.add(block((.66, .9, DEPTH + .4), (0, 6.45, 0), .08), 'gothic_dark')
    for s in (-1, 1):
        a.add(block((1.24, 1.0, DEPTH + .3), (s * 1.78, 4.75, 0), .12), 'gothic_dark')
        path = kit.spline([(s * 1.8, 4.9, 0), (s * 2.55, 6.0, 0), (s * 2.6, 7.4, 0), (s * 1.75, 8.6, .05), (s * .7, 9.4, .1)], 20)
        horn(a, path, .66, 'gothic')
        # One long crack winding up the horn on both sides, with short branches.
        radius = [.66 * (1 - .92 * k / 19) for k in range(20)]
        for face in (-1, 1):
            line = [np.asarray(path[k]) + ((.3 if k % 2 else -.3) * radius[k], 0, face * radius[k] * .93) for k in range(2, 15)]
            a.add(bend([tuple(p) for p in line], [.1 - .005 * k for k in range(len(line))], 6), 'flame')
            for k in (2, 5, 8):
                p = line[k]
                a.add(bend([tuple(p), tuple(p + (s * radius[k + 2] * .55, .34, -face * radius[k + 2] * .3))], [.08, .02], 5), 'flame')
    return floored(a, 'gothic_dark')


# ---------------------------------------------------------------------------- leaves

def _portal_opening():
    return lancet(2 * LEAF, HEIGHT - 1.5, 1.5)


def _plank_leaf(name, slot, straps):
    a, rng = Assembly(), random(name)
    a.add(block((LEAF - .04, HEIGHT - .08, .14), (LEAF / 2, HEIGHT / 2, 0), .02), 'wood_dark')
    planks(a, rng, HEIGHT - .06, LEAF - .03, .24, ((90, 0, 90), (LEAF / 2, HEIGHT / 2, 0)), 4, slot)
    _straps(a, straps)
    return a.build(loose=True)


def _edged(a, section, slot, rim, width=.13, thick=.17):
    """A leaf's plate with a raised rim around it."""
    a.add(facade(section, thick, -thick / 2), slot)
    b = part(a)
    b.add(facade(section, thick + .11, -(thick + .11) / 2), rim)
    b.cut(facade(section.offset(-width), 2, -1), rim)
    a.join(b.build_solid())


def _sluice_leaf():
    a, rng = Assembly(), random('sluice_leaf')
    section = _leaf_section(arched(2 * LEAF, HEIGHT - LEAF))
    _edged(a, section, 'iron_dark', 'band')
    _straps(a, (.9, 2.0, 3.1, 4.2), 'band', 'bolt', LEAF - .04, .2, 5)

    def stains(b):
        for k in range(6):
            x, h = .18 + .17 * k, rng.uniform(.3, .85)
            b.add(ball((x, .1, .1), (.14, h, .06), 8), 'moss')
    stained = part(a)
    _both(stained, stains)
    stained.cut(block((6, 2, 2), (0, -.97, 0), 0), 'moss')
    a.join(stained.build_solid())
    return a.build(loose=True)


def _rune_leaf(section, slot, cut, strap_slot, straps, runes, glow=None):
    """A leaf with great signs cut into both faces; `glow` lights their floor."""
    a = Assembly()
    b = part(a)
    b.add(facade(section, .3, -.15), slot)
    for (y, scale), rune in runes:
        strokes = _face_strokes(RUNES[rune], .1).scale((scale, scale)).translate((LEAF / 2, y - .91 * scale))
        for z in (.09, -.29):
            b.cut(facade(strokes, .2, z), glow or cut)
    a.join(b.build_solid())
    _straps(a, straps, strap_slot, 'bolt', LEAF - .1, .26, 3)
    return a.build(loose=True)


def _quarry_leaf():
    section = _leaf_section(rect(2 * LEAF, HEIGHT, (0, HEIGHT / 2)))
    return _rune_leaf(section, 'rock', 'rock_dark', 'band', (.62, 2.68, 4.78), (((1.65, 1.6), 1), ((3.72, 1.6), 0)))


def _demon_leaf():
    section = _leaf_section(lancet(2 * LEAF, HEIGHT - 1.3, 1.3))
    return _rune_leaf(section, 'iron', 'iron_dark', 'iron_dark', (.5, 2.0, 3.5), (((1.25, 1.1), 0), ((4.2, .95), 1)), glow='flame')


def _portal_leaf():
    """Crimson lacquer in a dull gold rim, each strap a plain bar ending in a spear head."""
    a = Assembly()
    section = _leaf_section(_portal_opening())
    red = 'cloth_red@wood'
    b = part(a)
    b.add(facade(section, .18, -.09), red)
    for x in (.4, .67, .93):
        for z in (.12, -.12):
            b.cut(block((.045, 12, .11), (x, 0, z), 0), red)
    a.join(b.build_solid())
    rim = part(a)
    rim.add(facade(section, .27, -.135), 'gold')
    rim.cut(facade(section.offset(-.11), 2, -1), 'gold')
    a.join(rim.build_solid())
    for y in (.95, 3.55):
        strap = outline([(.03, y - .13), (.62, y - .1), (.66, y - .24), (1.02, y), (.66, y + .24), (.62, y + .1), (.03, y + .13)])
        a.add(facade(strap, .32, -.16), 'gold')
        _both(a, lambda c, y=y: [c.add(rivet((x, y, .165), .06), 'gold') for x in (.18, .46)])
    return a.build(loose=True)


# ---------------------------------------------------------------------------- seals

def _chain_seal():
    """Two chains crossed over the seam, held by one great iron block with a cold blue plate."""
    a = Assembly()
    for x, y in ((-1.55, 1.75), (1.55, 1.75), (-1.55, -1.75), (1.55, -1.75)):
        _chain_along(a, [(x, y, .56), (x * .24, y * .24, .28)], .62, 'chain', coarse=True)
        a.add(block((.56, .56, .3), (x, y, .5), .06), 'iron_dark')
        a.add(rivet((x, y, .66), .13), 'bolt')
    a.add(block((1.3, 1.3, .62), (0, 0, .32), .1), 'chain')
    b = part(a)
    corner = outline([(-.46, -.28), (-.28, -.46), (.28, -.46), (.46, -.28), (.46, .28), (.28, .46), (-.28, .46), (-.46, .28)])
    b.add(facade(corner, .1, .6), 'ore_crystal')
    a.join(b.build_solid())
    a.add(facade(corner.offset(-.13), .12, .62), 'iron_dark')
    for x in (-.52, .52):
        for y in (-.52, .52):
            a.add(rivet((x, y, .64), .09), 'bolt')
    return a.build(loose=True)


def _beam_seal():
    """A timber barred across both leaves in iron hooks, bound with crimson cloth, a red-hot clamp in the middle."""
    a, rng = Assembly(), random('beam_seal')
    z = .72
    a.add(block((3.9, .56, .44), (0, 0, z), .06), 'wood_dark')
    planks(a, rng, 3.84, .6, .5, ((90, 0, 0), (0, 0, z)), 2, 'wood')
    for s in (-1, 1):
        a.add(block((.36, .86, .74), (s * 1.6, 0, z - .06), .06), 'iron')
        for y in (-.28, .28):
            a.add(rivet((s * 1.6, y, z + .32), .1), 'bolt')
        for k, turn in enumerate((14, -16)):
            a.add(framed(block((.2, .72, .6), (0, 0, 0), .05), ((0, 0, turn), (s * (.78 + .24 * k), 0, z))), 'cloth_red')
        a.add(facade(outline([(-.12, 0), (.12, 0), (.16, -.72), (.02, -.56), (-.12, -.78)]), .08, z + .2).translate((s * .92, -.24, 0)), 'cloth_red')
        a.add(block((.22, 1.04, .98), (s * .28, 0, .5), .05), 'iron_dark')
    a.add(block((.44, .74, .62), (0, 0, z), .06), 'flame')
    a.add(block((1.0, .2, .3), (0, .56, .14), .04), 'iron_dark')
    a.add(block((1.0, .2, .3), (0, -.56, .14), .04), 'iron_dark')
    return a.build(loose=True)


def _slime_seal():
    """A thick lump of the cube's jelly stuck across the seam, running down in drips."""
    a, rng = Assembly(), random('slime_seal')
    for x, y, w, h, d in ((-.36, .1, 1.1, 1.0, .9), (.38, .16, 1.0, 1.15, .84), (0, -.2, 1.4, .7, .8), (-.7, .36, .6, .5, .5), (.74, -.1, .56, .6, .5), (.1, .62, .7, .5, .56)):
        a.add(cushion((w, h, d), (x, y, d * .3), .6), 'slime')
    for x, length, r in ((-.7, .9, .1), (-.34, 1.5, .13), (.08, 1.0, .11), (.44, 1.75, .14), (.78, .8, .09)):
        a.add(sweep([(x, -.1, .2), (x, -.3 - length * .4, .17), (x, -.3 - length, .15)], [r * 1.7, r, r * 1.15], 8, 8), 'slime')
        a.add(ball((x, -.34 - length, .16), (r * 1.4, r * 1.7, r * 1.3), 8), 'slime')
    for x, y, r in ((.98, .72, .13), (.7, .98, .09), (-1.02, -.2, .1)):
        a.add(ball((x, y, .1), (r, r, r), 8), 'slime')
    a.cut(block((8, 12, 2), (0, 0, -1), 0), 'slime')
    return a.build(loose=True)


def _crystal_seal():
    """Blue crystals grown out of the seam, each as big as the hero."""
    a, rng = Assembly(), random('crystal_seal')
    for k, (x, y, tilt, h, r) in enumerate(((0, -.1, 26, 1.7, .36), (-.1, .1, -34, 1.45, .33), (.05, -.3, 118, 1.2, .3), (-.05, -.25, -128, 1.25, .3),
                                            (0, .3, 4, 1.35, .28), (.1, 0, 78, 1.0, .24), (-.1, .05, -84, .95, .24), (0, -.5, 172, 1.1, .24))):
        a.add(framed(_crystal_spire(r, h), [((34, 0, 0), (0, 0, 0)), ((0, 0, -tilt), (x, y, .12))]), 'ore_crystal_blue' if k % 3 == 1 else 'ore_crystal')
    for x, y in ((-.5, .7), (.5, -.9), (.62, .5), (-.6, -.6)):
        a.add(framed(_crystal_spire(.15, .6), [((60, 0, 0), (0, 0, 0)), ((0, 0, rng.uniform(-60, 60)), (x, y, 0))]), 'ore_crystal')
    a.cut(block((8, 12, 4), (0, 0, -2), 0), 'ore_crystal')
    return a.build(loose=True)


def _wax_seal():
    """A great round of crimson wax over the seam, pressed with a drop, and four ribbons drawn to the frame."""
    a = Assembly()
    wax, cloth = 'cloth_red@wax', 'cloth_red'
    for s in (-1, 1):
        for y in (1.0, -.9):
            a.add(sweep([(0, 0, .16), (s * .8, y * .42, .2), (s * 1.62, y, FACE + .1)], [.14, .15, .14], 10, 6).scale((1, 1.25, .8)), cloth)
        a.add(facade(outline([(-.15, 0), (.15, 0), (.24, -1.6), (.04, -1.36), (-.12, -1.66)]), .08, .12).rotate((0, 0, s * 12)).translate((s * .3, -.5, 0)), cloth)
    t = np.linspace(0, 2 * np.pi, 28, endpoint=False)
    wobble = .86 * (1 + .05 * np.sin(3 * t + .5) + .035 * np.sin(7 * t))
    blob = outline(np.column_stack([np.cos(t) * wobble, np.sin(t) * wobble]))
    a.add(mf.Manifold.batch_hull([facade(blob, .2, .06), facade(blob.offset(-.12), .02, .4)]), wax)
    b = part(a)
    b.add(framed(torus(.6, .1, 0, 26, 8), ((90, 0, 0), (0, 0, .42))), wax)
    b.add(framed(ball((0, -.1, 0), (.25, .25, .12), 14), ((0, 0, 0), (0, 0, .42))), wax)
    b.add(framed(lathe([(.21, 0), (.02, .5)], 10), ((0, 0, 0), (0, -.02, .42))).scale((1, 1, 1)), wax)
    a.join(b.build_solid())
    return a.build(loose=True)


def _molten_seal():
    """A weld of molten rock down the seam, cracks shooting out from its middle."""
    a, rng = Assembly(), random('molten_seal')
    a.add(ball((0, 0, .08), (.3, .4, .2), 10), 'flame')
    for s in (-1, 1):
        a.add(bend([(0, 0, .1), (.05, s * .7, .1), (-.05, s * 1.3, .09), (.02, s * 1.95, .08)], [.17, .13, .1, .03], 6), 'flame')
    for k, turn in enumerate((18, 48, 74, 112, 140, 164, 200, 232, 256, 292, 318, 344)):
        d = np.array([np.sin(np.radians(turn)), np.cos(np.radians(turn))])
        n = np.array([-d[1], d[0]])
        length = rng.uniform(.65, 1.05)
        knee = d * length * .5 + n * rng.uniform(-.14, .14)
        tip = d * length
        a.add(bend([(0, 0, .12), (*knee, .12), (*tip, .1)], [.1, .07, .02], 6), 'flame')
    return a.build(loose=True)


DOORS = {
    'warden': (_jail_frame, lambda: _plank_leaf('warden_leaf', 'wood', (.5, 1.65, 2.8, 3.95, 4.95)), _chain_seal),
    'minotaur': (_labyrinth_frame, lambda: _plank_leaf('minotaur_leaf', 'wood_light@wood', (.6, 1.75, 3.65, 4.8)), _beam_seal),
    'cube': (_sluice_frame, _sluice_leaf, _slime_seal),
    'golem': (_quarry_frame, _quarry_leaf, _crystal_seal),
    'vampire': (_portal_frame, _portal_leaf, _wax_seal),
    'demon': (_demon_frame, _demon_leaf, _molten_seal),
}


def boss_door(boss, piece):
    """One piece of a gatekeeper's door: its `frame`, `leaf` or `seal`."""
    return DOORS[boss][('frame', 'leaf', 'seal').index(piece)]()


KINDS = {'boss_door': boss_door}
