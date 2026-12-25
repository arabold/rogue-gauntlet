"""KayKit-style crossbows: a chunky wooden stock, a heavy prod with a thick string, a loaded bolt.

Built from the shared weapon construction in `items.forge`. Authored in the crossbow scenes' model frame:
+Y runs forward to the muzzle, +X is up and Z spans the prod; the scene turns it into the held pose.
The origin is the hand on the stock.
"""

import numpy as np

from core import kit
from items.forge import plate, tube, collar, gem, pyramid, dispatch
from items.solid import Assembly, box, ellipsoid


def arbalest():
    """Tier-five gilded siege arbalest: heavy steel prod with gold tips, front stirrup, windlass wheels, a bolt."""
    a = Assembly()
    plate(a, [(-.06, -.10), (.07, -.10), (.07, 1.06), (-.06, 1.06)], .07, 'wood', .02)
    plate(a, [(.06, -.06), (.03, -.42), (-.15, -.40), (-.06, -.02)], .065, 'wood', .02)
    plate(a, [(-.05, .04), (-.05, .20), (-.24, .12), (-.24, .00)], .055, 'wood', .018)
    for y0, y1 in ((.98, 1.12), (.40, .50)):
        plate(a, [(-.075, y0), (.085, y0), (.085, y1), (-.075, y1)], .085, 'gold', .015)
    gem(a, (.005, 1.05), .035, .085)
    a.add(box((.15, .14, .22), (0, .93, 0), .025), 'gold')
    for m in (1, -1):
        a.add(tube([(0, .97, 0), (0, .965, .26*m), (0, .90, .50*m), (0, .80, .68*m)], [.06, .052, .042, .032], 'steel'))
        a.add(box((.08, .08, .08), (0, .80, .685*m), .02), 'gold')
        a.add(collar((0, .02, .085*m), (0, 0, 1), .085, .035, 'gold'))
        a.add(pyramid((0, .02, .10*m), (0, 0, m), .05, .05, 'gold'))
    a.add(tube([(.02, .80, .66), (.075, .52, .02), (.075, .52, -.02), (.02, .80, -.66)], [.014]*4, 'string'))
    a.add(tube([(0, 1.08, -.07), (0, 1.27, -.10), (0, 1.35, 0), (0, 1.27, .10), (0, 1.08, .07)], [.026]*5, 'iron'))
    a.add(tube([(.085, .52, 0), (.085, 1.18, 0)], [.02, .02], 'birch'))
    a.add(pyramid((.085, 1.16, 0), (0, 1, 0), .05, .09, 'steel'))
    for turn in (0, 90, 180):
        vane = box((.07, .16, .022), (.035, .62, 0), .008)
        vane.verts = vane.verts @ kit.rotation([0, 1, 0], turn).T + (.085, 0, 0)
        a.add(vane, 'fletch')
    return a.build()


def vane(root, reach, width, half, slot):
    """One broad feather lying flat under the high camera: `reach` runs in the prod's plane, ridged along its middle."""
    root, reach = np.asarray(root, float), np.asarray(reach, float)
    side = np.cross((1, 0, 0), reach)
    side *= width/np.linalg.norm(side)
    points = [root + side*.35, root - side*.35, root + reach*.55 + side, root + reach*.55 - side, root + reach]
    return kit.hull([p + (x, 0, 0) for p in points[:4] for x in (-half*.3, half*.3)]
                    + [root + reach*.3 + (x, 0, 0) for x in (-half, half)] + [points[4]], slot)


def raven():
    """Tier-five raven crossbow: the prod is a pair of spread wings, a raven's skull looks out under the bolt."""
    a = Assembly()
    plate(a, [(-.06, -.10), (.07, -.10), (.07, 1.02), (-.06, 1.02)], .07, 'ebony', .02)
    plate(a, [(.06, -.06), (.03, -.42), (-.15, -.40), (-.06, -.02)], .065, 'ebony', .02)
    plate(a, [(-.05, .04), (-.05, .20), (-.24, .12), (-.24, .00)], .055, 'ebony', .018)
    plate(a, [(-.075, .40), (.085, .40), (.085, .50), (-.075, .50)], .085, 'silver', .015)
    a.add(box((.15, .16, .24), (0, .90, 0), .025), 'silver')
    for m in (1, -1):
        a.add(tube([(0, .92, 0), (.02, .97, .22*m), (.05, .96, .46*m), (.06, .88, .66*m)], [.058, .054, .044, .028], 'ebony'))
        # Flight feathers fan back from the arm, the longest at the wing tip.
        for z, reach, width, slot in ((.17, (.00, -.36, .09), .075, 'obsidian_edge'), (.30, (.02, -.44, .20), .085, 'obsidian'),
                                      (.43, (.04, -.46, .34), .090, 'feather'), (.55, (.06, -.36, .50), .090, 'obsidian'),
                                      (.62, (.08, -.14, .60), .085, 'obsidian_edge')):
            a.add(vane((.03 + z*.04, .93, z*m), (reach[0], reach[1], reach[2]*m), width, .030, slot))
    a.add(tube([(.06, .86, .64), (.085, .52, .02), (.085, .52, -.02), (.06, .86, -.64)], [.014]*4, 'string'))
    skull = a.label(ellipsoid((-.03, 1.12, 0), (.115, .17, .125), 12), 'bone')
    for m in (1, -1):
        skull = skull - a.label(ellipsoid((.02, 1.17, .115*m), (.045, .05, .05), 8), 'obsidian')
    a.parts.append(skull)
    a.add(tube([(-.03, 1.20, 0), (-.03, 1.36, 0), (-.06, 1.50, 0), (-.13, 1.58, 0)], [.085, .066, .042, .006], 'iron', 8))
    a.add(tube([(.105, .52, 0), (.105, 1.16, 0)], [.02, .02], 'birch'))
    a.add(pyramid((.105, 1.14, 0), (0, 1, 0), .05, .10, 'silver'))
    return a.build()


KINDS = {'arbalest': arbalest, 'raven': raven}
ranged = dispatch(KINDS, 'ranged')
