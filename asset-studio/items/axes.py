"""KayKit-style axes: thick bent hafts, rope-wrapped grips, wedge bits, bound sockets and silhouette wear.

Built from the shared weapon construction in `items.forge`. One-handed bits point to -X.
"""

import numpy as np
import manifold3d as mf
from core import kit
from prefabs.details import hilts
from items.forge import Haft, Blade, collar, plate, gem, placed, pyramid, tube, dispatch
from items.solid import Assembly, box

# One-handed haft stations (x, y, radius): a flared butt bending back from the blade side, then straight under the head.
ONE_HANDED = [(.022, -.285, .048), (.024, -.265, .066), (.020, -.20, .063), (.012, -.10, .059),
              (.004, .05, .057), (0, .30, .055), (0, .60, .053), (0, .99, .050), (0, 1.02, .038)]


def bearded():
    """Tier-three Viking axe: long hooked beard, rope-bound socket, rope grip, chips and a notched beard."""
    a = Assembly()
    haft = Haft(a, ONE_HANDED)
    haft.wraps(-.24, .10)
    haft.band(.60, .07, 'cloth')
    haft.knob(hilts.spiked_cap, length=.11)
    a.add(box((.15, .30, .15), (0, .80, 0), .025), 'steel')
    a.add(placed(hilts.rope_cross(.075, .075, .22), (0, .80)))
    edge = [(-.47, 1.02), (-.555, .95), (-.60, .82), (-.605, .66), (-.57, .50), (-.50, .36)]
    bit = Blade(a, [(0, .92), (-.18, .90), (-.33, .94), *edge, (-.42, .37), (-.33, .45), (-.22, .56), (-.10, .64), (0, .67)],
                edge, .11, .10, taper=(.065, -.10))
    bit.chip(.38, .045, .06, .3)
    bit.comb(.74, .92, 3, .03, .035)
    bit.finish()
    return a.build()


def executioner(gilded=True):
    """Tier-five hatchet: broad squared bit, gold socket and cheek, a gem, one small nick. The tier-three one has an iron
    socket under rope and a hooked, more worn bit."""
    a = Assembly()
    haft = Haft(a, ONE_HANDED)
    if gilded:
        haft.band(-.01, .30, 'leather', proud=.014)
        haft.band(.60, .05, 'gold')
        haft.knob(hilts.gem_cap)
    else:
        haft.wraps(-.22, .12, 'leather', swell=.014)
        haft.fit(hilts.riveted_band, .56, height=.08)
        haft.knob(hilts.spiked_cap, length=.10)
    a.add(box((.19, .34, .17), (0, .80, 0), .03), 'gold' if gilded else 'iron')
    foot = [(-.60, .70), (-.56, .57), (-.46, .51)] if gilded else [(-.62, .66), (-.60, .50), (-.54, .40)]
    edge = [(-.46, 1.05), (-.56, .99), (-.60, .86), *foot]
    bit = Blade(a, [(0, .93), (-.20, .92), (-.34, .97), *edge, (-.34, .59), (-.20, .66), (0, .67)],
                edge, .11, .10, taper=(.065, -.10))
    bit.chip(.55, .025, .04, .2)
    if not gilded:
        bit.chip(.24, .04, .06, .2)
    bit.finish()
    if gilded:
        plate(a, [(-.02, .69), (-.02, .91), (-.18, .90), (-.27, .86), (-.27, .72), (-.18, .68)], .071)
        gem(a, (0, .80), .045, .085)
    else:
        a.add(pyramid((.09, .80, 0), (1, 0, 0), .13, .16, 'iron'))
    return a.build()


TWO_HANDED = [(.018, -.455, .066), (.02, -.43, .092), (.014, -.30, .090), (.006, -.10, .087),
              (0, .20, .085), (0, .60, .083), (0, 1.00, .080), (0, 1.44, .078), (0, 1.47, .060)]


def double(bits, socket, socket_slot):
    """Shared two-handed haft and socket; `bits` are (outline, edge) for the -X side, mirrored to +X."""
    a = Assembly()
    haft = Haft(a, TWO_HANDED)
    a.add(box(*socket), socket_slot)
    made = []
    for mirror in (1, -1):
        outline, edge = (np.asarray(points, float)*(mirror, 1) for points in bits)
        made.append(Blade(a, outline, edge, .13, .13, .018, taper=(.075, -.12*mirror)))
    return a, haft, made


# -X bits as (outline, cutting edge); the edge is a run of the outline.
CLEAVER_EDGE = [(-.64, 1.44), (-.70, 1.32), (-.72, 1.12), (-.70, .94), (-.64, .84)]
CLEAVER = ([(0, 1.34), (-.36, 1.36), *CLEAVER_EDGE, (-.36, .92), (0, .96)], CLEAVER_EDGE)
CRESCENT_EDGE = [(-.58, 1.60), (-.69, 1.48), (-.75, 1.28), (-.75, 1.02), (-.69, .82), (-.58, .70)]
CRESCENT = ([(0, 1.32), (-.20, 1.30), (-.40, 1.42), *CRESCENT_EDGE, (-.40, .88), (-.20, 1.00), (0, .98)], CRESCENT_EDGE)


def cleaver_double():
    """Tier-two iron greataxe: squared cleaver bits on riveted straps, a rope grip, combed and chipped edges."""
    a, haft, (left, right) = double(CLEAVER, ((.24, .48, .22), (0, 1.15, 0), .035), 'iron')
    haft.wraps(-.30, .10)
    for y in (.82, .68):
        haft.fit(hilts.riveted_band, y, height=.09)
    haft.knob(hilts.spiked_cap)
    left.chip(.30, .06, .075, .3)
    left.chip(.72, .045, .055, -.3)
    right.chip(0, .07, .12)
    right.comb(.35, .75, 4, .04, .045)
    left.finish()
    right.finish()
    return a.build()


def runic_double():
    """Tier-five gilded battleaxe: flared crescent bits, rune-carved gold cheeks, gems, one nick."""
    a, haft, (left, right) = double(CRESCENT, ((.28, .52, .24), (0, 1.15, 0), .04), 'gold')
    haft.band(0, .40, 'cloth', proud=.016)
    for y in (.85, .24):
        haft.band(y, .06, 'gold')
    haft.knob(hilts.gem_cap)
    right.chip(.60, .025, .04, -.2)
    left.finish()
    right.finish()
    rune = [((-.23, 1.07), (-.23, 1.23)), ((-.23, 1.15), (-.31, 1.22)), ((-.23, 1.15), (-.15, 1.22))]
    for mirror in (1, -1):
        cheek = np.array([(-.06, 1.03), (-.06, 1.27), (-.24, 1.26), (-.38, 1.20), (-.38, 1.06), (-.24, 1.04)])*(mirror, 1)
        plate(a, cheek, .081, runes=[(np.multiply(p, (mirror, 1)), np.multiply(q, (mirror, 1))) for p, q in rune])
    gem(a, (0, 1.15), .05, .12)
    return a.build()



def dragonbone():
    """Two-handed axe cut from one dragon's shoulder blade: a single deep crescent with a chipped edge, lashed to a stout
    haft, a horn behind it. The haft is short, so the head stays off the floor when the hero carries it low."""
    a = Assembly()
    haft = Haft(a, [(x, y*.78, r) for x, y, r in TWO_HANDED], 'ebony')
    haft.wraps(-.26, .12)
    haft.band(.56, .09, 'leather')
    haft.knob(hilts.flared_knob, slot='bone')
    a.add(box((.26, .44, .26), (0, .90, 0), .05), 'leather')
    edge = [(-.40, 1.38), (-.62, 1.30), (-.79, 1.10), (-.83, .86), (-.75, .62), (-.56, .42)]
    bit = Blade(a, [(.02, 1.08), (-.20, 1.10), *edge, (-.44, .60), (-.22, .74), (.02, .74)], edge, .19, .15, .022, 'bone', 'tooth',
                taper=(.11, -.14))
    bit.chip(.30, .07, .09, .3)
    bit.chip(.72, .055, .07, -.3)
    bit.finish()
    for y in (.80, 1.00):
        a.add(box((.32, .075, .30), (0, y, 0), .02), 'wrap')
    a.add(tube([(.02, .90, 0), (.24, .92, 0), (.44, 1.02, 0), (.54, 1.20, 0), (.50, 1.38, 0)],
               [.12, .115, .092, .06, .008], 'horn', 8))
    return a.build()


def crescent_double():
    """Tier-three steel battle axe: flared crescent bits on an iron socket, a spike between them, a leather grip."""
    a, haft, (left, right) = double(CRESCENT, ((.26, .48, .23), (0, 1.15, 0), .04), 'iron')
    haft.wraps(-.28, .12, 'leather', swell=.014)
    for y in (.82, .30):
        haft.fit(hilts.riveted_band, y, height=.08)
    haft.knob(hilts.spiked_cap)
    left.chip(.36, .045, .06, .2)
    right.chip(.68, .04, .055, -.2)
    left.finish()
    right.finish()
    a.add(pyramid((0, 1.44, 0), (0, 1, 0), .15, .28, 'steel'))
    return a.build()


def great_axe():
    """Tier-four great axe: one huge bearded crescent on a long haft, balanced by a hooked iron beak."""
    a = Assembly()
    haft = Haft(a, TWO_HANDED)
    haft.wraps(-.30, .14)
    haft.band(.72, .08, 'cloth')
    haft.fit(hilts.riveted_band, .86, height=.08)
    haft.knob(hilts.spiked_cap)
    a.add(box((.26, .46, .24), (0, 1.18, 0), .04), 'iron')
    edge = [(-.54, 1.86), (-.76, 1.68), (-.89, 1.40), (-.90, 1.08), (-.82, .78), (-.64, .56)]
    bit = Blade(a, [(0, 1.38), (-.24, 1.41), (-.42, 1.58), *edge, (-.50, .78), (-.36, .97), (0, 1.02)], edge, .14, .14, .018,
                taper=(.075, -.12))
    bit.chip(.58, .035, .05, .2)
    bit.finish()
    a.add(tube([(.06, 1.22, 0), (.24, 1.25, 0), (.40, 1.20, 0), (.52, 1.06, 0)], [.12, .10, .07, .006], 'iron', 6))
    return a.build()


def war_pick():
    """Tier-three war pick: a long downward beak that punches through plate, a small hammer face behind it."""
    a = Assembly()
    haft = Haft(a, ONE_HANDED)
    haft.wraps(-.22, .12)
    haft.fit(hilts.riveted_band, .64, height=.08)
    haft.knob(hilts.spiked_cap, length=.10)
    a.add(box((.20, .24, .20), (0, .88, 0), .035), 'iron')
    beak = tube([(-.04, .89, 0), (-.22, .91, 0), (-.40, .86, 0), (-.54, .74, 0), (-.62, .57, 0)],
                [.105, .095, .075, .048, .006], 'steel', 6)
    beak.slots[beak.verts[beak.faces][:, :, 0].max(1) < -.47] = 'edge'
    a.add(beak)
    a.add(collar((.17, .88, 0), (1, 0, 0), .10, .20, 'steel'))
    return a.build()


def cleaver():
    """Tier-two butcher's cleaver: a tall slab of a blade with a hanging hole and a chewed edge, on a short grip."""
    a = Assembly()
    haft = Haft(a, [(0, -.28, .050), (0, -.25, .068), (0, .20, .058), (0, .24, .046)])
    for y in (-.12, .06):
        haft.band(y, .06, 'leather', .014)
    edge = [(-.52, 1.16), (-.58, .74), (-.52, .36)]
    bit = Blade(a, [(.11, .20), (.13, 1.08), (.02, 1.16), *edge, (-.12, .24)], edge, .11, .10, .014, 'steel', 'edge')
    bit.chip(.20, .05, .07, .2)
    bit.chip(.55, .035, .05, -.2)
    bit.chip(.78, .05, .08, .1)
    bit.shape = bit.shape - a.label(mf.Manifold.cylinder(.4, .045, circular_segments=8, center=True).translate((.03, 1.0, 0)),
                                    'iron')
    bit.finish()
    return a.build()


KINDS = {'bearded': bearded, 'executioner': executioner, 'hatchet': lambda: executioner(False), 'cleaver_double': cleaver_double, 'runic_double': runic_double,
         'dragonbone': dragonbone,
         'crescent_double': crescent_double, 'great_axe': great_axe, 'war_pick': war_pick, 'cleaver': cleaver}
axe = dispatch(KINDS, 'axe')
