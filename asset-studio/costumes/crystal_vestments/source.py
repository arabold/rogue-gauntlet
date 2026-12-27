"""Author the Crystal Vestments, a belled robe and deep hood that ice-blue crystals break out of, on the shipped Mage bind."""

import json
from math import cos, pi, radians, sin
from pathlib import Path
import sys

from mathutils import Vector


sys.path.insert(0, str(Path(__file__).resolve().parents[2]))

from blender.wearable import rigid, run_job
from core.cloth import Drape
from costumes.astral_vestments.source import SKIRT_CHAINS, SWATCHES, garments, sash_and_clasp, undertunic
from costumes.nightweave_armor.source import cowl


# The Astral cut in midnight blue and frost, with crystal in three tones of the pack's ice blue.
SWATCHES = {
    **SWATCHES,
    "indigo": (3, 2, .70, .95),
    "mauve": (1, 5, .35, .95),
    "plum lining": (3, 2, .90, .99),
    "brass": (1, 0, .20, .95),
    "brass rim": (1, 0, .05, .70),
    "antique brass": (1, 2, .30, .90),
    "robe": (3, 2, .74, .97),
    "frost": (1, 0, .15, .95),
    "ice": (2, 6, .02, .50),
    "bright ice": (1, 5, 0, .30),
    "deep ice": (2, 6, .45, .92),
    # The hood is the Nightweave's cowl in plum with a frosted rim.
    "slate": (1, 0, .30, .98),
    "graphite": (1, 3, .90, .99),
    "charcoal": (1, 3, .76, .99),
    "black cloth": (3, 2, .93, .99),
}


def crystal(wearable, name, zone, root, reach, radius, bone="chest"):
    """A six-sided prism that widens to its shoulder and ends in a point. Each facet keeps its own tone."""
    root, reach = Vector(root), Vector(reach)
    facets = ["ice", "bright ice", "ice", "deep ice", "ice", "deep ice"]
    wearable.horn(name, zone, [root, root + reach * .62, root + reach], [radius * .68, radius, .008],
                  [facets, facets[1:] + facets[:1], "ice"], bone, sides=6, crease=None)


def belled_robe(wearable):
    """The skirt flares into a bell whose frosted hem is cut in facets. Returns the skin of its swinging cloth."""
    columns = 41
    skirt = wearable.hang(Drape("skirt", "hips", SKIRT_CHAINS, [(.530, .400), (.345, .525), (.165, .635)], closed=True))
    rows = []
    for height, radius, depth, facet in ((.612, .350, .352, 0), (.500, .420, .410, .3), (.345, .535, .515, .7),
                                         (.225, .625, .600, 1), (.165, .645, .620, 1)):
        row = []
        for index in range(columns):
            angle = 2 * pi * index / (columns - 1)
            ridge = 1 + .035 * facet * (1 if index % 4 == 0 else -1 if index % 4 == 2 else 0)
            point = .045 * facet * (-1 if index % 4 == 0 else 1 if index % 4 == 2 else 0)
            row.append((radius * ridge * sin(angle), -depth * ridge * cos(angle), height + point))
        rows.append(row)
    wearable.lined_cloth("BelledRobe", rows, ["robe", "robe", "robe", "frost"], skirt, "plum lining", thickness=.045)
    return skirt


def panel(wearable, name, stations, skin, border=.055):
    """A flat stole with a frosted border and a point at the hem: `stations` are (height, half width, depth) from the
    top, and the sign of the depth picks front or back."""
    rows = []
    for index, (height, half, depth) in enumerate(stations):
        point = .11 if index == len(stations) - 1 else 0
        across = [-half, -half + border, 0, half - border, half]
        turned = across if depth < 0 else across[::-1]
        rows.append([(x, depth * (1 - .22 * (x / half) ** 2 * (half / .4)), height - point * (1 - abs(x) / half)) for x in turned])
    # The last row repeats the hem a border's width higher, so the frost runs round the point.
    hem = [(x, y, z + border * 1.3) for x, y, z in rows[-1]]
    rows.insert(-1, hem)
    cloth = [["frost", "indigo", "indigo", "frost"]] * (len(rows) - 2) + [["frost"] * 4]
    wearable.lined_cloth(name, rows, cloth, skin, "plum lining", thickness=.06)


def crystal_mantle(wearable, skirt):
    """A yoke of frosted cloth carries a stole down the back and one crystal growth on each shoulder, the right one the
    greater, so the suit is lopsided from every side."""
    chest = rigid("chest")
    wearable.trunk("FoldedScarf", [
        (1.050, .400, .350, 0), (1.090, .425, .385, .012), (1.180, .385, .365, .012), (1.235, .290, .290, .006),
        (1.262, .235, .240, 0),
    ], ["brass rim", "frost", "robe", "frost", "brass rim"], [chest] * 5)
    waist = [("spine", .5), ("chest", .5)]
    panel(wearable, "BackStole", [(1.200, .250, .375), (.900, .290, .455), (.600, .330, .545), (.330, .370, .665)],
          lambda point: chest if point[2] > .85 else waist if point[2] > .56 else skirt(point))
    panel(wearable, "FrontStole", [(.545, .150, -.415), (.400, .165, -.520), (.270, .180, -.640)],
          skirt, border=.045)
    # (root, reach, radius); few big prisms of clearly different sizes, all leaning out and back.
    for label, sign, growth in (
        ("Right", -1, (((.40, .08, 1.17), (.80, .46, .62), .190), ((.42, -.12, 1.15), (.56, -.10, .30), .130),
                       ((.34, .26, 1.13), (.40, .62, .10), .125))),
        ("Left", 1, (((.42, .04, 1.16), (.62, .30, .34), .150), ((.36, .24, 1.13), (.34, .50, .06), .105))),
    ):
        for index, (root, reach, radius) in enumerate(growth):
            crystal(wearable, f"{label}ShoulderCrystal{index}", "Limbs", (sign * root[0], *root[1:]),
                    (sign * reach[0], *reach[1:]), radius)


def ice_brow(wearable):
    """A faceted sheet of ice grips the front of the hood and rises in uneven points; its middle point dips between the
    eyes."""
    angles = [radians(a) for a in (-72, -46, -22, 0, 22, 46, 72)]
    # (radius, heights): the lower rim, the ridge that stands proud, and the broken upper rim.
    rows = [(.605, (.640, .740, .760, .640, .760, .740, .640)), (.690, (.720, .800, .850, .800, .850, .800, .720)),
            (.600, (.840, 1.060, .930, 1.300, .930, 1.000, .840)), (.500, (.830, .940, .920, 1.120, .920, .920, .830))]
    outer = [(radius * .94 * sin(a), -radius * 1.02 * cos(a) + .015, z) for radius, heights in rows for a, z in zip(angles, heights)]
    inner = [(x * .80, y * .80, z - .03) for x, y, z in outer]
    width, count = len(angles), len(outer)
    tones = (("ice", "bright ice", "ice", "bright ice", "deep ice", "ice"), ("bright ice", "ice", "bright ice", "ice", "bright ice", "deep ice"),
             ("deep ice",) * 6)
    faces, slots = [], []
    for row in range(len(rows) - 1):
        for column in range(width - 1):
            a = row * width + column
            b, c, d = a + 1, a + width + 1, a + width
            for face in (((a, b, c), (a, c, d)) if column % 2 else ((a, b, d), (b, c, d))):
                faces += [face, tuple(i + count for i in reversed(face))]
                slots += [tones[row][column], "deep ice"]
    rim = [*range(width), *(r * width + width - 1 for r in range(1, len(rows))), *range(count - 2, count - width - 1, -1),
           *(r * width for r in range(len(rows) - 2, 0, -1))]
    for start, end in zip(rim, rim[1:] + rim[:1]):
        faces.append((start, end, end + count, start + count))
        slots.append("ice")
    wearable.mesh("IceBrow", "Hood", outer + inner, faces, slots)


def ice_hood(wearable):
    """A deep plum hood with six shards breaking out of its crown and all sweeping back like one frozen wave, the
    greatest beside its middle."""
    cowl(wearable)
    ice_brow(wearable)
    for index, (root, reach, radius) in enumerate((
        ((-.08, -.06, .94), (-.26, 1.10, .84), .275), ((.18, .06, .94), (.16, .64, .30), .165),
        ((-.36, .08, .82), (-.30, .60, .12), .150), ((.41, .10, .74), (.20, .46, -.06), .125),
        ((-.45, .12, .56), (-.22, .42, -.06), .110), ((.06, .32, .84), (.06, .60, .00), .175),
    )):
        crystal(wearable, f"HoodShard{index}", "Hood", root, reach, radius, None)


def model(wearable):
    undertunic(wearable)
    skirt = belled_robe(wearable)
    sash_and_clasp(wearable)
    crystal_mantle(wearable, skirt)
    garments(wearable)
    ice_hood(wearable)


if __name__ == "__main__":
    run_job(
        json.loads(Path(sys.argv[-1]).read_text()),
        donor="mage",
        stem="crystal_vestments",
        swatches=SWATCHES,
        budgets={"Torso": 2200, "Limbs": 2300, "Hood": 1000},
        helmet="Hood",
        names=("Crystal_Vestments", "CrystalVestmentsDisplay", "IceHoodWorn", "IceHoodDisplay"),
        model=model,
    )
