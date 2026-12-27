"""Author the Foxfire Robe and Hat: a coat marked like a fox, its tail woven across the back, and a hat with two folded ears."""

from pathlib import Path
import sys


sys.path.insert(0, str(Path(__file__).resolve().parents[2]))

from blender.robes import belt, capelet, cuffs, drawn, lathe_hat, run_robe, stroke, tones, woven_coat
from costumes.astral_vestments.source import garments, undertunic


SWATCHES = tones((0, 6, .45, .85), (3, 0, .55, .99), (0, 7, .70, .98), **{
    "cream": (3, 0, .50, .99),
    "russet": (0, 4, .88, .995),
})
TAIL = ((.58, .20), (.46, .04), (.28, -.07), (.06, -.10), (-.14, -.05), (-.31, .07), (-.44, .30))
WIDTHS = (.03, .13, .21, .27, .28, .21, .01)


def fox_tail(angle, height, size):
    """A curled tail in russet with a cream tip."""
    return [("russet", drawn(stroke(TAIL, WIDTHS), angle, height, size)), ("cream", drawn(stroke(TAIL[4:], WIDTHS[4:]), angle, height, size))]


def markings(tall=.300, low=.235, points=14, opening=14):
    """The cream hem ends in points, as the white of a fox's legs does."""
    step = (360 - 2 * opening) / points
    edge = [(opening + step * i / 2, tall if i % 2 else low) for i in range(2 * points + 1)]
    return [(opening, 0), (360 - opening, 0), *edge[::-1]]


def eared_hat(wearable):
    lathe_hat(wearable, "FoxHat", "Hat", [
        (.790, .490), (.735, .690, lambda side: (0, -.02 if side % 3 else .03)), (.768, .700, lambda side: (0, -.02 if side % 3 else .03)),
        (.850, .575), (.852, .588), (.955, .565), (.958, .520), (1.130, .430, (0, .03)), (1.250, .300, (0, .09)),
        (1.300, .170, (.03, .19)), (1.260, .012, (.05, .34)),
    ], ["lining", "robe", "robe", "cream", "cream", "cream", "robe", "robe", "robe", "robe", "robe"])
    for sign, side in ((1, "Left"), (-1, "Right")):
        ear = [(sign * .18, -.09, 1.08), (sign * .55, -.03, .98), (sign * .60, -.06, 1.18), (sign * .56, -.10, 1.45), (sign * .33, -.12, 1.30)]
        middle = [sum(axis) / len(ear) for axis in zip(*ear)]
        inside = [tuple(p + (m - p) * .30 - (.015 if axis == 1 else 0) for axis, (p, m) in enumerate(zip(point, middle))) for point in ear]
        wearable.bands(side + "Ear", "Hat", [[(x, y + .10, z) for x, y, z in ear], ear, inside], ["robe", "robe", "cream"], crease=None)


def model(wearable):
    undertunic(wearable)
    woven_coat(wearable, [(.612, .362), (.500, .402), (.360, .468), (.230, .525), (.170, .545)], "robe",
               [("cream", markings()), *fox_tail(180, .385, .52)], "lining")
    belt(wearable, "leather", "brass")
    capelet(wearable, "cream", "cream", "lining", cut=lambda side: .05 * (side % 2), sides=16, spread=-.01)
    garments(wearable)
    cuffs(wearable, "robe", "cream", "cream", "lining", radius=.200)
    eared_hat(wearable)


if __name__ == "__main__":
    run_robe("foxfire_robe", "FoxfireRobe", "FoxfireHat", SWATCHES, model)
