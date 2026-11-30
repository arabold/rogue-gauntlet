"""Monster bodies built from solids. Rigless creatures the game animates by transform and shader instead of a
skeleton: the gelatinous cube is two models, its jelly shell, which the game colors with a translucent shader, and the
bones, coins and blade it has swallowed, which show through it. And procedural parts a scripted reconstruction rigs
instead of reconstructing them from a turnaround, such as the sewer tentacle."""
import numpy as np
import manifold3d as mf

from core import kit
from items.furnishing_kit import ball, block, random, rod
from items.furnishings import bone, skull
from items.solid import Assembly, lathe


def gelatinous_cube_shell(width=2.2, height=2.3, seed="gelatinous_cube_shell"):
    """The cube's jelly: a chunky beveled block seated in a foot of ooze that spreads past its walls in soft lobes,
    with a few low swells on its top so it reads as wobbling jelly rather than cut glass. Its one slot is a
    placeholder: the game draws the shell with its own jelly shader."""
    rng = random(seed)
    a = Assembly()
    a.add(block((width, height * .94, width), (0, height * .47, 0), width * .1), "slime")
    for _ in range(4):
        x, z = rng.uniform(-.28, .28) * width, rng.uniform(-.28, .28) * width
        r = rng.uniform(.22, .32) * width
        a.add(ball((x, height * .93, z), (r, r * .32, r), 10), "slime")
    # The ooze foot: overlapping flattened lobes melted into one sheet around the base.
    lobes = [(0.0, 0.0, width * .62, width * .62, .2)]
    for i in range(7):
        t = i / 7 * 2 * np.pi + rng.uniform(-.2, .2)
        reach = rng.uniform(.5, .62) * width
        lobes.append((np.cos(t) * reach, np.sin(t) * reach, rng.uniform(.16, .24) * width,
                      rng.uniform(.16, .24) * width, rng.uniform(.12, .18)))

    def field(x, y, z):
        total = sum(np.exp(-6 * (((x - cx) / rx) ** 2 + (y / h) ** 2 + ((z - cz) / rz) ** 2))
                    for cx, cz, rx, rz, h in lobes)
        return float(np.log(max(total, 1e-12)) / 6 + 1)
    span = width * .95
    foot = mf.Manifold.level_set(field, [-span, -.05, -span, span, .3, span], .08)
    a.add(foot.trim_by_plane((0, 1, 0), 0.0).simplify(.012), "slime")
    return a.build()


def gelatinous_cube_contents(width=2.2, height=2.3, seed="gelatinous_cube_contents"):
    """What the cube has swallowed, sized to float inside its shell: a big skull facing forward high in the jelly, a
    short sword tilted through the middle, two femurs and a scatter of gold coins low down, and a few air bubbles,
    every piece clear of the walls."""
    rng = random(seed)
    a = Assembly()
    skull(a, -width * .08, width * .08, 8, y=height * .5, tilt=-6, size=1.7)
    bone(a, (-width * .3, height * .2, width * .12), (width * .06, height * .13, width * .22), .085)
    bone(a, (width * .05, height * .22, -width * .2), (width * .32, height * .33, -width * .04), .085)
    # The sword, built upright along +Y from its pommel, then tilted through the jelly.
    sword = Assembly()
    sword.slots = a.slots
    sword.add(block((.22, .74, .06), (0, .64, 0), .02), "steel")
    sword.add(rod((0, 1.0, 0), (0, 1.16, 0), .11, 4).scale((1, 1, .4)), "steel")
    sword.add(block((.52, .1, .12), (0, .24, 0), .03), "copper")
    sword.add(rod((0, .03, 0), (0, .22, 0), .055, 6), "leather")
    sword.add(ball((0, .02, 0), (.08, .08, .08), 6), "copper")
    blade = sword.build_solid().rotate((0, 0, 38)).rotate((12, -20, 0)).translate((width * .22, height * .16, width * .06))
    a.join(blade)
    for _ in range(5):
        x, z = rng.uniform(-.3, .2) * width, rng.uniform(-.25, .25) * width
        coin = mf.Manifold.cylinder(.04, .12, .12, 8, True)
        a.add(coin.rotate(tuple(rng.uniform(-70, 70, 3))).translate((x, height * rng.uniform(.1, .3), z)), "gold")
    for _ in range(5):
        r = rng.uniform(.05, .11)
        x, z = rng.uniform(-.32, .32) * width, rng.uniform(-.3, .3) * width
        a.add(ball((x, height * rng.uniform(.35, .78), z), (r, r, r), 6), "ore_crystal")
    return a.build(loose=True)


# The tentacle's cross-section per unit radius (x across, z toward the front): a faceted D with a broad flat front for
# the suckers and a rounded back. Facet k runs from point k to point k + 1; the front face (8) and its two corner
# facets (0 and 7) are the pink underside, the rest the dusky hide.
TENTACLE_SECTION = np.array([(.72, .68), (.99, .2), (.94, -.34), (.6, -.8), (0, -.98), (-.6, -.8), (-.94, -.34),
                             (-.99, .2), (-.72, .68)])
TENTACLE_UNDERSIDE = (0, 7, 8)


def sewer_tentacle(length=3.22, base_radius=.29, tip_radius=.09, below=.9, suckers_from=-.5, fullness=1.6,
                   sucker_size=.34, sucker_gap=.2):
    """One Sewer tentacle rising out of a pool, modeled straight up the +Y axis from its pivot at the bank's floor level
    (y = 0) with its suckers on the front (+Z), for the reconstruction to rig and curl. A tapered faceted tube, full
    almost to its blunt tip (`fullness` > 1 keeps it thick longer), carries two rows of chunky ring suckers with carved
    pits on its flat pink front, under a dusky rounded back, and drips slime off its tip. Below the pivot an untapered
    base runs `below` down into the water, its suckers starting at `suckers_from`, about the water surface. Suckers are
    `sucker_size` of the local radius, `sucker_gap` of their radius apart."""
    def radius(s):
        t = np.clip(s / length, 0, 1)
        return tip_radius + (base_radius - tip_radius) * (1 - t ** fullness)

    # Rings close together where the base bends into the body at the pivot and toward the tip, where the rig curls the
    # tube tightest.
    heights, step = [-below, *(s for s in (-.33, -.22, -.11) if s > -below + .05), 0.0], .11
    while heights[-1] + step < length:
        step = float(np.clip(.45 * radius(heights[-1]), .04, .11))
        heights.append(heights[-1] + step)
    if length - heights[-1] < .4 * step:
        heights.pop()
    heights.append(length)
    n = len(TENTACLE_SECTION)
    rings = [np.column_stack([TENTACLE_SECTION[:, 0] * radius(s), np.full(n, s), TENTACLE_SECTION[:, 1] * radius(s)])
             for s in heights]
    rings.append(rings[-1] * [.72, 1, .72] + [0, .035, 0])  # the blunt tip's faceted dome
    verts, faces = kit._loft(rings)
    ringed = len(verts)
    verts, faces = kit._cap_loops(verts, faces, [list(range(n)), list(range(ringed - n, ringed))],
                                  centers=[(0, -below, 0), (0, length + .055, 0)])
    faces = kit._orient_closed(verts, faces)

    def facet(face):
        """The section facet a face lies on, read from the face itself: the side between its ring corners k, k + 1."""
        k = sorted({int(v) % n for v in face if v < ringed})
        return k[-1] if k == [0, n - 1] else k[0]
    slots = ["underside" if facet(f) in TENTACLE_UNDERSIDE else "hide" for f in faces]
    a = Assembly()
    a.add(kit.Piece(verts, faces, slots))

    # Suckers: two rows of chunky rings standing proud of the flat front, sunk into the tube and turned to its taper,
    # their pits carved down past the face.
    def sucker_radius(s):
        return max(sucker_size * radius(s), .03)

    pits = []
    face_x, face_z = TENTACLE_SECTION[0]
    for side in (1, -1):
        s = suckers_from
        while True:
            r, rs = radius(s), sucker_radius(s)
            if s + rs > length - .16:
                break
            slope = (radius(s + 1e-3) - radius(s - 1e-3)) / 2e-3
            tilt = np.degrees(np.arctan2(1, -face_z * slope))  # +Y onto the face's normal
            h, sides = .45 * rs, 8 if rs > .05 else 7
            at = (side * face_x / 2 * r, s, face_z * r)
            a.add(lathe([(rs, -.55 * rs), (rs, .55 * h), (.8 * rs, h)], sides).rotate((tilt, 0, 0)).translate(at),
                  "sucker")
            pits.append(lathe([(.5 * rs, -.3 * rs), (.5 * rs, h + .02)], sides).rotate((tilt, 0, 0)).translate(at))
            s += (1 + sucker_gap) * (rs + sucker_radius(s + (2 + sucker_gap) * rs))
    a.cut(mf.Manifold.batch_boolean(pits, mf.OpType.Add), "sucker_pit")

    # Slime: a goo cap over the blunt tip with two drips running off its end, which hang once the rig curls the tip
    # over.
    rt = radius(length)
    a.add(ball((0, length + .01, .1 * rt), (rt * 1.08, .06, rt * 1.08), 8), "slime")
    for x, z, reach, thick in ((.03, .035, .2, .032), (-.04, -.015, .13, .026)):
        # A drop running off the cap: a neck narrowing from the goo, swelling into a bead at its end.
        drop = lathe([(thick, 0), (thick * .55, reach * .45), (thick * .5, reach * .62), (thick * .95, reach * .82),
                      (thick * .8, reach * .95), (thick * .3, reach)], 7)
        a.add(drop.translate((x, length + .01, z)), "slime")
    return a.build()


KINDS = {"gelatinous_cube_shell": gelatinous_cube_shell, "gelatinous_cube_contents": gelatinous_cube_contents,
         "sewer_tentacle": sewer_tentacle}


def creature(design):
    """Build one explicit creature body; unknown kinds fail instead of falling back. Other design keys are arguments."""
    kind = design.get("kind")
    if kind not in KINDS:
        raise ValueError(f"Unknown creature design {kind}")
    return KINDS[kind](**{key: value for key, value in design.items() if key != "kind"})
