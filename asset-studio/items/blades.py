"""KayKit-style swords and daggers: thick bevelled blades with angular points, chunky guards and
pommels, short banded grips, and edge chips that scale inversely with tier.

Built from the shared weapon construction in `items.forge`. Blades point up +Y from a guard
just above the grip; the origin is the hand grip.
"""

import numpy as np
from core import kit
from items.forge import Haft, Blade, groove, loft, plate, disc, ring, gem, pyramid, tube, dispatch
from items.solid import Assembly


def grip(a, lo, hi, radius, slot='leather'):
    """A straight eight-sided grip with chamfered ends, overlapping its pommel and guard."""
    return Haft(a, [(0, lo-.012, radius*.8), (0, lo, radius), (0, hi, radius*.96), (0, hi+.012, radius*.8)], slot)


def straight(a, stations, tip, thickness, bevel, edge_thickness=.014, slot='steel', edge_slot='edge'):
    """A double-edged blade: right-side (y, half width) stations from the guard up, mirrored, to `tip` (x, y).

    Both sides and the point form one convex cutting edge, so the bevels meet in a ridge at the point.
    """
    right = [(w, y) for y, w in stations]
    outline = [*right, tuple(tip), *[(-w, y) for w, y in right[::-1]]]
    return Blade(a, outline, outline, thickness, bevel, edge_thickness, slot, edge_slot)


def curved(a, stations, tip, thickness, bevel, edge_thickness=.014, slot='steel', edge_slot='edge'):
    """A single-edged blade bending toward +X: (y, center x, half width) stations from the guard up.

    The convex -X side and the point carry the cutting edge; the concave spine stays square.
    """
    spine = [(x+w, y) for y, x, w in stations]
    edge = [tuple(tip), *[(x-w, y) for y, x, w in stations[::-1]]]
    return Blade(a, [*spine, *edge], edge, thickness, bevel, edge_thickness, slot, edge_slot)


def bow(a, path, slot, radius=.026):
    """A chunky knuckle bow swept from the guard down to the pommel."""
    a.add(kit.sweep(path, kit.ring_profile(radius, radius*.85, 6), slot, up=(0, 0, 1)))


def knight():
    """Tier-three one-handed broadblade: plain steel, angled bar guard, round pommel, two chips."""
    a = Assembly()
    disc(a, (0, -.28), .09, .058, 'iron')
    g = grip(a, -.235, .19, .058)
    for y in (-.13, .07):
        g.band(y, .06, 'wrap', .014)
    plate(a, [(-.26, .26), (.26, .26), (.30, .21), (.26, .16), (-.26, .16), (-.30, .21)], .065, 'iron')
    blade = straight(a, [(.16, .135), (1.20, .125)], (0, 1.46), .075, .05)
    blade.chip(.22, .045, .07, .2)
    blade.chip(.84, .035, .055, -.2)
    blade.finish()
    return a.build()


def sunblade():
    """Tier-five gilded sword: flared steel blade, winged gold guard and pommel with gems, cream grip."""
    a = Assembly()
    disc(a, (0, -.28), .085, .058, 'gold')
    gem(a, (0, -.28), .04, .058)
    g = grip(a, -.235, .19, .058, 'cloth')
    for y in (-.17, .13):
        g.band(y, .045, 'gold', .014)
    plate(a, [(-.10, .28), (.10, .28), (.10, .15), (-.10, .15)], .066, 'gold')
    for m in (1, -1):
        plate(a, np.array([(.05, .16), (.05, .27), (.30, .38), (.25, .19)])*(m, 1), .056, 'gold')
    gem(a, (0, .215), .04, .066)
    blade = straight(a, [(.16, .12), (.72, .145), (1.18, .13)], (0, 1.47), .075, .05)
    blade.finish()
    plate(a, [(0, .22), (.075, .32), (0, .42), (-.075, .32)], .05, 'gold')
    return a.build()


def claymore():
    """Tier-two iron claymore: long broad blade, forward-angled quillons, heavy wear and a broken point."""
    a = Assembly()
    disc(a, (0, -.41), .10, .064, 'iron')
    g = grip(a, -.35, .25, .064)
    for y in (-.24, -.04, .14):
        g.band(y, .06, 'wrap', .016)
    plate(a, [(-.12, .31), (.12, .31), (.12, .20), (-.12, .20)], .068, 'iron')
    for m in (1, -1):
        plate(a, np.array([(.08, .20), (.08, .31), (.38, .47), (.44, .38)])*(m, 1), .06, 'iron')
    blade = straight(a, [(.22, .17), (1.62, .155)], (0, 1.96), .09, .065, .016)
    blade.chip(.16, .055, .08, .3)
    blade.chip(.38, .045, .065, -.2)
    blade.chip(.5, .07, .2)
    blade.chip(.80, .06, .08, .2)
    blade.finish()
    return a.build()


def winged():
    """Tier-five greatsword: long steel blade, gold wings swept up from the guard, gems, cream grip."""
    a = Assembly()
    disc(a, (0, -.41), .095, .064, 'gold')
    gem(a, (0, -.41), .045, .064)
    g = grip(a, -.35, .25, .064, 'cloth')
    for y in (-.25, -.05, .15):
        g.band(y, .045, 'gold', .014)
    plate(a, [(-.11, .33), (.11, .33), (.11, .18), (-.11, .18)], .07, 'gold')
    for m in (1, -1):
        plate(a, np.array([(.06, .19), (.06, .31), (.46, .62), (.40, .30)])*(m, 1), .058, 'gold')
    gem(a, (0, .255), .045, .07)
    blade = straight(a, [(.24, .16), (1.30, .155), (1.62, .13)], (0, 1.96), .09, .065, .016)
    blade.finish()
    return a.build()


def broadsword():
    """Tier-three steel two-hander: KayKit horned guard, banded grip, a couple of chips."""
    a = Assembly()
    disc(a, (0, -.31), .09, .062, 'iron')
    g = grip(a, -.255, .22, .062)
    for y in (-.13, .07):
        g.band(y, .06, 'wrap', .015)
    plate(a, [(-.11, .30), (.11, .30), (.11, .17), (-.11, .17)], .066, 'iron')
    for m in (1, -1):
        plate(a, np.array([(.06, .17), (.06, .28), (.27, .30), (.33, .42)])*(m, 1), .058, 'iron')
    blade = straight(a, [(.20, .15), (1.12, .14)], (0, 1.42), .08, .055)
    blade.chip(.30, .045, .065, .2)
    blade.chip(.70, .04, .055, -.2)
    blade.finish()
    return a.build()


def greatsword():
    """Tier-four steel greatsword: tapering blade, an S-curved crossguard with one quillon up and one down, one nick."""
    a = Assembly()
    disc(a, (0, -.45), .10, .064, 'iron')
    g = grip(a, -.385, .22, .064)
    for y in (-.28, -.08, .12):
        g.band(y, .06, 'wrap', .015)
    plate(a, [(-.10, .31), (.10, .31), (.10, .19), (-.10, .19)], .07, 'iron')
    a.add(kit.sweep([(-.40, .44, 0), (-.33, .35, 0), (-.20, .28, 0), (0, .25, 0), (.20, .22, 0), (.33, .15, 0),
                     (.40, .06, 0)], kit.ring_profile(1, 1.15, 6), 'iron', up=(0, 0, 1),
                    scale=[.022, .04, .052, .058, .052, .04, .022]))
    blade = straight(a, [(.24, .16), (1.40, .12), (1.80, .09)], (0, 2.0), .085, .06, .016)
    blade.chip(.66, .03, .05, .2)
    blade.finish()
    return a.build()


def rapier():
    """Tier-two rapier: narrow ridged thrusting blade, round shell, chunky brass knuckle bow, one nick."""
    a = Assembly()
    disc(a, (0, -.26), .075, .055, 'brass')
    g = grip(a, -.21, .17, .055)
    for y in (-.11, .06):
        g.band(y, .05, 'wrap', .012)
    plate(a, [(-.17, .225), (.17, .225), (.20, .19), (.17, .155), (-.17, .155), (-.20, .19)], .06, 'brass')
    disc(a, (0, .23), .09, .03, 'brass', .01)
    bow(a, [(.17, .18, 0), (.21, .08, 0), (.20, -.08, 0), (.13, -.20, 0), (.03, -.26, 0)], 'brass')
    blade = straight(a, [(.18, .05), (1.20, .04)], (0, 1.50), .068, .06, .012)
    blade.chip(.3, .022, .035, .2)
    blade.finish()
    return a.build()


def saber():
    """Tier-two curved saber: single edge on the convex side, brass guard and knuckle bow, two chips."""
    a = Assembly()
    disc(a, (0, -.25), .072, .055, 'brass')
    g = grip(a, -.21, .155, .055)
    for y in (-.10, .05):
        g.band(y, .05, 'wrap', .012)
    plate(a, [(-.15, .215), (.12, .215), (.15, .18), (.12, .145), (-.15, .145), (-.18, .18)], .06, 'brass')
    bow(a, [(-.14, .16, 0), (-.19, .06, 0), (-.19, -.10, 0), (-.12, -.22, 0), (-.03, -.25, 0)], 'brass')
    blade = curved(a, [(.17, 0, .065), (.45, .01, .07), (.75, .04, .068), (1.05, .10, .06), (1.30, .18, .045)],
                   (.29, 1.48), .065, .04)
    blade.chip(.35, .04, .06, .2)
    blade.chip(.70, .035, .05, -.2)
    blade.finish()
    return a.build()


def dirk():
    """Tier-three heavy hunting dirk: broad leaf blade, block guard, wooden grip, one chip."""
    a = Assembly()
    disc(a, (0, -.22), .08, .056, 'iron')
    g = grip(a, -.175, .11, .056, 'wood')
    g.band(-.03, .05, 'wrap', .013)
    plate(a, [(-.15, .155), (.15, .155), (.18, .12), (.15, .085), (-.15, .085), (-.18, .12)], .062, 'iron')
    blade = straight(a, [(.11, .085), (.45, .11), (.75, .085)], (0, .99), .07, .045)
    blade.chip(.30, .035, .055, .2)
    blade.finish()
    return a.build()


def fang():
    """Tier-five obsidian fang: curved black glass blade, small winged gold guard, a violet gem."""
    a = Assembly()
    disc(a, (0, -.22), .078, .056, 'gold')
    gem(a, (0, -.22), .032, .056)
    g = grip(a, -.175, .11, .056)
    g.band(-.03, .05, 'gold', .012)
    plate(a, [(-.07, .17), (.07, .17), (.07, .07), (-.07, .07)], .062, 'gold')
    for m in (1, -1):
        plate(a, np.array([(.04, .08), (.04, .16), (.20, .24), (.17, .09)])*(m, 1), .046, 'gold')
    gem(a, (0, .12), .032, .062)
    blade = curved(a, [(.12, 0, .085), (.40, .015, .08), (.68, .05, .062), (.88, .10, .038)], (.17, 1.0),
                   .07, .045, .014, 'obsidian', 'obsidian_edge')
    blade.finish()
    return a.build()


def serpentine(stations, slot, edge_slot):
    """A double-edged blade lofted along a wave: (center x, y, half width, half thickness) stations from the guard up."""
    rings = [[(x + w, y, 0.0), (x + w*.42, y, t), (x - w*.42, y, t),
              (x - w, y, 0.0), (x - w*.42, y, -t), (x + w*.42, y, -t)] for x, y, w, t in stations]
    v, f = kit._loft(rings)
    v, f = kit._cap_loops(v, f, [list(range(6)), list(range(len(v) - 6, len(v)))])
    slots = np.array([slot if np.min(np.abs(v[tri, 2])) > 1e-4 else edge_slot for tri in f], dtype=object)
    return kit.Piece(v, f, slots)


def wavy():
    """Succubus wavy kris dagger: lofted serpentine diamond blade, gold winged guard, burgundy grip, amber gem."""
    a = Assembly()
    disc(a, (0, -.22), .078, .054, 'gold')
    a.add(pyramid((0, -.25, 0), (0, -1, 0), .055, .075, 'gold'))
    gem(a, (0, -.22), .030, .056)
    g = grip(a, -.175, .10, .054, 'leather')
    for y in (-.10, .02):
        g.band(y, .042, 'gold', .012)
    plate(a, [(-.075, .165), (.075, .165), (.075, .075), (-.075, .075)], .062, 'gold')
    for m in (1, -1):
        plate(a, np.array([(.045, .085), (.045, .155), (.22, .25), (.18, .10)])*(m, 1), .046, 'gold')
    gem(a, (0, .12), .032, .062)
    stations = [
        (0.0,    0.12, 0.088, 0.036),
        (0.048,  0.22, 0.084, 0.035),
        (0.062,  0.32, 0.078, 0.034),
        (0.010,  0.42, 0.072, 0.032),
        (-0.056, 0.52, 0.066, 0.030),
        (-0.052, 0.62, 0.058, 0.028),
        (0.015,  0.72, 0.050, 0.025),
        (0.048,  0.82, 0.040, 0.021),
        (0.018,  0.91, 0.026, 0.014),
        (0.0,    0.99, 0.006, 0.005),
    ]
    a.add(serpentine(stations, 'obsidian', 'obsidian_edge'))
    return a.build()


def short():
    """Tier-one short dagger: plain steel blade, small block guard, wooden grip, two chips."""
    a = Assembly()
    disc(a, (0, -.21), .07, .054, 'iron')
    g = grip(a, -.175, .08, .054, 'wood')
    g.band(-.05, .045, 'wrap', .012)
    plate(a, [(-.11, .125), (.11, .125), (.14, .09), (.11, .055), (-.11, .055), (-.14, .09)], .06, 'iron')
    blade = straight(a, [(.09, .07), (.48, .06)], (0, .69), .065, .04)
    blade.chip(.25, .035, .05, .2)
    blade.chip(.80, .03, .045, -.2)
    blade.finish()
    return a.build()


def practice():
    """Tier-one wooden practice greatsword: blunt pale-wood blade, wooden guard and pommel, dents from drills."""
    a = Assembly()
    disc(a, (0, -.41), .09, .062, 'wood')
    g = grip(a, -.36, .23, .062)
    for y in (-.25, -.05, .13):
        g.band(y, .06, 'wrap', .015)
    plate(a, [(-.24, .29), (.24, .29), (.27, .235), (.24, .18), (-.24, .18), (-.27, .235)], .07, 'wood')
    blade = straight(a, [(.21, .12), (1.36, .115)], (0, 1.66), .075, .035, .04, 'birch', 'birch')
    blade.chip(.20, .04, .07, .3)
    blade.chip(.62, .035, .06, -.3)
    blade.chip(.85, .045, .08, .2)
    blade.finish()
    return a.build()


def crescent():
    """Tier-three crescent longblade: long ridged blade, a guard drooping toward the hands, ring pommel."""
    a = Assembly()
    ring(a, (0, -.47), .095, .045, .062, 'iron')
    g = grip(a, -.40, .24, .062)
    g.wraps(-.36, .18)
    a.add(kit.sweep([(-.33, .05, 0), (-.27, .16, 0), (-.15, .245, 0), (0, .27, 0), (.15, .245, 0), (.27, .16, 0),
                     (.33, .05, 0)], kit.ring_profile(1, 1.1, 6), 'iron', up=(0, 0, 1),
                    scale=[.02, .046, .06, .066, .06, .046, .02]))
    plate(a, [(-.075, .31), (.075, .31), (.075, .21), (-.075, .21)], .068, 'iron')
    blade = straight(a, [(.24, .10), (1.30, .09), (1.70, .068)], (0, 2.04), .08, .12, .016)
    blade.chip(.25, .04, .06, .2)
    blade.chip(.72, .035, .05, -.2)
    blade.finish()
    return a.build()


def curved_great():
    """Tier-four curved greatblade: long single-edged blade, round guard, long wrapped grip, one nick."""
    a = Assembly()
    g = grip(a, -.42, .19, .062, 'cloth')
    g.wraps(-.36, .10, swell=.016)
    g.band(-.42, .05, 'iron', .016)
    g.band(.21, .04, 'iron', .085)
    plate(a, [(-.075, .30), (.075, .30), (.075, .21), (-.075, .21)], .068, 'iron')
    blade = curved(a, [(.22, 0, .075), (.70, .015, .075), (1.20, .05, .07), (1.60, .10, .062), (1.90, .16, .05)],
                   (.25, 2.08), .075, .05, .016)
    blade.chip(.55, .025, .04, .2)
    blade.finish()
    return a.build()


def flame():
    """Tier-five flame sword: a broad dark blade, molten down its carved fuller, on a gold hilt with flame-curled wings and a
    ruby. The fire round it is the game's."""
    a = Assembly()
    disc(a, (0, -.28), .085, .058, 'gold')
    gem(a, (0, -.28), .04, .058)
    g = grip(a, -.235, .19, .058)
    for y in (-.17, .13):
        g.band(y, .045, 'gold', .014)
    plate(a, [(-.10, .28), (.10, .28), (.10, .15), (-.10, .15)], .066, 'gold')
    for m in (1, -1):
        plate(a, np.array([(.05, .16), (.05, .27), (.20, .42), (.27, .33), (.21, .18)])*(m, 1), .056, 'gold')
    gem(a, (0, .215), .04, .066)
    blade = straight(a, [(.24, .115), (.62, .13), (1.12, .155)], (0, 1.52), .085, .055, .014, 'obsidian', 'obsidian_edge')
    for start, end in (((0, .36), (0, 1.22)), ((0, .56), (.065, .68)), ((0, .74), (-.065, .86)), ((0, .92), (.07, 1.04))):
        for face in (.0425, -.0425):
            blade.shape = blade.shape - a.label(groove(start, end, face, .038, .036), 'flame')
    blade.finish()
    return a.build()


# Ice shards on the frost blade as (base, direction, size, length): up and out from both edges and faces.
SHARDS = [((-.13, .40, 0), (-1, 1.4, 0), .075, .20), ((.13, .55, 0), (1, 1.1, 0), .08, .22),
          ((-.12, .74, 0), (-1, 1.6, 0), .06, .15), ((.12, 1.00, 0), (1, 1.8, 0), .05, .12),
          ((.04, .48, .05), (.4, 1, 1), .07, .16), ((-.05, .66, .05), (-.3, 1, 1), .06, .13),
          ((-.03, .44, -.05), (-.4, 1, -1), .07, .16), ((.05, .70, -.05), (.3, 1, -1), .06, .13)]


def frost():
    """Tier-four frost blade: a steel blade crusted in ice from the guard up, shards jutting up and out of the crust,
    an iron guard and knuckle bow over a rope grip."""
    a = Assembly()
    disc(a, (0, -.27), .08, .056, 'iron')
    g = grip(a, -.22, .17, .056)
    g.wraps(-.18, .13, swell=.016)
    plate(a, [(-.17, .225), (.17, .225), (.20, .19), (.17, .155), (-.17, .155), (-.20, .19)], .062, 'iron')
    bow(a, [(.17, .18, 0), (.21, .08, 0), (.20, -.08, 0), (.13, -.20, 0), (.03, -.27, 0)], 'iron')
    blade = straight(a, [(.18, .13), (1.15, .12)], (0, 1.44), .075, .05)
    blade.chip(.80, .03, .045, -.2)
    blade.finish()
    for outline in ([(-.155, .21), (.155, .21), (.15, .50), (.02, .60), (-.15, .52)],
                    [(-.16, .40), (-.04, .50), (-.09, .90), (-.16, .80)], [(.16, .45), (.04, .55), (.08, .76), (.16, .70)],
                    [(.16, .64), (.06, .80), (.11, 1.10), (.155, 1.02)], [(-.07, .48), (.06, .50), (0, .74)]):
        plate(a, outline, .05, 'ice', .014)
    for base, direction, size, length in SHARDS:
        a.add(pyramid(base, direction, size, length, 'ice'))
    return a.build()


def hellfire():
    """The horned demon's executioner blade: a black slab broadening to a clipped point, molten cracks carved into
    both faces, three hooks swept up its spine and a guard of two curling horns. Its fire is the game's."""
    a = Assembly()
    disc(a, (0, -.45), .10, .075, 'iron')
    a.add(pyramid((0, -.52, 0), (0, -1, 0), .10, .16, 'iron'))
    gem(a, (0, -.45), .05, .075, 'flame_core')
    g = grip(a, -.38, .24, .068, 'leather')
    for y in (-.26, -.06, .13):
        g.band(y, .055, 'iron', .016)
    a.add(kit.hull([(x, y, z) for y, x, z in ((.16, .13, .08), (.24, .19, .115), (.33, .19, .115), (.40, .13, .08))
                    for x in (-x, x) for z in (-z, z)], 'iron'))
    for side in (1, -1):
        a.add(kit.sweep([(side*x, y, 0) for x, y in ((.10, .27), (.30, .25), (.45, .33), (.50, .49), (.44, .64))],
                        kit.ring_profile(1, 1, 7), 'horn', up=(0, 0, 1), scale=[.088, .082, .066, .042, .006]))
        gem(a, (0, .285), .058, .113, 'flame_core')
    blade = curved(a, [(.34, 0, .155), (.80, -.015, .195), (1.26, -.03, .232), (1.66, -.03, .25)], (.20, 2.20), .11, .085,
                   .016, 'obsidian', 'obsidian_edge')
    blade.chip(.44, .05, .09, .2)
    blade.chip(.71, .035, .06, -.2)
    crack = [(.02, .40), (-.05, .60), (.05, .78), (-.03, 1.00), (.06, 1.20), (-.02, 1.42), (.07, 1.62), (.09, 1.84)]
    strokes = [*zip(crack, crack[1:]), ((.05, .78), (.13, .92)), ((-.03, 1.00), (-.12, 1.14)), ((.06, 1.20), (.15, 1.33)),
               ((-.02, 1.42), (-.13, 1.58))]
    for start, end in strokes:
        for face in (.055, -.055):
            blade.shape = blade.shape - a.label(groove(start, end, face, .040, .044), 'flame')
    blade.finish()
    for y, reach in ((.52, .20), (.94, .19), (1.36, .17)):
        plate(a, [(.12, y), (.12, y+.25), (.215, y+.25), (.215+reach, y+.42), (.215+reach*.62, y+.14), (.19, y)], .042,
              'obsidian', .012)
    return a.build()


def obsidian():
    """Greatsword of knapped black glass: three flaring sections stacked like arrowheads give both edges the same big
    steps, round a violet seam, over a guard of hooked black iron."""
    a = Assembly()
    disc(a, (0, -.43), .105, .068, 'iron')
    g = grip(a, -.37, .24, .066, 'leather')
    for y in (-.24, -.04, .14):
        g.band(y, .055, 'wrap', .016)
    a.add(kit.hull([(x, y, z) for x in (-.15, .15) for y in (.17, .35) for z in (-.12, .12)], 'iron'), 'iron')
    for side in (1, -1):
        a.add(kit.sweep([(side*.08, .27, 0), (side*.26, .28, 0), (side*.40, .20, 0), (side*.45, .04, 0)], kit.ring_profile(1, 1.1, 6),
                        'iron', up=(0, 0, 1), scale=[.085, .080, .062, .008]))
    straight(a, [(1.24, .13), (1.62, .225)], (0, 2.10), .13, .10, .02, 'obsidian', 'obsidian_edge').finish()
    straight(a, [(.74, .14), (1.16, .245)], (0, 1.52), .15, .10, .02, 'obsidian', 'obsidian_edge').finish()
    straight(a, [(.26, .15), (.68, .265)], (0, 1.04), .17, .10, .02, 'obsidian', 'obsidian_edge').finish()
    for side in (1, -1):
        a.add(kit.hull([(-.03, .36, side*.05), (.03, .36, side*.05), (.045, .95, side*.05), (-.045, .95, side*.05),
                        (0, 1.60, side*.05), (0, .36, side*.10), (0, .95, side*.105)], 'seam'))
    return a.build()


def gladius():
    """Tier-one shortsword: a stubby broad blade with a long point, a wooden block guard and ball pommel."""
    a = Assembly()
    disc(a, (0, -.25), .085, .062, 'wood')
    g = grip(a, -.20, .15, .055, 'wood')
    for y in (-.12, .06):
        g.band(y, .05, 'wrap', .013)
    plate(a, [(-.15, .21), (.15, .21), (.17, .175), (.15, .13), (-.15, .13), (-.17, .175)], .068, 'wood')
    blade = straight(a, [(.17, .115), (.48, .095), (.84, .125)], (0, 1.16), .08, .055)
    blade.chip(.20, .035, .05, .2)
    blade.chip(.76, .035, .055, -.2)
    blade.finish()
    return a.build()


def officer_saber():
    """Tier-four saber: a broad steel blade flaring before its point, a gold shell and knuckle bow, a dark grip."""
    a = Assembly()
    disc(a, (0, -.25), .078, .058, 'gold')
    gem(a, (0, -.25), .034, .058)
    g = grip(a, -.21, .155, .057, 'ebony')
    for y in (-.14, -.02, .10):
        g.band(y, .03, 'gold', .010)
    disc(a, (0, .19), .15, .045, 'gold')
    bow(a, [(-.14, .18, 0), (-.22, .08, 0), (-.22, -.10, 0), (-.13, -.23, 0), (-.03, -.26, 0)], 'gold', .032)
    blade = curved(a, [(.22, 0, .075), (.50, .005, .08), (.80, .03, .09), (1.08, .08, .105), (1.24, .12, .10)],
                   (.31, 1.54), .07, .05)
    blade.chip(.60, .025, .04, .2)
    blade.finish()
    return a.build()


def war_blade():
    """Tier-four curved greatblade: the long single edge widening to a clipped point, a gold guard, a dark red grip."""
    a = Assembly()
    disc(a, (0, -.47), .085, .062, 'gold')
    g = grip(a, -.42, .19, .062, 'leather')
    for y in np.linspace(-.34, .10, 5):
        g.band(y, .035, 'ebony', .012)
    plate(a, [(-.17, .30), (.13, .30), (.17, .255), (.13, .20), (-.17, .20), (-.22, .25)], .075, 'gold')
    blade = curved(a, [(.26, 0, .085), (.76, .01, .092), (1.26, .04, .105), (1.66, .09, .12)], (.27, 2.12), .08, .06, .016)
    blade.chip(.45, .025, .04, .2)
    blade.finish()
    return a.build()


def silver_stiletto():
    """Tier-four stiletto: a needle of a blade ridged down its whole width, silver quillons swept up, a dark grip."""
    a = Assembly()
    a.add(pyramid((0, -.21, 0), (0, -1, 0), .10, .12, 'silver'))
    disc(a, (0, -.20), .068, .055, 'silver')
    g = grip(a, -.17, .10, .054, 'ebony')
    for y in (-.10, .03):
        g.band(y, .035, 'silver', .012)
    plate(a, [(-.07, .175), (.07, .175), (.07, .085), (-.07, .085)], .064, 'silver')
    for m in (1, -1):
        plate(a, np.array([(.04, .09), (.04, .16), (.17, .27), (.21, .24), (.15, .11)])*(m, 1), .044, 'silver')
    gem(a, (0, .13), .032, .064, 'emerald')
    straight(a, [(.14, .062), (.50, .05)], (0, 1.08), .072, .05, .012).finish()
    return a.build()


def royal_dirk():
    """Tier-five dirk: the broad leaf blade in a horned gold guard, a bone grip and a ruby pommel."""
    a = Assembly()
    disc(a, (0, -.22), .085, .058, 'gold')
    gem(a, (0, -.22), .038, .058)
    g = grip(a, -.175, .11, .057, 'bone')
    for y in (-.11, .04):
        g.band(y, .035, 'gold', .012)
    a.add(kit.sweep([(-.23, .28, 0), (-.18, .16, 0), (0, .12, 0), (.18, .16, 0), (.23, .28, 0)], kit.ring_profile(1, 1.1, 6), 'gold',
                    up=(0, 0, 1), scale=[.010, .044, .066, .044, .010]))
    gem(a, (0, .12), .036, .070)
    straight(a, [(.13, .09), (.52, .135), (.78, .095)], (0, 1.08), .075, .055).finish()
    return a.build()


def falchion():
    """Tier-three falchion: a heavy single edge that widens to a clipped point, a guard with one quillon turned down."""
    a = Assembly()
    disc(a, (0, -.27), .088, .058, 'iron')
    g = grip(a, -.225, .17, .057)
    g.wraps(-.18, .12, 'leather', swell=.012)
    a.add(kit.sweep([(.24, .30, 0), (.18, .22, 0), (0, .20, 0), (-.18, .19, 0), (-.25, .09, 0)], kit.ring_profile(1, 1.2, 6), 'iron',
                    up=(0, 0, 1), scale=[.028, .046, .060, .046, .024]))
    blade = curved(a, [(.18, 0, .085), (.60, -.01, .105), (1.00, -.02, .145), (1.18, -.02, .155)], (.12, 1.48), .085, .07)
    blade.chip(.40, .04, .06, .2)
    blade.chip(.72, .035, .05, -.2)
    blade.finish()
    return a.build()


def flamberge():
    """Tier-four flamberge: a long waved steel blade above parrying hooks, a broad drooping guard, a long wrapped grip."""
    a = Assembly()
    disc(a, (0, -.46), .10, .064, 'iron')
    g = grip(a, -.40, .23, .063)
    g.wraps(-.36, .16)
    a.add(kit.sweep([(-.38, .17, 0), (-.30, .26, 0), (-.15, .27, 0), (0, .27, 0), (.15, .27, 0), (.30, .26, 0), (.38, .17, 0)],
                    kit.ring_profile(1, 1.1, 6), 'iron', up=(0, 0, 1), scale=[.03, .05, .06, .068, .06, .05, .03]))
    plate(a, [(-.085, .25), (.085, .25), (.105, .56), (-.105, .56)], .068, 'iron')
    for m in (1, -1):
        plate(a, np.array([(.04, .40), (.04, .50), (.21, .61), (.17, .46)])*(m, 1), .046, 'iron')
    y = np.linspace(.48, 1.78, 14)
    sway = .048*np.sin((y-.48)/1.30*2*np.pi*2.5)
    a.add(serpentine([*zip(sway, y, np.linspace(.125, .085, 14), np.linspace(.046, .034, 14)), (0, 2.06, .006, .005)],
                     'steel', 'edge'))
    return a.build()


def sai():
    """Tier-three fork dagger: a long ridged spike between two prongs that catch a blade."""
    a = Assembly()
    disc(a, (0, -.21), .075, .056, 'iron')
    g = grip(a, -.17, .10, .054)
    g.wraps(-.14, .06, 'leather', swell=.012)
    a.add(kit.sweep([(-.23, .52, 0), (-.22, .34, 0), (-.20, .20, 0), (-.10, .135, 0), (0, .13, 0), (.10, .135, 0), (.20, .20, 0),
                     (.22, .34, 0), (.23, .52, 0)], kit.ring_profile(1, 1, 6), 'iron', up=(0, 0, 1),
                    scale=[.006, .036, .046, .052, .062, .052, .046, .036, .006]))
    straight(a, [(.12, .065), (.60, .05)], (0, 1.02), .08, .05, .014).finish()
    return a.build()


def sickle():
    """Tier-one sickle: a farmer's hooked blade, sharp on the inside, on a turned wooden grip."""
    a = Assembly()
    haft = Haft(a, [(0, -.24, .046), (0, -.21, .064), (0, -.05, .052), (0, .14, .060), (0, .18, .046)])
    haft.band(.13, .06, 'iron', .014)
    t = np.radians(np.linspace(-62, 178, 11))
    width, depth = np.interp(np.arange(11), [0, 3, 7, 10], [.045, .075, .065, .004]), np.interp(np.arange(11), [0, 8, 10], [.036, .028, .004])
    center, radius = np.array([-.14, .56]), .30
    rings = []
    for angle, w, d in zip(t, width, depth):
        out = np.array([np.cos(angle), np.sin(angle)])
        inner, bevel, spine = (center + out*(radius + r) for r in (-w, -w*.15, w))
        rings.append([(*inner, -min(.006, d*.4)), (*bevel, -d), (*spine, -d), (*spine, d), (*bevel, d), (*inner, min(.006, d*.4))])
    blade = loft(rings, 'steel')
    for index in range((len(rings)-1)*12):
        if (index//2) % 6 in (0, 4, 5):
            blade.slots[index] = 'edge'
    a.add(blade)
    a.add(tube([(0, .10, 0), (0, .24, 0), (.02, .33, 0)], [.045, .042, .036], 'iron'))
    return a.build()


KINDS = {'knight': knight, 'sunblade': sunblade, 'claymore': claymore, 'winged': winged, 'broadsword': broadsword,
         'greatsword': greatsword, 'rapier': rapier, 'saber': saber, 'dirk': dirk, 'fang': fang, 'wavy': wavy,
         'short': short, 'practice': practice, 'crescent': crescent, 'curved_great': curved_great, 'flame': flame,
         'frost': frost, 'hellfire': hellfire, 'obsidian': obsidian,
         'gladius': gladius, 'officer_saber': officer_saber, 'war_blade': war_blade, 'silver_stiletto': silver_stiletto,
         'royal_dirk': royal_dirk, 'falchion': falchion, 'flamberge': flamberge, 'sai': sai, 'sickle': sickle}
blade = dispatch(KINDS, 'blade')
