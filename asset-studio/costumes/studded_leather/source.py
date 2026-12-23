"""Author the Tier 3 Studded Leather on the shipped Rogue bind."""

import json
from math import cos, pi, sin
from pathlib import Path
import sys


sys.path.insert(0, str(Path(__file__).resolve().parents[2]))

from blender.wearable import outline, rigid, run_job


SWATCHES = {
    "leather": (0, 4, .18, .86),
    "wear": (0, 2, .35, .81),
    "dark leather": (0, 7, .22, .88),
    "lining": (0, 7, .55, .95),
    "cloth": (2, 1, .77, .96),
    "cloth shadow": (0, 0, .50, .95),
    "welt": (1, 1, .49, .91),
    "pewter": (1, 2, .18, .76),
    "iron": (0, 1, .53, .95),
}


def coat(wearable):
    chest, spine, hips = (rigid(joint) for joint in ("chest", "spine", "hips"))
    waist = [("spine", .70), ("chest", .30)]
    # This closed coat shell covers the class tunic under the leather and seams.
    wearable.trunk("WornLeatherCoat", [
        (.385, .312, .308, .004), (.524, .351, .343, -.003), (.720, .370, .353, -.010),
        (.954, .386, .354, -.010), (1.106, .390, .342, -.006),
        (1.200, .343, .300, -.006), (1.255, .192, .199, 0),
    ], ["lining", "dark leather", "leather", "leather", "leather", "dark leather", "lining"],
        [hips, hips, spine, waist, chest, chest, chest])

    wearable.trunk("FoldedNeckFacing", [
        (1.125, .390, .357, -.012), (1.150, .392, .355, -.011),
        (1.203, .350, .322, -.008), (1.254, .251, .257, 0),
    ], ["dark leather", "cloth", "cloth", "lining"], [chest] * 4)
    wearable.trunk("HarnessBelt", [
        (.529, .346, .345, -.001), (.547, .372, .373, -.008),
        (.616, .372, .370, -.008), (.635, .351, .350, 0),
    ], ["lining", "dark leather", "leather", "lining"], [hips] * 4)
    wearable.relief("PewterBuckle", "Torso", [
        (-.082, -.382, .621), (.076, -.382, .621), (.086, -.386, .551), (-.086, -.386, .551),
    ], "dark leather", "hips", "pewter", inset=.24, wall=.029)

    seam = [
        [(.070, -.315, 1.164), (.140, -.309, 1.175)],
        [(.044, -.371, 1.041), (.122, -.366, 1.047)],
        [(.012, -.388, .901), (.090, -.383, .912)],
        [(-.012, -.381, .760), (.057, -.379, .762)],
        [(-.049, -.366, .614), (.029, -.372, .616)],
    ]
    wearable.lined_cloth("BoundFrontClosure", seam, ["wear", "dark leather", "dark leather", "leather"],
                         [[chest] * 2, [chest] * 2, [waist] * 2, [waist] * 2, [spine] * 2],
                         "lining", thickness=.14)

    # Broad rivet heads follow the curve of the chest and remain readable at normal zoom.
    for row, (z, depth, joint) in enumerate(((1.011, -.364, "chest"), (.885, -.369, "spine"), (.753, -.363, "spine"))):
        for column, x in enumerate((-.231, -.152, .155, .245)):
            y = depth + .35 * abs(x) ** 1.66
            wearable.relief(f"Stud{row+1}_{column+1}", "Torso", [
                (x, y, z + .023), (x + .019, y, z),
                (x, y - .006, z - .021), (x - .019, y - .006, z),
            ], "pewter", joint, "iron", inset=.23, wall=.048)

    # Split the long hem at front and rear. The corners of each panel follow the adjacent thigh.
    for sign, side, leg in ((1, "Left", "upperleg.l"), (-1, "Right", "upperleg.r")):
        angles = [.27 + (pi - .46) * index / 15 for index in range(16)]
        rows, weights = [], []
        for z, width, depth, flare, amount in [
            (.563,.353,.354,0,0), (.441,.394,.375,.30,.07),
            (.267,.448,.421,.88,.20), (.220,.467,.430,1,.25),
            (.196,.458,.422,1,.26),
        ]:
            row, skin = [], []
            for angle in angles:
                fold = 1 + flare * (.048 * cos(7 * angle) + .019 * cos(11 * angle))
                height = z + flare * (.048 * sin(angle) - .046 * cos(2 * angle))
                row.append((sign * width * sin(angle) * fold, -depth * cos(angle) * fold, height))
                share = amount * (.70 + .30 * sin(angle))
                skin.append([("hips", 1 - share), (leg, share)])
            rows.append(row)
            weights.append(skin)
        wearable.lined_cloth(side + "SplitCoatTail", rows, ["leather", "leather", "dark leather", "welt"],
                             weights, "cloth shadow", thickness=.09)

    # A short, staggered two-piece side skirt rides above the long coat tail.
    angles = [.62 + index * .14 for index in range(15)]
    for index, (top, lower, width, depth) in enumerate([
        (.592, .398, .424, .406), (.456, .279, .489, .454),
    ], start=1):
        rows, skin = [], []
        for z, scale, amount in [(top, .92, .02), (top-.041, 1, .06), (lower+.030, 1.04, .17), (lower, 1.01, .19)]:
            rows.append([(sin(angle) * width * scale, -cos(angle) * depth * scale - .008,
                          z + .057 * cos(angle) + .028 * cos(3 * angle)) for angle in angles])
            skin.append([[("hips", 1 - amount), ("upperleg.l", amount)]] * len(angles))
        wearable.lined_cloth(f"LayeredSidePanel{index}", rows, ["dark leather", "wear", "welt"],
                             skin, "lining", thickness=.11)


def limbs(wearable):
    for sign, side, suffix in ((1, "Left", ".l"), (-1, "Right", ".r")):
        upper, forearm, hand = (rigid(joint + suffix) for joint in ("upperarm", "lowerarm", "hand"))
        thigh, shin, foot = (rigid(joint + suffix) for joint in ("upperleg", "lowerleg", "foot"))
        elbow = [("upperarm" + suffix, .48), ("lowerarm" + suffix, .52)]
        knee = [("upperleg" + suffix, .43), ("lowerleg" + suffix, .57)]

        def arms(part, rows, slots, weights, square=.82):
            rings = [[(sign * x, y + offset, z + 1.1068 + rise)
                      for y, z in outline(depth, height, 10, square)]
                     for x, depth, height, offset, rise in rows]
            wearable.bands(side + part, "Limbs", rings, slots, weights, crease=39)

        arms("FittedSleeve", [
            (.212,.139,.142,0,0), (.319,.155,.149,-.005,0), (.427,.131,.132,.012,0),
            (.493,.123,.124,.012,0), (.649,.101,.103,0,0), (.757,.088,.090,0,0),
        ], ["cloth shadow", "cloth", "cloth", "cloth shadow", "cloth shadow", "lining"],
            [upper, upper, elbow, forearm, forearm, forearm])
        arms("ShapedLeatherBracer", [
            (.501,.112,.121,.012,.003), (.534,.138,.151,.007,.015), (.567,.149,.146,.003,.018),
            (.654,.120,.134,-.004,.009), (.704,.104,.116,-.004,.004), (.750,.093,.098,0,0),
        ], ["dark leather", "welt", "leather", "wear", "dark leather", "lining"], [forearm] * 6, square=.63)
        arms("Glove", [
            (.747,.087,.091,0,0), (.803,.104,.109,0,0), (.903,.113,.105,-.009,0), (.952,.081,.079,-.009,0),
        ], ["lining", "dark leather", "dark leather", "lining"], [hand] * 4)

        def legs(part, rows, slots, weights):
            rings = [[(sign * .171 + x, y + center, z) for x, y in outline(width, depth, 10, .80)]
                     for z, width, depth, center in rows]
            wearable.bands(side + part, "Limbs", rings, slots, weights)

        legs("Trousers", [
            (.130,.094,.098,.004), (.232,.111,.108,0), (.292,.122,.120,-.006),
            (.340,.121,.120,-.006), (.512,.134,.137,0),
        ], ["cloth shadow"] * 5, [shin, shin, knee, thigh, thigh])
        legs("HunterBoot", [
            (.011,.117,.179,-.074), (.033,.134,.199,-.079), (.082,.121,.180,-.061),
            (.127,.105,.133,-.016), (.188,.122,.125,.006), (.215,.109,.117,.005),
        ], ["lining", "dark leather", "leather", "dark leather", "welt", "lining"], [foot] * 6)


def model(wearable):
    coat(wearable)
    limbs(wearable)


if __name__ == "__main__":
    run_job(
        json.loads(Path(sys.argv[-1]).read_text()),
        donor="rogue",
        stem="studded_leather",
        swatches=SWATCHES,
        budgets={"Torso": 2450, "Limbs": 2000},
        names=("StuddedLeather_Armor", "StuddedLeatherDisplay"),
        model=model,
    )
