"""The Cathedral's blood works: a parapet for the bridge over its throne's moat, and its fountains, a gargoyle spilling into a basin against the wall, and the tiered fountain at the
heart of a fountain room.

Black gothic stone like the realm's walls, pale ribs on its rims. With `liquid` a design builds only its blood, a separate
model the game draws with the flowing blood surface (`scenes/levels/dungeon/water/blood.tres`). Decoration: they hold no
blessing, and nothing about them looks like the small bright healing fountains. Both meet the blood channels let into the
floor (`tiles/channels.py`): the wall basin overflows at its front onto the branch that runs under it, and the great
basin fills its 4x4 tile, where the channels of the four tiles around it begin.
"""

import manifold3d as mf
import numpy as np

from core import kit
from items.furnishing_kit import block, facade, floor_plan, outline
from items.solid import Assembly, lathe

# The seated Gargoyle's open mouth, in its own units.
MOUTH = np.array([.02, 1.3, .9])


def gargoyle(scale, seat, z=0.0):
    """The Gargoyle in stone with its feet on `seat`; also returns where its mouth is."""
    from items.furnishings import STATUES, figure
    body = figure(*STATUES['gargoyle'])
    lift = seat - .02 - body.bounding_box()[1] * scale
    return body.scale((scale,) * 3).translate((0, lift, z)), MOUTH * scale + (0, lift, z)


def pour(blood, path, width, depth=.035):
    """A thick ribbon of blood: broad at the lip, drawn together as it falls, spreading where it lands."""
    path = np.asarray(path, float)
    u = np.linspace(0, 1, len(path))
    blood.add(kit.sweep(path, kit.ring_profile(width, depth, 8), 'blood', scale=1 - .35 * np.sin(np.pi * u)), 'blood')


def pointed(width, foot, spring, top):
    """A pointed arch's outline: straight sides up to `spring`, then two arcs, each centered across the opening, meeting
    at `top`."""
    rise = top - spring
    radius = (rise ** 2 + (width / 2) ** 2) / width
    t = np.linspace(0, np.arcsin(min(1.0, rise / radius)), 6)
    right = [(radius * np.cos(a) - radius + width / 2, spring + radius * np.sin(a)) for a in t[:-1]]
    return outline([(-width / 2, foot), (width / 2, foot), *right, (0, top), *[(-x, y) for x, y in right[::-1]]])


def bay(width, depth, corner):
    """Half an octagon standing out from the wall, as a floor section from behind the wall face to `depth`."""
    return outline([(-width, -.01), (width, -.01), (width, depth * .45), (corner, depth), (-corner, depth), (-width, depth * .45)])


def wall_fountain(liquid=False):
    """A gargoyle crouched on a corbel before a pointed niche, bleeding into a half-octagon basin at the wall's foot."""
    a, blood = Assembly(), Assembly()
    seat, level = 1.02, .52
    beast, mouth = gargoyle(.56, seat, .27)
    a.add(facade(pointed(1.9, 0, 1.75, 3.2), .16), 'gothic_rib')
    a.cut(facade(pointed(1.6, -.1, 1.75, 2.97), .2, .07), 'gothic')
    a.add(floor_plan(bay(1.0, 1.06, .56), .16, 0), 'gothic')
    a.add(floor_plan(bay(.92, .98, .52), .5, .1), 'gothic')
    a.add(floor_plan(bay(.98, 1.04, .55), .12, .56), 'gothic_rib')
    a.cut(floor_plan(bay(.76, .82, .43), .6, .3), 'gothic_dark')
    # The blood brims over a notch in the front of the rim.
    a.cut(block((.3, .3, .5), (0, level + .13, .95), .03), 'gothic')
    # The corbel stands in the basin and carries the beast out over it.
    a.add(block((.62, .9, .36), (0, .55, .17), .04), 'gothic')
    a.add(mf.Manifold.hull_points(np.array([(x, y, z) for x in (-.36, .36) for y, z in ((.78, 0), (.78, .3), (seat, 0), (seat, .62), (seat - .1, .62))],
                                           np.float32)), 'gothic')
    a.add(beast.trim_by_plane((0, 0, 1), 0), 'gothic_figure')
    if not liquid:
        return a.build(loose=True)
    blood.add(floor_plan(bay(.78, .84, .44), level - .28, .28), 'blood')
    pour(blood, [mouth + (0, .02, -.1), mouth + (0, 0, .02), mouth + (0, -.12, .07), mouth + (0, -.6, .06), (0, level - .05, mouth[2] + .05)], .14, .05)
    pour(blood, [(0, level - .03, .78), (0, level + .0, .98), (0, level - .05, 1.08), (0, .28, 1.11), (0, .005, 1.12)], .19, .05)
    return blood.build()


def octagon(profile):
    """A turned octagon with a flat side toward each axis; radii are measured to its sides."""
    return lathe([(r / np.cos(np.pi / 8), y) for r, y in profile], 8).rotate((0, 22.5, 0))


def great_fountain(liquid=False):
    """A low octagonal pool with spiked posts around two overflowing bowls, a gargoyle bleeding on top."""
    a, blood = Assembly(), Assembly()
    level, lower, upper, seat = .4, 1.24, 2.02, 2.1
    a.add(octagon([(1.93, 0), (1.93, .14), (1.84, .18), (1.84, .5)]), 'gothic')
    a.add(octagon([(1.9, .48), (1.9, .6)]), 'gothic_rib')
    a.cut(octagon([(1.58, .2), (1.58, .8)]), 'gothic_dark')
    for k in range(8):
        # Two blind arches in each side, and a spiked post at each corner.
        for x in (-.34, .34):
            a.cut(facade(pointed(.44, .2, .27, .47), .1, 1.79).translate((x, 0, 0)).rotate((0, 45 * k, 0)), 'gothic')
        theta = np.radians(45 * k + 22.5)
        at = np.array([np.sin(theta), 0, np.cos(theta)]) * 1.83
        a.add(block((.34, .78, .34), (0, .39, 0), .04).rotate((0, 45 * k + 22.5, 0)).translate(tuple(at)), 'gothic')
        spike = np.array([(x, .77, z) for x in (-.18, .18) for z in (-.18, .18)] + [(x, .84, z) for x in (-.18, .18) for z in (-.18, .18)]
                         + [(0, 1.14, 0)], np.float32)
        a.add(mf.Manifold.hull_points(spike).rotate((0, 45 * k + 22.5, 0)).translate(tuple(at)), 'gothic_rib')
    a.add(octagon([(.62, .15), (.62, .5), (.44, .6), (.4, .85), (.62, .95), (1.0, 1.08), (1.14, 1.2)]), 'gothic')
    a.add(octagon([(1.14, 1.19), (1.18, 1.21), (1.18, 1.32), (1.14, 1.34)]), 'gothic_rib')
    a.cut(octagon([(.8, 1.1), (1.0, 1.2), (1.0, 1.5)]), 'gothic_dark')
    a.add(octagon([(.36, 1.05), (.3, 1.4), (.28, 1.62), (.42, 1.74), (.66, 1.86), (.74, 1.96)]), 'gothic')
    a.add(octagon([(.74, 1.95), (.78, 1.97), (.78, 2.08), (.74, 2.1)]), 'gothic_rib')
    a.cut(octagon([(.5, 1.9), (.62, 1.98), (.62, 2.3)]), 'gothic_dark')
    # Spill notches: the lower bowl's face the four sides, the upper's lie between them.
    for k in range(4):
        a.cut(block((.26, .2, .4), (0, lower + .1, 1.1), .02).rotate((0, 90 * k, 0)), 'gothic')
        a.cut(block((.2, .2, .34), (0, upper + .1, .7), .02).rotate((0, 90 * k + 45, 0)), 'gothic')
    a.add(octagon([(.36, 1.88), (.3, seat - .06), (.36, seat), (.36, seat + .1)]), 'gothic')
    beast, mouth = gargoyle(.6, seat + .1, -.08)
    a.add(beast, 'gothic_figure')
    if not liquid:
        return a.build(loose=True)
    blood.add(octagon([(1.6, .19), (1.6, level)]), 'blood')
    blood.add(octagon([(.79, 1.09), (1.02, 1.2), (1.02, lower)]), 'blood')
    blood.add(octagon([(.49, 1.89), (.64, 1.98), (.64, upper)]), 'blood')
    pour(blood, [mouth + (0, .02, -.1), mouth + (0, 0, .02), mouth + (0, -.14, .07), mouth + (0, -.45, .06), (0, upper - .04, mouth[2] + .05)], .13, .05)
    for k in range(4):
        for turn, y, r, foot, width in ((90 * k, lower, 1.18, level, .17), (90 * k + 45, upper, .78, lower, .13)):
            c, s = np.cos(np.radians(turn)), np.sin(np.radians(turn))
            path = np.array([(0, y - .03, r - .22), (0, y + .0, r - .02), (0, y - .06, r + .07), (0, (y + foot) / 2, r + .1), (0, foot - .04, r + .11)])
            pour(blood, np.column_stack([path[:, 2] * s, path[:, 1], path[:, 2] * c]), width, .05)
    return blood.build()


def parapet():
    """One side of the bridge over a moat: a hump-backed wall 4 long on X, standing in the moat on the causeway's kerb
    (z 0 to .56) with the mouth of a pointed arch in its outer face, so the blood seems to run on underneath."""
    a = Assembly()
    foot, end, crown = -.42, .52, .86
    x = np.linspace(-1.76, 1.76, 13)

    def hump(low, high, reach):
        rise = low + (high - low) * np.cos(x / 1.76 * np.pi / 2)
        return outline([(-reach, foot), (reach, foot), *zip(x[::-1] * reach / 1.76, rise[::-1])])
    a.add(facade(hump(end, crown, 1.76), .4, .06), 'gothic')
    # The coping follows the hump, proud of both faces.
    a.add(facade(hump(end + .13, crown + .13, 1.8) - hump(end, crown, 1.8), .52, 0), 'gothic_rib')
    a.add(facade(pointed(1.9, foot, .0, .62), .1, .43), 'gothic_rib')
    a.cut(facade(pointed(1.6, foot - .1, .0, .5), .34, .24), 'gothic_dark')
    for side in (-1, 1):
        a.add(block((.5, 1.3, .56), (side * 1.75, foot + .65, .28), .04), 'gothic')
        a.add(block((.56, .1, .62), (side * 1.72, foot + 1.32, .28), .03), 'gothic_rib')
        spike = np.array([(side * 1.75 + u, foot + 1.36, .28 + v) for u in (-.2, .2) for v in (-.2, .2)] + [(side * 1.75, foot + 1.78, .28)], np.float32)
        a.add(mf.Manifold.hull_points(spike), 'gothic_rib')
    return a.build()


KINDS = {'blood_fountain_wall': wall_fountain, 'blood_fountain': great_fountain, 'moat_parapet': parapet}
