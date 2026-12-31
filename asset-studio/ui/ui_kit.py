"""Renders the game's UI kit into assets/ui-kit/: hand-carved wooden frames with oversized gold curls, recessed
translucent item slots, wooden and gold plaques, curl-ended dividers, a scalloped header band, a tone-on-tone
backdrop, and the quiet pieces in-game UI is built from: feathered dark shades and thin carved outlines.

Everything is drawn from signed distance fields, supersampled and box-filtered, so the kit is our own art (CC0)
and can be re-rendered at any time. Shapes get their depth from height fields lit by one top-left light, the
same direction for every piece. Outlines wander and chip like hand-cut wood, ornaments are chunky and exaggerated,
and every corner's curls differ a little. Run:
    ./.venv/bin/python asset-studio/ui/ui_kit.py [out_dir]
"""
import argparse
import math
from pathlib import Path

import numpy as np
from PIL import Image

SS = 3  # supersampling per output pixel
LIGHT = np.array([-0.45, -0.75, 0.62]) / np.linalg.norm([-0.45, -0.75, 0.62])
WOBBLE = 5.0  # px the outlines of large pieces wander, like hand-cut wood
CHUNK = 1.7  # how much thicker than plain ornament, rims and bevels are drawn
ASYM = 1.0  # how much each corner's curls differ from the others
FRAME = 320  # panel_frame texture size; its 9-slice margin is 112


def color(hex_code):
    return np.array([int(hex_code[i:i + 2], 16) / 255 for i in (1, 3, 5)])


INK = color('#120b06')
WOOD_DEEP = color('#2b1d12')
WOOD_DARK = color('#3d2a1a')
WOOD = color('#5b4129')
WOOD_LIGHT = color('#8a6842')
LEATHER = color('#2a1d14')
RECESS = color('#18110b')
BRONZE = color('#6b4a22')
GOLD_DARK = color('#7a531b')
GOLD = color('#c99a42')
GOLD_LIGHT = color('#f6d684')
OCHRE = color('#b8862c')
GLOW = color('#fff3d2')
BACKDROP = color('#3a2819')
SHADE = color('#140c07')


# ---------------------------------------------------------------- canvas and compositing

class Canvas:
    """A supersampled RGBA layer stack; coordinates are in output pixels."""

    def __init__(self, width, height):
        self.width, self.height = width, height
        ys, xs = np.mgrid[0:height * SS, 0:width * SS].astype(np.float64)
        self.x = (xs + 0.5) / SS
        self.y = (ys + 0.5) / SS
        self.rgba = np.zeros((height * SS, width * SS, 4))

    def over(self, rgb, alpha):
        """Composites straight-alpha `rgb` (HxWx3 or a color) with coverage `alpha` over the layer."""
        composite(self.rgba, rgb, alpha)

    def save(self, path):
        h, w = self.height, self.width
        img = self.rgba.reshape(h, SS, w, SS, 4)
        # Average premultiplied color so transparent samples do not darken edges.
        premult = img[..., :3] * img[..., 3:4]
        alpha = img[..., 3].mean(axis=(1, 3))
        rgb = premult.mean(axis=(1, 3)) / np.maximum(alpha[..., None], 1e-6)
        out = np.dstack([rgb, alpha])
        Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8), 'RGBA').save(path)
        print(f'wrote {path} ({w}x{h})')


def composite(rgba, rgb, alpha):
    """Composites straight-alpha `rgb` (HxWx3 or a color) with coverage `alpha` over the straight-alpha `rgba`."""
    rgb = np.broadcast_to(rgb, rgba[..., :3].shape)
    a = np.clip(alpha, 0, 1)[..., None]
    below = rgba[..., 3:4]
    out = a + below * (1 - a)
    rgba[..., :3] = (rgb * a + rgba[..., :3] * below * (1 - a)) / np.maximum(out, 1e-6)
    rgba[..., 3:4] = out


def smooth(edge0, edge1, value):
    t = np.clip((value - edge0) / (edge1 - edge0), 0, 1)
    return t * t * (3 - 2 * t)


def fill(distance):
    """Antialiased coverage of the inside (distance < 0) of a field in output pixels."""
    return np.clip(0.5 - distance * SS, 0, 1)


def mix(a, b, t):
    t = np.asarray(t)[..., None] if np.ndim(t) else t
    return a * (1 - t) + b * t


# ---------------------------------------------------------------- distance fields

def round_rect(x, y, x0, y0, x1, y1, radius):
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    hx, hy = (x1 - x0) / 2 - radius, (y1 - y0) / 2 - radius
    qx, qy = np.abs(x - cx) - hx, np.abs(y - cy) - hy
    return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - radius


def box(c, x0, y0, x1, y1, radius, seed=0, amount=1.0):
    """A rounded slab outline, roughened like hand-cut wood; small pieces pass a lower `amount`."""
    return rough(c, round_rect(c.x, c.y, x0, y0, x1, y1, radius), seed, amount)


def rough(c, distance, seed, amount=1.0):
    """Hand-cut irregularity: a slow wander of the outline plus small chips, different along every edge."""
    wander = noise(c, 52, 1000 + seed, octaves=2) * 2 - 1
    chips = noise(c, 9, 2000 + seed, octaves=1) * 2 - 1
    return distance + WOBBLE * amount * (wander + 0.35 * chips)


def polygon(x, y, points):
    """Signed distance to a closed polygon (negative inside)."""
    points = np.asarray(points, dtype=np.float64)
    distance = np.full(x.shape, np.inf)
    inside = np.zeros(x.shape, dtype=bool)
    for i in range(len(points)):
        a, b = points[i], points[(i + 1) % len(points)]
        distance = np.minimum(distance, segment(x, y, a, b))
        crosses = ((a[1] > y) != (b[1] > y)) & (x < (b[0] - a[0]) * (y - a[1]) / (b[1] - a[1] + 1e-12) + a[0])
        inside ^= crosses
    return np.where(inside, -distance, distance)


def segment(x, y, a, b):
    bax, bay = b[0] - a[0], b[1] - a[1]
    pax, pay = x - a[0], y - a[1]
    h = np.clip((pax * bax + pay * bay) / (bax * bax + bay * bay + 1e-12), 0, 1)
    return np.hypot(pax - bax * h, pay - bay * h)


def polyline(x, y, points):
    distance = np.full(x.shape, np.inf)
    for a, b in zip(points[:-1], points[1:]):
        distance = np.minimum(distance, segment(x, y, a, b))
    return distance


def scroll(start, heading, radius, turns, lead=0.0, steps=90):
    """A C-scroll: an optional straight lead along `heading`, then a spiral that curls toward the side its sign picks."""
    hx, hy = math.cos(heading), math.sin(heading)
    points = [start, (start[0] + hx * lead, start[1] + hy * lead)]
    side = 1 if radius > 0 else -1
    radius = abs(radius)
    px, py = -hy * side, hx * side
    end = points[-1]
    center = (end[0] + px * radius, end[1] + py * radius)
    angle0 = math.atan2(end[1] - center[1], end[0] - center[0])
    for i in range(1, steps + 1):
        t = i / steps
        r = radius * (1 - 0.72 * t)
        angle = angle0 + side * t * turns * 2 * math.pi
        points.append((center[0] + r * math.cos(angle), center[1] + r * math.sin(angle)))
    return points


def noise(c, scale, seed, octaves=4):
    """Fractal value noise in [0, 1], seeded so every render matches; `scale` is the coarsest cell in pixels."""
    rng = np.random.default_rng(seed)
    total = np.zeros(c.x.shape)
    amplitude, weight = 1.0, 0.0
    for octave in range(octaves):
        cells = scale / 2 ** octave
        grid = rng.random((int(c.height / cells) + 3, int(c.width / cells) + 3))
        gx, gy = c.x / cells, c.y / cells
        ix, iy = gx.astype(int), gy.astype(int)
        fx, fy = gx - ix, gy - iy
        fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
        top = grid[iy, ix] * (1 - fx) + grid[iy, ix + 1] * fx
        bottom = grid[iy + 1, ix] * (1 - fx) + grid[iy + 1, ix + 1] * fx
        total += (top * (1 - fy) + bottom * fy) * amplitude
        weight += amplitude
        amplitude *= 0.5
    return total / weight


def lit(height, strength, samples=SS):
    """Lambert shading of a height field (in output pixels of rise, sampled `samples` times per pixel), 1.0 for a
    flat surface."""
    gy, gx = np.gradient(height * samples)
    normal = np.dstack([-gx * strength, -gy * strength, np.ones_like(height)])
    normal /= np.linalg.norm(normal, axis=2, keepdims=True)
    return (normal @ LIGHT) / LIGHT[2]


def texture(c, seed, amount):
    """Painted unevenness across a surface."""
    return 1 + (noise(c, 28, seed) - 0.5) * amount


# ---------------------------------------------------------------- shared pieces

def drop_shadow(c, distance, offset=5, spread=7, opacity=0.6):
    """A soft shadow below a shape, from its distance field shifted down by `offset`."""
    shifted = np.roll(distance, int(offset * SS), axis=0)
    c.over(INK, opacity * (1 - smooth(-2, spread, shifted)) ** 1.5)


def emboss_gold(c, distance, width, outline=1.4, dark=GOLD_DARK, mid=GOLD, light=GOLD_LIGHT, opacity=1.0):
    """Rounded raised strokes along a centerline distance field, outlined in ink so they read on any wood."""
    c.over(INK * 1.4, fill(distance - width - outline) * 0.85 * opacity)
    tube = np.sqrt(np.clip(1 - (distance / width) ** 2, 0, 1)) * width
    shade = np.clip(lit(tube, 1.4), 0, 2)
    tone = mix(dark, mid, np.clip(shade, 0, 1)) + (light - mid) * np.clip(shade - 1, 0, 1)[..., None] * 2.2
    c.over(np.clip(tone, 0, 1), fill(distance - width) * opacity)


def raised(c, distance, height, dark, light, outline=1.4):
    """A raised solid (stud, rivet, rosette) shaded from its own bevel."""
    c.over(INK, fill(distance - outline) * 0.9)
    shade = np.clip(lit(smooth(0, height, -distance) * height, 1.2), 0, 2)
    c.over(np.clip(mix(dark, light, np.clip(shade - 0.25, 0, 1)), 0, 1), fill(distance))


def corner_scrolls(x, y, band, variation, size=1.0):
    """Top-left corner ornament in local coordinates: scrolls running out along both edges and a corner rosette.
    `variation` in [-1, 1] makes each corner's curls a little different."""
    mid = band / 2
    v = variation * ASYM
    radius = (14 + 11 * (CHUNK - 1)) * (1 + 0.18 * v) * size
    turns = 1.2 + 0.25 * v
    lead = max(8, 30 - 30 * (CHUNK - 1)) * (1 - 0.2 * v) * size
    top = scroll((mid + 10 * size, mid), 0.0, -radius, turns, lead=lead)
    side = scroll((mid + 10 * size, mid), 0.0, -radius * (1 - 0.25 * v), turns - 0.15 * v, lead=lead * (1 + 0.25 * v))
    left = [(py, px) for px, py in side]
    inner_top = scroll((mid + 14 * size, mid + 8 * size), 0.0, 7.5 * CHUNK ** 0.5 * size, 0.95, lead=10 * size)
    inner_left = [(py, px) for px, py in inner_top]
    strokes = np.minimum.reduce([polyline(x, y, s) for s in (top, left, inner_top, inner_left)])
    rosette = (np.abs(x - mid) + np.abs(y - mid) - 13 * CHUNK ** 0.5 * size) / math.sqrt(2)
    return strokes, rosette


def corner_coordinates(c, corner):
    x = c.x if corner[0] == 0 else c.width - c.x
    y = c.y if corner[1] == 0 else c.height - c.y
    return x, y


CORNER_VARIATIONS = {(0, 0): 0.0, (1, 0): 1.0, (0, 1): -1.0, (1, 1): 0.5}


def carved_band(c, outer, inner, base, bevel):
    """A raised wooden band between two distance fields, bevelled on both edges."""
    height = smooth(0, bevel, -outer) * smooth(0, bevel, inner) * bevel
    shade = lit(height, 1.3)
    tone = base * (0.86 + 0.28 * smooth(c.height, 0, c.y))[..., None] * texture(c, 7, 0.18)[..., None]
    return np.clip(tone * np.clip(shade, 0.35, 1.6)[..., None], 0, 1)


# ---------------------------------------------------------------- kit pieces

def panel_frame(out):
    """Framed window for menus: translucent leather interior, carved wooden band, gold inlay and four corner
    ornaments. 9-slice 112."""
    c = Canvas(FRAME, FRAME)
    edge = 30
    band = int(round(24 + 20 * (CHUNK - 1)))
    outer = box(c, edge, edge, FRAME - edge, FRAME - edge, 18, seed=1)
    inner = box(c, edge + band, edge + band, FRAME - edge - band, FRAME - edge - band, 10, seed=2)
    drop_shadow(c, outer, offset=6, spread=12, opacity=0.65)
    c.over(INK, fill(outer - 1.5 * CHUNK) * (1 - fill(inner)))
    c.over(carved_band(c, outer, inner, WOOD, band * 0.22), fill(outer) * (1 - fill(inner)))
    # The interior lets the scene through a little; it darkens under the frame like a recess.
    depth = np.clip(-inner, 0, None)
    shadow = 1 - 0.55 * np.exp(-depth / 10) - 0.25 * np.exp(-depth / 34)
    interior = LEATHER * texture(c, 3, 0.16)[..., None] * shadow[..., None]
    c.over(interior, fill(inner) * (0.86 + 0.12 * np.exp(-depth / 16)))
    emboss_gold(c, np.abs(inner + 2.5), 1.6 * CHUNK ** 0.5, outline=0.8)
    c.over(WOOD_DEEP, fill(np.abs(outer + 7) - 0.8) * 0.7)
    for corner, variation in CORNER_VARIATIONS.items():
        x, y = corner_coordinates(c, corner)
        strokes, rosette = corner_scrolls(x - edge, y - edge, band, variation)
        emboss_gold(c, strokes, 2.8 * CHUNK)
        raised(c, rosette, 6 * CHUNK, GOLD_DARK, GOLD_LIGHT, outline=1.6)
    c.save(out / 'panel_frame.png')


def outline_frame(out):
    """A thin carved bronze line with small curls on its corners and nothing inside: groups content in-game without
    walling it in. 9-slice 64."""
    c = Canvas(192, 192)
    edge = 22
    line = box(c, edge, edge, 192 - edge, 192 - edge, 12, seed=71, amount=0.35)
    emboss_gold(c, np.abs(line), 1.3, outline=0.9, dark=BRONZE * 0.8, mid=BRONZE * 1.35, light=GOLD, opacity=0.9)
    for corner, variation in CORNER_VARIATIONS.items():
        x, y = corner_coordinates(c, corner)
        strokes, rosette = corner_scrolls(x - edge, y - edge, 0, variation, size=0.55)
        emboss_gold(c, strokes, 1.9, outline=1.0, dark=BRONZE * 0.8, mid=GOLD_DARK * 1.4, light=GOLD, opacity=0.95)
        raised(c, rosette, 3, BRONZE, GOLD, outline=1.0)
    c.save(out / 'outline_frame.png')


def shade(out):
    """A feathered dark area: in-game structure from darkness rather than frames, the scene still showing through
    its edges. 9-slice 56."""
    c = Canvas(160, 160)
    inside = round_rect(c.x, c.y, 28, 28, 132, 132, 20)
    alpha = 0.72 * (1 - smooth(-12, 26, inside)) * texture(c, 81, 0.12)
    c.over(SHADE, alpha)
    c.save(out / 'shade.png')


# The hand-cut outline of each piece that has a focus highlight, shared so the highlight always repeats it.
PLAQUE = dict(edge=8, radius=14, seed=11, amount=0.45)
PLAY_PLAQUE = PLAQUE | dict(radius=20)
SLOT = dict(edge=6, radius=14, seed=31, amount=0.4)
CARD = dict(edge=4, radius=12, seed=41, amount=0.4)


def piece_outline(c, edge, radius, seed, amount, sink=0):
    """A piece's outline, `edge` px inside its texture; `sink` drops its top edge."""
    return box(c, edge, edge + sink, c.width - edge, c.height - edge, radius, seed=seed, amount=amount)


def plaque(out, name, base, rim, state='normal', tall=False):
    """A wooden (or gold) button plaque with end-cap studs. 9-slice: 34/26, or 56/32 for the title."""
    h = 132 if tall else 80
    c = Canvas(200, h)
    outline = PLAY_PLAQUE if tall else PLAQUE
    edge = outline['edge']
    sink = 2 if state == 'pressed' else 0
    resting = piece_outline(c, **outline)
    shape = piece_outline(c, **outline, sink=sink)
    drop_shadow(c, resting, offset=4 - sink, spread=6, opacity=0.55)
    c.over(INK, fill(shape - 1.6 * CHUNK))
    bevel = (4 if state != 'pressed' else 2.5) * CHUNK
    height = smooth(0, bevel, -shape) * bevel
    shading = lit(height if state != 'pressed' else -height, 1.4)
    brighten = {'normal': 1.0, 'hover': 1.18, 'pressed': 0.82, 'disabled': 0.6}[state]
    vertical = (1.12 - 0.3 * (c.y - edge) / (h - 2 * edge))[..., None]
    tone = base * brighten * vertical * texture(c, 11, 0.12)[..., None]
    if state == 'disabled':
        tone = mix(tone, tone.mean(axis=2, keepdims=True).repeat(3, axis=2), 0.7)
    c.over(np.clip(tone * np.clip(shading, 0.4, 1.7)[..., None], 0, 1), fill(shape))
    rim_tone = rim * (1.35 if state == 'hover' else 1.0) * (0.55 if state == 'disabled' else 1.0)
    c.over(np.clip(rim_tone, 0, 1), fill(np.abs(shape + 5) - 0.9 * CHUNK) * 0.95)
    # End caps inside the 9-slice margins: diamond studs.
    for side in (-1, 1):
        cx = 100 + side * (100 - edge - (28 if tall else 15))
        stud = (np.abs(c.x - cx) + np.abs(c.y - h / 2 - sink) - (13 if tall else 6.5) * CHUNK ** 0.5) / math.sqrt(2)
        raised(c, stud, 3, np.clip(rim_tone * 0.55, 0, 1), np.clip(rim_tone * 1.5, 0, 1), outline=1.2)
    c.save(out / f'{name}_{state}.png')


FOCUS_PAD = 12  # room for a focus highlight's halo around the piece it belongs to


def focus(out, name, width, height, edge, radius, seed, amount, rim, tone=GOLD_LIGHT):
    """The highlight of a focused or selected piece: a fine bright line on its own hand-cut outline and a faint warm
    halo, hollow inside. It repeats the outline of the `width` x `height` piece from the same `edge`, `radius`, `seed`
    and `amount`, drawn `rim` px inside it. Its 9-slice is the piece's plus FOCUS_PAD on every side."""
    piece = Canvas(width, height)
    cut = piece_outline(piece, edge, radius, seed, amount) - round_rect(piece.x, piece.y, edge, edge, width - edge, height - edge, radius)
    c = Canvas(width + 2 * FOCUS_PAD, height + 2 * FOCUS_PAD)
    near, x1, y1 = edge + FOCUS_PAD, width - edge + FOCUS_PAD, height - edge + FOCUS_PAD
    shape = round_rect(c.x, c.y, near, near, x1, y1, radius) + np.pad(cut, FOCUS_PAD * SS, mode='edge')
    c.over(tone, np.where(shape > 0, 0.5 * np.exp(-shape / 4) * smooth(edge + FOCUS_PAD, 4, shape), 0.22 * np.exp(shape / 6)))
    c.over(tone, fill(np.abs(shape + rim) - 1.3))
    c.save(out / f'{name}.png')


def link_focus(out):
    """What a focused text link gets in place of an outline, having no shape of its own: a gold underline that fades
    out at both ends over a faint warm glow. Drawn for a 100 px tall link and stretched to its width."""
    c = Canvas(280, 100)
    across = np.clip(1 - np.abs(c.x - 140) / 132, 0, 1)
    c.over(GOLD, 0.2 * smooth(0, 0.8, across) * np.exp(-((c.y - 80) / 13) ** 2))
    c.over(GOLD_LIGHT, fill(np.abs(c.y - 80) - 1.6) * smooth(0, 0.3, across))
    c.save(out / 'link_focus.png')


def slot(out, name, gilded):
    """A recessed item slot whose dark interior lets the scene through; a gilded slot has a gold lip instead of a wooden
    one. The interior stays the same, because its color belongs to the item's quality. 9-slice 26."""
    c = Canvas(128, 128)
    lip_width = 4 * CHUNK
    outer = piece_outline(c, **SLOT)
    inner = piece_outline(c, SLOT['edge'] + lip_width, SLOT['radius'] - 3, seed=32, amount=0.4)
    c.over(INK, fill(outer - 1.2) * 0.75)
    # The lip catches light on its lower edge, the way a niche cut into wood does.
    lip = smooth(0, lip_width, -outer) * lip_width
    lip_shade = np.clip(lit(-lip, 1.2), 0.3, 1.8)
    lip_tone = GOLD if gilded else WOOD_DARK
    c.over(np.clip(lip_tone * lip_shade[..., None], 0, 1), fill(outer) * (1 - fill(inner)) * (1 if gilded else 0.9))
    depth = np.clip(-inner, 0, None)
    lift = np.exp(-((c.x - 64) ** 2 + (c.y - 76) ** 2) / (2 * 44 ** 2))
    tone = np.broadcast_to(RECESS, c.rgba[..., :3].shape) * (1 + 0.5 * lift)[..., None]
    opacity = 0.55
    # Inner shadow falls from the top edge, deepest where the lip overhangs.
    top_bias = 1 + 0.6 * smooth(64, 10, c.y)
    shadow = 1 - 0.6 * np.exp(-depth / (5 * top_bias)) - 0.3 * np.exp(-depth / 18)
    tone = tone * shadow[..., None] * texture(c, 5, 0.08)[..., None]
    c.over(np.clip(tone, 0, 1), fill(inner) * (opacity + (1 - opacity) * np.exp(-depth / 8)))
    c.save(out / f'{name}.png')
    if gilded:
        return
    # The interior alone in white, which an item's quality colors without touching the lip.
    c = Canvas(128, 128)
    c.over(np.array([1, 1, 1]), fill(inner))
    c.save(out / 'slot_tint.png')


def card(out):
    """A recessed translucent card with a bronze rim and rivets in its corners. 9-slice 24."""
    c = Canvas(96, 96)
    shape = piece_outline(c, **CARD)
    c.over(INK, fill(shape - 1.4) * 0.8)
    depth = np.clip(-shape, 0, None)
    tone = RECESS * 1.35 * (1 - 0.45 * np.exp(-depth / 7))[..., None] * texture(c, 9, 0.1)[..., None]
    c.over(np.clip(tone, 0, 1), fill(shape) * 0.7)
    c.over(BRONZE, fill(np.abs(shape + 2.2) - 0.9 * CHUNK ** 0.5))
    for cx in (14, 82):
        for cy in (14, 82):
            rivet = np.hypot(c.x - cx, c.y - cy) - 3.4 * CHUNK ** 0.5
            raised(c, rivet, 2.5, GOLD_DARK, GOLD_LIGHT, outline=1.0)
    c.save(out / 'card.png')


def divider(out):
    """A gold rule with scrolls at both ends. 9-slice 80 left/right."""
    c = Canvas(400, 40)
    rule = segment(c.x, c.y, (60, 20), (340, 20))
    left = scroll((60, 20), math.pi, 7 * CHUNK ** 0.5, 1.1, lead=16)
    left_lower = scroll((54, 20), math.pi, -5 * CHUNK ** 0.5, 0.9, lead=6)
    right = [(400 - px, py) for px, py in left]
    right_lower = [(400 - px, py) for px, py in left_lower]
    strokes = np.minimum.reduce([rule, polyline(c.x, c.y, left), polyline(c.x, c.y, right),
                                 polyline(c.x, c.y, left_lower), polyline(c.x, c.y, right_lower)])
    emboss_gold(c, strokes, 1.6 * CHUNK ** 0.5, outline=1.0)
    for cx in (66, 334):
        diamond = (np.abs(c.x - cx) + np.abs(c.y - 20) - 5 * CHUNK ** 0.5) / math.sqrt(2)
        raised(c, diamond, 3, GOLD_DARK, GOLD_LIGHT, outline=1.0)
    c.save(out / 'divider.png')


def tab_pennant(out):
    """The open tab's marker: a swallowtail pennant of dark cloth with a gold hem, hanging from the top edge of the
    screen in front of the header band and past its scallops. Soft folds run down it. 9-slice 44 left/right, 8 top,
    70 bottom, so it widens with its word and its tails keep their cut."""
    c = Canvas(230, 196)
    shape = rough(c, polygon(c.x, c.y, [(20, -20), (210, -20), (210, 178), (115, 140), (20, 178)]) - 3, 71, amount=0.35)
    drop_shadow(c, shape, offset=6, spread=10, opacity=0.6)
    c.over(INK, fill(shape - 1.6))
    folds = 0.5 + 0.5 * np.cos((c.x - 115) / 190 * np.pi * 4)
    tone = mix(RECESS, WOOD_DARK, np.clip(0.25 + 0.6 * folds * smooth(0, 5, -shape), 0, 1)) * texture(c, 7, 0.12)[..., None]
    c.over(np.clip(tone * (1.05 - 0.25 * c.y / c.height)[..., None], 0, 1), fill(shape))
    emboss_gold(c, np.where(c.y > 4, np.abs(shape + 9), np.inf), 1.9, outline=1.0)
    c.save(out / 'tab_pennant.png')


def header_band(out):
    """A tileable carved header strip whose lower edge hangs in scalloped tongues, each holding a gold scroll, with a
    gold rim along the whole silhouette. Its top 88 px stay clear for a centered screen title. Tiles horizontally
    every 256 px."""
    c = Canvas(256, 148)
    band_bottom = 100
    tongues = np.full(c.x.shape, np.inf)
    for i in range(-1, 6):
        tongues = np.minimum(tongues, np.hypot((c.x - (i * 64 + 32)) / 1.15, c.y - band_bottom) - 21)
    body = rough(c, np.minimum(c.y - band_bottom, tongues), 61, amount=0.7)
    drop_shadow(c, body, offset=7, spread=12, opacity=0.75)
    c.over(INK, fill(body - 1.8 * CHUNK))
    height = smooth(0, 6 * CHUNK, -body) * 6 * CHUNK
    shading = np.clip(lit(height, 1.3), 0.35, 1.6)
    tone = WOOD_LIGHT * (1.05 - 0.45 * c.y / 148)[..., None] * texture(c, 13, 0.14)[..., None]
    c.over(np.clip(tone * shading[..., None], 0, 1), fill(body))
    strokes = np.where(c.y > 30, np.abs(body + 5), np.inf)
    for i in range(-1, 6):
        curl = scroll((i * 64 + 20, band_bottom + 2), 0.0, -7.5 * CHUNK ** 0.5, 1.05, lead=12)
        strokes = np.minimum(strokes, polyline(c.x, c.y, curl))
    emboss_gold(c, strokes, 1.8 * CHUNK ** 0.5, outline=1.0)
    c.save(out / 'header_band.png')


def arrow(out):
    """Carousel arrows: a chunky carved gold dart, drawn pointing right and mirrored for the left one."""
    c = Canvas(64, 64)
    shape = rough(c, polygon(c.x, c.y, [(16, 9), (53, 32), (16, 55), (26, 32)]) - 3.5, 91, amount=0.25)
    drop_shadow(c, shape, offset=3, spread=4, opacity=0.55)
    raised(c, shape, 6, GOLD_DARK, GOLD_LIGHT, outline=2.2)
    c.save(out / 'arrow_right.png')
    Image.open(out / 'arrow_right.png').transpose(Image.FLIP_LEFT_RIGHT).save(out / 'arrow_left.png')


def disc(c, x, y, radius):
    return np.hypot(c.x - x, c.y - y) - radius


def rect(c, x0, y0, x1, y1, radius=0.0):
    return round_rect(c.x, c.y, x0, y0, x1, y1, radius)


def capsule(c, a, b, radius):
    return segment(c.x, c.y, a, b) - radius


def poly(c, points, grow=0.0):
    return polygon(c.x, c.y, points) - grow


def cut(shape, *holes):
    """`shape` with every hole carved out of it."""
    for hole in holes:
        shape = np.maximum(shape, -hole)
    return shape


def star(cx, cy, outer, inner):
    """The corners of a four-pointed star, its first tip straight up."""
    return [(cx + (outer if k % 2 == 0 else inner) * math.cos(-math.pi / 2 + k * math.pi / 4),
             cy + (outer if k % 2 == 0 else inner) * math.sin(-math.pi / 2 + k * math.pi / 4)) for k in range(8)]


def icon_shapes(c):
    """Chunky silhouettes on a 96 px canvas, each with the roughness seed that keeps its outline when the set changes.

    The touch technique button's (K) glyphs: a melee weapon's technique, a crossbow's bolt shot and a spell. The class moves (L): rage,
    protective burst, smoke bomb and shield charge. Then the other touch buttons: dodge, the floor map, the quick-item pouch and the run menu. Last the interact button's, one per thing
    the hero can do there: open a chest, open or close a door, unlock it with a key, pick its lock, drink from a fountain
    and trade with a shopkeeper."""
    union = np.minimum.reduce

    def padlock(cx, top, width):
        """A padlock `width` wide whose shackle tops out at `top`, with its keyhole cut through."""
        shackle = np.maximum(np.abs(disc(c, cx, top + 24, width / 2 - 9)) - 4.5, c.y - (top + 28))
        body = union([rect(c, cx - width / 2, top + 28, cx + width / 2, top + 66, 7), shackle])
        return cut(body, disc(c, cx, top + 42, 5), poly(c, [(cx - 2, top + 42), (cx + 2, top + 42), (cx + 4, top + 54),
                                                          (cx - 4, top + 54)]))

    def pan(cx):
        """A scale's pan hanging from the beam end at `cx`."""
        bowl = np.maximum(disc(c, cx, 54, 16), 54 - c.y)
        return union([bowl, capsule(c, (cx, 28), (cx - 13, 54), 1.8), capsule(c, (cx, 28), (cx + 13, 54), 1.8)])

    def blade():
        """Sword pointing up and right, reflected for the crossed swords."""
        return union([poly(c, [(81, 13), (78, 35), (38, 67), (28, 57), (60, 17)], 1.5),
                      capsule(c, (19, 47), (49, 77), 4), capsule(c, (15, 81), (34, 62), 5), disc(c, 15, 81, 7)])

    def sound_wave(radius):
        return np.maximum(np.abs(disc(c, 41, 48, radius)) - 4.5, 41 + np.abs(c.y - 48) - c.x)

    return {
        'new_run': (union([blade(), poly(c, star(25, 23, 16, 5), 1.5)]), 125),
        'runs': (union([rect(c, 12, 68, 61, 80, 5), rect(c, 41, 14, 84, 26, 5),
                        cut(poly(c, [(33, 14), (75, 14), (63, 76), (20, 76)], 2),
                            capsule(c, (39, 38), (58, 38), 3), capsule(c, (36, 52), (53, 52), 3))]), 126),
        'book': (union([poly(c, [(10, 20), (28, 18), (43, 24), (43, 78), (26, 71), (10, 72)], 1),
                        poly(c, [(86, 20), (68, 18), (53, 24), (53, 78), (70, 71), (86, 72)], 1)]), 127),
        'audio': (union([poly(c, [(10, 36), (26, 36), (48, 16), (48, 80), (26, 60), (10, 60)], 2),
                         sound_wave(24), sound_wave(42)]), 128),
        'music': (union([disc(c, 21, 70, 13), disc(c, 66, 59, 13), capsule(c, (30, 26), (30, 70), 4),
                         capsule(c, (75, 16), (75, 59), 4), poly(c, [(26, 24), (79, 10), (79, 29), (26, 43)])]), 129),
        'effects': (union([blade(), np.fliplr(blade())]), 130),
        'voice': (cut(union([rect(c, 10, 16, 86, 68, 15), poly(c, [(22, 56), (22, 83), (56, 59)])]),
                      *[capsule(c, (x, y), (x, 84 - y), 4) for x, y in ((29, 37), (48, 29), (67, 37))]), 131),
        'interface': (union([capsule(c, (39, 17), (39, 63), 7), capsule(c, (13, 49), (36, 75), 6),
                             rect(c, 32, 40, 77, 80, 9), rect(c, 49, 32, 61, 60, 5), rect(c, 65, 36, 76, 62, 4)]), 132),
        'technique': (union([capsule(c, (22, 62), (65, 26), 5), capsule(c, (36, 76), (79, 40), 5)]), 111),
        'bolt': (union([capsule(c, (28, 68), (64, 32), 4.5), poly(c, [(80, 16), (56, 27), (69, 40)], 2.5),
                        poly(c, [(29, 67), (13, 63), (17, 55), (37, 59)], 2),
                        poly(c, [(29, 67), (33, 83), (41, 79), (37, 59)], 2)]), 108),
        'cast': (union([poly(c, star(44, 52, 34, 9), 1.5), poly(c, star(74, 22, 13, 4), 1)]), 113),
        'rage': (cut(poly(c, [(46, 8), (56, 26), (66, 20), (78, 46), (76, 66), (64, 82), (48, 88), (30, 82), (18, 64), (20, 44),
                              (30, 28), (36, 38)], 1.5),
                     poly(c, [(48, 46), (58, 62), (56, 74), (48, 79), (39, 74), (37, 62)], 1)), 121),
        'burst': (union([np.abs(disc(c, 48, 48, 19)) - 4.5, disc(c, 48, 48, 6)]
                        + [poly(c, [(48 + r * math.cos(a + t), 48 + r * math.sin(a + t)) for r, t in ((44, 0), (31, .34), (31, -.34))], 1)
                           for a in [k * math.pi / 3 + math.pi / 6 for k in range(6)]]), 122),
        'smoke': (union([cut(disc(c, 42, 58, 27), capsule(c, (27, 54), (33, 43), 3)), rect(c, 51, 24, 67, 38, 3),
                         capsule(c, (60, 26), (68, 15), 3), poly(c, star(77, 15, 12, 4), 1)]), 123),
        'charge': (union([poly(c, [(44, 14), (66, 20), (86, 14), (86, 48), (80, 66), (65, 82), (50, 66), (44, 48)], 1.5),
                          capsule(c, (12, 30), (32, 30), 4), capsule(c, (6, 48), (32, 48), 4),
                          capsule(c, (18, 66), (36, 66), 4)]), 124),
        'dodge': (union([poly(c, [(14, 20), (44, 48), (14, 76), (26, 48)], 3),
                         poly(c, [(46, 20), (76, 48), (46, 76), (58, 48)], 3)]), 107),
        'map': (cut(poly(c, [(14, 26), (36, 18), (60, 26), (82, 18), (82, 70), (60, 78), (36, 70), (14, 78)], 3),
                    union([rect(c, 34, 16, 37, 80, 1), rect(c, 59, 16, 62, 80, 1)])), 109),
        'pouch': (union([disc(c, 48, 58, 24), poly(c, [(32, 22), (64, 22), (54, 39), (66, 55), (30, 55), (42, 39)], 3)]), 110),
        'menu': (union([rect(c, 16, y, 80, y + 8, 3) for y in (18, 44, 70)]), 112),
        'chest': (cut(rect(c, 8, 22, 88, 82, 10), rect(c, 2, 40, 94, 44.5), np.abs(rect(c, 39, 33, 57, 57, 3)) - 2,
                      capsule(c, (48, 41), (48, 48), 2.5)), 115),
        'door': (cut(poly(c, [(22, 84), (22, 36)] + [(48 + 26 * np.cos(np.radians(a)), 36 - 26 * np.sin(np.radians(a)))
                                                     for a in range(180, -1, -15)] + [(74, 84)], 2),
                     poly(c, [(36, 80), (36, 40), (60, 30), (60, 84)])), 116),
        'key': (cut(union([disc(c, 28, 48, 18), capsule(c, (40, 48), (82, 48), 5.5), rect(c, 66, 48, 74, 64, 2),
                           rect(c, 54, 48, 61, 60, 2)]), disc(c, 26, 48, 7)), 117),
        'lockpick': (union([padlock(37, 16, 46), capsule(c, (44, 62), (80, 26), 3.4), capsule(c, (80, 26), (86, 34), 3.4),
                            capsule(c, (66, 52), (84, 70), 5.5)]), 118),
        'drink': (cut(poly(c, [(48, 10)] + [(48 + 24 * np.cos(np.radians(a)), 62 + 24 * np.sin(np.radians(a)))
                                            for a in range(-30, 211, 15)], 1.5),
                      capsule(c, (36, 62), (40, 74), 3)), 119),
        'trade': (union([rect(c, 46, 24, 50, 78, 1), rect(c, 30, 76, 66, 84, 3), capsule(c, (14, 28), (82, 28), 3.5),
                         disc(c, 48, 22, 6), pan(18), pan(78)]), 120),
    }


def icons(out):
    """The gold action and touch-button icons, and the gold coin."""
    c = Canvas(96, 96)
    for name, (shape, seed) in icon_shapes(c).items():
        c.rgba[:] = 0
        shape = rough(c, shape, seed, amount=0.18)
        drop_shadow(c, shape, offset=3, spread=4, opacity=0.5)
        raised(c, shape, 5, GOLD_DARK, GOLD_LIGHT, outline=2.2)
        c.save(out / f'icon_{name}.png')
    c = Canvas(52, 52)
    gem = poly(c, [(26, 3), (49, 26), (26, 49), (3, 26)], 1)
    raised(c, gem, 9, GOLD_DARK, GOLD_LIGHT, outline=3)
    c.save(out / 'slider_gem.png')
    # The same gem lit, for the slider in use: brighter facets in a thin pale outline.
    c = Canvas(52, 52)
    raised(c, gem, 9, GOLD, GLOW, outline=3)
    c.over(GLOW, fill(np.abs(gem - 0.5) - 1.3))
    c.save(out / 'slider_gem_focus.png')
    c = Canvas(32, 32)
    raised(c, disc(c, 16, 16, 12), 5, GOLD_DARK, GOLD_LIGHT, outline=2)
    c.over(GOLD_DARK, fill(np.abs(disc(c, 16, 16, 7)) - 0.9) * 0.7)
    c.save(out / 'coin.png')


def slot_marks(out):
    """
    The outlined check and cross of an item slot's corner, legible on bright and dark item models. The cross is white too:
    the slot tints it with the palette's refusal color.
    """
    for name, strokes in {'icon_equipped': [[(7, 16), (14, 23), (27, 8)]],
                          'icon_unwearable': [[(8, 7), (26, 25)], [(26, 7), (8, 25)]]}.items():
        c = Canvas(34, 32)
        mark = np.minimum.reduce([polyline(c.x, c.y, stroke) for stroke in strokes])
        c.over(color('#000000'), fill(mark - 6))
        c.over(color('#ffffff'), fill(mark - 3))
        c.save(out / f'{name}.png')
    # The carved gold triangle on gear that beats what the hero wears.
    c = Canvas(34, 32)
    mark = polygon(c.x, c.y, [(17, 9), (26, 23), (8, 23)]) - 3
    c.over(color('#000000'), fill(mark - 2.5))
    raised(c, mark, 4, GOLD_DARK, GOLD_LIGHT, outline=0)
    c.save(out / 'icon_better.png')


def backdrop(out):
    """A tileable warm-wood backdrop with low tone-on-tone scroll relief, 256 px square."""
    c = Canvas(256, 256)
    tone = BACKDROP * (0.9 + 0.2 * noise(c, 64, 21))[..., None]
    strokes = np.full(c.x.shape, np.inf)
    for (mx, my), side in [((64, 80), 1), ((192, 208), -1)]:
        for ox in (-256, 0, 256):
            for oy in (-256, 0, 256):
                for heading in (0.0, math.pi):
                    curl = scroll((mx + ox, my + oy), heading, side * 30, 1.2, lead=34)
                    strokes = np.minimum(strokes, polyline(c.x, c.y, curl))
    width = 4.5 * CHUNK ** 0.5
    relief = np.sqrt(np.clip(1 - (strokes / width) ** 2, 0, 1)) * 3
    shading = lit(relief, 0.9)
    c.over(np.clip(tone * (1 + (shading - 1) * 0.5)[..., None] * (1 + 0.05 * (relief > 0))[..., None], 0, 1),
           np.ones(c.x.shape))
    c.save(out / 'backdrop.png')


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument('out', nargs='?', type=Path,
                        default=Path(__file__).resolve().parents[2] / 'assets' / 'ui-kit')
    out = parser.parse_args().out
    out.mkdir(parents=True, exist_ok=True)
    panel_frame(out)
    outline_frame(out)
    shade(out)
    for state in ('normal', 'hover', 'pressed', 'disabled'):
        plaque(out, 'button', WOOD, GOLD, state=state)
        plaque(out, 'button_primary', OCHRE, GOLD_DARK, state=state)
        plaque(out, 'button_play', OCHRE, GOLD_DARK, state=state, tall=True)
    focus(out, 'button_focus', 200, 80, **PLAQUE, rim=1)
    focus(out, 'button_play_focus', 200, 132, **PLAY_PLAQUE, rim=1)
    focus(out, 'card_focus', 96, 96, **CARD, rim=2.2)
    focus(out, 'slot_focus', 128, 128, **SLOT, rim=2, tone=GLOW)
    link_focus(out)
    slot(out, 'slot', gilded=False)
    slot(out, 'slot_gilded', gilded=True)
    card(out)
    divider(out)
    header_band(out)
    tab_pennant(out)
    arrow(out)
    icons(out)
    slot_marks(out)
    backdrop(out)


if __name__ == '__main__':
    main()
