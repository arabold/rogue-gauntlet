"""Author the Raven Mantle, a feathered cloak over the Nightweave Armor's limbs, on the shipped Rogue bind."""

import json
from math import cos, pi, radians, sin
from pathlib import Path
import sys

from mathutils import Vector


sys.path.insert(0, str(Path(__file__).resolve().parents[2]))

from blender.wearable import outline, rigid, run_job
from core.cloth import Drape
from costumes.nightweave_armor.source import SWATCHES, cowl, limbs, tunic


SWATCHES = {
    **SWATCHES,
    # Cloth and pewter keep off the feathers' texture cells, since a cell has one material kind.
    "graphite": (0, 0, .62, .97),
    "black cloth": (0, 0, .78, .99),
    "slate": (0, 0, .0, .45),
    "pewter": (0, 1, .30, .92),
    "raven": (0, 3, .0, .50),
    "raven shade": (0, 3, .18, .70),
    "slate feather": (1, 2, .45, .97),
    "violet": (1, 3, .42, .92),
    "bone": (3, 0, .52, .99),
    "socket": (0, 0, .97, .99),
}

# (share of the length, share of the width) from quill to tip.
VANE = ((0, .34), (.20, .74), (.48, 1), (.72, .86), (.89, .46), (1, .05))
# The same feather with a tear in it, for the great ones at the outline.
TORN_VANE = ((0, .40), (.22, .84), (.50, 1), (.56, .66), (.76, .84), (.81, .52), (1, .04))


def feather(wearable, name, zone, root, reach, width, up, skin, sheen, arch=.05, depth=.034, vane=VANE):
    """One big feather: a ridged blade that arches toward `up`. One vane is raven black and the other carries the
    sheen, so the ridge reads from the game camera."""
    root, reach = Vector(root), Vector(reach)
    along = reach.normalized()
    side = along.cross(Vector(up)).normalized()
    normal = side.cross(along)
    rows = []
    for share, spread in vane:
        center = root + reach * share + normal * (arch * 4 * share * (1 - share))
        half = side * (width * spread)
        thick = depth * (.4 + .6 * spread)
        rows.append([tuple(center - half), tuple(center + normal * thick), tuple(center + half),
                     tuple(center - normal * thick * .6)])
    # Mirrored feathers mirror their sheen, so both sides of the mantle match.
    vanes = ["raven", sheen] if reach.x >= 0 else [sheen, "raven"]
    slots = [[*vanes, "raven shade", "raven shade"]] * (len(vane) - 1)
    wearable.bands(name, zone, rows, slots + slots[-1:], skin if callable(skin) or skin is None else [skin] * len(rows), crease=24)


def body(wearable):
    """A plain dark tunic and belt: the feathers carry the suit."""
    chest = rigid("chest")
    tunic(wearable)
    # The skirt hangs in points, like a row of short feathers.
    count = 32
    angles = [2 * pi * index / count for index in range(count + 1)]
    rows, skin = [], []
    for height, width, depth, point, follow in ((.565, .349, .348, 0, 0), (.44, .392, .380, 0, .06),
                                                (.335, .438, .418, .055, .16)):
        rows.append([(width * sin(a), -depth * cos(a), height + point * (1 if index % 4 == 0 else -.6 if index % 4 == 2 else .2))
                     for index, a in enumerate(angles)])
        skin.append([[("hips", 1 - follow * abs(sin(a))),
                      ("upperleg.l" if sin(a) >= 0 else "upperleg.r", follow * abs(sin(a)))] for a in angles])
    wearable.lined_cloth("PointedSkirt", rows, ["graphite", "charcoal"], skin, "black cloth", thickness=.052)

    # The mantle's cloth yoke closes the neck and gives the feathers something to grow from.
    wearable.trunk("FoldedScarf", [
        (1.075, .398, .345, -.004), (1.125, .402, .352, 0), (1.185, .352, .325, 0),
        (1.235, .285, .280, 0), (1.262, .235, .240, 0),
    ], ["black cloth", "graphite", "charcoal", "graphite", "black cloth"], [chest] * 5)


def raven_skull(wearable):
    """A raven's skull clasps the mantle, its beak hanging down the chest."""
    rows, slots = [], []
    for z, width, depth, shift, slot in (
        (1.165, .030, .022, -.352, "bone"), (1.140, .078, .062, -.366, "bone"), (1.090, .098, .084, -.378, "bone"),
        (1.035, .082, .080, -.388, "bone"), (.990, .046, .058, -.402, "pewter"), (.925, .030, .042, -.408, "pewter"),
        (.850, .007, .010, -.396, "pewter"),
    ):
        rows.append([(x, y + shift, z) for x, y in outline(width, depth, 8, .9)])
        slots.append(slot)
    wearable.bands("RavenSkullClasp", "Torso", rows, slots, [rigid("chest")] * len(rows), crease=24,
                   sockets={(2, side): ("socket", .022) for side in (1, 6)})


def mantle(wearable):
    # The cloak hangs on five chains of cloth bones, so its feathers swing.
    cloak = wearable.hang(Drape("cape", "chest", (130, 155, 180, 205, 230), [(1.02, .47), (.72, .68), (.42, .87), (.10, 1.06)]))
    # A long ragged cloak: seven great torn feathers to the ankles, five coverts over them.
    for index, (x, out, back, drop, width, sheen) in enumerate((
        (.33, .62, .28, -.74, .180, "slate feather"), (.24, .44, .46, -.94, .200, "raven shade"),
        (.12, .22, .58, -1.06, .205, "slate feather"),
    )):
        for sign, side in ((1, "Left"), (-1, "Right")):
            feather(wearable, f"{side}Tail{index}", "Torso", (sign * x, .30 - .04 * (index == 0), 1.17), (sign * out, back, drop), width,
                    (sign * .3, 1, .8), cloak, sheen, arch=.07, depth=.045, vane=TORN_VANE)
    feather(wearable, "MiddleTail", "Torso", (0, .345, 1.17), (0, .74, -1.10), .215, (0, 1, .8), cloak, "violet", arch=.08,
            depth=.055, vane=TORN_VANE)
    for index, (x, out, back, drop, sheen) in enumerate((
        (.30, .36, .24, -.36, "raven shade"), (.17, .17, .36, -.46, "slate feather"),
    )):
        for sign, side in ((1, "Left"), (-1, "Right")):
            feather(wearable, f"{side}TailCovert{index}", "Torso", (sign * x, .32, 1.21), (sign * out, back + .06, drop),
                    .16, (sign * .3, 1, .8), cloak, sheen, arch=.08)

    # Two raised wings leave the shoulders: long torn primaries behind a row of broad coverts and a pewter bow.
    for sign, side, bone in ((1, "Left", ".l"), (-1, "Right", ".r")):
        shoulder = rigid("shoulder_cap" + bone)
        for index, (root, reach, width, sheen) in enumerate((
            ((.34, -.16, 1.24), (.62, -.18, .14), .130, "slate feather"),
            ((.36, -.02, 1.30), (.86, .02, .44), .160, "raven shade"),
            ((.36, .12, 1.31), (.96, .24, .70), .180, "slate feather"),
            ((.33, .23, 1.27), (.92, .56, .38), .180, "raven shade"),
        )):
            feather(wearable, f"{side}ShoulderWing{index}", "Limbs", (sign * root[0], *root[1:]),
                    (sign * reach[0], *reach[1:]), width, (0, -.5, 1), shoulder, sheen, arch=.07, depth=.04,
                    vane=TORN_VANE if index > 1 else VANE)
        for index, (root, reach, sheen) in enumerate((
            ((.30, -.10, 1.31), (.42, -.10, .06), "raven shade"), ((.30, .06, 1.37), (.54, .10, .16), "violet"),
            ((.28, .20, 1.34), (.50, .32, .08), "raven shade"),
        )):
            feather(wearable, f"{side}ShoulderCovert{index}", "Limbs", (sign * root[0], *root[1:]),
                    (sign * reach[0], *reach[1:]), .165, (0, 0, 1), shoulder, sheen, arch=.06)
        wearable.horn(side + "ShoulderBow", "Limbs", [
            (sign * .30, -.30, 1.20), (sign * .34, -.20, 1.33), (sign * .31, .02, 1.42), (sign * .28, .22, 1.39), (sign * .24, .34, 1.27),
        ], [.030, .062, .070, .062, .030], ["pewter"] * 5, "shoulder_cap" + bone, sides=6, crease=None)


def raven_hood(wearable):
    """A dark cowl with a great raven skull for a mask: hollow eyes, a beak hooked down past the chin, and three broad
    torn feathers swept back from the brow."""
    zone = "Hood"
    cowl(wearable)
    rings = []
    for y, z, width, height in ((.22, 1.01, .16, .08), (.02, .98, .34, .19), (-.26, .85, .48, .33), (-.52, .69, .51, .40),
                                (-.72, .59, .36, .32), (-.86, .53, .205, .215), (-1.03, .44, .150, .160), (-1.18, .30, .100, .115),
                                (-1.27, .14, .050, .070), (-1.29, .02, .008, .012)):
        # The rings lean with the brow, so the skull's crown lies further back than its jaw.
        rings.append([(x, y - up * .10, z + up) for x, up in outline(width, height, 8, .92)])
    wearable.bands("RavenSkullMask", zone, rings, ["bone"] * 6 + ["pewter"] * 4, crease=None,
                   sockets={(3, 2): ("socket", .10), (3, 5): ("socket", .10)})
    for sign, side in ((1, "Left"), (-1, "Right")):
        # Brow ridges run down toward the beak and give the empty eyes their frown.
        wearable.horn(side + "SkullBrow", zone, [
            (sign * .49, -.46, .90), (sign * .38, -.69, .88), (sign * .20, -.86, .76), (sign * .10, -.98, .64),
        ], [.030, .062, .055, .012], ["bone"] * 4, sides=5, crease=None)
        feather(wearable, f"{side}Crest", zone, (sign * .22, .06, 1.06), (sign * .46, .88, .26), .200,
                (0, -.3, 1), None, "slate feather", arch=.09, depth=.045, vane=TORN_VANE)
        feather(wearable, f"{side}Nape", zone, (sign * .24, .46, .86), (sign * .16, .22, -.72), .200, (sign * .3, 1, .3), None,
                "raven shade", arch=.06, depth=.04, vane=TORN_VANE)
    feather(wearable, "MiddleNape", zone, (0, .50, .92), (0, .26, -.86), .210, (0, 1, .3), None, "slate feather", arch=.06,
            depth=.05, vane=TORN_VANE)
    feather(wearable, "MiddleCrest", zone, (0, .04, 1.14), (0, 1.04, .52), .215, (0, -.4, 1), None, "violet", arch=.10,
            depth=.055, vane=TORN_VANE)


def model(wearable):
    body(wearable)
    raven_skull(wearable)
    limbs(wearable)
    mantle(wearable)
    raven_hood(wearable)


if __name__ == "__main__":
    run_job(
        json.loads(Path(sys.argv[-1]).read_text()),
        donor="rogue",
        stem="raven_mantle",
        swatches=SWATCHES,
        budgets={"Torso": 2600, "Limbs": 3000, "Hood": 1300},
        helmet="Hood",
        names=("Raven_Mantle", "RavenMantleDisplay", "RavenHoodWorn", "RavenHoodDisplay"),
        model=model,
    )
