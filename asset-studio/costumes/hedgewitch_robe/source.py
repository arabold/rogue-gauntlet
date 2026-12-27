"""Author the Hedgewitch Robe and Hat: torn homespun under a ragged double shawl, a bedroll and a battered hat."""

from pathlib import Path
import sys


sys.path.insert(0, str(Path(__file__).resolve().parents[2]))

from blender.robes import belt, capelet, carried, cuffs, drawn, lathe_hat, run_robe, tones, woven_coat
from costumes.astral_vestments.source import garments, undertunic


SWATCHES = tones((0, 7, .25, .88), (0, 0, .30, .95), (0, 3, .10, .60), (0, 7, .85, .995), **{
    "charcoal": (0, 0, .30, .95),
    "ash": (0, 0, .00, .60),
    "rust": (0, 4, .55, .95),
    "patch": (0, 5, .35, .90),
    "herb": (3, 4, .88, .998),
    "brass": (0, 0, .30, .90),
    "bone": (3, 0, .60, .98),
    "iron": (0, 1, .20, .80),
})
PATCH = ((-.5, -.42), (.46, -.5), (.5, .40), (-.40, .5))
# How far the hem and the shawls are torn up from point to point.
HEM = (0, .055, .010, .100, .030, 0, .070, .015, .045, .120, .020)
RAGS = (0, .075, .020, .110, .015, .055, 0, .090, .035)


def battered_hat(wearable):
    """A wide brim that sags and is torn at one side, and a crown that has caved in."""
    def brim(side):
        return ((.02, .03), (.05, -.05), (.01, -.09), (-.01, .00), (.04, .05), (-.02, .02), (.07, -.07), (-.19, .02), (.05, -.08),
                (.02, .01), (.05, .04), (.00, -.03))[side]

    def dent(side):
        return (-.05, -.03) if side in (4, 5) else (.02, 0) if side in (9, 10) else (0, 0)

    lathe_hat(wearable, "BatteredHat", "Hat", [
        (.785, .490), (.725, .820, brim), (.760, .832, brim), (.840, .570), (.842, .592), (.940, .572), (.943, .530),
        (1.100, .450, dent), (1.240, .320, (.03, .07)), (1.330, .205, (.08, .19)), (1.330, .130, (.14, .33)),
        (1.230, .012, (.22, .54)),
    ], ["lining", "robe", "robe", "rust", "rust", "rust", "robe", "robe", "robe", "robe", "robe", "robe"])


def herbs(wearable):
    """A tied bunch of drying herbs and a bag at the back of the belt."""
    for x, y, low in ((-.455, .150, .300), (-.420, .235, .270), (-.350, .290, .310)):
        wearable.horn("Herb", "Torso", [(-.390, .200, .600), ((x - .390) / 2, (y + .200) / 2, .500), (x, y, .400), (x * 1.08, y * 1.08, low)],
                      [.030, .038, .068, .012], ["patch", "herb", "herb", "herb"], "hips", sides=5)
    rings = [[(.400 + x, y + .150, z) for x, y in ((r, 0), (r * .5, -r), (-r * .5, -r), (-r, 0), (-r * .5, r), (r * .5, r))]
             for z, r in ((.360, .050), (.390, .110), (.480, .120), (.560, .065), (.605, .085))]
    wearable.bands("Bag", "Torso", rings, ["leather", "leather", "leather", "rust", "rust"], [[("hips", 1)]] * 5)


def model(wearable):
    undertunic(wearable)
    woven_coat(wearable, [(.612, .362), (.500, .402), (.360, .465), (.225, .515), (.165, .535)], "robe", [
        ("patch", drawn(PATCH, 206, .400, .15, 8)), ("rust", drawn(PATCH, 150, .345, .17, -9)),
        ("patch", drawn(PATCH, 318, .400, .15, 6))], "lining", columns=33, fray=HEM)
    belt(wearable, "leather", "iron")
    herbs(wearable)
    carried(wearable, "Bedroll", (-.370, .490, .745), (.370, .490, .745), .115, "patch", "rust", "chest")
    capelet(wearable, "charcoal", "charcoal", "lining", cut=lambda side: RAGS[side % 9], sides=28, name="LowerShawl", drop=.085, spread=.035)
    capelet(wearable, "ash", "ash", "lining", cut=lambda side: RAGS[(side * 2 + 3) % 9] * .8, sides=28, name="UpperShawl", drop=-.050, spread=-.004)
    garments(wearable)
    cuffs(wearable, "robe", "robe", "trim", "lining", radius=.175)
    battered_hat(wearable)


if __name__ == "__main__":
    run_robe("hedgewitch_robe", "HedgewitchRobe", "HedgewitchHat", SWATCHES, model)
