"""Author the Bonehunter Harness, trophies strapped over the Oathbreaker Harness's hides, on the Barbarian bind."""

import json
from math import cos, pi, sin
from pathlib import Path
import sys

from mathutils import Vector


sys.path.insert(0, str(Path(__file__).resolve().parents[2]))

from blender.wearable import outline, rigid, run_job
from costumes.oathbreaker_harness.source import SWATCHES, belt_and_hides, foundation, limbs, pelts


SWATCHES = {
    **SWATCHES,
    "pale bone": (3, 0, .30, .85),
    "bone": (3, 0, .58, .98),
    "old bone": (3, 0, .84, .99),
    "socket": (0, 3, .55, .92),
}


def skull_shades(rows):
    """Twelve-sided skull rings, light along the crown and darker down the cheeks, so the bone shows its form."""
    return [["old bone"] * 2 + ["old bone", "bone", "bone", "pale bone", "pale bone", "bone", "bone"] + ["old bone"] * 3] * rows


def beast_skull(wearable):
    """A horned beast's skull rides the left shoulder, looking ahead beside the hero's head."""
    center = Vector((.75, -.02, 1.43))
    # A hide pad carries the skull, so it sits on the shoulder in every pose.
    pad = [[(.600 + x, y, z - x * .30) for x, y in outline(width, depth, 10, .9)]
           for z, width, depth in ((1.085, .235, .245), (1.105, .265, .275), (1.215, .235, .250), (1.290, .150, .170))]
    wearable.bands("HideSkullPadShoulder", "Limbs", pad, ["fur tip", "fur", "leather", "leather"], [rigid("chest")] * 4)
    rings = []
    # From the nape forward: (forward, half width, half height, drop).
    for forward, width, height, drop in (
        (-.29, .10, .10, .02), (-.22, .21, .19, .01), (-.06, .285, .245, 0), (.12, .275, .225, 0),
        (.235, .205, .170, .035), (.38, .135, .110, .085), (.51, .125, .088, .115), (.575, .070, .046, .125),
    ):
        rings.append([tuple(center + Vector((x, -forward, z - drop))) for x, z in outline(width, height, 12, .86)])
    wearable.bands("BeastSkullShoulder", "Limbs", rings,
                   skull_shades(len(rings)), [rigid("chest")] * len(rings), crease=None,
                   sockets={(3, 3): ("socket", .07), (3, 8): ("socket", .07),
                            (6, 4): ("socket", .03), (6, 7): ("socket", .03)})
    for sign, label in ((1, "Outer"), (-1, "Inner")):
        for index, forward in enumerate((.33, .43, .52)):
            root = center + Vector((sign * .095, -forward, -.17 - forward * .06))
            wearable.horn(f"Skull{label}Tooth{index}Shoulder", "Limbs", [root, root + Vector((0, -.01, -.085))],
                          [.034, .006], ["bone", "bone"], "chest", sides=5, crease=None)
    for label, path, radii in (
        ("Outer", ((.17, .03, .11), (.36, .05, .16), (.50, .04, .32), (.51, -.02, .52), (.42, -.11, .68)),
         (.105, .098, .080, .050, .010)),
        ("Inner", ((-.10, .08, .16), (-.12, .18, .32), (-.07, .24, .48), (.03, .22, .62)), (.090, .075, .050, .010)),
    ):
        wearable.horn(f"Skull{label}HornShoulder", "Limbs", [center + Vector(point) for point in path], radii,
                      ["horn root", *["horn"] * (len(path) - 1)], "chest")


def tusks(wearable):
    """Three tusks sweep up from the right shoulder, the longest behind, bound at the root with leather."""
    for index, (x, y, z, out, up, radius) in enumerate((
        (-.30, .33, 1.24, -.72, .74, .120), (-.37, .10, 1.24, -.66, .46, .110), (-.36, -.13, 1.20, -.50, .24, .092),
    )):
        path = [(x, y, z), (x + out * .30, y * 1.10, z + .03), (x + out * .42, y * 1.14, z + .045),
                (x + out * .74, y * 1.26, z + up * .16), (x + out * .97, y * 1.32, z + up * .52),
                (x + out * .92, y * 1.25, z + up)]
        wearable.horn(f"ShoulderTusk{index}", "Limbs", path,
                      [radius * .95, radius * 1.10, radius, radius * .88, radius * .58, .010],
                      ["leather", "dark hide", "old bone", "bone", "bone", "bone"], "chest")


def skull_helm(wearable):
    """The hero looks out from under a horned skull: it lies over a fur hood, snout above the brow, fangs beside the cheeks."""
    zone = "Helm"
    wearable.trunk("FurHood", [
        (.585, .505, .500, .020), (.625, .555, .545, .015), (.770, .570, .560, .015), (.905, .515, .520, .025),
        (1.030, .375, .395, .035), (1.105, .170, .190, .040),
    ], ["fur tip", "fur", "fur", "fur", "fur", "fur"], None, zone)
    rings = []
    for forward, z, width, height in ((-.46, .990, .100, .060), (-.36, 1.040, .240, .130), (-.10, 1.080, .320, .170), (.20, 1.030, .345, .200),
                                      (.44, .930, .345, .215), (.60, .850, .285, .180), (.76, .785, .190, .135),
                                      (.93, .735, .165, .115), (1.00, .720, .090, .065)):
        rings.append([(x, -forward, z + up) for x, up in outline(width, height, 12, .88)])
    wearable.bands("SkullSnout", zone, rings, skull_shades(len(rings)), crease=None,
                   sockets={(4, 3): ("socket", .08), (4, 8): ("socket", .08), (7, 4): ("socket", .03), (7, 7): ("socket", .03)})
    for sign, label in ((1, "Left"), (-1, "Right")):
        for index, (x, forward, z, length, radius) in enumerate(((.095, .95, .650, .17, .046), (.155, .84, .665, .13, .040), (.185, .71, .690, .11, .036))):
            wearable.horn(f"{label}Tooth{index}", zone, [(sign * x, -forward, z), (sign * x, -forward - .01, z - length)],
                          [radius, .006], ["bone", "bone"], sides=5, crease=None)
        # Heavy brows slope down to the snout: the empty eyes scowl.
        wearable.horn(label + "SkullBrow", zone, [
            (sign * .43, -.30, 1.05), (sign * .35, -.50, 1.07), (sign * .20, -.68, .985), (sign * .09, -.82, .90),
        ], [.035, .072, .066, .015], ["pale bone"] * 4, sides=5, crease=None)
        wearable.horn(label + "CheekFang", zone, [
            (sign * .455, -.36, .690), (sign * .500, -.43, .520), (sign * .480, -.50, .360), (sign * .430, -.54, .240),
        ], [.090, .080, .055, .008], ["old bone", "bone", "bone", "bone"], sides=6)
        # The horns sweep up and back, clear of the shoulder trophies beside the head.
        wearable.horn(label + "SkullHorn", zone, [
            (sign * .24, .02, 1.050), (sign * .47, .02, 1.130), (sign * .60, .13, 1.300), (sign * .62, .36, 1.480),
            (sign * .53, .62, 1.570), (sign * .42, .82, 1.560),
        ], [.150, .138, .118, .090, .055, .008], ["horn root", "horn root", "horn", "horn", "horn", "horn"])
    angles = [.94 + (2 * pi - 1.88) * index / 24 for index in range(25)]
    nape = [[(sin(a) * width, -cos(a) * depth + .021, z + ragged * cos(11 * a)) for a in angles]
            for z, width, depth, ragged in ((.660, .525, .525, 0), (.520, .575, .575, .012), (.360, .560, .570, .035), (.270, .530, .550, .050))]
    wearable.lined_cloth("FurNape", nape, ["fur", "fur", "fur tip"], None, "lining", thickness=.09, zone=zone)


def bones(wearable):
    """A bone breastplate of curved ribs in front and a ridge of vertebrae down the back."""
    chest = rigid("chest")
    waist = [("spine", .75), ("chest", .25)]
    for row, (z, width, depth, skin) in enumerate(((1.055, .425, .378, chest), (.930, .430, .392, chest),
                                                   (.805, .405, .388, waist))):
        for sign, label in ((1, "Left"), (-1, "Right")):
            rings = []
            for share, angle in enumerate((1.25, .92, .60, .30, .10)):
                thick = (.018, .040, .046, .040, .026)[share]
                center = Vector((sign * width * sin(angle), -depth * cos(angle) + .012, z - .085 * (1 - share / 4) + .02))
                away = Vector((sign * sin(angle), -cos(angle), 0))
                rings.append([tuple(center + away * (thick * cos(2 * pi * i / 6)) + Vector((0, 0, thick * sin(2 * pi * i / 6))))
                              for i in range(6)])
            wearable.bands(f"{label}Rib{row}", "Torso", rings, ["old bone", "bone", "bone", "bone", "bone"], [skin] * 5)
    wearable.relief("Breastbone", "Torso", [
        (0, -.385, 1.150), (.062, -.392, 1.080), (.040, -.405, .930), (.052, -.400, .800), (0, -.392, .735),
        (-.052, -.400, .800), (-.040, -.405, .930), (-.062, -.392, 1.080),
    ], "bone", "chest", "old bone", inset=.18, wall=.05)
    for index, (z, y, reach) in enumerate(((1.30, .37, .36), (1.10, .46, .38), (.90, .45, .34), (.72, .42, .26))):
        wearable.horn(f"Vertebra{index}", "Torso", [
            (0, y - .12, z), (0, y, z), (0, y + reach * .45, z + .03), (0, y + reach, z + .15),
        ], [.130, .155, .105, .010], ["old bone", "bone", "pale bone", "pale bone"], "chest" if index < 2 else "spine", sides=6)


def model(wearable):
    foundation(wearable)
    pelts(wearable)
    belt_and_hides(wearable)
    bones(wearable)
    limbs(wearable)
    beast_skull(wearable)
    tusks(wearable)
    skull_helm(wearable)


if __name__ == "__main__":
    run_job(
        json.loads(Path(sys.argv[-1]).read_text()),
        donor="barbarian",
        stem="bonehunter_harness",
        swatches=SWATCHES,
        budgets={"Torso": 3100, "Limbs": 2900, "Helm": 1500},
        helmet="Helm",
        names=("Bonehunter_Harness", "BonehunterHarnessDisplay", "BonehunterHelmWorn", "BonehunterHelmDisplay"),
        model=model,
    )
