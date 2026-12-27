"""Author the Runescribe Robe and Hood: slate wool under a heavy mantle, a worn parchment stole with runes, a tome and scrolls."""

from pathlib import Path
import sys


sys.path.insert(0, str(Path(__file__).resolve().parents[2]))

from blender.robes import belt, border, capelet, carried, cuffs, deep_hood, flat_drawn, rune, run_robe, stole, tones, woven_coat
from costumes.astral_vestments.source import garments, undertunic


SWATCHES = tones((0, 0, .00, .75), (3, 0, .60, .98), (0, 3, .10, .60), (0, 7, .70, .98), **{
    "charcoal": (0, 0, .35, .97),
    "slate": (0, 1, .45, .98),
    "parchment": (3, 0, .50, .95),
    "oxblood": (0, 4, .70, .98),
})
HEM = (0, .020, .005, .045, .010, .030, 0, .060, .015)


def signs(x, *placed):
    return [("charcoal", flat_drawn(line, x, height, size)) for sign, height, size in placed for line in rune(sign)]


def tome(wearable):
    """A thick book hung from the belt behind the left hip, its spine down."""
    def box(name, half, deep, low, high, color, middle=0):
        # Turned to face away from the body and leaning on the skirt.
        rings = [[(.766 * (.500 + d) - .643 * a, .643 * (.500 + d) + .766 * a, z - d * .35)
                  for a, d in ((-half, middle - deep), (half, middle - deep), (half, middle + deep), (-half, middle + deep))]
                 for z in (low, high)]
        wearable.bands(name, "Torso", rings, [color, color], [[("hips", 1)]] * 2, crease=None)

    box("Pages", .130, .046, .325, .575, "parchment")
    box("FrontCover", .148, .014, .305, .595, "oxblood", .058)
    box("BackCover", .148, .014, .305, .595, "oxblood", -.058)
    box("BookStrap", .034, .078, .300, .640, "leather")


def model(wearable):
    undertunic(wearable)
    skirt = woven_coat(wearable, [(.612, .362), (.500, .402), (.360, .465), (.225, .515), (.165, .535)], "robe",
                       [("charcoal", border(.225, width=5))], "lining", columns=27, fray=HEM)
    belt(wearable, "leather", "brass")
    tome(wearable)
    carried(wearable, "LongScroll", (-.470, .120, .330), (-.400, .130, .720), .062, "parchment", "oxblood", "hips", (.5,))
    carried(wearable, "ShortScroll", (-.420, .275, .370), (-.350, .265, .690), .055, "parchment", "charcoal", "hips", (.5,))
    capelet(wearable, "charcoal", "charcoal", "lining", cut=lambda side: (0, .030, .008, .045, .015)[side % 5], sides=20, name="LowerMantle", drop=.085, spread=.040)
    capelet(wearable, "slate", "parchment", "lining", sides=20, name="UpperMantle", drop=-.040, spread=.004)
    stole(wearable, "BackStole", 0, .150, [(1.215, .345), (1.110, .435), (.980, .475), (.880, .480), (.640, .450), (.500, .465), (.360, .530), (.265, .580)],
          "parchment", signs(0, (0, .760, .21), (2, .440, .22)), "charcoal", skirt, behind=True)
    garments(wearable)
    cuffs(wearable, "robe", "robe", "parchment", "lining", radius=.195)
    deep_hood(wearable, "DeepHood", "robe", "parchment", "lining")


if __name__ == "__main__":
    run_robe("runescribe_robe", "RunescribeRobe", "RunescribeHood", SWATCHES, model)
