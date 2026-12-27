"""Author the Astral Robe and Hat: midnight blue with a gold border, wide violet-lined sleeves and a moon among stars."""

from pathlib import Path
import sys


sys.path.insert(0, str(Path(__file__).resolve().parents[2]))

from blender.robes import MOON, belt, border, capelet, cuffs, drawn, lathe_hat, run_robe, star, tones, woven_coat
from costumes.astral_vestments.source import garments, undertunic


SWATCHES = tones((3, 2, .84, .97), (3, 1, .10, .50), (1, 3, .40, .80), (0, 0, .55, .99), **{
    "gold": (3, 1, .05, .45),
    "hat": (3, 2, .78, .95),
})


def night_sky():
    """A moon low on the back with stars around the coat."""
    art = [("gold", drawn(MOON, 180, .400, .25, 20))]
    for angle, height, size in ((212, .475, .115), (216, .335, .085), (146, .470, .085), (120, .370, .14), (244, .400, .14), (82, .455, .09),
                                (278, .455, .09), (52, .360, .13), (308, .360, .13)):
        art.append(("gold", drawn(star(), angle, height, size)))
    return art


def tall_hat(wearable):
    lathe_hat(wearable, "AstralHat", "Hat", [
        (.790, .490), (.745, .665), (.750, .690), (.782, .690), (.850, .575), (.852, .592), (.945, .574), (.948, .525),
        (1.200, .400, (0, .01)), (1.450, .275, (.01, .04)), (1.680, .165, (.04, .10)), (1.860, .080, (.10, .20)), (1.960, .010, (.19, .31)),
    ], ["lining", "gold", "gold", "hat", "gold", "gold", "gold", "hat", "hat", "hat", "hat", "hat", "hat"])


def model(wearable):
    undertunic(wearable)
    woven_coat(wearable, [(.612, .362), (.500, .408), (.360, .482), (.205, .550), (.155, .570)], "robe",
               [*night_sky(), ("gold", border(.205, width=4))], "lining")
    belt(wearable, "leather", "brass")
    capelet(wearable, "hat", "gold", "gold")
    garments(wearable)
    cuffs(wearable, "robe", "robe", "gold", "lining", radius=.235)
    tall_hat(wearable)


if __name__ == "__main__":
    run_robe("astral_robe", "AstralRobe", "AstralHat", SWATCHES, model)
