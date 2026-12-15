"""Leather travel packs. Model in centimetres, with the outer flap facing +Z."""

import numpy as np
from core import kit
from items.solid import Assembly


def place(piece, pos, tilt=0):
    """Tilt a fitting in its local face plane before mounting it."""
    if tilt:
        piece.verts = piece.verts @ kit.rotation([0, 0, 1], tilt).T
    piece.verts += pos
    return piece


def padded(size, pos, slot):
    return kit.rounded_box(size, slot, pos, roundness=.34, n=16, rings=7)


def strap(path, width, slot="leather_dark"):
    return kit.sweep(path, kit.rect_profile(width, 1.2), slot, up=(0, 0, 1))


def buckle(x, y, z):
    """Cast frame and tongue over a pierced leather strap."""
    corners = [(-3, -2.6), (3, -2.6), (3.7, -1.9), (3.7, 1.9),
               (3, 2.6), (-3, 2.6), (-3.7, 1.9), (-3.7, -1.9)]
    frame = kit.sweep([(a, b, 0) for a, b in corners], kit.rect_profile(1.55, 1.25),
                      "gold", up=(0, 0, 1), closed=True)
    pin = kit.bevel_box((1.1, 3.5, 1.1), .23, "gold", (0, 1.1, .28))
    return place(kit.Piece.merge(frame, pin), (x, y, z))


def side_pocket():
    """A gusset with a buttoned fold, built looking at the pack's right side."""
    flap = kit.prism([(-8, 4), (-7, -1), (0, -3), (7, -1), (8, 4)], 2, "leather_light", .45)
    pieces = [padded((16, 18, 10), (0, 0, 2), "leather"),
              padded((17, 5, 11), (0, 7, 2), "leather_light"),
              place(flap, (0, 3, 6)), place(kit.stud(1.45, 1.45, "gold"), (0, 2.6, 7.1))]
    pocket = kit.Piece.merge(*pieces)
    x, y, z = pocket.verts.T
    x *= 1.04 - .07 * np.cos((y + 2) / 2)
    y += .09 * x
    z -= .012 * x ** 2
    pocket.verts = pocket.verts @ kit.rotation([0, 1, 0], 90).T
    return pocket


def bedroll():
    """Bound wool, pinched under the two ties and rolled at both ends."""
    profile = kit.ring_profile(8, 8, 14)
    roll = kit.sweep([(x, 0, 0) for x in (-30, -28, -17, -13, 0, 13, 17, 28, 30)],
                     profile, "cloth", scale=[.88, 1, .97, .97, 1.03, .97, .97, 1, .88])
    pieces = [roll]
    tie = kit.sweep([(x, 0, 0) for x in (12.8, 17.2)], profile * 1.06, "leather_dark")
    for sign in (-1, 1):
        spiral = [(sign * 30, r * np.cos(t), r * np.sin(t))
                  for t, r in zip(np.linspace(0, 10, 26), np.linspace(.8, 6.7, 26))]
        pieces.append(kit.sweep(spiral, kit.ring_profile(.56, .56, 5), "hide_dark"))
        pieces.append(tie if sign == 1 else tie.mirrored())
        pieces.append(place(kit.stud(1, .75, "gold"), (sign * 15, 0, 8.05)))
    bundled = kit.Piece.merge(*pieces)
    x, y, z = bundled.verts.T
    y += .55 * np.sin(x / 7)
    return bundled


def shell(height):
    """Full haunches with a pair of diagonal compression folds below the lid."""
    levels = [2, 7, 10, 13, 15, 18, height - 17, height - 13, height - 4]
    widths = [.84, .97, 1.015, 1.0, .948, 1.004, .967, .91, .91]
    profile = kit.ring_profile(1, 1, 20)
    profile = np.sign(profile) * np.abs(profile) ** .43
    body = kit.sweep([(0, y, 0) for y in levels], profile * (20, 12), "leather",
                     up=(0, 0, 1), scale=widths)
    x, y, z = body.verts.T
    side = (x / 20) ** 2
    # Preserve a broad, nearly flat panel for repairs and strap hardware.
    z += np.sign(z) * (12 - np.abs(z)) * (1 - side.clip(0, 1)) * (np.abs(z) > 8)
    y += side * (1.4 * np.sin(z / 5 + height) + x / 13)
    x += .48 * np.sin(y / 5 + height) + .36 * np.cos(z / 4)
    return body


def flap(height, simple, expedition):
    """Fold a single piece of hide over the top and curl its rubbed lip outwards."""
    x = np.array([-20, -18, -15, -10, -6, -2, 3, 8, 12, 15, 18, 20.])
    side = (x / 20) ** 4
    drop = 20.5 - 6 * side + .6 * np.sin(x / 4 + height)
    rows = []
    for y, depth, width in [(.25, 9, .84), (-1.8, 13.6, .94), (-6, 14.65, .99),
                             (-12, 14.6, .99), (1.4 - drop, 14.55, .94), (-drop, 14.1, .92)]:
        rows.append(np.column_stack((x * width, y + .4 * np.cos(x / 3),
                                     depth - 3.3 * side + .23 * np.sin(x / 3))))
    front = np.array(rows)
    # Close the curled ends one quad at a time so the sides follow the fold.
    inner = front - [0, 0, 3.5]
    grid = np.arange(front.size // 3).reshape(front.shape[:2])
    faces, slots = [], []

    def quad(a, b, c, d, slot):
        faces.extend([(a, b, c), (a, c, d)])
        slots.extend([slot, slot])

    n = grid.size
    for row, below in zip(grid, grid[1:]):
        for a, b, c, d in zip(row, below, below[1:], row[1:]):
            rubbed = b >= grid[-1, 0] and np.sin(front[-1, a % len(x), 0] + height) > .22
            quad(a, b, c, d, "scuff" if rubbed else "leather_light")
            quad(d+n, c+n, b+n, a+n, "leather_dark")
        a, b = row[0], below[0]
        quad(b, a, a+n, b+n, "leather_light")
        c, d = below[-1], row[-1]
        quad(d, c, c+n, d+n, "leather_light")
    for a, b in zip(grid[0], grid[0, 1:]):
        quad(a, b, b+n, a+n, "leather_light")
    for a, b in zip(grid[-1], grid[-1, 1:]):
        quad(b, a, a+n, b+n, "leather_dark")
    panel = kit.Piece(np.vstack((front, inner)), faces, slots)
    worn = Assembly().add(panel)
    marks = [(8, -11, 4), (11, -10, 3)] if simple else [(-4, -9, 5), (-1, -8, 3)]
    if expedition:
        marks = [(13.5, -12, 3)]
    for a, b, length in marks:
        cut = kit.prism([(0, 0), (.8, 1.6), (length, length), (1.8, .9)], 3, "hide")
        worn.cut(place(cut, (a, b, 14 - 3.3 * ((a + 1) / 20) ** 4)), "hide")
    return place(worn.build(), (0, height, 0))


def backpack(design):
    """Share the same soft shell and hardware across three increasingly equipped packs."""
    style = design["style"]
    expedition = style == "expedition"
    simple = style == "adventurer"
    height = {"adventurer": 39, "reinforced": 44, "expedition": 49}[style]
    base = padded((43, 9, 27), (0, 4, 0), "leather_dark")
    x, y, z = base.verts.T
    y += np.maximum(y, 0) / 9 * (1.6 * (x / 21) ** 2 + .55 * np.sin(x / 4 + height))
    # Abrasion at the corners breaks through the dark sole to the leather below.
    sole = Assembly().add(base, "leather_dark")
    for x, y, width in [(9, 3.5, 6), (13, 2.7, 3), (-17, 5.5, 4)]:
        if not simple:
            x = -x - width
        scratch = kit.prism([(0, 0), (1.4, .65), (width, 1.2), (width - 1, .52)], 2, "leather")
        sole.cut(place(scratch, (x, y, 12.9), (height % 7) - 6), "leather")
    pieces = [shell(height), sole.build(), flap(height, simple, expedition),
              padded((41, 12, 25), (0, height - 5, 0), "leather_light")]
    pocket = None if simple else place(side_pocket(), (19, 15, 1))
    for sign in (-1, 1):
        pieces.append(strap([(sign * x, y, z) for x, y, z in (
            (8, height - 5, -9), (9, height - 4, -15), (11, height - 9, -19),
            (13, 16, -20), (14, 9, -17), (14, 6, -8))], 5))
        if pocket is not None:
            pieces.append(pocket if sign > 0 else pocket.mirrored())
    if expedition:
        pieces.append(place(bedroll(), (0, height + 7.8, 0)))
    else:
        path = [(-7, -3, 0), (-6, 3, 0), (-4, 5, 0), (4, 5, 0), (6, 3, 0), (7, -3, 0)]
        pieces.append(place(strap(path, 2.5), (0, height, -3)))

    for x in ([0] if simple else [-10, 10]):
        tongue = strap([(x, height - 1, -8), (x, height + 1.35, -5),
                             (x, height + 1.35, 10),
                             (x, height + .6, 13.6), (x, height - 1, 14.9),
                             (x, height - 17, 15.05), (x, height - 21, 14.5),
                             (x, height - 25, 12.7), (x + .45, height - 28, 13.2)], 5.3)
        # Slightly rounded, dog-eared strap tips.
        tip = tongue.verts[:, 1] < height - 27
        tongue.verts[tip, 0] = x + (tongue.verts[tip, 0] - x) * .73
        tongue.verts[tip, 1] += .18 * (tongue.verts[tip, 0] - x)
        pieces.append(tongue)
        pieces.append(buckle(x, height - 15, 15.65))
        for dy in (6, 25):
            pieces.append(place(kit.stud(.85, .72, "gold"), (x, height - dy, 15 if dy == 6 else 12.8)))
    if expedition:
        pieces.append(place(kit.stud(4.8, 1, "gold", 8), (0, height - 10, 14.05)))
        pieces.append(place(kit.gem(3.4, "cloth", "diamond", 1.5), (0, height - 10, 15)))
        pieces.extend([padded((27, 13, 7), (0, 12, 13), "leather_dark"),
                       padded((28, 7, 8), (0, 16, 13), "leather_light")])
        for x in (-8, 8):
            pieces.append(place(kit.stud(1.15, .85, "gold"), (x, 15.5, 16.75)))
    # A mismatched patch caught down with coarse linen thread.
    if simple:
        repair = [kit.bevel_box((8, 5.8, 1.2), .4, "hide")]
        for x in (-3.7, 3.7):
            for y in (-1.45, .2, 1.85):
                repair.append(place(kit.bevel_box((2.2, .55, .65), .12, "stitch"), (x, y, .55), 12))
        pieces.append(place(kit.Piece.merge(*repair), (-10, 12, 11.86), -14))
    elif not expedition:
        pieces.append(place(kit.prism([(-6, -.4), (1, -.65), (6, .2), (0, .5)], .6, "leather_dark"),
                            (0, 13, 11.71), 22))
        for x, tilt in [(-3, -55), (-1.1, -66), (1.2, -60), (3, -48)]:
            pieces.append(place(kit.bevel_box((2.7, .48, .9), .1, "stitch"),
                                (x, 13 + .4 * x, 12.11), tilt))
    result = kit.Piece.merge(*pieces)
    result.verts *= .01
    return result
