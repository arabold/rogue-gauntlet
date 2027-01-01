"""Chunky construction vocabulary for room furnishings, matching the dungeon art pack.

Everything is chunky. Boards are thick with broad chamfers, laid side by side so the
chamfers read as grooves; posts are square; stone is stacked from beveled blocks; rivets,
candles and heads are oversized. Boards and blocks vary a little in size and angle and lose
the odd corner to a chip, so a piece looks hand-made rather than machined. Each design
passes its own seeded generator, which keeps builds reproducible.

Placement frames: a `frame` is (turn degrees about x, y, z; origin) applied after a part is
placed in its local coordinates, so whole panels and racks can be tilted or turned.
"""

import zlib

import numpy as np
import manifold3d as mf
from core import kit
from items import forge
from items.solid import Assembly, box, lathe, loop, tube, welded


def random(name):
    """Each design's own reproducible generator."""
    return np.random.default_rng(zlib.crc32(name.encode()))


def solid(piece):
    """A closed kit piece as a manifold, so it can be turned and cut like the other primitives."""
    p, f = welded(piece.verts, piece.faces)
    return mf.Manifold(mf.Mesh(np.asarray(p, np.float32), np.asarray(f, np.uint32)))


def loft(sections):
    """A solid through rows of matching section loops, capped at both ends."""
    return solid(forge.loft(np.asarray(sections, float), 'loft'))


def chamfer(size):
    """The pack's broad bevel: about a quarter of the thinnest side, never sharp, never mushy."""
    return float(min(.05, .26 * min(size)))


def block(size, center=(0, 0, 0), bevel=None):
    return solid(box(size, center, chamfer(size) if bevel is None else bevel))


def cushion(size, center=(0, 0, 0), roundness=.35):
    """A soft, rounded box: mattresses, pillows, blankets, sacks."""
    return solid(kit.rounded_box(size, 'base', center, roundness, 14, 9))


def post(radius, y0, y1, x=0, z=0, sides=10, top=None):
    """Turned upright (or frustum with `top`) on the Y axis at x, z."""
    return lathe([(radius, y0), (radius if top is None else top, y1)], sides).translate((x, 0, z))


def rod(a, b, radius, sides=8):
    return solid(tube(a, b, radius, sides))


def ball(center, radii, n=12):
    return mf.Manifold.sphere(1, n).scale(radii).translate(center)


def bend(path, radii, sides=7):
    """A tapered bar, limb or handle swept through `path`, one radius per point."""
    return solid(kit.sweep(path, kit.ring_profile(1, 1, sides), 'base', scale=radii))


def framed(shape, frame):
    """Apply a frame (turn, origin), or a list of frames in order, to a placed part."""
    if frame is None:
        return shape
    for turn, origin in (frame if isinstance(frame, list) else [frame]):
        shape = shape.rotate(tuple(turn)).translate(tuple(origin))
    return shape


CRACKS = {'wood': 'wood_dark', 'wood_dark': 'wood_dark', 'bark': 'wood_dark'}


def board(a, rng, size, center, slot='wood', frame=None, chips=1, wobble=.7, chip_slot='wood_light', wear=True):
    """One board, beam or stone: chamfered and a little uneven, aged with chipped corners, small notches bitten out of
    its long edges and now and then, in wood, a crack grooved along its face. Wear shows fresh material (`chip_slot`) in the
    notches and a dark line in the cracks."""
    size = np.asarray(size, float) * (1 + rng.uniform(-.02, .02, 3))
    shape = a.label(block(size), slot)
    along = int(np.argmax(size))
    thin = int(np.argmin(size))
    face = 1 if along != 1 else (2 if thin != 2 else 0)
    for _ in range(chips):
        if rng.random() > .6:
            continue
        corner = np.where(rng.random(3) < .5, -1.0, 1.0) * size / 2
        if along != 1:
            corner[1] = size[1] / 2
        c = float(min(np.sort(size)[0] * rng.uniform(.55, .85), .16))
        chip = block((c, c, c), (0, 0, 0), c * .12).rotate(tuple(rng.uniform(20, 70, 3))).translate(tuple(corner))
        shape = shape - a.label(chip, chip_slot)
    if wear:
        across = [axis for axis in range(3) if axis not in (along, face)][0]
        for _ in range(int(rng.integers(1, 4)) if size[along] > .5 else int(rng.integers(0, 2))):
            # A small notch bitten out of a long edge on the visible face.
            point = np.zeros(3)
            point[along] = rng.uniform(-.42, .42) * size[along]
            point[face] = size[face] / 2
            point[across] = rng.choice((-1, 1)) * size[across] / 2
            n = float(min(np.sort(size)[0] * rng.uniform(.3, .5), .07))
            notch = block((n, n, n * rng.uniform(1.2, 2.4)), (0, 0, 0), n * .1)
            notch = notch.rotate((45, 0, 0) if along == 2 else (0, 0, 45) if along == 1 else (0, 45, 0))
            notch = notch.rotate(tuple(rng.uniform(-15, 15, 3))).translate(tuple(point))
            shape = shape - a.label(notch, chip_slot)
        if size[along] > .6 and rng.random() < .55:
            # A crack along the grain, short of both ends.
            length = rng.uniform(.25, .55) * size[along]
            groove = np.full(3, .018)
            groove[along] = length
            groove[face] = .05
            point = np.zeros(3)
            point[along] = rng.uniform(-.5, .5) * (size[along] - length)
            point[face] = size[face] / 2
            point[across] = rng.uniform(-.3, .3) * size[across]
            # Wood splits along its grain; on stone the same slit would read as a drawn line.
            if not slot.startswith(('stone', 'marble', 'rock')):
                shape = shape - a.label(block(tuple(groove), tuple(point), .004), CRACKS.get(slot, chip_slot))
    shape = shape.rotate(tuple(rng.uniform(-wobble, wobble, 3))).translate(tuple(center))
    a.join(framed(shape, frame))


def planks(a, rng, length, width, thickness, frame, count=None, slot='wood', chips=1, y=0.0):
    """Parallel boards along local X, laid across local Z, `thickness` along Y: tops, seats, shelves, backs."""
    count = count or max(2, int(round(width / .3)))
    edges = np.cumsum(np.r_[0, rng.uniform(.85, 1.15, count)])
    edges = edges / edges[-1] * width - width / 2
    for z0, z1 in zip(edges[:-1], edges[1:]):
        shift = rng.uniform(-.03, .03) * length
        board(a, rng, (length * rng.uniform(.97, 1.0), thickness, z1 - z0 + .006), (shift * .2, y, (z0 + z1) / 2),
              slot, frame, chips, .5)


def strut(a, rng, start, end, width, slot='wood', chips=1):
    """A square timber from `start` to `end`: braces, stringers, rafters."""
    start, end = np.asarray(start, float), np.asarray(end, float)
    d = end - start
    pitch = np.degrees(np.arctan2(d[1], np.hypot(d[0], d[2])))
    yaw = np.degrees(np.arctan2(-d[2], d[0]))
    board(a, rng, (float(np.linalg.norm(d)), width, width), (0, 0, 0), slot,
          [((0, 0, pitch), (0, 0, 0)), ((0, yaw, 0), tuple((start + end) / 2))], chips, .3)


def square_post(a, rng, size, y0, y1, x=0, z=0, slot='wood', cap=None, frame=None):
    """A square timber post, optionally capped with a wider block."""
    # Posts sink a little into what they stand on so the joint stays one solid.
    y0 -= .02
    board(a, rng, (size, y1 - y0, size), (x, (y0 + y1) / 2, z), slot, frame, 1, .4)
    if cap:
        board(a, rng, (size + cap, cap * 1.4, size + cap), (x, y1, z), slot, frame, 1, .4)


def stones(a, rng, x0, x1, y0, y1, depth, z=0.0, rows=1, slot='stone', frame=None, span=(.5, .85), chips=1):
    """Courses of beveled stone blocks filling a box; joints stagger from row to row."""
    heights = np.linspace(y0, y1, rows + 1)
    for row, (b, t) in enumerate(zip(heights[:-1], heights[1:])):
        widths, total = [], x1 - x0
        start = rng.uniform(*span) * (.5 if row % 2 else 1)
        widths.append(min(start, total))
        while sum(widths) < total - 1e-6:
            widths.append(min(rng.uniform(*span), total - sum(widths)))
        if len(widths) > 1 and widths[-1] < span[0] * .45:
            widths[-2] += widths.pop()
        x = x0
        for w in widths:
            d = depth + rng.uniform(-.02, .03)
            board(a, rng, (w + .006, t - b + .006, d), (x + w / 2, (b + t) / 2, z + rng.uniform(-.012, .012)),
                  slot, frame, chips, .6, slot + '_dark' if not slot.endswith('_dark') else slot)
            x += w


def crack_path(rng, start, heading, length, bends=4, wander=30.0):
    """Points of a jagged crack on a face (x across, y up): from `start` along `heading` degrees, kinking at random."""
    points, angle = [np.asarray(start, float)], np.radians(heading)
    for _ in range(bends):
        angle += np.radians(rng.uniform(-wander, wander))
        points.append(points[-1] + length / bends * rng.uniform(.7, 1.3) * np.array([np.cos(angle), np.sin(angle)]))
    return points


def chisel(start, end, width, z=0.0, depth=None):
    """A V-shaped groove between two points on a face at z (x across, y up), to `cut`: its two slopes take the light
    differently, so a carved line reads without a dark color. Shallow, since steep slopes under the game's overhead light
    go as dark as paint. Turn it onto other faces like any part."""
    start, end = np.asarray(start, float), np.asarray(end, float)
    along = (end - start) / np.hypot(*(end - start))
    across = np.array([-along[1], along[0]])
    depth = depth or width * .42
    over = .03
    half = width / 2 * (1 + over / depth)
    points = [(*(p + along * s * half + across * t * half), z + over) for p, s in ((start, -1), (end, 1)) for t in (-1, 1)]
    points += [(*start, z - depth), (*end, z - depth)]
    return mf.Manifold.hull_points(np.asarray(points, np.float64))


def on_top(shape):
    """A cut drawn on a face (x across, y up, z out) laid onto a top: x stays, up runs toward -Z and out becomes up."""
    return shape.rotate((-90, 0, 0))


def crack(points, z=0.0, width=.08, depth=.034):
    """A chiseled groove along a polyline drawn on a face at z (x across, y up), narrowing toward its end, to `cut`
    from stone. Turn the result onto other faces like any part."""
    grooves = []
    for i, (p, q) in enumerate(zip(points[:-1], points[1:])):
        taper = 1 - .5 * i / max(1, len(points) - 2)
        grooves.append(chisel(p, q, width * taper, z, depth * taper))
    return mf.Manifold.batch_boolean(grooves, mf.OpType.Add)


def rivet(center, radius=.045, facing=(0, 0, 1)):
    """A domed rivet head, flattened against the surface it faces."""
    f = np.asarray(facing, float)
    scale = np.where(np.abs(f) > .5, .55, 1.0) * radius
    return ball(tuple(center), tuple(scale), 8)


def flame(x, y, z, radius):
    s = max(radius, .09)
    return lathe([(s * .42, y), (s * .7, y + s * .55), (s * .5, y + s * 1.35), (s * .03, y + s * 2.3)], 8).translate((x, 0, z))


def candle(a, tips, x, z, y, height, radius, drips=2, seed=0):
    """A chunky pillar candle: flared foot, slumped rim, fat wax runs and a thick wick. Its flame joins `tips`."""
    a.add(lathe([(radius * 1.16, y), (radius * 1.04, y + .05), (radius, y + .1), (radius, y + height - .06),
                 (radius * 1.04, y + height - .025), (radius * .82, y + height)], 10).translate((x, 0, z)), 'wax')
    for i in range(drips):
        t = seed * 2.4 + i * 2.3
        length = radius * (1.1 + .5 * (i % 2))
        a.add(ball((x + np.cos(t) * radius * .93, y + height - .04 - length * .55, z + np.sin(t) * radius * .93),
                   (radius * .3, length * .55, radius * .3), 7), 'wax')
    a.add(post(radius * .16, y + height - .03, y + height + .08, x, z, 5), 'wick')
    if tips is not None:
        tips.append(flame(x, y + height + .055, z, radius))


def lit(a, tips, flames, loose=False):
    """The model, or with `flames` only its flame tips, each a separate body."""
    if not flames:
        return a.build(loose=loose)
    meshes = [tip.to_mesh() for tip in tips]
    return kit.Piece.merge(*[kit.Piece(np.asarray(m.vert_properties[:, :3], float), np.asarray(m.tri_verts), 'flame')
                             for m in meshes])


# ---------------------------------------------------------------------------- outlines and placement

def outline(points):
    pts = np.asarray(points, float)
    if np.sum(pts[:, 0] * np.roll(pts[:, 1], -1) - pts[:, 1] * np.roll(pts[:, 0], -1)) < 0:
        pts = pts[::-1]
    return mf.CrossSection([pts])


def arched(width, spring, lift=0.0, sides=10):
    """A round arch's outline standing on y = `lift`: straight to `spring`, then a half circle."""
    r = width / 2
    return outline([(-r, lift), (r, lift)] + [(np.cos(t) * r, spring + np.sin(t) * r) for t in np.linspace(0, np.pi, sides + 1)])


def lancet(width, spring, rise, lift=0.0, count=6):
    """A pointed arch's outline standing on y = `lift`: straight to `spring`, then two arcs meeting `rise` higher."""
    right = [(width / 2 * (1 - s ** 1.7), spring + rise * s) for s in np.linspace(0, 1, count)]
    return outline([(-width / 2, lift), (width / 2, lift)] + right + [(-x, y) for x, y in right[-2::-1]])


def rect(width, height, center=(0, 0)):
    w, h = width / 2, height / 2
    return outline([(center[0] - w, center[1] - h), (center[0] + w, center[1] - h),
                    (center[0] + w, center[1] + h), (center[0] - w, center[1] + h)])


def star(points, outer, inner, center=(0, 0), turn=np.pi / 2):
    angles = turn + np.arange(points * 2) * np.pi / points
    radii = np.where(np.arange(points * 2) % 2, inner, outer)
    return outline(np.column_stack([center[0] + np.cos(angles) * radii, center[1] + np.sin(angles) * radii]))


def disc(radius, center=(0, 0), sides=20):
    t = np.linspace(0, 2 * np.pi, sides, endpoint=False)
    return outline(np.column_stack([center[0] + np.cos(t) * radius, center[1] + np.sin(t) * radius]))


def facade(section, thickness, z=0.0):
    """Extrude a section drawn in wall coordinates (x across, y up) forward from z."""
    return mf.Manifold.extrude(section, thickness).translate((0, 0, z))


def floor_plan(section, thickness, y=0.0):
    """Extrude a section drawn in floor coordinates (x, z) upward from y."""
    # Extrusion runs along +Z; turning 90 about X lays it down with section y along world z.
    return mf.Manifold.extrude(section, thickness).rotate((90, 0, 0)).translate((0, y + thickness, 0))


def jag(y, width=2.0, depth=2.0, above=True, amplitude=.07, teeth=5):
    """A jagged break: the solid above (or below) an irregular zigzag at height y, spanning x and z."""
    xs = np.linspace(-width / 2, width / 2, teeth * 2 + 1)
    edge = [(x + .04 * np.sin(i * 2.7), y + (amplitude if i % 2 else -amplitude) * (1 - .45 * (i % 3)) + .05 * np.sin(i * 1.3))
            for i, x in enumerate(xs)]
    cap = y + 4 if above else y - 4
    return facade(outline(edge + [(width / 2, cap), (-width / 2, cap)]), depth, -depth / 2)


def painted(shape, base, rule):
    """Color a solid's faces by `rule(centers, normals)`, a list of (mask, slot) pairs; later pairs win."""
    mesh = shape.to_mesh()
    result = kit.Piece(np.asarray(mesh.vert_properties[:, :3], float), np.asarray(mesh.tri_verts), base)
    tri = result.verts[result.faces]
    normals = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
    normals /= np.maximum(np.linalg.norm(normals, axis=1, keepdims=True), 1e-12)
    for mask, slot in rule(tri.mean(1), normals):
        result.slots[mask] = slot
    return result


def bands(shape, base, ranges):
    """Paint horizontal bands: `ranges` of (y0, y1, slot). Keep profile points on the band edges."""
    return painted(shape, base, lambda c, n: [((c[:, 1] >= y0) & (c[:, 1] < y1), slot) for y0, y1, slot in ranges])


def turned(piece, degrees, axis='y'):
    """A built piece turned about the origin, for loose parts lying on the floor."""
    rotation = kit.rotation({'x': (1, 0, 0), 'y': (0, 1, 0), 'z': (0, 0, 1)}[axis], degrees)
    return kit.Piece(piece.verts @ rotation.T, piece.faces, piece.slots)


def moved(piece, offset):
    return kit.Piece(piece.verts + np.asarray(offset, float), piece.faces, piece.slots)


def grounded(piece, x=None, z=None):
    """Stand a loose piece on the floor, optionally centered at x, z."""
    lo, hi = piece.verts.min(0), piece.verts.max(0)
    dx = 0 if x is None else x - (lo[0] + hi[0]) / 2
    dz = 0 if z is None else z - (lo[2] + hi[2]) / 2
    return moved(piece, (dx, -lo[1], dz))


def ring(inner, outer, y0, y1, sides=12):
    """A flat band around the Y axis: hoops, rims, belts, tree rings."""
    section = mf.CrossSection([np.array([(inner, y0), (outer, y0), (outer, y1), (inner, y1)], float)])
    return mf.Manifold.revolve(section, sides).rotate((-90, 0, 0))


def chain(a, x, top, links, z=.14, size=1.0):
    """Hanging chain links in alternating planes, overlapping so the solid stays one piece. Returns the last link's center."""
    step = .15 * size
    for i in range(links):
        link = loop((0, 0, 0), (.065 * size, .105 * size), .034 * size, 10)
        if i % 2:
            link = link.rotate((0, 90, 0))
        a.add(link.translate((x, top - step * i, z)), 'iron')
    return top - step * (links - 1)


def torus(radius, thickness, y=0.0, sides=20, ring_sides=8):
    """A rounded rim around the Y axis: cauldron and bowl lips, hoops."""
    t = np.linspace(0, 2 * np.pi, ring_sides, endpoint=False)
    section = mf.CrossSection([np.column_stack([radius + np.cos(t) * thickness, y + np.sin(t) * thickness])])
    return mf.Manifold.revolve(section, sides).rotate((-90, 0, 0))


def log(a, rng, length, radius, frame=None, stub=False):
    """A chunky log standing on local Y from 0 to `length`: pale ringed end grain inside a rim of chunky,
    uneven bark strips, some chipped, their ends staggered past the cut faces."""
    core = a.label(painted(post(radius * .86, 0, length, sides=12), 'bark', lambda c, n: [(np.abs(n[:, 1]) > .8, 'endgrain')]), None)
    for r in (radius * .3, radius * .58):
        for y in (0, length):
            core = core - a.label(ring(r, r + .025, y - .015, y + .015, 12), 'wood_light')
    a.join(framed(core, frame))
    count = max(7, int(round(2 * np.pi * radius / .2)))
    for k in range(count):
        angle = 360 * k / count + rng.uniform(-6, 6)
        thick = rng.uniform(.07, .12) * min(1, radius / .4 + .3)
        width = 2 * np.pi * radius / count * 1.18
        extra = rng.uniform(0, .07)
        strip = (width, length + extra, thick)
        center = (0, length / 2 + rng.uniform(-.035, .035) * (extra > .03), radius * .86 + thick / 2 - .03)
        board(a, rng, strip, center, 'bark', [((0, angle, 0), (0, 0, 0))] + ([] if frame is None else (frame if isinstance(frame, list) else [frame])),
              chips=1, wobble=.8, chip_slot='wood_light')
    if stub:
        twig = [((0, 0, -70), (0, length * .55, 0)), ((0, rng.uniform(0, 360), 0), (0, 0, 0))]
        twig_core = framed(post(.07, radius * .8, radius * 1.35, sides=7, top=.05), twig)
        a.join(framed(a.label(twig_core, 'bark'), frame))
        leaf = framed(ball((0, radius * 1.32, .07), (.06, .025, .12), 6), twig)
        a.join(framed(a.label(leaf, 'leaf'), frame))


# ---------------------------------------------------------------------------- remains

def bone(a, start, end, radius=.07, knob=6):
    """A long bone with two knobs at each end; litter that lies about in numbers takes coarser ones with `knob=4`."""
    start, end = np.asarray(start, float), np.asarray(end, float)
    a.add(rod(tuple(start), tuple(end), radius, 6), 'bone')
    side = np.cross(end - start, (0, 1, 0))
    side = side / max(np.linalg.norm(side), 1e-6) * radius * .9
    for p in (start, end):
        for s in (-1, 1):
            a.add(ball(tuple(p + s * side), (radius * 1.35,) * 3, knob), 'bone')


def skull(a, x, z, turn, y=0.0, slot='bone', socket='socket', tilt=0.0, size=1.0):
    """A chunky skull with real eye sockets, added to `a` as one solid; `slot` carves it in stone instead."""
    head = part(a)
    head.add(ball((0, .24, 0), (.24, .21, .26), 10), slot)
    head.add(block((.28, .12, .16), (0, .1, .14), .04), slot)
    for s in (-1, 1):
        head.cut(ball((s * .09, .24, .22), (.065, .07, .07), 7), socket)
    head.cut(block((.06, .06, .08), (0, .16, .25), .015), socket)
    a.join(head.build_solid().scale((size,) * 3).rotate((tilt, turn, 0)).translate((x, y, z)))


# ---------------------------------------------------------------------------- goods and fittings shared by set pieces

def sweep(points, radii, count=16, sides=10):
    """A round bar along a smoothed path, its thickness eased through `radii`."""
    radii = np.interp(np.linspace(0, 1, count), np.linspace(0, 1, len(radii)), radii)
    return bend(kit.spline(points, count - 1), list(radii), sides)


def hoop(a, radius, y, height, count=8, slot='band', sides=10, thickness=.07, x=0, z=0, frame=None):
    """An iron hoop around an upright of `radius`, studded with `count` rivets."""
    a.add(framed(ring(radius - .06, radius + thickness, y - height / 2, y + height / 2, sides).translate((x, 0, z)), frame), slot)
    for k in range(count):
        # Rivets sit on the middle of a facet, where the hoop is thinnest.
        t = 2 * np.pi * (np.floor((k + .5) * sides / count) + .5) / sides
        flat = (radius + thickness) * np.cos(np.pi / sides)
        a.add(framed(ball((x + np.cos(t) * flat, y, z + np.sin(t) * flat), (.055,) * 3, 6), frame), 'bolt')


def part(a):
    """A part assembled apart from `a` but sharing its slots, so its cuts stay its own; `a.join` its `build_solid`."""
    own = Assembly()
    own.slots = a.slots
    return own


def keg(a, at, radius, length, frame=None, slot='wood', open_end=False):
    """A fat faceted barrel, standing on Y before `frame`, then moved to `at`: ten staves, studded hoops, a planked and
    bunged head, or an empty mouth."""
    b, h = part(a), length / 2
    b.add(lathe([(radius * .8, -h), (radius * .95, -h * .45), (radius, 0), (radius * .95, h * .45), (radius * .8, h)], 10), slot)
    for y, r in ((-h * .78, .86), (-h * .34, .965), (h * .34, .965), (h * .78, .86)):
        hoop(b, radius * r, y, length * .1, 5 if y > h * .5 else 0, thickness=radius * .1)
    if open_end:
        b.cut(post(radius * .68, -h * .7, h + .1, sides=10), 'wood_dark')
    else:
        b.cut(post(radius * .66, h - .06, h + .1, sides=10), 'wood_light')
        for x in (-.22, .22):
            b.cut(block((.035, .08, radius * 1.3), (x * radius, h - .06, 0), .004), 'wood_dark')
        b.add(post(radius * .15, h - .1, h + .06, x=0, z=radius * .3, sides=8), 'wood_dark')
    a.join(framed(b.build_solid(), [frame or ((0, 0, 0), (0, 0, 0)), ((0, 0, 0), at)]))


def crate(a, at, size, turn=0, tilt=0):
    """A plank crate in a heavy frame with iron corners, standing at `at`."""
    b, s = part(a), size
    b.add(block((s * .9, s * .9, s * .9), (0, s / 2, 0), .02), 'wood')
    for x in (-1, 1):
        b.cut(block((.03, s * 2, s * 2), (x * s * .15, s / 2, 0), .004), 'wood_dark')
    w = s * .17
    for u in (-1, 1):
        for v in (-1, 1):
            e = s / 2 - w * .4
            b.add(block((w, s, w), (u * e, s / 2, v * e), .025), 'wood_dark')
            b.add(block((s, w, w), (0, s / 2 + u * e, v * e), .025), 'wood_dark')
            b.add(block((w, w, s), (u * e, s / 2 + v * e, 0), .025), 'wood_dark')
            for y in (.1, .9):
                b.add(block((w * 1.35, w * 1.35, w * 1.35), (u * (e + .01), s * y, v * (e + .01)), .03), 'band')
    a.join(b.build_solid().rotate((tilt, 0, 0)).rotate((0, turn, 0)).translate(at))


def tied_sack(a, at, size=1.0, slot='linen', tilt=0, turn=0):
    """A plump sack slumped on its foot, its neck tied with rope and its mouth flaring."""
    b = part(a)
    b.add(lathe([(.3, 0), (.43, .1), (.46, .28), (.36, .5), (.15, .64), (.12, .7), (.22, .84), (.17, .88)], 12)
          .scale((1.06, 1, .94)), slot)
    b.add(torus(.14, .05, .67, 10, 6), 'rope')
    b.add(sweep([(.13, .66, .08), (.2, .56, .2), (.17, .42, .34)], [.035, .035, .045], 6, 6), 'rope')
    a.join(b.build_solid().scale((size,) * 3).rotate((tilt, 0, 0)).rotate((0, turn, 0)).translate(at))


def coin(at, radius=.15, tilt=(0, 0, 0)):
    """One fat coin with a raised rim."""
    face = lathe([(radius, -.03), (radius, .03), (radius * .8, .03), (radius * .74, .012)], 10)
    return face.rotate(tilt).translate(at)


def coin_heap(a, rng, at, radius, height, count=14):
    """A domed heap of coins: loose fat coins half sunk in a mound."""
    x, y, z = at
    a.add(ball((x, y, z), (radius, height, radius), 14).trim_by_plane((0, 1, 0), y - .04), 'gold')
    for k in range(count):
        t, r = k * 2.4 + rng.uniform(-.3, .3), radius * np.sqrt((k + .5) / count) * .95
        lift = height * np.sqrt(max(0, 1 - (r / radius) ** 2))
        lean = np.degrees(np.arctan2(height * r / radius, radius * max(.35, np.sqrt(max(0, 1 - (r / radius) ** 2)))))
        a.add(coin((0, 0, 0), .15).rotate((0, 0, -lean * .8 + rng.uniform(-14, 14))).rotate((0, -np.degrees(t), 0))
              .translate((x + np.cos(t) * r, y + lift + .012, z + np.sin(t) * r)), 'trim')


def coin_stack(a, rng, x, y, z, count):
    """A leaning stack of coins."""
    for k in range(count):
        a.add(coin((x + rng.uniform(-.02, .02), y + .03 + k * .056, z + rng.uniform(-.02, .02))), 'trim' if k % 2 else 'gold')


def lantern(a, at, size=1.0):
    """A chunky iron lantern with a glowing core, standing at `at`; the game hangs its light at the core's height, .32 up."""
    b = part(a)
    b.add(lathe([(.24, 0), (.26, .06), (.2, .12)], 8), 'iron')
    b.add(post(.15, .1, .54, sides=8), 'lantern_glow')
    for k in range(4):
        t = np.pi / 4 + k * np.pi / 2
        b.add(rod((np.cos(t) * .2, .08, np.sin(t) * .2), (np.cos(t) * .2, .56, np.sin(t) * .2), .035, 6), 'iron')
    b.add(lathe([(.28, .52), (.26, .6), (.1, .74), (.06, .8)], 8), 'iron')
    b.add(loop((0, .86, 0), (.1, .1), .035, 10), 'iron')
    a.join(b.build_solid().scale((size,) * 3).translate(at))


# ---------------------------------------------------------------------------- shared by the realms' set pieces

FACING = ((90, 0, 0), (0, 0, 0))  # turns a part built around Y to face +Z
CHAIN_FOOT = 5.5  # where every ceiling piece's eye and its chain meet


def around(count, phase=np.pi / 2):
    """Unit directions spread around the Y axis, the first toward +Z."""
    t = phase + np.arange(count) * 2 * np.pi / count
    return np.column_stack([np.cos(t), np.zeros(count), np.sin(t)])


def spike(base, tip, radius, slot, a):
    """A fat four-sided spike from `base` to `tip`."""
    a.add(bend([tuple(base), tuple(tip)], [radius, radius * .08], 4), slot)


def wheel(a, radius, width, frame, spokes=6, tire='band', hub=.2, sides=16):
    """A heavy spoked wheel around local Y: a thick wooden rim in an iron tire, blocky spokes and a bossed hub."""
    a.add(framed(ring(radius - .2, radius, -width / 2, width / 2, sides), frame), 'wood')
    for k in range(spokes // 2):
        a.add(framed(block((radius * 2 - .14, width * .62, .17), (0, 0, 0), .03).rotate((0, 180 * k / (spokes // 2) + 15, 0)), frame), 'wood')
    if tire:
        a.add(framed(ring(radius - .04, radius + .06, -width * .36, width * .36, sides), frame), tire)
    a.add(framed(lathe([(hub, -width * .62), (hub * 1.15, -width * .5), (hub * 1.15, width * .5), (hub, width * .62)], 8), frame), 'band')
    a.add(framed(lathe([(hub * .55, 0), (hub * .55, width * .78), (hub * .35, width * .86)], 6), frame), 'bolt')


def padlock(a, x, y, z, size=1.0, slot='gold'):
    """An oversized padlock hanging at (x, y, z), its shackle's top there."""
    a.add(loop((0, 0, 0), (.17 * size, .2 * size), .06 * size, 12, .08 * size).translate((x, y - .16 * size, z)), 'iron')
    a.add(block((.5 * size, .44 * size, .2 * size), (x, y - .46 * size, z), .06 * size), slot)
    a.cut(rod((x, y - .42 * size, z + .05), (x, y - .42 * size, z + .2), .06 * size, 8), 'socket')
    a.cut(block((.06 * size, .16 * size, .15), (x, y - .52 * size, z + .12 * size), .01), 'socket')


def eye(a, y):
    """The ring a hanging piece's chain hooks into."""
    a.add(loop((0, 0, 0), (.24, .26), .09, 12).rotate((0, 90, 0)).translate((0, y, 0)), 'iron')


def horn(a, path, radius, slot='bone'):
    """A horn or tusk along `path`, tapering to its tip."""
    count = len(path)
    a.add(bend(path, [radius * (1 - .92 * k / (count - 1)) for k in range(count)], 8), slot)


def floor_cut(a, slot):
    """Cut an assembly off at the floor plane, so everything stands on it or grows out of it."""
    a.cut(block((40, 4, 40), (0, -2, 0), 0), slot)


def floored(a, slot):
    """The finished assembly, cut off at the floor plane."""
    floor_cut(a, slot)
    return a.build(loose=True)


def trimmed(a, normal):
    """The assembly cut off flat at the plane through the origin facing `normal`, still open to more parts."""
    return part(a).join(a.build_solid().trim_by_plane(normal, 0.0))


def floorless(a):
    """The assembly cut off at the floor, still open to more parts."""
    return trimmed(a, (0, 1, 0))


def wall_backed(a, loose=False):
    """The finished assembly, cut off flat at the wall, z = 0."""
    return trimmed(a, (0, 0, 1)).build(loose=loose)
