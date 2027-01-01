"""The dungeon's silk: the spider den's webs, wrappings and guy lines, and the cobwebs in any old room, as fine round threads, the way the giant spider's own web is
made (`asset-studio/godot/build_spider_web.gd`), over the solid bodies of `items/spider_den.py`.

Threads are too thin to model as solids. Each is a centre line here, `asset-studio/godot/build_den_silk.gd` bakes them into
one strip mesh per piece, and the game's shader turns the strips to the camera. Run after changing a shape here:
  (cd asset-studio && ../.venv/bin/python -m items.spider_silk /tmp/den_silk.json)
  scripts/godot.sh --headless --path "$PWD" --script asset-studio/godot/build_den_silk.gd -- /tmp/den_silk.json

What makes silk read as a spider's work: many threads rather than thick ones, spokes that meet at a hub, lace that sags
toward it between them, and stray lines that run off to whatever is near. Threads wound around a body carry the way it
faces, so the wrapping takes light and shade like the body does. The rest moves in the dungeon's draft: `sway` says how far
the web around a point gives, so everything tied together there moves together, and a thread that is slack or hangs by one
end flutters by itself.
"""

import json
import sys
import numpy as np
from core import kit
from items.furnishing_kit import random
from items import spider_den as den

FINE, LACE, STAY = .008, .0105, .0145  # half widths in metres
UP = np.array([0.0, 1.0, 0.0])


def _v(*p):
    return np.array(p, float)


class Web:
    """The threads of one piece."""

    def __init__(self, name):
        self.rng, self.threads, self.sway = random('silk_' + name), [], lambda p: 0.0

    def thread(self, points, width=LACE, start=1.0, end=1.0, beads=(), out=None, free=0):
        """One thread smoothed through `points`; `start` and `end` scale its width there, `beads` hang droplets on it.
        `out`, one direction per point, lays it on a body that faces that way, where it holds still. It flutters if `free`:
        1 between its two tied ends, 2 toward its loose end."""
        points = np.asarray(points, float)
        length = np.linalg.norm(np.diff(points, axis=0), axis=1).sum()
        if length < .01:
            return
        # A bend every 20 cm; the camera stands too far off to see finer ones, and threads are most of a den's triangles.
        count = int(np.clip(length / .2, 4 if len(points) > 2 else 2, 24))
        path = kit.spline(points, count) if len(points) > 2 else np.linspace(points[0], points[1], count + 1)
        path[:, 1] = np.maximum(path[:, 1], .02)
        t = np.linspace(0, 1, len(path))
        loose = {0: t * 0, 1: 4 * t * (1 - t) * min(length * .07, .05), 2: t * t * min(length * .22, .14)}[free]
        faces = np.zeros_like(path) if out is None else np.stack([np.interp(t, np.linspace(0, 1, len(out)), column) for column in np.asarray(out, float).T], 1)
        self.threads.append({
            'points': np.round(path, 4).tolist(), 'width': width, 'start': start, 'end': end, 'beads': list(beads),
            'out': np.round(faces, 3).tolist(), 'loose': np.round(loose, 4).tolist(),
            'sway': [round(float(np.clip(self.sway(p), 0, 1)), 3) if out is None else 0.0 for p in path]})

    def hang(self, a, b, sag, width=LACE, bead=0.0):
        """A thread from `a` to `b` whose middle is displaced by the vector `sag`."""
        a, b, sag = np.asarray(a, float), np.asarray(b, float), np.asarray(sag, float)
        self.thread([a + (b - a) * t + sag * 4 * t * (1 - t) for t in (0, .25, .5, .75, 1)], width,
                    beads=[self.rng.uniform(.3, .7)] if self.rng.random() < bead else (), free=1)

    def weave(self, spokes, levels, hub, sag=.16, gaps=.06, width=LACE, bead=.05, jitter=.02, closed=True):
        """Spokes (each a path by share, 0 at the hub) and the lace between neighbours, sagging toward `hub`. `gaps` of
        the lace is torn: one end hangs. Unless `closed`, the last spoke is not tied to the first."""
        rng = self.rng
        for spoke in spokes:
            self.thread([spoke(t) for t in np.linspace(0, 1, 9)], STAY, .75, 1.25)
        pairs = list(zip(spokes, spokes[1:] + spokes[:1] if closed else spokes[1:]))
        for level in levels:
            for one, other in pairs:
                a, b = (spoke(np.clip(level + rng.uniform(-jitter, jitter), 0, 1)) for spoke in (one, other))
                middle, span = (a + b) / 2, np.linalg.norm(b - a)
                toward = np.asarray(hub, float) - middle
                pull = toward / max(np.linalg.norm(toward), 1e-6) * min(span * sag, np.linalg.norm(toward) * .5)
                if rng.random() < gaps:
                    if rng.random() < .5:
                        self.thread([a, a * .8 + b * .2 - UP * .06, a * .72 + b * .28 - UP * rng.uniform(.12, .3)], width, 1, .4, free=2)
                    continue
                self.hang(a, b, pull, width, bead)

    def floor(self, radius, spokes=13, rings=7, first=.16):
        """A web lying on the floor."""
        rng = self.rng
        turn = rng.uniform(0, 2 * np.pi)
        paths = []
        for k in range(spokes):
            t, reach = turn + (k + rng.uniform(-.24, .24)) * 2 * np.pi / spokes, radius * rng.uniform(.72, 1.08)
            foot = _v(np.cos(t) * reach, .03, np.sin(t) * reach)
            paths.append(lambda s, foot=foot: foot * _v(s, 1, s) + UP * .012 * np.sin(s * 9))
        self.weave(paths, np.linspace(first, .9, rings), UP * .03, .2, gaps=.1)

    def wrap(self, body, count, tilt=.3, span=(.04, .96), lift=(.004, .03), avoid=None, turns=(.55, 1.5), width=(FINE, .016)):
        """`count` threads wound around `body`, each its own way, so they cross like a spider's own wrapping. `avoid`
        names points they must not cover."""
        rng = self.rng
        for _ in range(count):
            turn, phase, begin = rng.uniform(*turns) * 2 * np.pi, rng.uniform(0, 2 * np.pi), rng.uniform(0, 2 * np.pi)
            s0, lean, climb = rng.uniform(*span), rng.uniform(-tilt, tilt) / body.length, rng.uniform(-.16, .16)
            angles = begin + np.linspace(0, turn, max(6, int(turn * 3.2)))
            along = np.linspace(-.5, .5, len(angles))
            s = np.clip(s0 + lean * np.cos(angles - phase) + climb * along, *span)
            thick = rng.uniform(*width)
            run = []
            for p, n in zip(*body.at(s, angles, rng.uniform(*lift))):
                if avoid is not None and avoid(p):
                    if len(run) > 2:
                        self.lay(run, thick, .5, .5)
                    run = []
                else:
                    run.append((p, n))
            if len(run) > 2:
                self.lay(run, thick, .5, .5)

    def lay(self, run, *look, **more):
        """A thread along (point, way the body faces there) pairs."""
        self.thread([p for p, _ in run], *look, out=[n for _, n in run], **more)

    def lengthwise(self, body, count, lift=(.01, .035), avoid=None):
        """Threads running from one end of `body` to the other, gathered where it is tied."""
        for _ in range(count):
            t, drift = self.rng.uniform(0, 2 * np.pi), self.rng.uniform(-.9, .9)
            s = np.linspace(.01, .99, 12)
            run = [(p, n) for p, n in zip(*body.at(s, t + drift * s, self.rng.uniform(*lift))) if avoid is None or not avoid(p)]
            if len(run) > 3:
                self.lay(run, self.rng.uniform(FINE, LACE))

    def fuzz(self, body, count, reach=(.05, .13), avoid=None):
        """Slack loops standing off the wrapping, which break up its outline."""
        for _ in range(count):
            s, t = self.rng.uniform(.06, .94), self.rng.uniform(0, 2 * np.pi)
            s2, t2 = np.clip(s + self.rng.uniform(-.16, .16), .02, .98), t + self.rng.uniform(-.9, .9)
            run = [body.at(s, t), body.at((s + s2) / 2, (t + t2) / 2, self.rng.uniform(*reach)), body.at(s2, t2)]
            if avoid is None or not any(avoid(p) for p, _ in run):
                self.lay(run, FINE, free=1)

    def ceiling(self, top, count=7, spread=(.35, 1.5), height=9.2):
        """Lines from a hanging piece's top, gathered in one strand and then parting toward the unseen ceiling."""
        top = np.asarray(top, float)
        self.sway = lambda p: .8 * _ease(top[1] + .2, top[1] + 2.5, p[1])
        for k in range(count):
            t, r = (k + self.rng.uniform(-.3, .3)) * 2 * np.pi / count, self.rng.uniform(*spread)
            out = _v(np.cos(t), 0, np.sin(t))
            self.thread([top - UP * .12 + out * .09, top + UP * .25 + out * .035, top + UP * 1.1 + out * r * .16, _v(top[0], height, top[2]) + out * r], self.rng.uniform(LACE, STAY))
        for level in (1.0, 1.5, 2.1):
            for k in range(count):
                if self.rng.random() < .35:
                    continue
                a, b = (self.threads[-1 - ((k + j) % count)]['points'] for j in (0, 1))
                y = top[1] + level
                p, q = (np.asarray(min(path, key=lambda point: abs(point[1] - y))) for path in (a, b))
                self.hang(p, q, -UP * .08, FINE)

    def loose_end(self, p, fall, aside, tip=0, start=1, end=.4, bead=.3):
        """A thread hanging slack from `p`, its middle `aside` and its end `tip` off the plumb line, some with a droplet."""
        self.thread([p, p - UP * fall * .5 + aside, p - UP * fall + tip], FINE, start, end, [1.0] if self.rng.random() < bead else (), free=2)

    def trail(self, body, count, length=(.25, .8), s=(.7, .97)):
        """Loose ends hanging from a body, some ending in a droplet."""
        for _ in range(count):
            p = body.at(self.rng.uniform(*s), self.rng.uniform(0, 2 * np.pi), .01)[0]
            drop = self.rng.uniform(*length)
            self.loose_end(p, drop, self.rng.uniform(-.04, .04, 3), self.rng.uniform(-.07, .07, 3), end=.5, bead=.4)

    def over(self, radius, height, count):
        """Threads thrown over a heap `height` tall and `radius` around, from floor to floor."""
        for _ in range(count):
            t, off = self.rng.uniform(0, np.pi), self.rng.uniform(-.75, .75)
            d, side = _v(np.cos(t), 0, np.sin(t)), _v(-np.sin(t), 0, np.cos(t))
            low = np.sqrt(1 - off * off)
            ends = self.rng.uniform(1.1, 1.5, 2)
            path = [side * off * radius + d * -radius * low * ends[0] + UP * .03]
            for q in np.linspace(.12, .88, 7) * np.pi:
                path.append(side * off * radius * (1 - .3 * np.sin(q)) - d * np.cos(q) * radius * low * 1.04 + UP * height * low * np.sin(q) ** .8)
            path.append(side * off * radius + d * radius * low * ends[1] + UP * .03)
            middle = UP * height * .2
            self.lay([(p, (p - middle) / np.linalg.norm(p - middle)) for p in path], self.rng.uniform(FINE, .015))


# ---------------------------------------------------------------------------- how far a web gives in the draft

def _ease(low, high, x):
    t = np.clip((x - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


def _along(path):
    """The point a share of the way along evenly spaced `path` points."""
    return lambda s: np.array([np.interp(s * (len(path) - 1), np.arange(len(path)), path[:, k]) for k in range(3)])


def _panel_sway(hub, still, wide=1.8, tall=1.6):
    """A web strung over a wall panel: still where it is tied to the frame and around its hub, `still` metres wide."""
    def sway(p):
        frame = max(abs(p[0] - hub[0]) / wide, abs(p[1] - hub[1]) / tall)
        return _ease(still * .8, still * 1.7, np.hypot(p[0] - hub[0], p[1] - hub[1])) * (1 - _ease(.62, .97, frame))
    return sway


# ---------------------------------------------------------------------------- pieces

def _tear(p):
    """Whether a point covers the sac's tear, where the glowing eggs show."""
    return np.linalg.norm((np.asarray(p) - _v(.06, 1.5, .92)) * _v(1, 1, .8)) < .53


def spider_nest_sac(w):
    w.wrap(den.SAC, 120, .7, avoid=_tear)
    w.lengthwise(den.SAC, 26, avoid=_tear)
    w.fuzz(den.SAC, 46, (.05, .16), _tear)
    # The last threads across the tear.
    for a, b in (((-.62, 1.78, .74), (.62, 2.0, .56)), ((-.66, 1.3, .82), (.64, 1.62, .78)), ((-.3, 2.02, .6), (.36, .98, 1.0)), ((-.5, 1.06, .92), (.2, 2.08, .52))):
        w.hang(a, b, (0, -.04, .16), FINE)


def spider_nest_stays(w):
    """The web that carries the sac: stays from its shoulders down to the floor with lace between them, and lines up."""
    w.sway = lambda p: _ease(3.0, 5.5, p[1]) if p[1] > 2.6 else .6 * _ease(1.05, 1.5, np.hypot(p[0], p[2])) * _ease(.08, .5, p[1])
    count, stays = 15, []
    for k in range(count):
        t = (k + w.rng.uniform(-.25, .25)) * 2 * np.pi / count
        d, reach, high = _v(np.cos(t), 0, np.sin(t)), w.rng.uniform(1.65, 2.35), w.rng.uniform(1.35, 1.85)
        # Low in front, so the tear stays open to view.
        if d[2] > .5:
            high = w.rng.uniform(.62, .8)
        stays.append(lambda s, d=d, reach=reach, high=high: d * (.93 + (reach - .93) * s) + UP * (.03 + high * (1 - s) ** 1.6))
    w.weave(stays, (.16, .29, .42, .56, .7, .85), (0, .1, 0), .2, gaps=.09, bead=.1)
    w.ceiling((0, 2.6, 0), 9, (.7, 2.4), 7.2)


def spider_nest_base(w):
    w.floor(2.5, 17, 8, first=.34)
    w.over(1.0, .55, 34)


def egg_clutch(w):
    w.floor(1.05, 11, 5, first=.4)
    w.over(.5, .84, 22)


def egg_clutch_hatched(w):
    w.floor(1.05, 11, 5, first=.3)
    w.over(.52, .3, 9)


def egg_heap(w):
    w.floor(1.75, 14, 5, first=.52)
    w.over(1.08, 1.5, 44)


def _panel(t, middle, wide=1.8, low=.25, high=3.36):
    """Where a ray from `middle` at angle `t` leaves the wall panel."""
    c, s = np.cos(t), np.sin(t)
    reach = min(wide / max(abs(c), 1e-6), (high - middle[1] if s > 0 else middle[1] - low) / max(abs(s), 1e-6))
    return c * reach, s * reach


def _wall_orb(w, hub, count, levels, wide=1.8, low=.25):
    """An orb web strung across a wall panel, its hub standing out from the wall."""
    hub, spokes = np.asarray(hub, float), []
    turn = w.rng.uniform(0, 2 * np.pi)
    for k in range(count):
        t = turn + (k + w.rng.uniform(-.25, .25)) * 2 * np.pi / count
        x, y = _panel(t, hub, wide, low)
        share = w.rng.uniform(.84, 1)
        foot = _v(hub[0] + x * share, hub[1] + y * share, .05)
        spokes.append(lambda s, foot=foot: hub + (foot - hub) * s - UP * .06 * np.sin(np.pi * s))
    w.weave(spokes, levels, hub, .17, gaps=.08)


def web_funnel(w):
    w.sway = _panel_sway((0, 1.78), .9)
    count, spokes, hub = 21, [], _v(0, 1.78, .1)
    for k in range(count):
        t = (k + w.rng.uniform(-.2, .2)) * 2 * np.pi / count
        d = _v(np.cos(t), np.sin(t), 0)
        x, y = _panel(t, hub, 1.85)
        foot = _v(x, hub[1] + y, .05) if np.hypot(x, y) < 2.05 else hub * _v(1, 1, .5) + d * 2.05
        path = kit.spline([hub + d * .34, hub + d * .46 + _v(0, 0, .24), hub + d * .8 + _v(0, 0, .56), hub + d * 1.02 + _v(0, 0, .5), (hub + d * .92 + foot) / 2 + _v(0, 0, .2), foot], 40)
        spokes.append(_along(path))
    w.weave(spokes, (.03, .08, .13, .18, .23, .28, .33, .38, .43, .5, .58, .67, .77, .88), hub + _v(0, 0, .3), .16, gaps=.05, jitter=.008)


def web_hammock(w):
    # Still around the eggs and where it is tied.
    w.sway = lambda p: .7 * _ease(.8, 1.15, np.hypot(p[0] * .8, p[1] - 1.8)) * (1 - _ease(2.8, 3.3, p[1])) * (1 - _ease(1.1, 1.6, abs(p[0])))
    span = 1.6

    def sheet(v, q):
        belly = 1 - v * v
        lip = 3.15 - 1.12 * belly ** .8
        return _v(v * span, lip + .12 * np.cos(q) * belly - np.sin(q) * (.02 + .72 * belly ** 1.1), .06 + (.04 + .74 * belly ** .9) * (1 - np.cos(q)) / 2)
    around = np.linspace(0, np.pi, 11)
    for k, q in enumerate(around):
        w.thread([sheet(v, q) for v in np.linspace(-1, 1, 15)], STAY if k in (0, 10) else LACE)
    for v in np.linspace(-.93, .93, 27):
        w.thread([sheet(np.clip(v + w.rng.uniform(-.02, .02), -1, 1), q) for q in around], FINE)
    # Strays felted across the sheet, then the lines it hangs by.
    for _ in range(26):
        a, b = w.rng.uniform(-.85, .85), w.rng.uniform(0, np.pi)
        c, d = np.clip(a + w.rng.uniform(-.4, .4), -.9, .9), np.clip(b + w.rng.uniform(-1.2, 1.2), 0, np.pi)
        w.thread([sheet(a + (c - a) * t, b + (d - b) * t) for t in np.linspace(0, 1, 5)], FINE)
    for k in range(17):
        v = -.94 + 1.88 * k / 16 + w.rng.uniform(-.03, .03)
        w.thread([sheet(v, np.pi), sheet(v, np.pi) * .5 + _v(v * 1.75, 3.36, .05) * .5 - UP * .05, _v(np.clip(v * 1.75 + w.rng.uniform(-.2, .2), -1.85, 1.85), 3.36, .05)], LACE)
    for s in (-1, 1):
        for y in (3.36, 3.0, 2.6, 2.2):
            w.thread([sheet(s, 0), _v(s * 1.88, y, .05)], STAY)
    for _ in range(9):
        p = sheet(w.rng.uniform(-.7, .7), np.pi * .5)
        w.thread([p, p - UP * w.rng.uniform(.2, .7) + _v(w.rng.uniform(-.05, .05), 0, 0)], FINE, 1, .5, [1.0] if w.rng.random() < .5 else (), free=2)


def web_drapes(w):
    """Layer on layer of old cobweb sagging from the top of the wall, laced together and torn at the foot."""
    w.sway = lambda p: _ease(.05, .5, 3.34 - p[1]) * (1 - _ease(.8, 1.75, abs(p[0])))
    layers = [(-1.8, 1.8, .16, .3), (-1.85, 1.78, .5, .42), (-1.75, 1.85, .9, .46), (-1.86, 1.7, 1.32, .4), (-1.7, 1.86, 1.75, .3)]
    curves = []
    for k, (a, b, sag, out) in enumerate(layers):
        drop = .1 * k
        curves.append(lambda s, a=a, b=b, sag=sag, out=out, drop=drop, k=k: _v(
            a + (b - a) * s, 3.34 - drop - sag * 4 * s * (1 - s) * (1 + .12 * np.sin(s * 7 + k)), .05 + out * np.sin(np.pi * s) ** .7))
        w.thread([curves[-1](s) for s in np.linspace(0, 1, 13)], STAY)
        w.thread([curves[-1](s) + _v(0, .03 * np.sin(s * 21), .03) for s in np.linspace(0, 1, 13)], FINE)
    for upper, lower in zip(curves, curves[1:]):
        for s in np.linspace(.05, .95, 19):
            a, b = upper(np.clip(s + w.rng.uniform(-.02, .02), 0, 1)), lower(np.clip(s + w.rng.uniform(-.03, .03), 0, 1))
            w.hang(a, b, (w.rng.uniform(-.04, .04), 0, .04), LACE, .05)
        for q in (.33, .66):
            points = [upper(s) * (1 - q) + lower(s) * q for s in np.linspace(.05, .95, 19)]
            for a, b in zip(points, points[1:]):
                if w.rng.random() > .12:
                    w.hang(a, b, (0, .035, 0), FINE)
    for s in np.linspace(.08, .92, 26):
        p = curves[-1](s + w.rng.uniform(-.015, .015))
        drop = w.rng.uniform(.15, .95)
        w.loose_end(p, drop, _v(w.rng.uniform(-.05, .05), 0, .02), _v(w.rng.uniform(-.09, .09), 0, 0), 1.2, bead=.25)
    for x in np.linspace(-1.6, 1.6, 9):
        w.thread([curves[0]((x + 1.8) / 3.6), _v(x + w.rng.uniform(-.2, .2), 3.4, .05)], LACE)


def web_bundle(w):
    """An orb web leaning from the top of the wall to the floor before it, its catch bound at the hub."""
    def sheet(x, y):
        v = np.clip((3.32 - y) / 3.3, 0, 1)
        return _v(x, y, .07 + .72 * v ** 1.3)
    hub, spokes = (0.0, 1.74), []
    w.sway = _panel_sway(hub, .6)
    for k in range(19):
        t = (k + w.rng.uniform(-.22, .22)) * 2 * np.pi / 19
        x, y = _panel(t, hub, 1.8, .03, 3.34)
        spokes.append(lambda s, x=x, y=y: sheet(hub[0] + x * s, hub[1] + y * s))
    w.weave(spokes, (.2, .28, .36, .44, .52, .6, .69, .79, .9), sheet(*hub), .15, gaps=.07)
    w.wrap(den.CATCH, 60, .4)
    w.lengthwise(den.CATCH, 12)
    w.fuzz(den.CATCH, 18)


def web_eggs(w):
    w.sway = _panel_sway((0, 1.9), .8)
    _wall_orb(w, (0, 1.9, .34), 18, (.34, .42, .5, .59, .69, .8, .92))
    middle = _v(0, 1.86, .1)
    for _ in range(46):
        t, off = w.rng.uniform(0, np.pi), w.rng.uniform(-.7, .7)
        d, side, low = _v(np.cos(t), np.sin(t), 0), _v(-np.sin(t), np.cos(t), 0), np.sqrt(1 - off * off)
        path = [middle + side * off * .8 - d * np.cos(q) * .9 * low + _v(0, 0, .56 * low * np.sin(q) ** .7) for q in np.linspace(0, np.pi, 9)]
        w.lay([(p, _v(*(p - middle) * _v(.7, .7, 1.6))) for p in path], w.rng.uniform(FINE, .015))


def _cobweb_corner(w, reach, drop, spokes, levels):
    """A sheet spun across a corner (the walls run along x = -z and x = z from the origin), open to the camera above. It
    hangs from the walls' tops, sags to a hub deep in the corner, and trails what has come loose below."""
    top, side = 3.34, reach / np.sqrt(2)
    w.sway = lambda p: .8 * _ease(.1, .5, p[2] - abs(p[0])) * _ease(.15, .6, p[2])
    hub = _v(0, top - drop, .1)

    def rim(v):
        """The free edge from wall (-1) to wall (1), pulled in toward the corner between its ends."""
        return _v(v * side, top - .05 - drop * .3 * (1 - v * v), side * (1 - .2 * (1 - v * v)))

    def spoke(v, low=0.0):
        foot = rim(v) - UP * low
        return lambda s: hub + (foot - hub + UP * low * .4) * s - UP * (low * .4 + .1 * np.sin(np.pi * s) * (1 - v * v))
    fan = [spoke(np.clip(v + w.rng.uniform(-.05, .05), -1, 1)) for v in np.linspace(-1, 1, spokes)]
    w.weave(fan, levels, hub, .17, gaps=.07, closed=False)
    for lift in (0, .05):
        w.thread([rim(v) - UP * lift for v in np.linspace(-1, 1, 11)], STAY if lift == 0 else FINE)
    # An older, slacker sheet under it.
    w.weave([spoke(v, drop * .55) for v in np.linspace(-.9, .9, spokes // 2 + 1)], levels[1::2], hub, .26, .25, FINE, closed=False)
    # Strays tied off along both walls, and ends that hang.
    for _ in range(spokes):
        wall, a, b = w.rng.choice((-1, 1)), *w.rng.uniform(.15, .9, 2)
        w.hang(_v(wall * a * side, top - w.rng.uniform(0, .1), a * side), _v(wall * b * side, top - drop - w.rng.uniform(.1, .6), b * side), -UP * .06, FINE)
    for v in w.rng.uniform(-.85, .85, spokes // 2):
        p, fall = rim(v), w.rng.uniform(.2, .75)
        w.loose_end(p, fall, w.rng.uniform(-.04, .04, 3))


def web_corner_small(w):
    _cobweb_corner(w, 1.45, .6, 11, (.2, .32, .44, .57, .7, .85))


def web_corner_large(w):
    _cobweb_corner(w, 2.2, .85, 15, (.14, .22, .3, .39, .48, .58, .68, .79, .9))


def web_corner_lair(w):
    """A funnel spider's lair filling a corner from the floor to the top of the walls: a sheet across it that pours into a
    dark tunnel leading back to the corner."""
    hub, radius = _v(0, 1.3, .62), .36
    w.sway = lambda p: .7 * _ease(.55, 1.0, np.hypot(p[0], p[1] - hub[1])) * _ease(.12, .6, p[2] - abs(p[0])) * _ease(.1, .6, p[1])

    def side(y):
        return 1.72 - .42 * _ease(0, 2.2, y)
    count, spokes = 23, []
    for k in range(count):
        t = (k + w.rng.uniform(-.2, .2)) * 2 * np.pi / count
        d = _v(np.cos(t), np.sin(t), 0)
        # Out from the mouth until it meets a wall, the floor or the walls' tops.
        reach = next(r for r in np.linspace(.5, 4, 90) if abs(d[0] * r) >= side(hub[1] + d[1] * r) or not .04 < hub[1] + d[1] * r < 3.34)
        x, y = d[0] * reach, np.clip(hub[1] + d[1] * reach, .03, 3.34)
        foot = _v(x, y, max(abs(x), side(y) * .86))
        path = kit.spline([hub * _v(1, 1, .45) + d * radius * .7, hub + d * radius, hub + d * (radius + .14) + _v(0, 0, .28), (hub + d * (radius + .3) + foot) / 2 + _v(0, 0, .22), foot], 30)
        spokes.append(_along(path))
    w.weave(spokes, (.03, .09, .15, .21, .27, .33, .39, .46, .53, .61, .7, .8, .91), hub, .15, gaps=.07, jitter=.01)
    for _ in range(14):
        wall, high = w.rng.choice((-1, 1)), w.rng.uniform(2.2, 3.3)
        out, far = w.rng.uniform(1.3, 2.3), w.rng.uniform(1.3, 1.9)
        w.hang(_v(wall * out, high, out), _v(wall * far * .5, w.rng.uniform(.03, 1.0), far), (0, -.08, 0), FINE)


def web_passage(w):
    """A web that closed a corridor until something tore through it: lines overhead from wall to wall, and shreds left
    hanging down both walls."""
    wide, top = 1.68, 3.34
    w.sway = lambda p: _ease(.0, .5, wide - abs(p[0]))
    lines = []
    for k in range(9):
        # A canopy along the corridor, lowest in its middle line.
        z = (k - 4) * .24 + w.rng.uniform(-.05, .05)
        high, sag = top - .5 * (1 - abs(k - 4) / 4), .12 + .3 * (1 - abs(k - 4) / 4)
        lines.append(lambda s, high=high, sag=sag, z=z: _v((2 * s - 1) * wide, high - sag * 4 * s * (1 - s), z * (1 - .25 * np.sin(np.pi * s))))
        w.thread([lines[-1](s) for s in np.linspace(0, 1, 11)], STAY)
    for upper, lower in zip(lines, lines[1:]):
        for s in np.linspace(.04, .96, 17):
            if w.rng.random() > .1:
                w.hang(upper(s), lower(np.clip(s + w.rng.uniform(-.05, .05), 0, 1)), (w.rng.uniform(-.04, .04), -.03, 0), LACE, .04)
    # What is left along the walls, narrowing toward the floor.
    for wall in (-1, 1):
        edge = lambda q, depth, wall=wall: _v(wall * (wide - depth * (.95 - .55 * q) * (1 + .12 * np.sin(q * 17))), top - .25 - 3.0 * q, .1 * np.sin(q * 5 + depth * 3))
        depths = (0, .25, .5, .75, 1)
        for depth in depths[1:]:
            w.thread([edge(q, depth) for q in np.linspace(0, 1, 11)], LACE)
        for q in np.linspace(.04, .98, 20):
            for a, b in zip(depths, depths[1:]):
                if w.rng.random() > .12:
                    w.hang(edge(q, a), edge(np.clip(q + w.rng.uniform(-.02, .02), 0, 1), b), (0, -.05, 0), LACE, .03)
    for s in np.linspace(.12, .88, 24):
        p, fall = lines[w.rng.integers(len(lines))](s), w.rng.uniform(.15, .8)
        w.loose_end(p, fall, w.rng.uniform(-.04, .04, 3), start=1.1)


def web_floor(w):
    """Silk matted over the floor where spiders come and go."""
    w.floor(1.95, 17, 9, first=.1)
    for _ in range(26):
        a, turn = w.rng.uniform(0, 2 * np.pi), w.rng.uniform(1.2, 3.6)
        p, q = (_v(np.cos(t), 0, np.sin(t)) * w.rng.uniform(.9, 2.1) + UP * .03 for t in (a, a + turn))
        w.thread([p, (p + q) / 2 * w.rng.uniform(.5, 1.2) + UP * .02, q], FINE)


def web_wall_small(w):
    """A torn cobweb sagging between two holds under the top of the wall."""
    w.sway = lambda p: _ease(.05, .4, 3.34 - p[1]) * (1 - _ease(.35, .68, abs(p[0])))
    curves = [lambda s, k=k: _v((-.68 + .05 * k) + (1.36 - .09 * k) * s, 3.34 - .13 * k - (.16 + .2 * k) * 4 * s * (1 - s), .05 + (.14 + .035 * k) * np.sin(np.pi * s)) for k in range(4)]
    for curve in curves:
        w.thread([curve(s) for s in np.linspace(0, 1, 11)], STAY)
    for upper, lower in zip(curves, curves[1:]):
        for s in np.linspace(.06, .94, 12):
            w.hang(upper(s), lower(np.clip(s + w.rng.uniform(-.04, .04), 0, 1)), (w.rng.uniform(-.03, .03), 0, .03), LACE, .05)
        for a, b in zip(np.linspace(.06, .94, 12), np.linspace(.06, .94, 12)[1:]):
            if w.rng.random() > .15:
                w.hang((upper(a) + lower(a)) / 2, (upper(b) + lower(b)) / 2, (0, .025, 0), FINE)
    for s in w.rng.uniform(.1, .9, 10):
        p, fall = curves[-1](s), w.rng.uniform(.12, .6)
        w.loose_end(p, fall, _v(w.rng.uniform(-.04, .04), 0, .02), start=1.1, bead=.25)


def web_wall_large(w):
    """An orb web on a bare wall, its hub standing out from it."""
    hub = _v(.05, 2.3, .26)
    w.sway = lambda p: .8 * _ease(.1, .35, np.hypot(p[0] - hub[0], p[1] - hub[1])) * (1 - _ease(.6, .97, np.hypot(p[0] - hub[0], p[1] - hub[1])))
    _wall_orb(w, hub, 15, (.12, .2, .29, .38, .48, .58, .69, .81, .92), 1.05, 1.3)


def cocoon_hanging(w):
    for body, count in zip(den.HUNG, (92, 44)):
        w.wrap(body, count, .5)
        w.fuzz(body, count // 4)
    w.lengthwise(den.HUNG[0], 18)
    w.trail(den.HUNG[1], 7, (.2, .5))
    w.ceiling((.04, 5.0, 0))


def egg_sac_hanging(w):
    w.wrap(den.EGG_SAC, 110, .9, (.02, .98), (.02, .1))
    w.lengthwise(den.EGG_SAC, 34, (.03, .1))
    w.fuzz(den.EGG_SAC, 26)
    w.trail(den.EGG_SAC, 9, (.2, .6), (.02, .3))
    w.ceiling((0, 4.7, 0), 9)


def cocoon_bundle_hanging(w):
    for body in den.catches():
        w.wrap(body, 42, .3)
        w.fuzz(body, 9)
        w.lengthwise(body, 8)
        top = body.path[0]
        for _ in range(5):
            w.thread([top + w.rng.uniform(-.06, .06, 3), top * .55 + _v(0, 4.95, 0) * .45, _v(0, 4.95, 0) + w.rng.uniform(-.03, .03, 3)], LACE)
    w.ceiling((0, 4.95, 0))


def cocoon_torn_hanging(w):
    def open_(p):
        return np.linalg.norm(np.asarray(p) - _v(0, 3.45, .62)) < .56
    w.wrap(den.TORN, 84, .5, avoid=open_)
    w.lengthwise(den.TORN, 16, avoid=open_)
    w.fuzz(den.TORN, 24, avoid=open_)
    w.trail(den.TORN, 26, (.3, 1.0), (.72, .98))
    for _ in range(12):
        t = w.rng.uniform(0, 2 * np.pi)
        p = _v(np.cos(t) * .5, 3.45 + np.sin(t) * .5, .62)
        w.thread([p, p + _v(0, -.12, .1), p + _v(w.rng.uniform(-.08, .08), -w.rng.uniform(.2, .5), .08)], FINE, 1, .4, free=2)
    w.ceiling((0, 4.88, 0))


def silk_scrap(w):
    """A scrap torn out of a web (1 m long): a few limp strands with bits of lace between them, what flies when a sac
    bursts."""
    rng = w.rng
    strands = []
    for k in range(5):
        x, z = (k - 2) * .1, .05 * (-1) ** k
        low, high = rng.uniform(.05, .2), rng.uniform(.75, 1.05)
        path = kit.spline(np.array([(x + rng.uniform(-.05, .05), low, z), (x * 1.3, .4, z + .1), (x * .8 + .08, .65, z - .06), (x * .5 + .1, high, z)]), 12)
        w.thread(path, FINE, .5, .5, free=1)
        strands.append(path)
    for one, other in zip(strands, strands[1:]):
        for k in range(2, 11, 2):
            if rng.random() < .75:
                w.hang(one[k], other[k + rng.integers(-1, 2)], (0, -.04, .02), .006)


PIECES = {f.__name__: f for f in (
    spider_nest_sac, spider_nest_stays, spider_nest_base, egg_clutch, egg_clutch_hatched, egg_heap,
    web_funnel, web_hammock, web_drapes, web_bundle, web_eggs, web_corner_small, web_corner_large, web_wall_small, web_wall_large, web_corner_lair, web_passage, web_floor, cocoon_hanging, egg_sac_hanging, cocoon_bundle_hanging, cocoon_torn_hanging, silk_scrap)}


def weave(name):
    web = Web(name)
    PIECES[name](web)
    return web.threads


if __name__ == '__main__':
    with open(sys.argv[1], 'w') as out:
        json.dump({name: weave(name) for name in PIECES}, out)
