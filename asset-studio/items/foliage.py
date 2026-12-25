"""Floor plants: the jungle's ferns, leafy and broadleaf bushes, root tangles and mushroom clusters, and the
Cathedral's black roses.

The jungle's are the growth on its walls (`tiles/dressing.py`) come down to the floor: the recipes take the
walls' moss, fern and root colors with the tiles' gentle ramp, so a fern in a room matches the ferns at a
wall's foot. Built chunky like the rest of the set: few broad fronds and leaves with a folded midrib,
faceted moss cushions, thick tapered roots, fat mushrooms. Plants stand on y = 0 around the origin.
"""

import zlib

import numpy as np
import manifold3d as mf
from core import kit
from items.solid import Assembly, lathe
from items.furnishing_kit import ball, bend, block, outline, painted, part


def random(name):
    return np.random.default_rng(zlib.crc32(name.encode()))


def lump(r, center, radii, slot, points=16):
    """A faceted cushion of growth: the hull of jittered points on an ellipsoid, flat underneath, like the walls' moss."""
    d = r.normal(size=(points, 3))
    d /= np.linalg.norm(d, axis=1, keepdims=True)
    d[:, 1] = np.abs(d[:, 1]) * .9 - .25
    p = np.asarray(center) + d * np.asarray(radii) * r.uniform(.85, 1.1, (points, 1))
    return kit.hull(p, slot)


def blade(length, width, teeth=0, notch=.45):
    """A leaf outline along +X from the origin, widest past its middle: smooth, or with `teeth` leaflets a side."""
    t = np.linspace(0, 1, max(2 * teeth + 1, 13))
    half = width / 2 * np.sin(np.pi * t ** .8) ** .8
    if teeth:
        half = half * np.where(np.arange(len(t)) % 2, 1.0, notch)
    half[0] = width * .06
    top = np.column_stack([t * length, half])
    bottom = np.column_stack([t[1:-1] * length, -half[1:-1]])[::-1]
    return outline(np.vstack([top, [(length * 1.02, 0)], bottom]))


def leaf(r, length, width, yaw, root, rise=.6, droop=.15, fold=.3, teeth=0, thickness=.04):
    """A frond or leaf: `blade` thickened, folded along its midrib and arched from `root` (rising to `rise` of its
    length, its tip falling to `droop`), turned `yaw` degrees about Y from +X."""
    shape = mf.Manifold.extrude(blade(length, width, teeth), thickness).translate((0, 0, -thickness / 2))
    shape = shape.refine_to_length(length / 8)
    p0, p1, p2 = np.zeros(2), np.array([length * .32, length * rise]), np.array([length * .88, length * droop])

    def arch(v):
        v = np.array(v)
        t = np.clip(v[:, 0] / length, 0, 1.02)[:, None]
        point = (1 - t) ** 2 * p0 + 2 * (1 - t) * t * p1 + t ** 2 * p2
        tangent = 2 * (1 - t) * (p1 - p0) + 2 * t * (p2 - p1)
        tangent /= np.linalg.norm(tangent, axis=1, keepdims=True)
        normal = np.column_stack([-tangent[:, 1], tangent[:, 0]])
        # Thickness follows the arch's normal; the blade's halves lift away from the midrib.
        flat = point + normal * v[:, 2:3]
        # Across maps to -Z so the warp keeps the solid's handedness (outward faces stay outward).
        return np.column_stack([flat[:, 0], flat[:, 1] + np.abs(v[:, 1]) * fold, -v[:, 1]])
    shape = shape.warp_batch(arch)
    return shape.rotate((0, yaw, 0)).translate(tuple(root))


def fiddlehead(r, root, yaw, height, radius=.04):
    """A young fern frond still curled: a stalk rising into a tight spiral."""
    turns = np.linspace(0, 1.7 * np.pi, 9)
    curl = .11 * height
    path = [(0, 0, 0), (.02, height * .45, 0)] + [(.05 + curl * np.sin(a), height * .8 + curl * np.cos(a), 0) for a in turns]
    path = np.array(path) * [1, 1, 1]
    path = path @ kit.rotation((0, 1, 0), yaw).T + np.asarray(root)
    return bend(path, np.linspace(radius, radius * .6, len(path)), 6)


def fern(fronds=9, size=1.0, curls=2, seed='fern'):
    """A fern clump: broad notched fronds arching out from a mossy crown, a few curled young fronds in the middle."""
    a, r = Assembly(), random(seed)
    a.add(lump(r, (0, .04, 0), (.3 * size, .2 * size, .3 * size), 'moss_dark'))
    for k in range(fronds):
        yaw = 360 * k / fronds + r.uniform(-14, 14)
        length = size * r.uniform(.85, 1.15)
        a.add(leaf(r, length, .3 * size, yaw, (0, .08 * size, 0), r.uniform(.5, .75), r.uniform(.05, .22), .28, teeth=7),
              'fern' if k % 2 else 'fern_dark')
    for k in range(curls):
        a.add(fiddlehead(r, (r.uniform(-.06, .06), .1, r.uniform(-.06, .06)), 120 * k + r.uniform(0, 60), .55 * size), 'fern')
    return a.build()


def bush(lobes=7, size=1.0, leaves=8, seed='bush'):
    """A round leafy shrub: faceted cushions of foliage heaped on a dome, broad leaves poking out between them."""
    a, r = Assembly(), random(seed)
    tones = ['moss', 'moss_dark', 'moss_light']
    centers = []
    for k in range(lobes):
        # A ring of lobes resting on the floor around one heaped on top; lumps reach a quarter of their height below center.
        angle = 2 * np.pi * k / (lobes - 1) + r.uniform(-.3, .3)
        ring = .45 * size if k < lobes - 1 else 0
        radius = r.uniform(.36, .44) * size * (1.15 if not ring else 1)
        center = (np.cos(angle) * ring, (.1 if ring else .42) * size, np.sin(angle) * ring)
        a.add(lump(r, center, (radius, radius * 1.25, radius), tones[k % 3], 18))
        centers.append((np.array(center), radius))
    for k in range(leaves):
        center, radius = centers[k % len(centers)]
        yaw = r.uniform(0, 360)
        out = np.array([np.cos(np.radians(-yaw)), 0, np.sin(np.radians(-yaw))])
        root = center + out * radius * .5 + (0, radius * r.uniform(.15, .35), 0)
        a.add(leaf(r, .55 * size, .3 * size, yaw, root, r.uniform(.2, .45), r.uniform(-.1, .1), .18), 'fern' if k % 2 else 'moss_light')
    return a.build()


def broadleaf(leaves=6, size=1.0, seed='broadleaf'):
    """A jungle broadleaf: big rounded leaves on long stalks, rising from a mossy crown and bowing outward."""
    a, r = Assembly(), random(seed)
    a.add(lump(r, (0, .04, 0), (.28 * size, .18 * size, .28 * size), 'moss_dark'))
    for k in range(leaves):
        yaw = 360 * k / leaves + r.uniform(-18, 18)
        reach, height = r.uniform(.25, .5) * size, r.uniform(.55, 1.0) * size
        heading = kit.rotation((0, 1, 0), yaw) @ np.array([1.0, 0, 0])
        stalk = np.array([(0, .06, 0), heading * reach * .3 + (0, height * .6, 0), heading * reach + (0, height, 0)])
        a.add(bend(stalk, [.05, .04, .035], 6), 'fern_dark')
        a.add(leaf(r, .8 * size, .48 * size, yaw, stalk[-1] - heading * .04, .22, -.32, .22), 'fern' if k % 2 else 'fern_dark')
    return a.build()


def root(r, start, heading, length, radius, humps=1):
    """A thick root snaking out from `start` along `heading`: half buried, arching clear of the floor `humps`
    times, tapering as it dives back under."""
    t = np.linspace(0, 1, 11)
    side = np.cross(heading, (0, 1, 0))
    sway = np.sin(t * np.pi * r.uniform(1.2, 2.2) + r.uniform(0, np.pi)) * r.uniform(.05, .1) * length
    arch = np.abs(np.sin(np.pi * humps * t)) * r.uniform(.12, .2) * (1 - .5 * t)
    path = np.asarray(start) + np.outer(t, heading) * length + np.outer(sway - sway[0], side)
    path[:, 1] = start[1] * (1 - t) ** 2 + arch - radius * .6 * t
    return bend(path, radius * (1 - .62 * t), 7)


def roots(count=5, size=1.0, seed='roots', knot=True):
    """Thick roots breaking out of the floor: radiating from a gnarled knot, or (`knot` off) long roots snaking
    across the floor side by side. Moss sits in their crooks; everything below the floor is cut away."""
    a, r = Assembly(), random(seed)
    if knot:
        a.add(lump(r, (0, .02, 0), (.5 * size, .62 * size, .5 * size), 'root', 22))
    for k in range(count):
        if knot:
            heading = kit.rotation((0, 1, 0), 360 * k / count + r.uniform(-20, 20)) @ np.array([1.0, 0, 0])
            start, length, humps = heading * .25 * size + (0, .22 * size, 0), r.uniform(.95, 1.3) * size, 1
        else:
            heading = kit.rotation((0, 1, 0), r.uniform(-12, 12)) @ np.array([1.0, 0, 0])
            offset = (k - (count - 1) / 2) * .55 + r.uniform(-.1, .1)
            start, length, humps = heading * -1.2 * size + np.cross(heading, (0, 1, 0)) * offset * size + (0, -.04, 0), \
                r.uniform(2.1, 2.5) * size, 2
        a.join(a.label(root(r, start, heading, length, .17 * size if knot else .15 * size, humps), 'root'))
        # A rootlet forks off a third of the way along.
        fork = kit.rotation((0, 1, 0), r.choice([-1, 1]) * r.uniform(30, 50)) @ heading
        a.join(a.label(root(r, np.asarray(start) + heading * length * .3 + (0, .02, 0), fork, length * .4, .08 * size), 'root'))
    spots = [(0, .36, 0)] if knot else []
    spots += [(r.uniform(-.8, .8), .1, r.uniform(-.5, .5)) for _ in range(3 - len(spots))]
    for k, spot in enumerate(spots):
        a.add(lump(r, np.asarray(spot) * size, (.22 * size, .12 * size, .22 * size), ['moss', 'moss_light', 'moss_dark'][k]))
    a.cut(block((8, 2, 8), (0, -1.02, 0), 0), 'root')
    return a.build(loose=not knot)


# Cap profiles as (radius, rise) in cap radii: a fat dome, a broad flat cap, a tall bell.
CAPS = {'dome': [(.3, 0), (.98, .08), (1, .2), (.8, .5), (.42, .7), (.01, .76)],
        'flat': [(.3, 0), (1, .06), (.98, .18), (.62, .3), (.01, .34)],
        'bell': [(.3, 0), (.86, .05), (.8, .4), (.46, .9), (.01, 1.15)]}


def mushroom(a, r, x, z, height, cap, spots=0, lean=0.0, turn=0.0, shape='dome'):
    """One chunky mushroom: a swollen stem under a fat cap with dark gills beneath and raised warts on top."""
    m = part(a)
    stem = cap * .4
    m.add(lathe([(stem * 1.25, 0), (stem * 1.15, height * .25), (stem, height * .7), (stem * .9, height + cap * .1)], 10), 'stem')
    dome = lathe([(cap * radius, height + cap * rise) for radius, rise in CAPS[shape]], 14)
    m.add(painted(dome, 'cap', lambda c, n: [(n[:, 1] < -.4, 'gill')]))
    for k in range(spots):
        angle, rise = 2 * np.pi * k / spots + r.uniform(-.4, .4), r.uniform(.25, .6)
        radial = cap * (.95 - .5 * rise)
        point = (np.cos(angle) * radial, height + cap * (.2 + .55 * rise), np.sin(angle) * radial)
        m.add(ball(point, (cap * .14, cap * .07, cap * .14), 6), 'spot')
    a.join(m.build_solid().rotate((0, 0, lean)).rotate((0, turn, 0)).translate((x, 0, z)))


def mushrooms(spec, spots=0, seed='mushrooms', shape='dome'):
    """A cluster of mushrooms of different sizes, leaning apart, on a cushion of moss. `spec` lists (x, z, height,
    cap radius) per mushroom; `shape` names their cap profile in `CAPS`."""
    a, r = Assembly(), random(seed)
    extent = max(max(abs(x), abs(z)) + cap * .6 for x, z, _, cap in spec)
    a.add(lump(r, (0, 0, 0), (max(.55, extent), .16, max(.45, extent * .85)), 'moss_dark', 18))
    for x, z, height, cap in spec:
        lean = np.degrees(np.arctan2(np.hypot(x, z), 1.5)) * .6
        mushroom(a, r, x, z, height, cap, spots, -lean, np.degrees(np.arctan2(-z, x)), shape)
    return a.build()


def shelf_fungus(shelves=((-.62, 1.1, .5), (.1, 1.5, .62), (.6, 1.14, .4), (-.36, 2.0, .46), (.5, 2.24, .5), (-.02, 2.72, .32)), seed='shelf_fungus'):
    """Bracket fungi growing up a wall like steps, flat against z = 0: `shelves` lists (x, y, reach) per bracket."""
    a, r = Assembly(), random(seed)
    for x, y, reach in shelves:
        bracket = lathe([(.3 * reach, -.34 * reach), (.98 * reach, -.06), (reach * 1.04, .02), (reach * .9, .1), (.01, .2)], 16)
        bracket = painted(bracket, 'cap', lambda c, n: [(n[:, 1] < -.3, 'gill'), ((n[:, 1] > .3) & (np.hypot(c[:, 0], c[:, 2]) > reach * .88), 'stem')])
        a.join(a.label(bracket, None).scale((1.15, 1, 1)).rotate((r.uniform(4, 9), 0, r.uniform(-5, 5))).translate((x, y, .02)))
        a.add(lump(r, (x, y - .1, .02), (reach * .6, .2, .12), 'moss_dark'))
    a.add(lump(r, (0, 1.75, 0), (.62, 1.2, .1), 'moss_dark', 24))
    for at, radii, slot in (((.55, 1.4, 0), (.6, .75, .1), 'moss'), ((-.55, 1.35, 0), (.6, .75, .1), 'moss_dark'), ((0, 2.5, 0), (.42, .6, .1), 'moss')):
        a.add(lump(r, at, radii, slot, 20))
    return part(a).join(a.build_solid().trim_by_plane((0, 0, 1), 0)).build()


def puffballs(seed='puffballs'):
    """A cluster of round puffballs, the largest as big as the hero's head and shoulders, on a cushion of moss."""
    a, r = Assembly(), random(seed)
    a.add(lump(r, (0, 0, 0), (.95, .16, .8), 'moss_dark', 18))
    for x, z, size in ((-.2, -.1, .52), (.46, .1, .36), (-.12, .52, .26), (.3, -.46, .24), (-.72, .24, .22), (.66, .52, .16)):
        a.add(ball((x, size * .74, z), (size, size * .86, size), 16), 'stem')
        a.add(ball((x, size * 1.54, z), (size * .24, size * .1, size * .24), 10), 'gill')
        for k in range(5):
            t = 2 * np.pi * k / 5 + r.uniform(-.3, .3)
            a.add(ball((x + np.cos(t) * size * .68, size * 1.24, z + np.sin(t) * size * .68), (size * .1, size * .07, size * .1), 6), 'spot')
    a.cut(block((6, 2, 6), (0, -1.0, 0), 0), 'moss_dark')
    return a.build()


def rose(a, center, facing, size):
    """An open rose: two rings of cupped petals around a bud, turned toward `facing`."""
    flower = [(ball((0, .3, 0), (.4, .5, .4), 6))]
    for count, reach, lift, lean, turn in ((5, .62, .12, 38, 0), (4, .4, .3, 18, 40)):
        for k in range(count):
            petal = mf.Manifold.hull_points(np.array([(-.2, -.45, 0), (.2, -.45, 0), (-.48, .1, 0), (.48, .1, 0), (-.26, .5, .06), (.26, .5, .06),
                                                      (0, -.1, .2), (0, -.3, -.55)], np.float32)).rotate((lean, 0, 0)).translate((0, lift, reach))
            flower.append(petal.rotate((0, 360 * k / count + turn, 0)))
    up = np.asarray(facing, float) / np.linalg.norm(facing)
    tilt = np.degrees(np.arccos(np.clip(up[1], -1, 1)))
    yaw = np.degrees(np.arctan2(up[0], up[2]))
    for petal in flower:
        a.add(petal.scale((size,) * 3).rotate((tilt, 0, 0)).rotate((0, yaw, 0)).translate(tuple(center)), 'rose')


def rose_bush(canes=9, roses=6, size=1.0, seed='rose_bush'):
    """A black rose bush: arching canes with stout thorns over a low heap of near-black leaves, red roses at their tips."""
    a, r = Assembly(), random(seed)
    for k in range(4):
        angle = 2 * np.pi * k / 4 + r.uniform(-.3, .3)
        a.add(lump(r, (np.cos(angle) * .24 * size, .08 * size, np.sin(angle) * .24 * size), (.3 * size, .3 * size, .3 * size), 'thorn_leaf', 16))
    for k in range(canes):
        yaw = 2 * np.pi * k / canes + r.uniform(-.25, .25)
        out, height = r.uniform(.42, .72) * size, r.uniform(.62, 1.02) * size
        heading = np.array([np.cos(yaw), 0, np.sin(yaw)])
        t = np.linspace(0, 1, 6)[:, None]
        path = heading * out * t ** 1.5 + np.array([0, 1, 0]) * height * np.sin(t * np.pi * .6) / np.sin(np.pi * .5)
        side = np.cross(heading, (0, 1, 0))
        path += side * np.sin(t * 5 + r.uniform(0, 6)) * .035 * size
        path[0, 1] = 0
        a.add(bend(path, np.linspace(.055, .025, 6) * size, 5), 'thorn')
        for i in range(1, 5):
            around = r.uniform(0, 2 * np.pi)
            tangent = path[i + 1] - path[i - 1]
            tangent /= np.linalg.norm(tangent)
            away = np.cos(around) * side + np.sin(around) * np.cross(tangent, side)
            foot = [path[i] + v * .035 * size for v in (tangent, -tangent, np.cross(away, tangent), -np.cross(away, tangent))]
            a.add(kit.hull(np.array([*foot, path[i] + (away * .15 + tangent * .03) * size]), 'thorn'), 'thorn')
        for i in (2, 4):
            blade_yaw = yaw + r.choice([-1, 1]) * r.uniform(.6, 1.4)
            along = np.array([np.cos(blade_yaw), .25, np.sin(blade_yaw)]) * .28 * size
            across = np.array([-np.sin(blade_yaw), 0, np.cos(blade_yaw)]) * .1 * size
            lift = np.array([0, .035, 0]) * size
            a.add(kit.hull(np.array([path[i], path[i] + along, path[i] + along * .5 + across + lift, path[i] + along * .5 - across + lift,
                                     path[i] + along * .5 - lift]), 'thorn_leaf'), 'thorn_leaf')
        if k < roses:
            tip = path[-1] - path[-2]
            rose(a, path[-1], tip / np.linalg.norm(tip) + (0, 1.1, 0), r.uniform(.15, .19) * size)
    a.cut(block((4, 1, 4), (0, -.5, 0), 0), 'thorn')
    return a.build()


KINDS = {'rose_bush': rose_bush, 'fern': fern, 'bush': bush, 'broadleaf': broadleaf, 'roots': roots, 'mushrooms': mushrooms,
         'shelf_fungus': shelf_fungus, 'puffballs': puffballs}
