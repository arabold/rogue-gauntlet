"""KayKit-style polearms: long thick shafts with wrapped hand positions, socketed bevelled heads and a
feather tuft under the head.

Built from the shared weapon construction in `items.forge` and the blade shapes in `items.blades`.
The origin is the lower hand; heads sit at the top of +Y, and axe bits point to -X.
"""

import numpy as np
import manifold3d as mf
from core import kit
from prefabs.details import hilts
from items.forge import Haft, Blade, collar, gem, loft, plate, pyramid, tube, dispatch
from items.blades import straight, curved
from items.solid import Assembly

SHAFT = [(0, -.66, .062), (0, -.62, .082), (0, .40, .079), (0, 1.40, .076), (0, 1.44, .06)]


def polearm_shaft(a):
    """The shared shaft: rope-wrapped at both hand positions, a spiked iron butt cap."""
    haft = Haft(a, SHAFT)
    for lo, hi in ((-.12, .12), (.36, .60)):
        haft.wraps(lo, hi)
    haft.knob(hilts.spiked_cap)
    return haft


def spear():
    """Tier-two spear: a long ridged leaf head on an iron socket over a feather tuft."""
    a = Assembly()
    haft = polearm_shaft(a)
    a.add(collar((0, 1.48, 0), (0, 1, 0), .095, .18, 'iron'))
    haft.fit(hilts.feather_tuft, 1.38)
    head = straight(a, [(1.52, .06), (1.70, .13), (1.92, .105)], (0, 2.22), .075, .07, .016)
    head.chip(.2, .03, .045, .2)
    head.finish()
    return a.build()


def halberd():
    """Tier-three halberd: a crescent axe bit, a ridged top spike and a rear beak on a long socket."""
    a = Assembly()
    haft = polearm_shaft(a)
    a.add(collar((0, 1.50, 0), (0, 1, 0), .10, .40, 'iron'))
    haft.fit(hilts.feather_tuft, 1.28)
    edge = [(-.38, 1.74), (-.47, 1.66), (-.50, 1.50), (-.47, 1.34), (-.38, 1.26)]
    bit = Blade(a, [(0, 1.62), (-.20, 1.60), *edge, (-.20, 1.38), (0, 1.36)], edge, .10, .10, taper=(.06, -.08))
    bit.chip(.66, .035, .05, .2)
    bit.finish()
    straight(a, [(1.64, .055), (1.86, .05)], (0, 2.10), .07, .06, .016).finish()
    beak = [(.30, 1.44), (.16, 1.42), (0, 1.40), (0, 1.58), (.16, 1.54)]
    Blade(a, beak, beak[3:] + beak[:1], .08, .05).finish()
    return a.build()


def war_scythe():
    """Tier-three war scythe: a curved single-edged blade socketed upright, its edge facing -X."""
    a = Assembly()
    haft = polearm_shaft(a)
    a.add(collar((0, 1.46, 0), (0, 1, 0), .098, .22, 'iron'))
    for z in (-.09, .09):
        a.add(pyramid((0, 1.46, z*1.1), (0, 0, np.sign(z)), .045, .03, 'iron'))
    haft.fit(hilts.feather_tuft, 1.34)
    blade = curved(a, [(1.50, 0, .07), (1.78, .02, .085), (2.04, .07, .08), (2.26, .15, .06)], (.27, 2.42),
                   .075, .06, .016)
    blade.chip(.45, .035, .05, .2)
    blade.finish()
    return a.build()


def wraith_scythe():
    """The Cathedral Wraith's hooked scythe with two grips fitted to its bone mitts."""
    a = Assembly()
    haft = Haft(a, [
        (.022, -.29, .026), (.014, -.262, .036), (0, -.169, .035),
        (0, -.105, .015), (0, .105, .015), (0, .160, .034),
        (0, .199, .013), (0, .442, .013), (0, .550, .017),
        (.004, .63, .024), (.032, .74, .041), (.058, .88, .046), (.062, 1.09, .040),
    ], 'ebony')
    haft.wraps(-.095, .095, 'leather', swell=.002)
    haft.wraps(.208, .435, 'leather', swell=.001)
    haft.band(-.17, .052, 'brass', proud=.008)
    haft.band(.153, .046, 'brass', proud=.008)
    haft.knob(hilts.flared_knob, slot='brass')
    a.add(collar((.054, 1.00, 0), (0, 1, 0), .082, .21, 'brass'))

    # Cross sections follow the hook from the socket to the tip. Keep the concave bevel continuous.
    stations = [
        (.062, .882, 1.108, .053), (-.115, .868, 1.228, .053),
        (-.343, .913, 1.247, .050), (-.552, .918, 1.179, .046),
        (-.735, .867, 1.057, .035), (-.865, .770, .912, .024),
        (-.945, .667, .759, .014), (-.976, .611, .620, .0035),
    ]
    rings = []
    for x, edge, spine, depth in stations:
        bevel = edge + (spine - edge) * .36
        edge_depth = min(.008, depth * .42)
        rings.append([
            (x, edge, -edge_depth), (x, bevel, -depth), (x, spine, -depth),
            (x, spine, depth), (x, bevel, depth), (x, edge, edge_depth),
        ])
    blade = loft(rings, 'steel')
    for index in range((len(rings) - 1) * 12):
        if (index // 2) % 6 in (0, 4, 5):
            blade.slots[index] = 'edge'
    a.add(blade)
    return a.build()


def bolt(a, points, radii, slot='lightning'):
    """A zig-zag lightning bolt: faceted diamonds at each XY corner, hulled pairwise into chunky segments that taper
    to a point."""
    axes = np.vstack([np.eye(3), -np.eye(3)])
    joints = [np.array([*p, 0]) + axes*r for p, r in zip(points, radii)]
    for lo, hi in zip(joints[:-1], joints[1:]):
        a.add(kit.hull(np.vstack([lo, hi]), slot))


# Lightning prongs as (XY corners, radii); the side prongs rise from the crossbar's upturned ends.
BOLTS = [([(0, 1.56), (.11, 1.84), (-.08, 1.88), (.09, 2.14), (-.05, 2.18), (.02, 2.50)], [.085, .08, .08, .07, .06, 0]),
         ([(-.36, 1.72), (-.27, 1.92), (-.44, 1.96), (-.34, 2.16), (-.39, 2.36)], [.075, .07, .07, .058, 0]),
         ([(.37, 1.72), (.46, 1.90), (.31, 1.95), (.40, 2.14), (.36, 2.34)], [.075, .07, .07, .058, 0])]


def storm_trident():
    """Tier-five storm trident: three glowing zig-zag lightning prongs on an upturned gold crossbar and socket."""
    a = Assembly()
    haft = polearm_shaft(a)
    a.add(collar((0, 1.50, 0), (0, 1, 0), .10, .24, 'gold'))
    haft.fit(hilts.feather_tuft, 1.34)
    a.add(tube([(-.365, 1.78, 0), (-.33, 1.66, 0), (-.18, 1.59, 0), (0, 1.57, 0), (.18, 1.59, 0), (.33, 1.66, 0),
                (.37, 1.78, 0)], [.055, .066, .072, .078, .072, .066, .055], 'gold'))
    for points, radii in BOLTS:
        bolt(a, points, radii)
    return a.build()



def moon_glaive():
    """Glaive with a great silver crescent moon standing open to one side, its horns nearly closing round a pale stone.
    The moon is as deep as a fist and the stone bulges past it, so neither thins to a line edge-on."""
    a = Assembly()
    haft = Haft(a, SHAFT, 'ebony')
    for lo, hi in ((-.12, .12), (.36, .60)):
        haft.wraps(lo, hi)
    haft.knob(hilts.flared_knob, slot='silver')
    a.add(collar((0, 1.44, 0), (0, 1, 0), .11, .26, 'silver'))
    # Two circles make the moon: the inner one sits off center toward the opening, so the horns taper to points.
    center, turn = np.array([-.06, 2.02]), np.radians(28)
    t = np.linspace(np.radians(32), np.radians(328), 13) + turn
    outer = center + np.column_stack([np.cos(t), np.sin(t)])*.62
    s = np.linspace(np.radians(318), np.radians(42), 11) + turn
    inner = center + np.array([np.cos(turn), np.sin(turn)])*.17 + np.column_stack([np.cos(s), np.sin(s)])*.44
    Blade(a, [*outer, *inner], outer, .20, .11, .03, 'silver', 'edge').finish()
    hold = center + np.array([np.cos(turn), np.sin(turn)])*.02
    a.add(tube([(*(center - np.array([np.cos(turn), np.sin(turn)])*.36), 0), (*hold, 0)], [.06, .05], 'silver'))
    a.add(mf.Manifold.sphere(.19, 10).translate((*hold, 0)), 'moonstone')
    return a.build()


def coral_trident():
    """Trident grown from red coral: three crooked prongs with side twigs reaching out in depth, studded with pearls."""
    a = Assembly()
    haft = Haft(a, SHAFT, 'ebony')
    for lo, hi in ((-.12, .12), (.36, .60)):
        haft.wraps(lo, hi)
    haft.knob(hilts.flared_knob, slot='coral')
    limbs = (([(0, 1.18, 0), (.02, 1.45, .02), (-.05, 1.75, -.03), (.04, 2.05, .03), (-.02, 2.42, 0)], (.12, .125, .10, .08, .02)),
             ([(0, 1.42, 0), (-.24, 1.56, .10), (-.44, 1.78, .06), (-.40, 2.02, .14), (-.50, 2.28, .10)], (.11, .10, .085, .07, .02)),
             ([(0, 1.48, 0), (.24, 1.60, -.10), (.42, 1.80, -.16), (.52, 2.04, -.08), (.44, 2.28, -.14)], (.11, .10, .085, .07, .02)),
             ([(0, 1.55, 0), (.04, 1.72, .22), (-.03, 1.88, .38), (.03, 2.06, .40)], (.09, .08, .06, .02)),
             ([(0, 1.62, 0), (-.05, 1.78, -.22), (.03, 1.96, -.36), (-.03, 2.14, -.36)], (.09, .08, .06, .02)),
             ([(-.43, 1.76, .06), (-.62, 1.88, .02), (-.72, 2.04, .05)], (.07, .06, .02)),
             ([(.43, 1.82, -.15), (.62, 1.88, -.12), (.74, 2.02, -.15)], (.07, .06, .02)),
             ([(0, 1.30, 0), (.18, 1.36, .10), (.27, 1.48, .15)], (.08, .06, .02)))
    for points, radii in limbs:
        a.add(tube(points, radii, 'coral', 7))
    for center in ((-.26, 1.58, .19), (.26, 1.62, -.19), (.02, 1.46, .13), (.02, 1.70, -.13)):
        a.add(mf.Manifold.sphere(.062, 8).translate(center), 'pearl')
    return a.build()


def hunting_spear():
    """Tier-one hunting spear: a plain chipped leaf lashed into the split shaft with rope, no socket and no cap."""
    a = Assembly()
    haft = Haft(a, SHAFT, 'wood')
    haft.wraps(-.12, .12, 'leather', swell=.014)
    haft.knob(hilts.flared_knob, slot='wood')
    haft.wraps(1.20, 1.44)
    head = straight(a, [(1.34, .06), (1.58, .115)], (0, 1.94), .08, .06, .016, 'iron', 'steel')
    head.chip(.25, .035, .05, .2)
    head.chip(.72, .03, .045, -.2)
    head.finish()
    return a.build()


def winged_spear():
    """Tier-three winged spear: a long broad blade over two lugs that stop a charging boar, on a banded shaft."""
    a = Assembly()
    haft = polearm_shaft(a)
    haft.band(1.22, .07, 'leather')
    a.add(collar((0, 1.46, 0), (0, 1, 0), .10, .28, 'iron'))
    for m in (1, -1):
        plate(a, np.array([(.04, 1.40), (.04, 1.54), (.30, 1.66), (.36, 1.58), (.24, 1.44)])*(m, 1), .052, 'iron')
    head = straight(a, [(1.56, .075), (1.80, .165), (2.02, .135)], (0, 2.44), .085, .08, .016)
    head.chip(.3, .03, .045, .2)
    head.finish()
    return a.build()


def partisan():
    """Tier-four partisan: a tall ox-tongue blade rising from two flaring side wings, a gold socket and red tuft."""
    a = Assembly()
    haft = Haft(a, SHAFT, 'ebony')
    for lo, hi in ((-.12, .12), (.36, .60)):
        haft.wraps(lo, hi)
    haft.knob(hilts.spiked_cap)
    a.add(collar((0, 1.44, 0), (0, 1, 0), .105, .26, 'gold'))
    haft.fit(hilts.feather_tuft, 1.26)
    for m in (1, -1):
        wing = [(m*x, y) for x, y in ((.02, 1.52), (.20, 1.54), (.42, 1.86), (.20, 1.76), (.02, 1.78))]
        Blade(a, wing, wing[1:4], .08, .05).finish()
    straight(a, [(1.52, .11), (1.80, .13), (2.10, .10)], (0, 2.52), .085, .07, .016).finish()
    gem(a, (0, 1.44), .05, .10)
    return a.build()


def storm_fork():
    """Tier-four storm trident: steel side prongs hold one bolt of lightning between them."""
    a = Assembly()
    haft = polearm_shaft(a)
    a.add(collar((0, 1.48, 0), (0, 1, 0), .10, .24, 'iron'))
    haft.fit(hilts.feather_tuft, 1.32)
    for m in (1, -1):
        a.add(tube([(0, 1.54, 0), (m*.20, 1.58, 0), (m*.32, 1.74, 0), (m*.32, 2.02, 0), (m*.26, 2.32, 0)],
                   [.075, .072, .066, .055, .006], 'steel'))
    points, radii = BOLTS[0]
    bolt(a, [(x, 1.54+(y-1.56)*.80) for x, y in points], radii)
    return a.build()


KINDS = {'spear': spear, 'halberd': halberd, 'war_scythe': war_scythe, 'wraith_scythe': wraith_scythe,
         'storm_trident': storm_trident, 'moon_glaive': moon_glaive, 'coral_trident': coral_trident,
         'hunting_spear': hunting_spear, 'winged_spear': winged_spear, 'partisan': partisan,
         'storm_fork': storm_fork}
polearm = dispatch(KINDS, 'polearm')
