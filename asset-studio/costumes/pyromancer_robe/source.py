"""Author the Pyromancer Robe and Hat: a crimson coat with flames woven up from its charcoal hem."""

from pathlib import Path
import sys


sys.path.insert(0, str(Path(__file__).resolve().parents[2]))

from blender.robes import belt, border, capelet, cuffs, lathe_hat, run_robe, tones, woven_coat
from costumes.astral_vestments.source import garments, undertunic


SWATCHES = tones((2, 3, .90, .995), (0, 0, .55, .99), (0, 0, .60, .99), **{
    "cape": (2, 3, .84, .99),
    "flame": (0, 6, .05, .30),
    "flame heart": (2, 4, .25, .60),
})
# One lick of the woven fire, from left to right in shares of its width and height.
FLAME = ((0, .16), (.08, .40), (.13, .30), (.20, .60), (.27, .44), (.36, .72), (.46, 1), (.50, .78), (.47, .60), (.56, .42),
         (.65, .66), (.71, .84), (.76, .56), (.73, .42), (.82, .28), (.90, .50), (.94, .34), (1, .16))
HEART = ((.03, 0), (.12, .20), (.19, .08), (.28, .28), (.41, .60), (.45, .46), (.53, .18), (.64, .44), (.71, .16), (.86, .22), (.95, 0))
HEM = .225


def woven_flames(opening=14, licks=5, tall=.34):
    """Fire around the hem, highest behind."""
    art, width = [], (360 - 2 * opening) / licks
    for color, line in (("flame", FLAME), ("flame heart", HEART)):
        for lick in range(licks):
            height = tall * (1 if lick == licks // 2 else .82 if lick % 2 else .66)
            left = opening + lick * width
            points = [(left + x * width, HEM + y * height) for x, y in line]
            art.append((color, [(points[-1][0], HEM - .02), (points[0][0], HEM - .02), *points]))
    return art


def pointed_hat(wearable):
    def brim(side):
        """The brim droops unevenly and has one nick."""
        return (-.075, .015) if side == 8 else (.02, -.035) if side % 4 == 1 else (0, 0)

    lathe_hat(wearable, "PointedHat", "Hat", [
        (.790, .490), (.725, .735, brim), (.758, .745, brim), (.850, .575), (.852, .582), (.874, .584),
        (.935, .570, lambda side: (0, .045 if side % 2 else -.030)), (1.010, .545), (1.012, .505),
        (1.200, .400, (0, .015)), (1.380, .285, (.03, .03)), (1.530, .185, (.10, .06)), (1.590, .105, (.24, .11)),
        (1.560, .015, (.40, .17)),
    ], ["trim", "robe", "robe", "trim", "flame heart", "flame", "trim", "trim", "robe", "robe", "robe", "robe", "robe", "robe"])


def model(wearable):
    undertunic(wearable)
    woven_coat(wearable, [(.612, .362), (.500, .405), (.360, .480), (HEM, .545), (.165, .565)], "robe",
               [*woven_flames(), ("trim", border(HEM))], "trim")
    belt(wearable, "leather", "brass")
    capelet(wearable, "cape", "trim", "trim", hood=True)
    garments(wearable)
    cuffs(wearable, "robe", "flame", "trim", "trim")
    pointed_hat(wearable)


if __name__ == "__main__":
    run_robe("pyromancer_robe", "PyromancerRobe", "PyromancerHat", SWATCHES, model)
