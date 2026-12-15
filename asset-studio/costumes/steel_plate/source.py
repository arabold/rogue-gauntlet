"""Rebuild the Tier 3 Steel Plate on the shipped Knight bind."""

import json
from math import cos, pi, sin
from pathlib import Path
import sys


sys.path.insert(0, str(Path(__file__).resolve().parents[2]))

from blender.wearable import outline, rigid, run_job


SWATCHES = {
    "steel": (0, 1, .12, .86),
    "edge": (1, 2, .11, .62),
    "iron": (0, 0, .22, .92),
    "mail": (0, 3, .09, .53),
    "brick cloth": (2, 3, .76, .95),
    "leather": (0, 7, .29, .82),
    "dark leather": (0, 7, .62, .95),
}


def torso(wearable):
    chest, spine, hips = (rigid(joint) for joint in ("chest", "spine", "hips"))
    belly = [("spine", .66), ("chest", .34)]
    wearable.trunk("PaddedUndercoat", [
        (.368, .315, .310, .003), (.53, .346, .342, .002), (.73, .360, .352, -.008),
        (.957, .387, .348, -.009), (1.113, .396, .343, -.006), (1.193, .347, .305, 0),
        (1.253, .185, .190, 0),
    ], ["mail"] * 7, [hips, hips, spine, belly, chest, chest, chest])
    wearable.trunk("SquaredBreastplate", [
        (.845, .359, .353, -.017), (.868, .395, .369, -.021), (1.024, .427, .359, -.012),
        (1.139, .404, .314, -.005), (1.202, .315, .258, 0), (1.233, .213, .195, 0),
    ], ["iron", "steel", "steel", "steel", "edge", "iron"], [chest] * 6)
    wearable.trunk("ReinforcedCollar", [
        (1.084, .393, .350, -.010), (1.108, .392, .351, -.013),
        (1.162, .373, .338, -.009), (1.209, .334, .302, -.005),
        (1.251, .230, .220, 0), (1.264, .210, .200, 0),
    ], ["iron", "steel", "steel", "steel", "edge", "iron"], [chest] * 6)

    # Each lame turns inward at its upper rim so the next plate overlaps it.
    # The lower plates follow the spine while the breastplate stays on the chest.
    wearable.trunk("SegmentedFauld", [
        (.605, .341, .342, -.008), (.629, .373, .368, -.017),
        (.694, .364, .356, -.015), (.708, .376, .371, -.016),
        (.768, .369, .358, -.015), (.784, .380, .373, -.018),
        (.850, .376, .362, -.015), (.877, .368, .355, -.013),
    ], ["iron", "steel", "iron", "steel", "iron", "steel", "iron", "iron"], [spine] * 8)
    wearable.trunk("LoadBearingBelt", [
        (.521, .337, .336, 0), (.539, .368, .375, -.008), (.618, .366, .372, -.008),
        (.634, .347, .348, 0),
    ], ["dark leather", "leather", "dark leather", "leather"], [hips] * 4)
    wearable.relief("IronBuckle", "Torso", [
        (-.096, -.384, .618), (.095, -.384, .618), (.102, -.385, .540), (-.102, -.385, .540),
    ], "dark leather", "hips", "edge", inset=.26, wall=.029)
    wearable.relief("SplitClothTongue", "Torso", [
        (-.102, -.378, .546), (.102, -.378, .546), (.118, -.402, .246),
        (0, -.408, .275), (-.118, -.402, .246),
    ], "brick cloth", "hips", "brick cloth", inset=.08, wall=.047)

    # One wraparound plate per hip tier, with a dark overlap and a distinct open front.
    for sign, side in ((1, "Left"), (-1, "Right")):
        angles = [.37 + index * (pi - .85) / 12 for index in range(13)]
        for number, (top, lower, width, depth) in enumerate([
            (.556, .402, .405, .381), (.466, .311, .445, .409), (.373, .222, .465, .424),
        ], start=1):
            rows = []
            for z, spread in ((top, .94), (top - .027, 1), (lower + .021, 1.02), (lower, .995)):
                rows.append([(sign * (sin(angle) * width * spread), -cos(angle) * depth * spread - .012,
                              z + .043 * sin(angle) + .016 * cos(2 * angle)) for angle in angles])
            wearable.lined_cloth(side + f"HipLame{number}", rows, ["iron", "steel", "edge"],
                                 [[hips] * len(angles) for _ in rows], "iron", thickness=.078)
    for sign in (-1, 1):
        for number, z in enumerate((.765, .842), start=1):
            x = sign * .289
            wearable.relief(f"FauldRivet{sign}_{number}", "Torso", [
                (x, -.287, z + .024), (x + .020, -.289, z),
                (x, -.301, z - .023), (x - .020, -.301, z),
            ], "edge", "spine", "iron", inset=.23, wall=.038)


def limbs(wearable):
    for sign, side, suffix in ((1, "Left", ".l"), (-1, "Right", ".r")):
        shoulder, upper, forearm, hand = (rigid(joint + suffix) for joint in
                                         ("shoulder_cap", "upperarm", "lowerarm", "hand"))
        thigh, shin, foot = (rigid(joint + suffix) for joint in ("upperleg", "lowerleg", "foot"))
        elbow = [("upperarm" + suffix, .52), ("lowerarm" + suffix, .48)]
        knee = [("upperleg" + suffix, .44), ("lowerleg" + suffix, .56)]

        def arm(part, rows, colors, weights):
            rings = [[(sign * x, y + offset, z + 1.1068)
                      for y, z in outline(depth, height, 10, .88)]
                     for x, depth, height, offset in rows]
            wearable.bands(side + part, "Limbs", rings, colors, weights)

        arm("MailSleeve", [
            (.216,.141,.143,0), (.319,.148,.147,0), (.445,.121,.117,.012),
            (.496,.117,.122,.010), (.662,.105,.110,0), (.764,.089,.090,0),
        ], ["mail"] * 6, [upper, upper, elbow, forearm, forearm, forearm])
        arm("Vambrace", [
            (.519,.125,.130,.009), (.560,.141,.146,.005), (.681,.133,.139,0), (.747,.104,.108,0),
        ], ["iron", "steel", "iron", "mail"], [forearm] * 4)
        arm("Gauntlet", [
            (.74,.083,.095,0), (.792,.110,.114,0), (.905,.116,.106,-.009), (.950,.085,.082,-.010),
        ], ["dark leather", "iron", "steel", "dark leather"], [hand] * 4)

        # Broader outer corners and shallow upper faces keep each step visible from above.
        for number, (center, width, depth, low, height) in enumerate([
            (.427, .235, .237, 1.169, .213), (.477, .186, .222, 1.098, .143),
            (.525, .147, .197, 1.054, .114),
        ], start=1):
            rings = []
            for scale, elevation, shift in [
                (.93, 0, 0), (1, .024, 0), (.94, .055, -.008),
                (.78, height * .76, -.032), (.53, height, -.065),
            ]:
                rings.append([(sign * (center + x + shift), y - .007, low + elevation - x * .25)
                              for x, y in outline(width * scale, depth * scale, 8, .51)])
            wearable.bands(side + f"ShoulderLame{number}", "Limbs", rings,
                           ["iron", "edge", "steel", "steel", "steel"], [shoulder] * 5, crease=34)

        def leg(part, rows, colors, weights):
            rings = [[(sign * .171 + x, y + center, z) for x, y in outline(width, depth, 10, .79)]
                     for z, width, depth, center in rows]
            wearable.bands(side + part, "Limbs", rings, colors, weights)

        leg("Breeches", [
            (.130,.097,.101,.006), (.234,.114,.113,0), (.292,.126,.121,-.004),
            (.337,.123,.120,-.005), (.512,.132,.139,0),
        ], ["mail"] * 5, [shin, shin, knee, thigh, thigh])
        leg("Greave", [
            (.079,.112,.135,-.020), (.139,.133,.147,-.026), (.233,.126,.148,-.023),
            (.274,.107,.130,-.014),
        ], ["iron", "steel", "iron", "mail"], [shin] * 4)
        leg("SteelBoot", [
            (.011,.120,.194,-.073), (.034,.133,.210,-.077), (.078,.131,.203,-.065),
            (.128,.112,.159,-.030), (.169,.101,.130,-.002),
        ], ["dark leather", "iron", "steel", "iron", "dark leather"], [foot] * 5)


def model(wearable):
    torso(wearable)
    limbs(wearable)


if __name__ == "__main__":
    run_job(
        json.loads(Path(sys.argv[-1]).read_text()),
        donor="knight",
        stem="steel_plate",
        swatches=SWATCHES,
        budgets={"Torso": 2400, "Limbs": 2350},
        names=("SteelPlate_Armor", "SteelPlateDisplay"),
        model=model,
    )
