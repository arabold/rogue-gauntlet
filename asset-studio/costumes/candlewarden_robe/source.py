"""Author the Candlewarden Robe and Cap: plum cloth under an ivory cape that drips like wax, with flames along the hem."""

from pathlib import Path
import sys


sys.path.insert(0, str(Path(__file__).resolve().parents[2]))

from blender.robes import belt, border, capelet, cuffs, drawn, lathe_hat, run_robe, tones, woven_coat
from costumes.astral_vestments.source import garments, undertunic


SWATCHES = tones((1, 4, .95, .998), (3, 0, .60, .99), (0, 7, .75, .99), **{
    "plum": (1, 4, .88, .995),
    "ivory": (3, 0, .50, .99),
    "ochre": (2, 5, .70, .99),
    "light": (2, 5, .15, .45),
})
FLAME = ((0, -.5), (.24, -.36), (.30, -.10), (.16, .16), (.05, .5), (-.12, .20), (-.28, -.06), (-.24, -.36))
DRIPS = (0, 0, .11, .11, 0, 0, .06, .06, 0, 0, .16, .16)


def small_flames():
    art = []
    for index in range(9):
        angle, size = 36 + 36 * index, .20 if index % 2 else .155
        art += [("ochre", drawn(FLAME, angle, .245 + size / 2, size)), ("light", drawn(FLAME, angle, .245 + size * .36, size * .5))]
    return art


def waxen_cap(wearable):
    """A round cap with wax running over its band."""
    drip = lambda side: (0, -DRIPS[side % 12] * .8)
    lathe_hat(wearable, "WaxenCap", "Hat", [
        (.640, .500), (.622, .545), (.810, .580, drip), (.812, .600, drip), (.900, .625), (.935, .600), (.940, .575), (1.030, .590),
        (1.130, .500), (1.200, .270), (1.215, .012),
    ], ["lining", "robe", "ivory", "ivory", "ivory", "ivory", "plum", "plum", "plum", "plum", "plum"], sides=24)


def model(wearable):
    undertunic(wearable)
    woven_coat(wearable, [(.612, .362), (.500, .402), (.360, .468), (.225, .525), (.175, .540)], "robe",
               [*small_flames(), ("ochre", border(.215, width=3))], "lining")
    belt(wearable, "leather", "brass")
    capelet(wearable, "ivory", "ivory", "lining", cut=lambda side: DRIPS[side % 12], sides=24)
    garments(wearable)
    cuffs(wearable, "robe", "robe", "ivory", "lining", radius=.190)
    waxen_cap(wearable)


if __name__ == "__main__":
    run_robe("candlewarden_robe", "CandlewardenRobe", "CandlewardenCap", SWATCHES, model)
