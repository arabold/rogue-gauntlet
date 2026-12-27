"""Author the Sporecaller Robe and Hat: green cloth, two scalloped capes like shelf fungus and a soft toadstool hat."""

from pathlib import Path
import sys


sys.path.insert(0, str(Path(__file__).resolve().parents[2]))

from blender.robes import belt, border, capelet, cuffs, disc, drawn, flat_drawn, run_robe, stroke, tones, woven_coat, woven_dome
from costumes.astral_vestments.source import garments, undertunic


SWATCHES = tones((0, 7, .60, .99), (1, 1, .60, .99), (0, 7, .70, .98), (0, 7, .45, .90), **{
    "tan": (1, 1, .60, .99),
    "cream": (3, 0, .55, .99),
    "cap": (0, 4, .20, .85),
})
CAP = ((-.5, -.02), (-.44, .20), (-.26, .38), (0, .46), (.26, .38), (.44, .20), (.5, -.02), (.22, .03), (-.22, .03))


def toadstool(angle, foot, size):
    stem = stroke(((.02, 0), (-.02, .45), (0, .80)), (.30, .20, .22))
    return [("cream", drawn(stem, angle, foot, size)), ("cap", drawn(CAP, angle, foot + .72 * size, size * 1.05)),
            *(("cream", drawn(disc(7), angle + x * size * 118, foot + y * size, size * .15)) for x, y in ((-.22, .92), (.06, 1.03), (.28, .86)))]


def toadstool_hat(wearable):
    spots = [(0, .02, .20), (.30, .16, .17), (-.24, .30, .19), (.10, .45, .16), (-.42, -.02, .15), (.46, -.20, .17), (-.20, -.34, .19),
             (.17, -.44, .15), (-.46, -.36, .13), (.42, .42, .14), (-.52, .30, .13)]
    woven_dome(wearable, "ToadstoolHat", "Hat", [(.735, .720), (.700, .830), (.580, .990), (.400, 1.130), (.200, 1.210), (0, 1.230)],
               "cap", [("cream", flat_drawn(disc(), x, y, size)) for x, y, size in spots], "cream",
               droop=lambda angle: .07 * (angle % 90 > 40) + .03 * (angle > 180))


def model(wearable):
    undertunic(wearable)
    woven_coat(wearable, [(.612, .362), (.500, .402), (.360, .465), (.225, .515), (.175, .530)], "robe",
               [*toadstool(180, .235, .30), *toadstool(100, .235, .20), *toadstool(260, .235, .20), ("trim", border(.228, width=4))], "lining")
    belt(wearable, "leather", "brass")
    scallop = lambda side: (0, .055, .065, .055)[side % 4]
    capelet(wearable, "tan", "tan", "lining", cut=scallop, sides=24, name="LowerFungus", drop=.075, spread=.045)
    capelet(wearable, "cream", "cream", "lining", cut=lambda side: scallop(side + 2), sides=24, name="UpperFungus", drop=-.065, spread=-.006)
    garments(wearable)
    cuffs(wearable, "robe", "robe", "tan", "lining", radius=.190)
    toadstool_hat(wearable)


if __name__ == "__main__":
    run_robe("sporecaller_robe", "SporecallerRobe", "SporecallerHat", SWATCHES, model)
