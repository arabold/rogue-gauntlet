"""Author the Dread Plate, spiked and caped over the Gilded Full Plate's construction, on the shipped Knight bind."""

import json
from math import cos, pi, radians, sin
from pathlib import Path
import sys


sys.path.insert(0, str(Path(__file__).resolve().parents[2]))

from blender.wearable import outline, rigid, run_job
from core.cloth import Drape
from costumes.gilded_full_plate.source import SWATCHES, cuirass, greathelm, jewel, limbs, tassets


# The Gilded plate's regions in black iron with worn bright rims, over black and blood red.
SWATCHES = {
    **SWATCHES,
    "steel": (0, 0, .0, .85),
    "pale steel": (1, 2, .55, .95),
    "gunmetal": (0, 3, .0, .60),
    "gold": (0, 1, .0, .55),
    "gold edge": (2, 3, .30, .80),
    "horn": (0, 0, .0, 1),
    "navy": (0, 3, .20, .85),
    "blue": (0, 3, .05, .70),
    "shadow": (2, 3, .12, .30),  # the visor slit and vents burn red
    "blood": (2, 3, .45, .95),
    "dark blood": (2, 3, .82, .99),
}


def pauldrons(wearable):
    """Broad domes over a lower lame, ridged down the middle, each with one great spike sweeping up."""
    chest = [rigid("chest")]
    for sign, side in ((1, "Left"), (-1, "Right")):
        for tier, (x, width, depth, low, tall) in enumerate(((.740, .290, .345, 1.190, .390), (.815, .265, .300, 1.050, .230))):
            rings = []
            for spread, height, shift in ((.90, 0, 0), (1, .025, 0), (.985, .065, 0), (.90, tall * .50, -.020),
                                          (.62, tall * .84, -.050), (.22, tall, -.070)):
                rings.append([(sign * (x + a + shift), b + .03, low + height - a * .22)
                              for a, b in outline(width * spread, depth * spread, 10, .88)])
            wearable.bands(f"{side}DreadPauldron{tier}", "Limbs", rings,
                           ["gunmetal", "gold", "steel", "steel", "pale steel", "pale steel"], chest * len(rings), crease=30)
        wearable.horn(f"{side}PauldronSpike", "Limbs", [
            (sign * .82, .05, 1.37), (sign * .96, .05, 1.48), (sign * 1.08, .06, 1.62), (sign * 1.13, .08, 1.79),
            (sign * 1.09, .11, 1.95),
        ], [.165, .145, .105, .060, .008], ["gold", "horn", "horn", "horn", "horn"], "chest", sides=6, crease=30)
        wearable.horn(f"{side}PauldronBarb", "Limbs", [
            (sign * .98, .03, 1.14), (sign * 1.07, .03, 1.16), (sign * 1.18, .04, 1.26),
        ], [.085, .070, .008], ["gold", "horn", "horn"], "chest", sides=6, crease=30)


def torn_cape(wearable):
    """A wide cape falls from the shoulders to the heels, spreads as it falls and ends in long tatters. Below the
    shoulder blades it hangs on three chains of cloth bones, so it swings."""
    columns = 33
    tears = (0, .30, .55, .22, .02, .28, .12, .46, .74, .40, .10, .34, .60, .26, 0, .22, .48, .80, .46, .10, .36, .58, .20,
             .04, .30, .66, .38, .12, .44, .60, .30, .10, 0)
    lines = ((.440, 44, 1.215, .1, 0), (.530, 47, 1.00, .8, 0), (.620, 51, .70, 1.2, 0), (.720, 55, .40, 1.5, .10),
             (.810, 58, .10, 1.7, .46))
    skin = wearable.hang(Drape("cape", "chest", (142, 180, 218), [(height, radius) for radius, _, height, _, _ in lines[1:]]))
    rows = []
    for radius, half, height, fold, tear in lines:
        row = []
        for index in range(columns):
            angle = radians(180 - half + 2 * half * index / (columns - 1))
            reach = radius + .034 * fold * cos(index * pi / 2)
            row.append((reach * sin(angle), -reach * cos(angle), height + tear * tears[index]))
        rows.append(row)
    folds = [["blood" if index % 4 in (0, 3) else "dark blood" for index in range(columns - 1)]] * 4
    wearable.lined_cloth("TornCape", rows, folds, skin, "dark blood", thickness=.05)


def gorget(wearable):
    """A low steel collar closes the neck between helmet and cape."""
    wearable.trunk("Gorget", [(1.170, .345, .335, .01), (1.215, .400, .390, .02), (1.330, .370, .365, .02), (1.345, .300, .300, .02)],
                   ["gunmetal", "steel", "gold", "gunmetal"], [rigid("chest")] * 4)


def horned_helm(wearable):
    """The greathelm grows two great horns, a spike over the brow and an armored comb that breaks up its dome."""
    zone = "Greathelm"
    wearable.trunk("CrownBand", [
        (.770, .500, .490, .008), (.795, .555, .545, .008), (.885, .530, .520, .010), (.905, .440, .430, .012),
    ], ["gunmetal", "steel", "gold", "gunmetal"], None, zone)
    # Overlapping comb plates run from brow to nape; each starts proud of the one before it.
    arc = [(-.47, .87), (-.30, 1.04), (-.02, 1.12), (.28, 1.04), (.46, .84), (.53, .60)]
    for index, ((y0, z0), (y1, z1)) in enumerate(zip(arc, arc[1:])):
        length = ((y1 - y0) ** 2 + (z1 - z0) ** 2) ** .5
        ny, nz = -(z1 - z0) / length, (y1 - y0) / length
        rings = []
        for y, z, wide, rise in ((y0, z0, .150, .105), (y1 + (y1 - y0) * .10, z1 + (z1 - z0) * .10, .120, .045)):
            rings.append([(x, y + ny * up, z + nz * up) for x, up in
                          ((-wide, -.09), (wide, -.09), (wide, rise * .45), (0, rise), (-wide, rise * .45))])
        wearable.bands(f"CombPlate{index}", zone, rings, [["steel", "gold", "pale steel", "pale steel", "gold"], "gold"], crease=None)
    for sign, side in ((1, "Left"), (-1, "Right")):
        wearable.horn(side + "GreatHorn", zone, [
            (sign * .40, -.04, .86), (sign * .64, -.05, .92), (sign * .86, -.03, 1.08), (sign * .95, .06, 1.33), (sign * .84, .16, 1.64),
        ], [.190, .175, .145, .095, .008], ["gold", "horn", "horn", "horn", "horn"], sides=7, crease=None)
        wearable.horn(side + "BackSpike", zone, [
            (sign * .30, .36, .86), (sign * .42, .54, .95), (sign * .46, .70, 1.14),
        ], [.110, .090, .008], ["gold", "horn", "horn"], sides=6, crease=None)
    wearable.horn("BrowSpike", zone, [(0, -.46, .80), (0, -.62, .92), (0, -.66, 1.12), (0, -.58, 1.36)],
                  [.125, .115, .075, .008], ["gold", "horn", "horn", "horn"], sides=6, crease=None)


def keel(wearable):
    """The breastplate rises to a sharp ridge with angled plates and a blood-red stone."""
    wearable.relief("KeelPlate", "Torso", [
        (0, -.352, 1.190), (.105, -.345, 1.120), (.118, -.375, .985), (0, -.410, .800), (-.118, -.375, .985),
        (-.105, -.345, 1.120),
    ], "pale steel", "chest", "gold", inset=.20, wall=.075)
    jewel(wearable, "BloodStone", "Torso", 0, -.418, 1.030, .050, .078, "gold edge", "chest")


def model(wearable):
    cuirass(wearable)
    tassets(wearable)
    keel(wearable)
    gorget(wearable)
    torn_cape(wearable)
    limbs(wearable)
    pauldrons(wearable)
    greathelm(wearable)
    horned_helm(wearable)


if __name__ == "__main__":
    run_job(
        json.loads(Path(sys.argv[-1]).read_text()),
        donor="knight",
        stem="dread_plate",
        swatches=SWATCHES,
        budgets={"Torso": 2300, "Limbs": 3500, "Greathelm": 1500},
        helmet="Greathelm",
        names=("Dread_Plate", "DreadPlateDisplay", "DreadHelmWorn", "DreadHelmDisplay"),
        model=model,
    )
