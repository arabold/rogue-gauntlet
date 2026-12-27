"""Author the Nightweave Armor and Nightglass Hood on the shipped Rogue bind."""

import json
from math import cos, pi, sin
from pathlib import Path
import sys


sys.path.insert(0, str(Path(__file__).resolve().parents[2]))

from blender.wearable import outline, rigid, run_job


SWATCHES = {
    "charcoal": (0, 0, .13, .92),
    "graphite": (0, 3, .08, .69),
    "black cloth": (0, 3, .34, .86),
    "teal": (2, 0, .72, .96),
    "slate": (0, 1, .48, .95),
    "pewter": (1, 2, .18, .77),
    "silver": (1, 0, .16, .78),
    "leather": (0, 7, .30, .88),
    "dark leather": (0, 7, .67, .95),
}


def tunic(wearable):
    hips, spine, chest = (rigid(name) for name in ("hips", "spine", "chest"))
    waist = [("spine", .75), ("chest", .25)]
    wearable.trunk("TailoredUndertunic", [
        (.389, .315, .307, .003), (.52, .347, .333, .001), (.72, .358, .331, -.007),
        (.975, .378, .343, -.012), (1.115, .389, .330, -.010),
        (1.196, .338, .293, -.007), (1.249, .177, .182, 0),
    ], ["black cloth", "charcoal", "charcoal", "charcoal", "graphite", "charcoal", "black cloth"],
        [hips, hips, spine, waist, chest, chest, chest])
    wearable.trunk("WaistBelt", [
        (.541, .338, .334, 0), (.556, .367, .361, -.003),
        (.618, .365, .359, -.003), (.631, .343, .338, 0),
    ], ["dark leather", "leather", "dark leather", "dark leather"], [hips] * 4)
    wearable.relief("BeltClasp", "Torso", [
        (-.08, -.365, .621), (.074, -.365, .621), (.074, -.367, .550), (-.08, -.367, .550),
    ], "dark leather", "hips", "pewter", inset=.23, wall=.025)


def coat(wearable):
    hips, spine, chest = (rigid(name) for name in ("hips", "spine", "chest"))
    waist = [("spine", .75), ("chest", .25)]
    angles = [.30 + (2 * pi - .69) * index / 24 for index in range(25)]
    rows, skin = [], []
    for height, width, depth, asymmetry, follow in [
        (.565, .349, .348, 0, 0), (.466, .379, .369, .25, .04),
        (.310, .460, .408, .92, .16), (.278, .464, .414, 1, .18),
        (.258, .455, .402, 1, .18),
    ]:
        row, weights = [], []
        for angle in angles:
            side = sin(angle)
            fold = 1 + asymmetry * (.054 * cos(7 * angle) + .022 * cos(11 * angle))
            row.append((width * side * fold, -depth * cos(angle) * fold,
                        height + asymmetry * (.102 * side + .037 * cos(3 * angle))))
            amount = follow * abs(side)
            weights.append([("hips", 1 - amount), ("upperleg.l" if side >= 0 else "upperleg.r", amount)])
        rows.append(row)
        skin.append(weights)
    wearable.lined_cloth("AsymmetricCoatTails", rows, ["graphite", "charcoal", "teal", "slate"],
                        skin, "black cloth", thickness=.052)
    for name, index, neighbor in (("Left", 0, 1), ("Right", -1, -2)):
        binding, weights = [], []
        for row, row_weights in zip(rows, skin, strict=True):
            x, y, z = row[index]
            a, b, c = row[neighbor]
            binding.append([(x, y - .012, z), (x + (a - x) * .34, y + (b - y) * .34 - .015,
                                                   z + (c - z) * .34)])
            weights.append([row_weights[index]] * 2)
        wearable.lined_cloth(name + "TailBinding", binding, ["slate"] * 4, weights, "black cloth")

    # A short scarf wraps the neck without lifting against the hood in a dodge.
    wearable.trunk("FoldedScarf", [
        (1.105, .367, .323, -.009), (1.130, .372, .341, -.012),
        (1.174, .351, .328, -.009), (1.222, .312, .295, -.006),
        (1.254, .257, .265, 0),
    ], ["black cloth", "graphite", "graphite", "slate", "black cloth"], [chest] * 5)
    wrap = [
        [(.203, -.344, 1.147), (.349, -.235, 1.168)],
        [(.047, -.377, 1.011), (.242, -.342, 1.055)],
        [(-.116, -.375, .918), (.095, -.380, .955)],
        [(-.254, -.334, .829), (-.040, -.373, .852)],
        [(-.302, -.291, .747), (-.156, -.354, .774)],
    ]
    wearable.lined_cloth("CrossedTealLapel", wrap, ["slate", "teal", "teal", "charcoal"],
                        [[chest] * 2, [chest] * 2, [waist] * 2, [waist] * 2, [spine] * 2],
                        "graphite", thickness=.14)
    yoke = []
    angles = [1.21 + index * .16 for index in range(15)]
    for z, width, depth, drape in [
        (1.223, .245, .262, .038), (1.143, .376, .294, .054),
        (.974, .392, .356, .082), (.946, .388, .358, .084),
    ]:
        yoke.append([(sin(angle) * width, -cos(angle) * depth + .012,
                      z + drape * sin(angle) + .013 * cos(4 * angle)) for angle in angles])
    wearable.lined_cloth("ShoulderYoke", yoke, ["graphite", "charcoal", "slate"],
                        [[chest] * len(angles) for _ in yoke], "black cloth", thickness=.064)
    strap = [
        [(.271, -.306, 1.185), (.339, -.260, 1.162)],
        [(.105, -.390, 1.035), (.162, -.381, 1.002)],
        [(-.079, -.399, .903), (-.024, -.403, .861)],
        [(-.255, -.353, .781), (-.193, -.385, .737)],
        [(-.310, -.275, .684), (-.263, -.321, .663)],
    ]
    wearable.lined_cloth("DiagonalHarness", strap, ["dark leather", "leather", "leather", "dark leather"],
                        [[chest] * 2, [chest] * 2, [waist] * 2, [waist] * 2, [spine] * 2],
                        "dark leather", thickness=.17)
    wearable.relief("OffsetPewterClasp", "Torso", [
        (.224, -.363, 1.180), (.296, -.326, 1.219), (.379, -.272, 1.151),
        (.345, -.307, 1.101), (.269, -.351, 1.092), (.204, -.375, 1.133),
    ], "pewter", "chest", "silver", inset=.16, wall=.058)
    wearable.relief("ClaspInset", "Torso", [
        (.275, -.383, 1.183), (.328, -.350, 1.161), (.291, -.374, 1.124), (.244, -.400, 1.150),
    ], "slate", "chest", "pewter", inset=.19, wall=.022)


def limbs(wearable):
    for sign, name, side in ((1, "Left", ".l"), (-1, "Right", ".r")):
        upper, lower, hand = (rigid(joint + side) for joint in ("upperarm", "lowerarm", "hand"))
        thigh, shin, foot = (rigid(joint + side) for joint in ("upperleg", "lowerleg", "foot"))
        elbow = [("upperarm" + side, .48), ("lowerarm" + side, .52)]
        knee = [("upperleg" + side, .43), ("lowerleg" + side, .57)]

        def sleeve(part, rows, colors, weights):
            rings = [[(sign * x, y + center, z + 1.1068) for y, z in outline(depth, height, 10, .81)]
                     for x, depth, height, center in rows]
            wearable.bands(name + part, "Limbs", rings, colors, weights)

        sleeve("Sleeve", [
            (.213, .138, .141, 0), (.332, .152, .144, 0), (.432, .123, .124, .01),
            (.495, .117, .122, .01), (.666, .105, .103, 0), (.764, .092, .089, 0),
        ], ["black cloth", "charcoal", "charcoal", "charcoal", "charcoal", "black cloth"],
            [upper, upper, elbow, lower, lower, lower])
        sleeve("LeatherBracer", [
            (.521, .119, .120, .011), (.553, .137, .135, .010), (.636, .130, .132, .003),
            (.697, .118, .114, 0), (.748, .098, .096, 0),
        ], ["dark leather", "graphite", "slate", "leather", "dark leather"], [lower] * 5)
        sleeve("Glove", [
            (.738, .084, .091, 0), (.797, .103, .103, 0), (.907, .109, .109, -.011),
            (.952, .083, .080, -.012),
        ], ["dark leather", "black cloth", "graphite", "dark leather"], [hand] * 4)

        def boot(part, rows, colors, weights):
            rings = [[(sign * .171 + x, y + shift, z) for x, y in outline(width, depth, 10, .83)]
                     for z, width, depth, shift in rows]
            wearable.bands(name + part, "Limbs", rings, colors, weights)

        boot("Trousers", [
            (.133, .096, .096, .005), (.241, .110, .107, -.002), (.292, .122, .117, -.006),
            (.334, .119, .120, -.006), (.510, .136, .136, 0),
        ], ["black cloth", "graphite", "charcoal", "graphite", "black cloth"], [shin, shin, knee, thigh, thigh])
        boot("SoftSoleBoot", [
            (.012, .119, .186, -.076), (.035, .130, .198, -.081),
            (.076, .121, .183, -.062), (.132, .104, .131, -.01),
            (.192, .113, .124, .009), (.217, .108, .116, .011),
        ], ["black cloth", "leather", "dark leather", "graphite", "slate", "dark leather"], [foot] * 6)


def shoulder_guard(wearable):
    # The cloth-covered leather guard is narrow and deliberately one-sided.
    shoulder = rigid("shoulder_cap.l")
    guard = []
    for width, depth, z, dx in [
        (.175, .185, 1.139, .402), (.184, .200, 1.161, .401),
        (.150, .173, 1.216, .367), (.082, .118, 1.332, .323),
    ]:
        guard.append([(dx + x, y, z - x * .34) for x, y in outline(width, depth, 8, .82)])
    wearable.bands("LeftShoulderGuard", "Limbs", guard, ["black cloth", "slate", "graphite", "charcoal"],
                   [shoulder] * 4, crease=35)


def cowl(wearable):
    zone = "Hood"
    # Trace the almond opening from the brow around both cheeks. The front is open and lined.
    opening = [
        (0, -.608, .855), (.209, -.583, .790), (.412, -.501, .665),
        (.477, -.420, .490), (.459, -.462, .292), (.343, -.523, .143),
        (0, -.566, .080), (-.343, -.523, .143), (-.459, -.462, .292),
        (-.477, -.420, .490), (-.412, -.501, .665), (-.209, -.583, .790),
    ]
    outer = [opening]
    outer.append([(x * 1.055, y + .045, .49 + (z - .49) * 1.115) for x, y, z in opening])
    outer.append([
        (0, -.228, 1.149), (.265, -.227, 1.054), (.461, -.181, .855),
        (.553, -.157, .558), (.526, -.144, .291), (.348, -.133, .103),
        (0, -.132, .074), (-.348, -.133, .103), (-.526, -.144, .291),
        (-.553, -.157, .558), (-.461, -.181, .855), (-.265, -.227, 1.054),
    ])
    outer.append([
        (0, .256, 1.101), (.249, .253, 1.011), (.423, .244, .835),
        (.513, .275, .567), (.490, .285, .298), (.325, .255, .112),
        (0, .246, .078), (-.325, .255, .112), (-.490, .285, .298),
        (-.513, .275, .567), (-.423, .244, .835), (-.249, .253, 1.011),
    ])
    rear = outer[-1]
    for width, depth, height in [(.82, .432, .88), (.53, .546, .66), (.22, .589, .29), (.08, .600, .11)]:
        outer.append([(x * width, depth - .040 * abs(x), .548 + (z - .548) * height) for x, _, z in rear])

    # Caps close the back of each surface. The outer edge joins the lining without filling the face opening.
    inner = [[(x * .93, y + (.020 if idx < 3 else -.020), .51 + (z - .51) * .92)
              for x, y, z in ring] for idx, ring in enumerate(outer)]
    vertices = [point for ring in outer + inner for point in ring]
    sides = len(opening)
    half = sides * len(outer)
    faces, colors = [], []
    hood_colors = ["slate", "graphite"] + ["charcoal"] * (len(outer) - 3)
    for ring, color in enumerate(hood_colors):
        for col in range(sides):
            a, b = ring * sides + col, ring * sides + (col + 1) % sides
            faces.append((a, b, b + sides, a + sides))
            faces.append((a + half, a + sides + half, b + sides + half, b + half))
            colors.extend([color, "black cloth"])
    for col in range(sides):
        adjacent = (col + 1) % sides
        faces.append((col, col + half, adjacent + half, adjacent))
        colors.append("graphite")
    faces.extend([tuple(range(half - sides, half)), tuple(range(2 * half - 1, 2 * half - sides - 1, -1))])
    colors.extend(["charcoal", "black cloth"])
    wearable.mesh("AngularNightglassHood", zone, vertices, faces, colors, crease=43)


def hood(wearable):
    zone = "Hood"
    cowl(wearable)
    mask = []
    for half_row in [
        [(0, -.688, .419), (.173, -.668, .348), (.338, -.589, .358), (.438, -.469, .356)],
        [(0, -.706, .391), (.176, -.679, .321), (.337, -.603, .333), (.451, -.472, .330)],
        [(0, -.704, .232), (.160, -.673, .217), (.327, -.595, .245), (.429, -.481, .254)],
        [(0, -.651, .031), (.146, -.636, .078), (.300, -.568, .143), (.349, -.519, .159)],
    ]:
        mask.append([(-x, y, z) for x, y, z in reversed(half_row[1:])] + half_row)
    wearable.lined_cloth("FoldedHalfMask", mask, ["slate", "graphite", "charcoal"], None,
                        "black cloth", thickness=.11, zone=zone)

    wearable.relief("OffsetBrowGuard", zone, [
        (-.072, -.630, .846), (.098, -.628, .877), (.283, -.575, .783),
        (.439, -.522, .661), (.375, -.550, .678), (.185, -.615, .782),
        (.056, -.644, .803),
    ], "slate", edge="pewter", inset=.13, wall=.055)


def model(wearable):
    tunic(wearable)
    coat(wearable)
    limbs(wearable)
    shoulder_guard(wearable)
    hood(wearable)


if __name__ == "__main__":
    run_job(
        json.loads(Path(sys.argv[-1]).read_text()),
        donor="rogue",
        stem="nightweave_armor",
        swatches=SWATCHES,
        budgets={"Torso": 2100, "Limbs": 2300, "Hood": 1200},
        helmet="Hood",
        names=("Nightweave_Armor", "NightweaveDisplay", "NightglassHoodWorn", "NightglassHoodDisplay"),
        model=model,
    )
