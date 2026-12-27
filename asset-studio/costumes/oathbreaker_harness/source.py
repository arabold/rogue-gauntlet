"""Author the Oathbreaker Harness and Ironhorn Helm on the Barbarian bind."""

import json
from math import cos, pi, sin
from pathlib import Path
import sys

from mathutils import Vector


sys.path.insert(0, str(Path(__file__).resolve().parents[2]))

from blender.wearable import outline, rigid, run_job


SWATCHES = {
    "blackened iron": (0, 0, .21, .89),
    "iron": (0, 1, .28, .91),
    "bright edge": (1, 2, .21, .79),
    "soot": (0, 3, .34, .89),
    "leather": (0, 4, .53, .95),
    "dark hide": (0, 7, .32, .91),
    "lining": (0, 7, .63, .95),
    "russet hide": (0, 4, .35, .83),
    "fur": (0, 7, .14, .74),
    "fur tip": (0, 7, .08, .47),
    "skin": (1, 1, .13, .61),
    "horn": (3, 0, .20, .72),
    "horn root": (3, 0, .52, .92),
}


def cut_pelt(wearable, name, rows, colors, bones, tint):
    """Give the pelt a lined edge that follows the changing height of the tufts."""
    wearable.lined_cloth(name, rows, colors, bones, tint, thickness=.10)


def foundation(wearable):
    chest, spine, hips = (rigid(bone) for bone in ("chest", "spine", "hips"))
    waist = [("spine", .75), ("chest", .25)]
    # The fitted shell covers the common tunic. Its upper panels show through between the straps.
    wearable.trunk("HarnessFoundation", [
        (.385, .319, .311, .006), (.532, .343, .335, .004),
        (.699, .362, .345, -.009), (.897, .387, .355, -.013),
        (1.038, .402, .345, -.010), (1.137, .392, .326, -.009),
        (1.206, .342, .302, -.007), (1.249, .187, .192, 0),
    ], ["lining", "dark hide", "leather", "russet hide", "russet hide", "russet hide", "dark hide", "lining"],
        [hips, hips, spine, waist, chest, chest, chest, chest])


def baldric(wearable):
    chest, spine = rigid("chest"), rigid("spine")
    waist = [("spine", .75), ("chest", .25)]
    strap = [
        [(-.352, -.256, 1.218), (-.244, -.339, 1.226)],
        [(-.243, -.381, 1.105), (-.129, -.405, 1.112)],
        [(-.121, -.418, .963), (.001, -.424, .984)],
        [(.063, -.410, .809), (.168, -.397, .836)],
        [(.210, -.354, .637), (.308, -.304, .676)],
    ]
    wearable.lined_cloth("ChestBaldric", strap, ["dark hide", "leather", "leather", "dark hide"],
                         [[chest] * 2, [chest] * 2, [waist] * 2, [waist] * 2, [spine] * 2],
                         "lining", thickness=.19)
    wearable.relief("BaldricSlide", "Torso", [
        (-.168, -.420, 1.094), (-.079, -.417, 1.035), (-.146, -.431, .960), (-.230, -.406, 1.014),
    ], "leather", "chest", "bright edge", inset=.22, wall=.046)
    wearable.relief("BaldricPin", "Torso", [
        (-.157, -.444, 1.079), (-.137, -.447, 1.063), (-.173, -.444, 1.022), (-.193, -.441, 1.038),
    ], "iron", "chest", "bright edge", inset=.11, wall=.024)


def pelts(wearable):
    chest, waist = rigid("chest"), [("spine", .75), ("chest", .25)]
    # A pelt crosses the exposed shoulder and trails down the back in two ragged layers.
    angles = [1.06 + index * .210 for index in range(25)]
    pelt = []
    for x, y, z, fall in [
        (.235, .255, 1.230, 0), (.347, .336, 1.314, .14),
        (.482, .409, 1.231, .48), (.525, .454, 1.085, .83),
        (.524, .460, .974, 1),
    ]:
        pelt.append([
            (sin(angle) * x * (.92 + .16 * max(0, -sin(angle))), -cos(angle) * y + .022,
             z + fall * (.110 * sin(angle) + .067 * cos(angle) + .056 * cos(11 * angle)))
            for angle in angles
        ])
    cut_pelt(wearable, "HeavyShoulderPelt", pelt, ["lining", "fur", "fur", "fur tip"],
             [[chest] * len(angles) for _ in pelt], "lining")

    angles = [1.84 + index * .176 for index in range(22)]
    flap = []
    for height, depth, width, fall in [
        (1.109, .371, .356, 0), (.961, .421, .400, .39),
        (.836, .430, .378, .74), (.774, .403, .344, 1),
    ]:
        flap.append([(width * sin(angle), -depth * cos(angle) + .031,
                      height + fall * (.080 * cos(5 * angle) + .055 * cos(12 * angle))) for angle in angles])
    cut_pelt(wearable, "PeltBackfall", flap, ["lining", "fur", "fur tip"],
             [[chest] * len(angles), [chest] * len(angles), [waist] * len(angles), [waist] * len(angles)],
             "lining")


def belt_and_hides(wearable):
    hips = rigid("hips")
    wearable.trunk("BroadWaistBelt", [
        (.506, .345, .339, 0), (.527, .373, .371, -.006),
        (.615, .374, .376, -.008), (.642, .351, .350, 0),
    ], ["lining", "dark hide", "leather", "lining"], [hips] * 4)
    wearable.relief("HammeredBuckle", "Torso", [
        (-.117, -.378, .641), (.117, -.378, .641), (.129, -.382, .578),
        (.099, -.382, .526), (-.099, -.382, .526), (-.129, -.382, .578),
    ], "iron", "hips", "bright edge", inset=.18, wall=.033)
    wearable.relief("BuckleInset", "Torso", [
        (-.064, -.412, .612), (.064, -.412, .612), (.078, -.413, .581),
        (.049, -.413, .554), (-.049, -.413, .554), (-.078, -.413, .581),
    ], "dark hide", "hips", "blackened iron", inset=.17, wall=.016)

    for index, (start, end, color) in enumerate([
        (-.52, .63, "russet hide"), (.62, 2.11, "dark hide"), (2.08, 3.96, "dark hide"),
        (3.94, 5.79, "leather"),
    ]):
        hem = []
        hem_skin = []
        angles = [start + (end - start) * col / 8 for col in range(9)]
        for z, w, d, fall, follow in [
            (.535, .350, .347, 0, 0), (.425, .400, .376, .16, .035),
            (.304, .447, .404, .77, .12), (.259, .443, .405, 1, .14),
        ]:
            row, weights = [], []
            for angle in angles:
                side = sin(angle)
                row.append((w * side, -d * cos(angle) + .012,
                            z + fall * (.052 * cos(angle * 6 + index) + .043 * side)))
                influence = follow * abs(side)
                weights.append([("hips", 1 - influence), ("upperleg.l" if side >= 0 else "upperleg.r", influence)])
            hem.append(row)
            hem_skin.append(weights)
        cut_pelt(wearable, f"HidePanel{index + 1}", hem, [color, color, "fur"], hem_skin, "lining")


def limbs(wearable):
    for sign, label, side in ((1, "Left", ".l"), (-1, "Right", ".r")):
        upper, lower, hand = (rigid(joint + side) for joint in ("upperarm", "lowerarm", "hand"))
        thigh, shin, foot = (rigid(joint + side) for joint in ("upperleg", "lowerleg", "foot"))
        elbow = [("upperarm" + side, .49), ("lowerarm" + side, .51)]
        knee = [("upperleg" + side, .42), ("lowerleg" + side, .58)]

        def sleeve(part, rows, colors, weights):
            rings = [[(sign * x, y + offset, z + 1.1068) for y, z in outline(depth, height, 10, .87)]
                     for x, depth, height, offset in rows]
            wearable.bands(label + part, "Limbs", rings, colors, weights)

        sleeve("BareUpperArm", [
            (.221, .139, .137, 0), (.314, .162, .148, -.008), (.400, .146, .145, .006),
            (.454, .119, .122, .014), (.515, .125, .118, .010), (.651, .095, .100, 0),
        ], ["skin"] * 6, [upper, upper, upper, elbow, lower, lower])
        sleeve("WrappedForearm", [
            (.548, .124, .128, .009), (.575, .138, .142, .006), (.623, .133, .140, .001),
            (.672, .127, .135, 0), (.708, .112, .116, 0), (.760, .093, .098, 0),
        ], ["dark hide", "iron" if sign > 0 else "leather", "dark hide", "leather", "lining", "lining"],
            [lower] * 6)
        sleeve("HideGlove", [
            (.743, .085, .096, 0), (.790, .108, .112, 0), (.905, .118, .114, -.009),
            (.947, .088, .083, -.012),
        ], ["dark hide", "dark hide", "leather", "lining"], [hand] * 4)

        def boot(part, rows, colors, weights):
            rings = [[(sign * .171 + x, y + shift, z) for x, y in outline(width, depth, 10, .84)]
                     for z, width, depth, shift in rows]
            wearable.bands(label + part, "Limbs", rings, colors, weights)

        boot("Breeches", [
            (.124, .100, .100, .009), (.218, .114, .111, .001), (.292, .120, .123, -.006),
            (.335, .124, .121, -.005), (.512, .134, .138, 0),
        ], ["lining", "dark hide", "leather", "dark hide", "lining"], [shin, shin, knee, thigh, thigh])
        boot("HeavyHideBoot", [
            (.012, .124, .181, -.070), (.037, .138, .204, -.075), (.083, .133, .194, -.061),
            (.137, .110, .133, -.015), (.196, .118, .121, .005),
            (.226, .125, .123, .006), (.248, .111, .109, .007),
        ], ["lining", "dark hide", "dark hide", "dark hide", "fur", "fur tip", "lining"], [foot] * 7)


def shoulder_lames(wearable):
    shoulder = rigid("shoulder_cap.l")
    for index, (x, width, depth, bottom, height) in enumerate([
        (.422, .229, .236, 1.208, .211),
        (.471, .194, .225, 1.133, .136),
        (.536, .151, .194, 1.067, .116),
    ]):
        rings = []
        for width_factor, depth_factor, up, slide in [
            (.92, .93, 0, 0), (1, 1, .016, 0), (.965, .975, .041, -.012),
            (.73, .80, height * .66, -.034), (.37, .51, height, -.060),
        ]:
            rings.append([(x + a + slide, b - .005, bottom + up - a * .24)
                          for a, b in outline(width * width_factor, depth * depth_factor, 8, .90)])
        wearable.bands(f"IronShoulderLame{index + 1}", "Limbs", rings,
                       ["soot", "iron", "blackened iron", "blackened iron", "blackened iron"], [shoulder] * 5,
                       crease=40)

    for index, (x, z, radius) in enumerate([(.410, 1.298, .042), (.505, 1.218, .032), (.572, 1.135, .028)]):
        wearable.relief(f"ShoulderRivet{index + 1}", "Limbs", [
            (x, -.210, z + radius), (x + radius, -.203, z),
            (x, -.237, z - radius), (x - radius, -.236, z),
        ], "bright edge", "shoulder_cap.l", "iron", wall=.046, inset=.22)


def horns(wearable):
    zone = "Helm"
    # Mesh the horn and its mounting collar on one curved axis so their roots overlap.
    for sign, label in ((1, "Left"), (-1, "Right")):
        axis = [
            (Vector((sign * .465, .020, .700)), .137, .130),
            (Vector((sign * .552, .016, .685)), .136, .123),
            (Vector((sign * .632, .010, .681)), .123, .115),
            (Vector((sign * .756, -.033, .691)), .103, .096),
            (Vector((sign * .865, -.093, .757)), .071, .069),
            (Vector((sign * .918, -.134, .865)), .045, .044),
            (Vector((sign * .932, -.175, .961)), .013, .015),
        ]
        rings = []
        for index, (point, width, depth) in enumerate(axis):
            tangent = (axis[min(index + 1, len(axis) - 1)][0] - axis[max(index - 1, 0)][0]).normalized()
            sideways = tangent.cross(Vector((0, 0, 1))).normalized()
            up = sideways.cross(tangent).normalized()
            rings.append([tuple(point + sideways * a + up * b) for a, b in outline(width, depth, 8, .91)])
        wearable.bands(label + "IronHorn", zone, rings,
                       ["horn root", "horn root", "horn", "horn", "horn", "horn", "horn"], crease=42)
        # Seat the sleeve on the same attachment axis as the horn root.
        socket = [[(sign * x, a + .016, b + .700) for a, b in outline(radius, height, 10, .91)]
                  for x, radius, height in [(.411, .148, .146), (.456, .180, .171),
                                            (.548, .173, .160), (.595, .143, .134)]]
        wearable.bands(label + "HornSocket", zone, socket,
                       ["blackened iron", "iron", "bright edge", "soot"], crease=34)


def helm(wearable):
    zone = "Helm"
    crown = [
        (.563, .467, .472, .008), (.581, .523, .532, .018), (.687, .551, .542, .021),
        (.824, .530, .491, .026), (.957, .423, .414, .034), (1.064, .296, .303, .038),
        (1.100, .098, .120, .042),
    ]
    wearable.trunk("IronCrown", crown,
                   ["soot", "blackened iron", "iron", "iron", "iron", "iron", "iron"],
                   None, zone)
    angles = [.94 + (2 * pi - 1.88) * index / 16 for index in range(17)]
    nape = [[(sin(angle) * width, -cos(angle) * depth + .021,
              z + rise * max(0, cos(angle)) - .027 * max(0, -cos(angle))) for angle in angles]
            for z, width, depth, rise in [(.644, .524, .529, .09), (.567, .536, .535, .12),
                                          (.475, .508, .503, .13), (.445, .487, .489, .14)]]
    wearable.lined_cloth("NapeGuard", nape, ["blackened iron", "blackened iron", "iron"], None,
                         "soot", thickness=.09, zone=zone)
    wearable.relief("FacetedBrow", zone, [
        (0, -.591, .432), (.145, -.558, .535), (.304, -.496, .560), (.513, -.272, .606),
        (.505, -.318, .721), (.317, -.480, .712), (0, -.568, .829),
        (-.317, -.480, .712), (-.505, -.318, .721), (-.513, -.272, .606),
        (-.304, -.496, .560), (-.145, -.558, .535),
    ], "blackened iron", edge="iron", inset=.123, wall=.081)
    wearable.relief("KeelBrowPlate", zone, [
        (0, -.591, .469), (.108, -.594, .603), (.093, -.552, .777), (.092, -.478, .955),
        (0, -.327, 1.118), (-.092, -.478, .955), (-.093, -.552, .777), (-.108, -.594, .603),
    ], "iron", edge="bright edge", inset=.16, wall=.092)
    for sign, label in ((1, "Left"), (-1, "Right")):
        wearable.relief(label + "CheekGuard", zone, [
            (sign * .382, -.432, .594), (sign * .512, -.374, .655),
            (sign * .557, -.283, .503), (sign * .531, -.329, .325),
            (sign * .460, -.401, .288), (sign * .423, -.433, .442),
        ], "blackened iron", edge="iron", inset=.16, wall=.079)
        wearable.relief(label + "CheekRivet", zone, [
            (sign * .484, -.434, .558), (sign * .520, -.416, .533),
            (sign * .477, -.445, .500), (sign * .447, -.452, .528),
        ], "iron", edge="bright edge", inset=.16, wall=.048)
    horns(wearable)


def model(wearable):
    foundation(wearable)
    baldric(wearable)
    pelts(wearable)
    belt_and_hides(wearable)
    limbs(wearable)
    shoulder_lames(wearable)
    helm(wearable)


if __name__ == "__main__":
    run_job(
        json.loads(Path(sys.argv[-1]).read_text()),
        donor="barbarian",
        stem="oathbreaker_harness",
        swatches=SWATCHES,
        budgets={"Torso": 2450, "Limbs": 2400, "Helm": 1200},
        helmet="Helm",
        names=("OathbreakerHarness_Armor", "OathbreakerHarnessDisplay", "IronhornHelmWorn", "IronhornHelmDisplay"),
        model=model,
    )
