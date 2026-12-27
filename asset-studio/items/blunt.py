"""KayKit-style blunt weapons: chamfered block and barrel heads, flanged maces, studded mauls and clubs on
thick hafts, with chipped corners on the low tiers.

Built from the shared weapon construction in `items.forge`. Heads sit on +Y above the grip origin;
their striking faces point along X.
"""

import numpy as np
import manifold3d as mf
from core import kit
from prefabs.details import hilts
from items.forge import Haft, plate, collar, crystal, pyramid, gem, groove, placed, tube, dispatch
from items.solid import Assembly, box

ONE_HANDED = [(.012, -.30, .044), (.014, -.28, .062), (.010, -.20, .058), (.004, 0, .054), (0, .40, .052),
              (0, .80, .050), (0, 1.04, .048), (0, 1.07, .036)]
TWO_HANDED = [(.018, -.455, .066), (.02, -.43, .092), (.014, -.30, .090), (.006, -.10, .087), (0, .20, .085),
              (0, .60, .083), (0, 1.00, .080), (0, 1.40, .078), (0, 1.47, .060)]


def corner_bite(a, shape, corner, size, slot):
    """Knock a chunk off a block's corner: a cube turned onto its point, centered on the corner."""
    bite = mf.Manifold.cube((size, size, size), center=True).rotate((45, 35, 0)).translate(corner)
    return shape - a.label(bite, slot)


def mallet():
    """Tier-one wooden mallet: an iron-hooped barrel head on a plain haft, its rims chipped."""
    a = Assembly()
    haft = Haft(a, ONE_HANDED)
    haft.wraps(-.24, .08)
    head = a.label(collar((0, .88, 0), (1, 0, 0), .18, .66, 'wood', .035), 'wood')
    for corner in ((-.33, 1.04, .09), (.33, .74, -.10)):
        head = corner_bite(a, head, corner, .11, 'wood_cut')
    a.parts.append(head)
    for x in (-.22, .22):
        a.add(collar((x, .88, 0), (1, 0, 0), .198, .06, 'iron'))
    return a.build()


def mace():
    """Tier-five gilded paladin mace: six chunky gold flanges round a core, gem finial, cream grip."""
    a = Assembly()
    haft = Haft(a, [(0, -.30, .044), (0, -.28, .058), (0, .66, .050), (0, .70, .040)])
    a.add(collar((0, -.03, 0), (0, 1, 0), .068, .34, 'cloth', .012))
    for y in (-.20, .14):
        haft.band(y, .045, 'gold', .02)
    haft.band(.60, .07, 'gold', .035)
    haft.knob(hilts.gem_cap)
    a.add(collar((0, .88, 0), (0, 1, 0), .11, .42, 'gold'))
    for k in range(6):
        flange = box((.20, .38, .055), (.16, .88, 0), .02)
        flange.verts = flange.verts @ kit.rotation([0, 1, 0], 60*k).T
        a.add(flange, 'gold')
    a.add(kit.hull([(.06, 1.08, 0), (-.06, 1.08, 0), (0, 1.08, .06), (0, 1.08, -.06), (0, 1.22, 0), (0, 1.04, 0)], 'gem'))
    gem(a, (0, .88), .045, .11)
    return a.build()


# The sledge's chipped face corners, (y, z) per side: the leading -X face took the most blows.
BITES = {-1: ((1.50, .26), (.98, -.26)), 1: ((1.50, .26),)}


def maul(spiked):
    """Two-handed iron maul: an oversized three-part block head with steel faces on a rope grip and spiked butt;
    studded or plain, chipped by tier."""
    a = Assembly()
    haft = Haft(a, TWO_HANDED)
    haft.wraps(-.32, .14)
    haft.band(.94, .08, 'leather')
    haft.knob(hilts.spiked_cap)
    a.add(box((.70, .46, .46), (0, 1.24, 0), .055), 'iron')
    for side in (-1, 1):
        face = a.label(box((.13, .52, .52), (side*.39, 1.24, 0), .06), 'steel')
        if not spiked:
            for corner in BITES[side]:
                face = corner_bite(a, face, (side*.455, *corner), .14, 'edge')
        a.parts.append(face)
        if spiked:
            for y in (1.12, 1.36):
                for z in (-.12, .12):
                    a.add(pyramid((side*.455, y, z), (side, 0, 0), .11, .12, 'steel'))
    if spiked:
        for z in (-.23, .23):
            a.add(pyramid((0, 1.24, z), (0, 0, np.sign(z)), .12, .11, 'steel'))
    return a.build()


def cudgel():
    """Tier-two steel cudgel: a wooden club shod with iron bands and a ring of chunky iron studs."""
    a = Assembly()
    haft = Haft(a, [(0, -.30, .040), (0, -.28, .056), (0, .10, .052), (0, .40, .062), (0, .70, .10), (0, .95, .125),
                    (0, 1.04, .115), (0, 1.07, .075)], add=False)
    a.parts.append(a.label(haft.piece, 'wood'))
    haft.wraps(-.22, .06)
    haft.band(.99, .09, 'iron', .018)
    haft.band(.55, .06, 'iron', .016)
    for k in range(6):
        t = np.radians(60*k)
        d = np.array([np.cos(t), 0, np.sin(t)])
        a.add(pyramid(d*.11 + (0, .80, 0), d, .08, .09, 'iron'))
    return a.build()


def wooden_club(profile, bites, band):
    """Hew a knobby club blank and finish it with a leather band at the grip."""
    a = Assembly()
    haft = Haft(a, profile, add=False)
    body = a.label(haft.piece, 'wood')
    for corner, size in bites:
        body = corner_bite(a, body, corner, size, 'wood_cut')
    a.parts.append(body)
    band_y, band_width = band
    haft.band(band_y, band_width, 'leather', .014)
    return a.build()


def club():
    """Tier-one old wooden club: a knobby, slightly bent body with chunks knocked out of it."""
    return wooden_club(
        [(0, -.30, .040), (0, -.28, .056), (.005, .10, .052), (0, .40, .066), (-.012, .65, .10),
         (0, .85, .135), (.012, .98, .128), (.012, 1.04, .095), (.01, 1.06, .055)],
        (((-.115, 1.02, .07), .11), ((.13, .80, -.08), .09), ((-.06, .62, -.09), .08)),
        (-.07, .07))


def troll_club():
    """A rough log head above a short, narrow handle for the Troll's shackled fist."""
    return wooden_club(
        [(0, -.28, .056), (0, -.24, .076), (0, .18, .082), (.008, .49, .095), (.022, .86, .118),
         (.039, 1.19, .19), (.060, 1.55, .294), (.037, 1.83, .315), (.065, 2.08, .267), (.069, 2.22, .168)],
        (((-.19, 2.16, .12), .22), ((.35, 1.68, -.14), .20), ((-.12, 1.14, -.16), .15)),
        (.05, .14))


def morning_star():
    """Tier-three morning star: a faceted iron ball bristling with chunky spikes on a wrapped haft."""
    a = Assembly()
    haft = Haft(a, ONE_HANDED[:5] + [(0, .74, .050), (0, .78, .04)])
    haft.wraps(-.22, .16)
    haft.knob(hilts.spiked_cap, length=.10)
    haft.band(.70, .10, 'iron', .022)
    center = np.array([0, .94, 0])
    a.add(mf.Manifold.sphere(.19, 10).translate(center), 'iron')
    golden = np.pi*(3 - np.sqrt(5))
    for k in range(12):
        y = 1 - 2*(k+.5)/12
        r = np.sqrt(1 - y*y)
        d = np.array([np.cos(golden*k)*r, y, np.sin(golden*k)*r])
        if d[1] > -.75:
            a.add(pyramid(center + d*.17, d, .09, .15, 'steel'))
    return a.build()


# A square spiral glyph, as strokes winding out from the center of a face.
SPIRAL = np.array([(0, 0), (.06, 0), (.06, .06), (-.06, .06), (-.06, -.06), (.12, -.06), (.12, .12), (-.12, .12),
                   (-.12, -.12)])


def hewn(size, center, bevel, slot, seed, rough=(.06, .06, .03)):
    """A rough-hewn block: a chamfered box whose eight corners are each knocked a little off square, by up to
    `rough` of its size per axis."""
    block = box(size, center, bevel)
    corner = ((block.verts - center) > 0) @ (4, 2, 1)
    offsets = np.random.default_rng(seed).uniform(-1, 1, (8, 3))*np.multiply(size, rough)
    return kit.hull(block.verts + offsets[corner], slot)


def stone_maul():
    """Tier-four earth maul: a rough-hewn sandstone block, chunks knocked off its corners and a glowing spiral glyph
    carved into each face, held by iron bands on a rope grip."""
    a = Assembly()
    haft = Haft(a, TWO_HANDED)
    haft.wraps(-.32, .14)
    haft.band(.94, .08, 'leather')
    haft.knob(hilts.spiked_cap)
    head = a.label(hewn((.80, .52, .52), (0, 1.24, 0), .05, 'stone', 3), 'stone')
    for corner, size in (((-.40, 1.50, .26), .24), ((.40, .98, -.26), .20), ((.40, 1.50, -.26), .16),
                         ((-.40, .98, .26), .15), ((.40, 1.50, .26), .12), ((-.40, 1.50, -.26), .10)):
        head = corner_bite(a, head, corner, size, 'stone_cut')
    for side in (1, -1):
        for start, end in zip(SPIRAL[:-1], SPIRAL[1:]):
            head = head - a.label(groove(start + (0, 1.24), end + (0, 1.24), side*.26, .032, .06), 'emerald')
    a.parts.append(head)
    for x in (-.28, .28):
        a.add(box((.07, .56, .56), (x, 1.24, 0), .02), 'iron')
    return a.build()



def crystal_mace():
    """One-handed mace: raw crystals burst in every direction round one tall one, held by an iron cup with four claws."""
    a = Assembly()
    haft = Haft(a, ONE_HANDED[:5] + [(0, .66, .050), (0, .70, .04)])
    haft.wraps(-.22, .14)
    haft.knob(hilts.spiked_cap, length=.10)
    a.add(collar((0, .66, 0), (0, 1, 0), .11, .16, 'iron'))
    center = np.array([0, .88, 0])
    a.add(mf.Manifold.sphere(.17, 8).translate(center), 'crystal')
    # One tall crystal leads and uneven ones lean off it, so the head never rounds into a ball. (Tilt from upright, turn
    # round the haft, length, radius.)
    for tilt, turn, length, radius in ((-10, 0, .86, .17), (48, 15, .60, .135), (62, 150, .50, .13), (44, 265, .64, .125),
                                       (100, 75, .40, .11), (104, 215, .46, .115)):
        shard = crystal((0, .10, 0), radius, length, 'crystal')
        shard.verts = shard.verts @ (kit.rotation([0, 1, 0], turn) @ kit.rotation([0, 0, 1], tilt)).T
        a.add(placed(shard, center))
    for turn in (45, 135, 225, 315):
        claw = tube([(.08, .66, 0), (.22, .72, 0), (.28, .84, 0), (.24, .96, 0)], [.05, .046, .038, .008], 'iron')
        claw.verts = claw.verts @ kit.rotation([0, 1, 0], turn).T
        a.add(claw)
    return a.build()


def anvil():
    """Two-handed maul headed with a smith's anvil: narrow waist, broad foot and a flat striking face. The horn sweeps up
    behind, where the high camera sees its full length; pointing down it would be foreshortened."""
    a = Assembly()
    haft = Haft(a, TWO_HANDED)
    haft.wraps(-.32, .14)
    haft.knob(hilts.spiked_cap)
    for y in (.80, .66):
        haft.fit(hilts.riveted_band, y, height=.08)
    a.add(box((.78, .24, .40), (-.10, 1.52, 0), .035), 'steel')
    a.add(tube([(.20, 1.52, 0), (.46, 1.55, 0), (.72, 1.64, 0), (.94, 1.80, 0)], [.18, .155, .10, .012], 'steel', 8))
    a.add(kit.hull([(x*w, y, z*d) for x in (-1, 1) for z in (-1, 1)
                    for w, d, y in ((.24, .15, 1.44), (.17, .11, 1.26), (.17, .11, 1.20))], 'iron'), 'iron')
    a.add(kit.hull([(x*w, y, z*d) for x in (-1, 1) for z in (-1, 1)
                    for w, d, y in ((.18, .12, 1.22), (.40, .27, 1.10), (.40, .27, .98), (.36, .23, .95))], 'iron'), 'iron')
    return a.build()


def striker(x0, x1, y, radius, slot, flare=1.12):
    """An eight-sided striking face along X from `x0` at the core to `x1`, flaring toward the blow."""
    lip = np.sign(x1-x0)*.03
    return kit.sweep([(x0, y, 0), (x1-3*lip, y, 0), (x1-lip, y, 0), (x1, y, 0)], kit.ring_profile(1, 1, 8), slot, up=(0, 1, 0),
                     scale=[radius*.86, radius, radius*flare, radius*(flare-.12)])


def smith_hammer():
    """Tier-two hammer: a smith's compact block with a flat face and a wedge peen, on a wrapped haft."""
    a = Assembly()
    haft = Haft(a, ONE_HANDED)
    haft.wraps(-.22, .08)
    haft.knob(hilts.flared_knob, slot='wood')
    a.add(box((.24, .24, .24), (0, .90, 0), .035), 'iron')
    a.add(striker(-.10, -.32, .90, .135, 'steel'))
    a.add(kit.hull([(x, .90+y, z) for x, h, d in ((.10, .10, .11), (.18, .10, .11), (.37, .025, .10)) for y in (-h, h)
                    for z in (-d, d)], 'steel'))
    return a.build()


def battle_hammer():
    """Tier-three battle hammer: two flared steel faces on a narrow iron core, langets riveted down the haft."""
    a = Assembly()
    haft = Haft(a, ONE_HANDED)
    haft.wraps(-.22, .12)
    haft.knob(hilts.spiked_cap, length=.10)
    haft.fit(hilts.riveted_band, .66, height=.09)
    a.add(box((.22, .28, .24), (0, .90, 0), .04), 'iron')
    for side in (-1, 1):
        a.add(striker(side*.08, side*.36, .90, .15, 'steel', 1.2))
    a.add(pyramid((0, 1.05, 0), (0, 1, 0), .12, .15, 'iron'))
    return a.build()


def warhammer():
    """Tier-four warhammer: a studded striking face, a long hooked beak behind it and a spike on top, held by
    langets on a long haft."""
    a = Assembly()
    haft = Haft(a, TWO_HANDED)
    haft.band(-.10, .40, 'leather', proud=.014)
    for y in (-.32, .12):
        haft.band(y, .06, 'iron')
    haft.knob(hilts.spiked_cap)
    for z in (-.085, .085):
        a.add(box((.09, .40, .05), (0, .94, z), .015), 'iron')
    haft.fit(hilts.riveted_band, .82, height=.09)
    a.add(box((.30, .34, .32), (0, 1.26, 0), .05), 'iron')
    a.add(striker(-.12, -.42, 1.26, .19, 'steel', 1.16))
    for y in (1.18, 1.34):
        for z in (-.08, .08):
            a.add(pyramid((-.41, y, z), (-1, 0, 0), .10, .09, 'steel'))
    a.add(tube([(.08, 1.28, 0), (.26, 1.30, 0), (.44, 1.25, 0), (.58, 1.13, 0), (.65, .97, 0)],
               [.15, .135, .105, .065, .006], 'steel', 6))
    a.add(pyramid((0, 1.43, 0), (0, 1, 0), .15, .30, 'steel'))
    return a.build()


def royal_hammer():
    """Tier-four royal hammer: a gold core set with rubies between two steel faces, a cream grip and a gem cap."""
    a = Assembly()
    haft = Haft(a, ONE_HANDED)
    haft.band(-.06, .30, 'cloth', proud=.014)
    for y in (-.24, .12, .70):
        haft.band(y, .05, 'gold')
    haft.knob(hilts.gem_cap)
    a.add(box((.24, .30, .27), (0, .92, 0), .045), 'gold')
    gem(a, (0, .92), .065, .135)
    for side in (-1, 1):
        a.add(striker(side*.09, side*.35, .92, .145, 'steel', 1.16))
        a.add(collar((side*.18, .92, 0), (1, 0, 0), .172, .06, 'gold'))
    a.add(pyramid((0, 1.08, 0), (0, 1, 0), .12, .12, 'gold'))
    return a.build()


def gilded_maul():
    """Tier-five gilded warhammer: broad steel faces in gold collars, winged gold core with a ruby, a cream grip."""
    a = Assembly()
    haft = Haft(a, TWO_HANDED)
    haft.band(-.10, .42, 'cloth', proud=.014)
    for y in (-.34, .14, .90):
        haft.band(y, .06, 'gold')
    haft.knob(hilts.gem_cap)
    a.add(box((.34, .42, .38), (0, 1.26, 0), .06), 'gold')
    gem(a, (0, 1.26), .10, .19)
    for side in (-1, 1):
        a.add(striker(side*.12, side*.50, 1.26, .215, 'steel', 1.16))
        for x in (.24, .40):
            a.add(collar((side*x, 1.26, 0), (1, 0, 0), .25, .055, 'gold'))
        plate(a, np.array([(.02, 1.42), (.13, 1.42), (.40, 1.68), (.32, 1.80), (.12, 1.66)])*(side, 1), .055, 'gold')
    a.add(pyramid((0, 1.48, 0), (0, 1, 0), .15, .26, 'gold'))
    return a.build()


def rough_sledge():
    """Tier-one sledge: one plain iron block, chipped at its corners, wedged on a leather-gripped haft."""
    a = Assembly()
    haft = Haft(a, TWO_HANDED)
    haft.band(-.14, .26, 'leather', proud=.014)
    haft.knob(hilts.flared_knob, slot='wood')
    head = a.label(box((.66, .38, .38), (0, 1.22, 0), .05), 'iron')
    for corner, size in (((-.33, 1.41, .19), .17), ((.33, 1.03, -.19), .15), ((.33, 1.41, .19), .11)):
        head = corner_bite(a, head, corner, size, 'steel')
    a.parts.append(head)
    a.add(box((.24, .10, .10), (0, 1.43, 0), .02), 'wood_cut')
    return a.build()


def spiked_cudgel():
    """Tier-four cudgel: a full iron head on the wooden club, two staggered rings of long spikes and one on top."""
    a = Assembly()
    haft = Haft(a, [(0, -.30, .040), (0, -.28, .056), (0, .10, .052), (0, .40, .062), (0, .62, .085), (0, .66, .06)])
    haft.wraps(-.22, .06)
    haft.knob(hilts.spiked_cap, length=.10)
    a.add(kit.sweep([(0, y, 0) for y in (.50, .54, .82, 1.02, 1.10)], kit.ring_profile(1, 1, 8), 'iron', up=(0, 0, 1),
                    scale=[.09, .115, .155, .150, .09]))
    a.add(collar((0, .56, 0), (0, 1, 0), .135, .07, 'steel'))
    for y, turn in ((.76, 0), (.96, 30)):
        for k in range(6):
            t = np.radians(60*k + turn)
            d = np.array([np.cos(t), .12, np.sin(t)])
            a.add(pyramid((d[0]*.14, y, d[2]*.14), d, .085, .15, 'steel'))
    a.add(pyramid((0, 1.09, 0), (0, 1, 0), .11, .19, 'steel'))
    return a.build()


def jawbone():
    """Tier-two jawbone club: a beast's jaw, teeth and all, lashed to a short haft."""
    a = Assembly()
    haft = Haft(a, ONE_HANDED[:4] + [(0, .40, .052), (0, .60, .046)])
    haft.wraps(-.22, .10, 'leather', swell=.014)
    haft.knob(hilts.flared_knob, slot='bone')
    path = np.array([(.05, .34, 0), (.09, .58, 0), (.10, .82, 0), (.02, 1.04, 0), (-.16, 1.18, 0), (-.34, 1.20, 0)])
    a.add(tube(path, [.075, .105, .125, .12, .095, .05], 'bone', 7))
    a.add(tube([(.12, .74, 0), (.26, .84, 0), (.32, 1.00, 0)], [.10, .085, .03], 'bone', 6))
    for base, d, size in (((.00, .62, 0), (-1, .1, 0), .11), ((.00, .76, 0), (-1, .05, 0), .115), ((-.03, .90, 0), (-1, -.15, 0), .11),
                          ((-.09, 1.02, 0), (-.9, -.6, 0), .10), ((-.21, 1.09, 0), (-.5, -1, 0), .09)):
        a.add(pyramid(base, d, size, .17, 'tooth'))
    for y in (.36, .48):
        haft.band(y, .07, 'leather', .075)
    return a.build()


KINDS = {'mallet': mallet, 'mace': mace, 'sledge': lambda: maul(False), 'spiked_maul': lambda: maul(True),
         'cudgel': cudgel, 'club': club, 'troll_club': troll_club, 'morning_star': morning_star, 'stone_maul': stone_maul,
         'crystal_mace': crystal_mace, 'anvil': anvil,
         'smith_hammer': smith_hammer, 'battle_hammer': battle_hammer, 'warhammer': warhammer,
         'royal_hammer': royal_hammer, 'gilded_maul': gilded_maul, 'rough_sledge': rough_sledge,
         'spiked_cudgel': spiked_cudgel, 'jawbone': jawbone}
blunt = dispatch(KINDS, 'blunt')
