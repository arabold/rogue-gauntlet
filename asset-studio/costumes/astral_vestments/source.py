"""Author the Astral Vestments and Circlet from the approved Mage concept."""

import json
from math import cos, pi, sin
from pathlib import Path
import sys


sys.path.insert(0, str(Path(__file__).resolve().parents[2]))

from blender.wearable import outline, rigid, run_job
from core.cloth import Drape


SWATCHES = {
    "indigo": (3, 2, .74, .96),
    "indigo lining": (3, 2, .88, .96),
    "plum": (1, 3, .15, .61),
    "mauve": (1, 3, .08, .44),
    "plum lining": (1, 3, .57, .95),
    "brass": (1, 1, .08, .83),
    "brass rim": (1, 1, .07, .53),
    "antique brass": (3, 1, .40, .88),
    "pearl": (3, 0, .11, .73),
    "amethyst": (1, 3, .07, .73),
    "deep amethyst": (1, 3, .34, .90),
    "leather": (0, 7, .37, .89),
    "boot heel": (0, 7, .77, .95),
}


def fan_samples(start, end, steps):
    return [start + (end - start) * index / steps for index in range(steps + 1)]


def undertunic(wearable):
    hips, spine, chest = (rigid(name) for name in ("hips", "spine", "chest"))
    neckline = [("chest", .82), ("spine", .18)]
    wearable.trunk("FittedUndertunic", [
        (.394, .311, .308, .005), (.52, .343, .335, .002), (.72, .358, .336, -.008),
        (.969, .361, .324, -.011), (1.112, .363, .305, -.005),
        (1.194, .318, .268, 0), (1.248, .172, .178, 0),
    ], ["indigo lining", "indigo", "indigo", "indigo", "indigo", "indigo", "indigo lining"],
        [hips, hips, spine, neckline, chest, chest, chest])


# Nine chains around the hips, one before each knee.
SKIRT_CHAINS = (20, 60, 100, 140, 180, 220, 260, 300, 340)


def split_coat(wearable):
    chest = rigid("chest")
    neckline = [("chest", .82), ("spine", .18)]
    angles = fan_samples(.245, 2 * pi - .245, 24)
    skirt_rows = []
    for height, width, depth, front_open, drape in [
        (.612, .348, .350, 0, 0),
        (.509, .389, .362, .055, .20),
        (.305, .485, .410, .090, 1),
        (.272, .495, .419, .093, 1),
        (.252, .483, .407, .098, 1),
    ]:
        row = []
        for angle in angles:
            fold = 1 + drape * (.045 * cos(8 * angle) + .025 * cos(5 * angle))
            x = (width + front_open * max(cos(angle), 0)) * sin(angle) * fold
            y = -depth * cos(angle) * fold
            z = height + drape * (.055 * cos(angle) - .039 * cos(2 * angle))
            row.append((x, y, z))
        skirt_rows.append(row)
    # Open in front, so the two edges swing apart.
    skirt_skin = wearable.hang(Drape("skirt", "hips", SKIRT_CHAINS, [(.530, .375), (.400, .430), (.255, .475)]))
    wearable.lined_cloth("SplitCoat", skirt_rows, ["plum", "plum", "brass", "plum lining"],
                skirt_skin, "plum lining")
    for edge_name, edge_index, neighbor in (("Left", 0, 1), ("Right", -1, -2)):
        binding = []
        for row in skirt_rows:
            x, y, z = row[edge_index]
            next_x, next_y, next_z = row[neighbor]
            width = .29
            binding.append([(x, y - .012, z),
                            (x + (next_x - x) * width, y + (next_y - y) * width - .014,
                             z + (next_z - z) * width)])
        wearable.lined_cloth(edge_name + "CoatBinding", binding,
                    ["brass"] * (len(binding) - 1), skirt_skin, "antique brass")

    for side in (-1, 1):
        lapel = [
            [(side * inside, front, z), (side * outside, edge, z + .017)]
            for z, inside, outside, front, edge in [
                (1.153, .181, .315, -.274, -.225),
                (1.049, .136, .244, -.344, -.294),
                (.945, .105, .199, -.373, -.342),
                (.831, .085, .155, -.369, -.363),
                (.806, .077, .138, -.369, -.365),
            ]
        ]
        wearable.lined_cloth(f"Lapel{side}", lapel, ["mauve", "plum", "plum", "brass"],
                    [[neckline] * 2 for _ in lapel], "plum lining", thickness=.13)

    # The standing collar and the lower mantle are cloth with an open front.
    angles = fan_samples(.93, 2 * pi - .93, 16)
    mantle = []
    for width, depth, shoulder, back in [
        (.253, .314, 1.181, 1.204),
        (.395, .474, 1.275, 1.509),
        (.411, .485, 1.263, 1.487),
        (.440, .441, 1.128, 1.226),
        (.476, .401, 1.047, 1.140),
        (.480, .411, 1.016, 1.105),
    ]:
        row = []
        for index, angle in enumerate(angles):
            front = max(0, cos(angle))
            fold = 1 + .025 * cos(7 * angle)
            x, y = width * sin(angle) * fold, -depth * cos(angle) * fold
            opening = (.053 if index in (0, len(angles) - 1) else 0)
            z = shoulder + (back - shoulder) * max(0, -cos(angle)) - .112 * front - opening
            row.append((x, y, z))
        mantle.append(row)
    wearable.lined_cloth("RaisedCollarAndMantle", mantle,
                ["plum lining", "brass rim", "mauve", "plum", "brass"],
                [[chest] * len(angles) for _ in mantle], "plum lining")

    angles = fan_samples(1.18, 2 * pi - 1.18, 16)
    cape = []
    for width, depth, height, tip in [
        (.374, .332, 1.158, .025), (.451, .397, 1.043, .043),
        (.434, .417, .794, .155), (.435, .422, .763, .155),
    ]:
        cape.append([(width * sin(angle), -depth * cos(angle) - .012 * cos(7 * angle),
                      height + tip * cos(angle) + .021 * cos(5 * angle)) for angle in angles])
    cape_skin = [[chest] * len(angles), [chest] * len(angles),
                 [neckline] * len(angles), [neckline] * len(angles)]
    wearable.lined_cloth("MantleBackfall", cape, ["plum", "plum", "brass"], cape_skin, "indigo lining")


def sash_and_clasp(wearable):
    hips = rigid("hips")
    wearable.trunk("Sash", [
        (.548, .348, .353, 0), (.559, .372, .369, 0),
        (.626, .371, .368, 0), (.641, .348, .354, 0),
    ], ["plum lining", "leather", "brass", "leather"], [hips] * 4)

    clasp = [(0, -.345, 1.105), (.086, -.331, 1.041), (.072, -.357, .961),
             (0, -.390, .927), (-.072, -.357, .961), (-.086, -.331, 1.041)]
    wearable.relief("MantleClasp", "Torso", clasp, "pearl", "chest", "brass rim", inset=.19, wall=.048)
    stone(wearable, "ClaspMoonstone", "Torso", 0, -.401, 1.017, .035, .046, "pearl", "chest")
    wearable.relief("SashFastener", "Torso", [
        (-.072, -.376, .620), (.072, -.376, .620), (.078, -.377, .560), (-.078, -.377, .560),
    ], "leather", "hips", "brass rim", inset=.21, wall=.025)


def garments(wearable):
    for sign, side, suffix in ((1, "Left", ".l"), (-1, "Right", ".r")):
        upper = rigid("upperarm" + suffix)
        forearm = rigid("lowerarm" + suffix)
        hand = rigid("hand" + suffix)
        thigh = rigid("upperleg" + suffix)
        shin = rigid("lowerleg" + suffix)
        foot = rigid("foot" + suffix)
        elbow = [("upperarm" + suffix, .48), ("lowerarm" + suffix, .52)]
        knee = [("upperleg" + suffix, .42), ("lowerleg" + suffix, .58)]

        def sleeve(name, rows, colors, weights):
            rings = [
                [(sign * length, y, z + 1.1068) for y, z in outline(depth, height, 10, .78)]
                for length, depth, height in rows
            ]
            wearable.bands(side + name, "Limbs", rings, colors, weights)

        sleeve("WideSleeve", [
            (.213, .139, .139), (.328, .163, .163), (.427, .139, .145),
            (.489, .127, .133), (.59, .137, .139), (.698, .158, .148), (.756, .114, .109),
        ], ["indigo lining", "indigo", "indigo", "indigo", "indigo", "indigo", "indigo lining"],
            [upper, upper, elbow, forearm, forearm, forearm, forearm])
        sleeve("FoldedCuff", [
            (.637, .151, .155), (.672, .181, .171), (.722, .176, .166),
            (.752, .159, .149), (.766, .133, .126),
        ], ["plum lining", "mauve", "brass", "brass rim", "plum lining"], [forearm] * 5)
        sleeve("Glove", [
            (.75, .087, .089), (.788, .104, .103), (.902, .114, .105), (.952, .082, .076),
        ], ["leather", "leather", "leather", "boot heel"], [hand] * 4)

        def legwear(name, rows, colors, weights):
            rings = [
                [(sign * .171 + x, y + offset, z) for x, y in outline(width, depth, 10, .80)]
                for z, width, depth, offset in rows
            ]
            wearable.bands(side + name, "Limbs", rings, colors, weights)

        legwear("Trousers", [
            (.125, .094, .092, .013), (.236, .11, .105, 0), (.292, .12, .114, -.005),
            (.332, .12, .118, -.007), (.51, .132, .135, -.002),
        ], ["indigo lining", "indigo", "indigo", "indigo", "indigo lining"], [shin, shin, knee, thigh, thigh])
        legwear("SoftBoot", [
            (.012, .115, .175, -.06), (.041, .132, .193, -.069),
            (.094, .120, .177, -.062), (.145, .111, .120, 0),
            (.188, .119, .124, .008), (.204, .115, .116, .008),
        ], ["boot heel", "leather", "leather", "leather", "brass", "leather"], [foot] * 6)


def stone(wearable, name, zone, x, y, z, width, height, color, bone=None):
    perimeter = [
        (0, 1), (.72, .62), (1, 0), (.65, -.63),
        (0, -1), (-.65, -.63), (-1, 0), (-.72, .62),
    ]
    rings = []
    for size, depth in [(1, .020), (1, 0), (.62, -.044)]:
        rings.append([(x + px * width * size, y + depth, z + pz * height * size)
                      for px, pz in perimeter])
    skin = [rigid(bone)] * 3 if bone else None
    wearable.bands(name, zone, rings, [color, color, color], skin, crease=None)


def fitted_cap(wearable):
    zone = "Circlet"
    # The lower edge sits over the brows and leaves the ears and face clear.
    cap = [
        (.622, .478, .481, .012), (.641, .511, .506, .011),
        (.768, .515, .518, .018), (.910, .481, .480, .018),
        (1.008, .356, .360, .022), (1.054, .202, .215, .025),
        (1.070, .085, .098, .025),
    ]
    cap_rings = [[(x, y + offset, z) for x, y in outline(width, depth, 16, .88)]
                 for z, width, depth, offset in cap]
    wearable.bands("IndigoCap", zone, cap_rings, ["indigo"] * len(cap_rings))


def brow_band(wearable):
    zone = "Circlet"
    band = []
    for z, width, depth in [
        (.603, .490, .488), (.619, .533, .529), (.668, .539, .534),
        (.704, .548, .547), (.713, .531, .534),
    ]:
        band.append([(x, y + .012, z - .023 * cos(pi * x / width))
                     for x, y in outline(width, depth, 16, .88)])
    wearable.bands("BrassBrowBand", zone, band, ["antique brass", "brass", "brass rim", "brass", "antique brass"])


def circlet(wearable):
    zone = "Circlet"
    fitted_cap(wearable)
    brow_band(wearable)
    wearable.relief("CentralCrownPoint", zone, [
        (0, -.472, 1.265), (.057, -.505, 1.041), (.142, -.530, .837),
        (.096, -.541, .663), (0, -.576, .579), (-.096, -.541, .663),
        (-.142, -.530, .837), (-.057, -.505, 1.041),
    ], "brass", edge="brass rim", inset=.11, wall=.056)
    stone(wearable, "AstralAmethystSetting", zone, 0, -.572, .817, .111, .154, "antique brass")
    stone(wearable, "AstralAmethyst", zone, 0, -.610, .819, .084, .123, "amethyst")
    for sign, label in ((1, "Left"), (-1, "Right")):
        wearable.relief(label + "CrownPoint", zone, [
            (sign * .359, -.414, 1.078), (sign * .420, -.379, .817),
            (sign * .388, -.415, .684), (sign * .209, -.493, .678),
            (sign * .247, -.497, .787),
        ], "brass", edge="brass rim", inset=.13, wall=.080)
        stone(wearable, label + "Inlay", zone, sign * .300, -.480, .764,
              .033, .060, "deep amethyst")


def model(wearable):
    undertunic(wearable)
    split_coat(wearable)
    sash_and_clasp(wearable)
    garments(wearable)
    circlet(wearable)


if __name__ == "__main__":
    run_job(
        json.loads(Path(sys.argv[-1]).read_text()),
        donor="mage",
        stem="astral_vestments",
        swatches=SWATCHES,
        budgets={"Torso": 2600, "Limbs": 2300, "Circlet": 1200},
        helmet="Circlet",
        names=("AstralVestments_Armor", "AstralVestmentsDisplay", "AstralCircletWorn", "AstralCircletDisplay"),
        model=model,
    )
