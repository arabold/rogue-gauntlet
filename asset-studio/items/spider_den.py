"""The spider den's solid parts: a breeding egg sac, egg clutches and heaps, and victims bound in silk and hung from the
ceiling.

Only what has a body is modelled here. The silk itself, every web, wrapping and line, is woven of fine threads around
these same bodies by `items/spider_silk.py`, so a `Body` (a soft shape along a spine) is shared with it by name. Bodies
wear a deeper stretch of the webs' swatch, so the pale threads stand out on them; eggs take the warmer tan one. Floor props
stand on y = 0 facing +Z, wall pieces keep their backs on z = 0 at the height they hang, and ceiling pieces are modelled at
the height they hang, above walkers. The nest comes in parts on one origin: its remains and foot eggs stand still while
the sac swells and the eggs inside glow.
"""

import numpy as np
from core import kit
from items.solid import Assembly, lathe
from items.furnishing_kit import ball, bend, block, floored, loft, outline, part, post, random, rod, sweep, wall_backed

FRONT = np.pi / 2  # the angle around a body that faces its front


# ---------------------------------------------------------------------------- silk

def _unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)


class Body:
    """A soft body along a spine: a radius per spine point, `flat` squeezing it from front to back. Points on it are
    named by `s` (0 to 1 along the spine) and an angle around it, `FRONT` toward `front`."""

    def __init__(self, spine, radii, front=(0, 0, 1), flat=1.0):
        self.path = kit.spline(spine, 48)
        self.reach = kit.spline([(r, 0, 0) for r in radii], 48)[:, 0]
        self.length = np.linalg.norm(np.diff(self.path, axis=0), axis=1).sum()
        along = _unit(np.gradient(self.path, axis=0))
        ahead = np.asarray(front, float)
        self.ahead = _unit(ahead - (along @ ahead)[:, None] * along)
        self.side = np.cross(along, self.ahead)
        self.flat = flat

    def _point(self, s, angle):
        t = np.clip(s, 0, 1) * 48
        core, side, ahead = (np.stack([np.interp(t, np.arange(49), table[:, k]) for k in range(3)], -1)
                             for table in (self.path, self.side, self.ahead))
        r = np.interp(t, np.arange(49), self.reach)[..., None]
        return core + r * (np.cos(angle)[..., None] * side + self.flat * np.sin(angle)[..., None] * ahead), core

    def at(self, s, angle, lift=0.0):
        """The surface point at (s, angle), `lift` above it, and the way it faces."""
        s, angle = np.broadcast_arrays(np.asarray(s, float), np.asarray(angle, float))
        here, core = self._point(s, angle)
        low, high = np.clip(s - .02, 0, 1), np.clip(s + .02, 0, 1)
        normal = _unit(np.cross(self._point(high, angle)[0] - self._point(low, angle)[0],
                                self._point(s, angle + .02)[0] - self._point(s, angle - .02)[0]))
        normal = np.where(((here - core) * normal).sum(-1, keepdims=True) < 0, -normal, normal)
        return here + normal * lift, normal

    def solid(self, rings=9, sides=12, lift=0.0):
        angles = np.arange(sides) * 2 * np.pi / sides
        return loft([self.at(np.full(sides, v), angles, lift)[0] for v in (1 - np.cos(np.linspace(0, np.pi, rings))) / 2])


def ribbon(points, normals, width, lift=.05, sink=.05):
    """A chamfered band of silk along `points`, flat against the surface facing `normals`: `lift` proud of it and sunk
    `sink` into it. `width` may vary along the band."""
    points, normals = np.asarray(points, float), np.asarray(normals, float)
    along = np.gradient(points, axis=0)
    side = _unit(np.cross(normals, along))
    half = (np.broadcast_to(np.asarray(width, float), len(points)) / 2)[:, None]
    edge = min(.03, lift * .6)
    rows = np.stack([points - side * half - normals * sink, points + side * half - normals * sink,
                     points + side * half + normals * (lift - edge), points + side * (half - edge) + normals * lift,
                     points - side * (half - edge) + normals * lift, points - side * half + normals * (lift - edge)], 1)
    return loft(rows)


# ---------------------------------------------------------------------------- eggs

def _egg(a, rng, at, r, slot='egg', n=16):
    a.add(ball((0, 0, 0), (r, r * 1.1, r), n).rotate(tuple(rng.uniform(-25, 25, 3))).translate(tuple(at)), slot)


def _star(rng, outer, inner, points, depth):
    """A ragged star-shaped cutter along +Z, for tears in silk."""
    corners = []
    for k in range(points):
        t = 2 * np.pi * k / points
        for turn, reach in ((0, outer), (np.pi / points + rng.uniform(-.1, .1), inner)):
            wide = rng.uniform(.74, 1.16)
            corners.append((np.cos(t + turn) * reach * wide, np.sin(t + turn) * reach * wide))
    return outline(corners).extrude(depth)


def _shell(a, rng, at, r, tilt=(0, 0, 0), keep=.35):
    """A hatched egg: an empty shell broken open at the top in jagged teeth. `keep` is where the break runs, as a share
    of the radius above the middle."""
    shell = part(a)
    shell.add(ball((0, 0, 0), (r, r * 1.1, r), 16), 'egg')
    shell.cut(ball((0, 0, 0), (r * .8, r * .9, r * .8), 14), 'egg_inner')
    high = r * (keep + .2)
    shell.cut(block((3 * r, 2 * r, 3 * r), (0, high + r, 0), 0), 'egg')
    for k in range(7):
        notch = outline([(-r * .46, high + .01), (0, r * (keep - .25) + rng.uniform(-.08, .08) * r), (r * .46, high + .01)]).extrude(r * 1.4)
        shell.cut(notch.rotate((0, 360 * k / 7 + rng.uniform(-6, 6), 0)), 'egg')
    a.join(shell.build_solid().rotate(tilt).translate(tuple(at)))


# ---------------------------------------------------------------------------- the nest

# The sac's outline: a fat teardrop, widest low down, its crown a small dome.
SAC = Body([(0, .06, 0), (0, .5, 0), (0, 1.05, 0), (0, 1.6, 0), (0, 2.1, 0), (0, 2.45, 0), (0, 2.66, 0)],
           [.72, .98, 1.06, .93, .64, .42, .1])


def _facing(normal, turn):
    """The axes across and up a surface that faces `normal`, turned on it by `turn`, and its unturned up."""
    across = _unit(np.cross((0, 1, 0), normal))
    up = np.cross(normal, across)
    return across * np.cos(turn) + up * np.sin(turn), up * np.cos(turn) - across * np.sin(turn), up


def _husk(a, body, s, angle, size, turn=0.0):
    """A curled spiderling pressed against the silk from inside: a dark shape standing barely proud of the skin."""
    here, normal = body.at(s, angle)
    x, y, up = _facing(normal, turn)
    basis = np.column_stack([x, y, normal, here])
    a.add(ball((0, -.12 * size, 0), (.3 * size, .34 * size, .09), 10).transform(basis), 'husk')
    a.add(ball((0, .27 * size, 0), (.17 * size, .16 * size, .08), 8).transform(basis), 'husk')
    r = np.interp(s * 48, np.arange(49), body.reach)
    # The way the angle runs across the surface here.
    ahead = _unit(body.at(s, angle + .05)[0] - here)
    for side in (-1, 1):
        for k, lean in enumerate((58, 24, -12, -48)):
            knee, foot = np.radians(lean + 10), np.radians(lean - 22)
            path = np.array([(.08 * side, .14 - .08 * k, 0), (.52 * np.cos(knee) * side, .52 * np.sin(knee) + .06, 0),
                             (.86 * np.cos(foot) * side, .86 * np.sin(foot) + .06, 0)]) * size
            flat = [x * px + y * py for px, py, _ in kit.spline(path, 5)]
            points, normals = body.at([s + f @ up / body.length for f in flat], [angle + f @ ahead / r for f in flat])
            a.add(ribbon(points, normals, np.linspace(.1, .055, 6) * size * 1.15, .035, .04), 'husk')


def spider_nest_sac():
    """The breeding sac (2.7 m tall): a silk teardrop torn open at the front, with spiderlings showing dark through its
    skin."""
    a, rng = Assembly(), random('spider_nest_sac')
    a.add(SAC.solid(17, 24), 'silk_dark')
    for s, angle, size, turn in ((.47, FRONT + .92, .56, .3), (.24, FRONT - .75, .4, .6), (.24, FRONT - 1.7, .42, -.3),
                                 (.5, FRONT + 2.1, .54, .2), (.55, FRONT + 3.7, .42, -.4)):
        _husk(a, SAC, s, angle, size, turn)
    # The tear opens on a hollow the glowing eggs fill. It is turned up toward the game's camera.
    a.cut(SAC.solid(13, 20, -.1), 'web_inner')
    a.cut(_star(rng, .7, .56, 9, 2).rotate((-28, 6, 0)).translate((.1, 1.42, .3)), 'silk')
    return a.build(loose=True)


def _unborn(a, at, r, turn):
    """The dark shape of a curled spiderling in a glowing egg, on the side the game's camera sees."""
    out = _unit(np.array((0, .55, 1)))
    x, y, _ = _facing(out, turn)
    # Sunk so far that it barely stands out of the egg; legs that small would only read as scribbles.
    basis = np.column_stack([x, y, out, np.asarray(at, float) + out * r * .86])
    for piece in (ball((0, -.14 * r, 0), (.36 * r, .4 * r, .2 * r), 9), ball((.1 * r, .3 * r, 0), (.22 * r, .2 * r, .2 * r), 7)):
        a.add(piece.transform(basis), 'husk')


def spider_nest_eggs():
    """The eggs that fill the sac behind its tear, glowing, with their spiderlings showing dark in them: a model of its
    own, so the glow can beat."""
    a, rng = Assembly(), random('spider_nest_eggs')
    a.add(ball((0, 1.25, -.05), (.66, .62, .6), 12), 'egg_ember')
    for k, (x, y, z, r) in enumerate(((-.24, 1.3, .56, .27), (.3, 1.24, .6, .25), (.05, 1.62, .5, .29), (.52, 1.58, .36, .25), (-.36, 1.72, .32, .25),
                       (.02, 1.12, .68, .2), (.2, 1.96, .24, .24), (.42, 1.9, .16, .2), (-.1, 2.0, .1, .22))):
        _egg(a, rng, (x, y, z), r, ('egg_glow', 'egg_ember')[k % 2])
        if k in (0, 1, 2, 3):
            _unborn(a, (x, y, z), r, .5 * (-1) ** k)
    return a.build()


def _collapsed(a, rng):
    """The heap of torn silk the sac leaves behind (1 m around, .55 m tall): slumped folds and ragged flaps. The sac
    hides it while it stands."""
    sides = 18
    angles = np.arange(sides) * 2 * np.pi / sides
    folds = 1 + .07 * (-1) ** np.arange(sides) + rng.uniform(-.04, .04, sides)
    rows = [np.column_stack([np.cos(angles) * r * (1 + (folds - 1) * fold), np.full(sides, y) + (folds - 1) * lift, np.sin(angles) * r * (1 + (folds - 1) * fold)])
            for r, y, fold, lift in ((.92, -.05, 1, 0), (.96, .1, 1, 0), (.82, .27, 1.2, .5), (.62, .36, 1.4, 1), (.46, .5, 1.6, .6), (.24, .46, 1.6, .3), (.08, .36, 1, 0))]
    a.add(loft(rows), 'silk_dark')


def spider_nest_base():
    """What stays once the nest is destroyed: its heap of torn silk and the eggs clustered at its foot."""
    a, rng = Assembly(), random('spider_nest_base')
    _collapsed(a, rng)
    for degrees, reach, r in ((92, 1.12, .27), (76, 1.3, .17), (38, 1.16, .25), (146, 1.14, .28), (133, 1.34, .18), (192, 1.16, .24), (238, 1.16, .27), (288, 1.15, .24), (340, 1.14, .27), (356, 1.34, .17)):
        t = np.radians(degrees)
        _egg(a, rng, (np.cos(t) * reach, r * .86, np.sin(t) * reach), r)
    return floored(a, 'silk')


# ---------------------------------------------------------------------------- clutches

# (x, y, z, radius) of a small clutch.
CLUTCH = ((-.2, .22, .16, .24), (.24, .2, .14, .22), (-.24, .21, -.2, .22), (.2, .22, -.2, .24), (0, .54, -.02, .25))


def egg_clutch():
    """A clutch of five fat eggs (.9 m across, .8 m tall)."""
    a, rng = Assembly(), random('egg_clutch')
    for x, y, z, r in CLUTCH:
        _egg(a, rng, (x, y, z), r)
    return floored(a, 'silk')


def egg_clutch_hatched():
    """The same clutch hatched: empty jagged shells and a flat shard, low enough to walk over."""
    a, rng = Assembly(), random('egg_clutch')
    for (x, _, z, r), tilt in zip(CLUTCH[:4], ((12, 0, 10), (8, 0, -14), (-10, 0, 10), (-6, 0, -8))):
        _shell(a, rng, (x * 1.12, r * .82, z * 1.12), r, tilt, .1)
    _shell(a, rng, (.02, .16, .4), .15, (64, 20, 0), .1)
    return floored(a, 'silk')


def egg_heap():
    """A heap of eggs as tall as a barrel (2.2 m across): some still whole, some hatched into jagged shells."""
    a, rng = Assembly(), random('egg_heap')
    a.add(lathe([(.72, 0), (.66, .3), (.36, .78), (.1, 1.0)], 12), 'silk_dark')
    for degrees, reach, y, r in ((84, .6, .34, .36), (20, .66, .34, .37), (-40, .64, .36, .38), (-92, .62, .35, .37), (-150, .66, .36, .38),
                                 (60, .3, .88, .38), (-62, .36, .92, .34), (-170, .3, .94, .3)):
        t = np.radians(degrees)
        _egg(a, rng, (np.cos(t) * reach, y, np.sin(t) * reach), r)
    _egg(a, rng, (.02, 1.32, -.06), .36)
    _shell(a, rng, (-.56, .36, .46), .37, (30, -20, 12), .3)
    _shell(a, rng, (-.42, .94, .2), .33, (26, -30, 16), .35)
    _shell(a, rng, (.92, .13, .52), .2, (18, 0, -16), .05)
    return floored(a, 'silk')


def _hand(a, wrist, along, across, size, forearm):
    """A skeletal hand, and `forearm` metres of the two bones behind it."""
    wrist, along, across = (np.asarray(v, float) for v in (wrist, along, across))
    palm = wrist + along * .12 * size
    a.add(rod(tuple(wrist - along * .03 * size), tuple(palm + along * .05 * size), .085 * size, 7), 'bone')
    for spread in (-1.5, -.5, .5, 1.5):
        root = palm + across * spread * .055 * size
        bent = root + along * .13 * size + across * spread * .035 * size
        a.add(bend([tuple(root), tuple(bent), tuple(bent + along * .12 * size + across * spread * .012 * size)], [.04 * size, .038 * size, .026 * size], 5), 'bone')
    for s in (-1, 1):
        a.add(bend([tuple(wrist - along * forearm), tuple(wrist - along * forearm / 2 + across * s * .06 * size), tuple(wrist)],
                   [.055 * size, .04 * size, .055 * size], 6), 'bone')
    a.add(ball(tuple(wrist), (.085 * size,) * 3, 7), 'bone')


# ---------------------------------------------------------------------------- ceiling

# A victim head down: the body, then the bulge of its head.
HUNG = (Body([(.04, 5.0, 0), (.02, 4.6, 0), (0, 4.1, 0), (0, 3.6, 0), (0, 3.25, 0), (0, 3.0, 0)], [.04, .27, .42, .58, .5, .28], flat=.86),
        Body([(0, 3.14, .02), (0, 2.8, .03), (0, 2.44, .03)], [.28, .38, .16]))
EGG_SAC = Body([(0, 4.72, 0), (0, 4.45, 0), (0, 4.05, 0), (0, 3.3, 0), (0, 2.62, 0), (0, 2.38, 0)], [.03, .2, .62, .95, .64, .12])
TORN = Body([(0, 4.9, 0), (0, 4.5, 0), (0, 3.9, 0), (0, 3.3, 0), (0, 2.86, 0), (0, 2.66, 0)], [.03, .34, .62, .66, .42, .16])


def catches():
    """The three small catches of a bunch, hung at uneven heights."""
    bodies = []
    for degrees, y, size in ((80, 2.95, 1.0), (205, 3.45, 1.05), (325, 3.62, .98)):
        t = np.radians(degrees)
        bodies.append(Body([(np.cos(t) * .44, y + up * size, np.sin(t) * .44) for up in (.74, .4, 0, -.36, -.56)], np.array([.05, .27, .42, .32, .1]) * size))
    return bodies


def cocoon_hanging():
    """A victim hung head down in its wrappings (2.6 m), one skeletal arm slipped out."""
    a = Assembly()
    for body in HUNG:
        a.add(body.solid(14, 18), 'silk_dark')
    a.add(ball((-.46, 3.32, .12), (.17, .2, .17), 10), 'silk_dark')
    a.add(bend([(-.46, 3.36, .12), (-.56, 3.0, .16)], [.075, .06], 6), 'bone')
    a.add(ball((-.56, 2.98, .16), (.1, .1, .1), 7), 'bone')
    along = _unit(np.array([-.05, -1, .06]))
    _hand(a, (-.58, 2.6, .18), along, _unit(np.cross(along, (.3, 0, 1))), 1.25, .38)
    return a.build()


def egg_sac_hanging():
    """A fat round egg sac (1.9 m across), its eggs bulging through the skin."""
    a = Assembly()
    a.add(EGG_SAC.solid(16, 20), 'silk_dark')
    golden = np.pi * (3 - np.sqrt(5))
    for k in range(30):
        s, t = .3 + .6 * (k + .5) / 30, golden * k
        a.add(ball(tuple(EGG_SAC.at(s, t, -.2)[0]), (.27, .29, .27), 12), 'egg')
    return a.build()


def cocoon_bundle_hanging():
    """Three small catches hung in one bunch, a rat's tail trailing out of the lowest."""
    a = Assembly()
    for body in catches():
        a.add(body.solid(12, 16), 'silk_dark')
    root = catches()[0].path[24]
    a.add(sweep([root + (0, .08, 0), root + (.3, -.06, .04), root + (.54, -.2, .1), root + (.72, -.12, .14), root + (.9, -.18, .16)], [.075, .065, .05, .035, .015], 14, 6), 'tail')
    return a.build(loose=True)


def cocoon_torn_hanging():
    """An empty cocoon (2.2 m) torn open at the front: whatever was in it is out."""
    a, rng = Assembly(), random('cocoon_torn_hanging')
    a.add(TORN.solid(14, 20), 'silk_dark')
    a.cut(TORN.solid(12, 18, -.08), 'web_inner')
    a.cut(_star(rng, .58, .46, 9, 2).rotate((-14, 12, 0)).translate((0, 3.45, .1)), 'silk')
    return a.build(loose=True)


# ---------------------------------------------------------------------------- what the wall webs hold

# The catch bound at the hub of a leaning web.
CATCH = Body([(.05, 2.5, .34), (.03, 2.24, .42), (0, 1.74, .5), (-.04, 1.3, .52), (-.06, 1.04, .5)], [.08, .28, .4, .3, .1])


def web_funnel():
    """The lining of a funnel web: a silk tunnel narrowing to a throat with nothing in it but dark."""
    funnel = Assembly()
    funnel.add(lathe([(.42, -.02), (.42, .14), (.5, .34), (.78, .6), (.76, .63)], 24), 'web_inner')
    funnel.cut(lathe([(.34, .06), (.36, .16), (.45, .37), (.75, .64), (.8, .9)], 24), 'web_inner')
    funnel.cut(post(.34, .02, .2, sides=24), 'socket')
    a = part(funnel)
    a.join(funnel.build_solid().rotate((90, 0, 0)).translate((0, 1.78, 0)))
    return wall_backed(a, loose=True)


def web_hammock():
    """The eggs lying in a hammock of silk."""
    a, rng = Assembly(), random('web_hammock')
    for x, y, z, r in ((-.46, 1.72, .42, .27), (.04, 1.62, .46, .3), (.52, 1.72, .42, .27), (-.2, 1.98, .36, .26), (.3, 1.98, .38, .25)):
        _egg(a, rng, (x, y, z), r)
    return a.build(loose=True)


def web_bundle():
    """The wrapped catch at the hub of a leaning web."""
    a = Assembly()
    a.add(CATCH.solid(12, 16), 'silk_dark')
    return a.build()


def web_eggs():
    """Eggs glued high on the wall in a clump."""
    a, rng = Assembly(), random('web_eggs')
    a.add(ball((0, 1.9, 0), (.7, .7, .26), 18), 'silk_dark')
    for x, y, z, r in ((-.52, 2.1, .24, .32), (.0, 2.36, .24, .34), (.5, 2.16, .24, .33), (-.34, 1.62, .26, .33), (.28, 1.58, .26, .34), (.0, 1.98, .42, .34), (-.02, 1.28, .2, .25)):
        _egg(a, rng, (x, y, z), r)
    return wall_backed(a, loose=True)


KINDS = {f.__name__: f for f in (
    spider_nest_base, spider_nest_sac, spider_nest_eggs, egg_clutch, egg_clutch_hatched, egg_heap, cocoon_hanging,
    egg_sac_hanging, cocoon_bundle_hanging, cocoon_torn_hanging, web_funnel, web_hammock, web_bundle, web_eggs)}
