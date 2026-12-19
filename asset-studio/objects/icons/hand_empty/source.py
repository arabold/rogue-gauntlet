"""Empty hand: the hero's free hand as an icon model, a chunky open left hand, palm to the viewer, in a leather cuff.

KayKit's own hands are mittens with no fingers, which read as a lump at icon size, so this hand is drawn the pack's
way instead: few, thick, rounded parts, short fingers fanned just enough to show their gaps, and a thumb set well out.
Run by `studio.py item model icons/hand_empty`; Blender frame: Z up, front toward -Y, metres. The wrist is at the
origin and the fingers point up.
"""

import math

import bmesh
from mathutils import Matrix, Vector

PALM_WIDTH, PALM_HEIGHT, PALM_DEPTH = 0.100, 0.088, 0.046


def rounded_box(bm, size, center, bevel, index=0):
    """A box of `size` at `center` with every edge rounded by `bevel`."""
    made = bmesh.ops.create_cube(bm, size=1.0)
    verts = made["verts"]
    bmesh.ops.scale(bm, vec=Vector(size), verts=verts)
    bmesh.ops.translate(bm, vec=Vector(center), verts=verts)
    edges = list({e for v in verts for e in v.link_edges})
    bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=3, profile=0.5, affect="EDGES", clamp_overlap=True)
    for face in bm.faces:
        face.material_index = index


def capsule(bm, base, direction, length, radius, index=0, flat=1.0):
    """A rounded finger: a sphere of `radius` stretched `length` along `direction` from `base`, flattened front to
    back by `flat`."""
    made = bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=8, radius=radius)
    verts = made["verts"]
    for v in verts:
        if v.co.z > 0:
            v.co.z += length
        v.co.y *= flat
    up = Vector((0.0, 0.0, 1.0))
    turn = up.rotation_difference(direction.normalized()).to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation(base) @ turn, verts=verts)
    for face in {f for v in verts for f in v.link_faces}:
        face.material_index = index


def palm(ctx):
    """A thick, slightly cupped palm, narrower at the wrist."""
    bm = bmesh.new()
    rounded_box(bm, (PALM_WIDTH, PALM_DEPTH, PALM_HEIGHT), (0.0, 0.0, PALM_HEIGHT / 2), 0.021)
    for v in bm.verts:
        low = 1.0 - v.co.z / PALM_HEIGHT  # 1 at the wrist, 0 at the knuckles
        v.co.x *= 1.0 - 0.14 * low
        # The palm's centre sits a little deeper than its rim, the way an open hand cups.
        if v.co.y < 0:
            v.co.y += 0.006 * max(0.0, 1.0 - (abs(v.co.x) / (PALM_WIDTH / 2)) ** 2) * (1.0 - abs(v.co.z / PALM_HEIGHT - 0.5) * 2)
    ctx.add("Palm", bm, ["skin"], sharp_angle=None)


def fingers(ctx):
    """Four short, thick fingers from inside the knuckles, fanned from the thumb side (-X) to the little finger."""
    bm = bmesh.new()
    #            x       length  radius  lean (degrees toward +X)
    for x, length, radius, lean in ((-0.035, 0.050, 0.0130, -9.0), (-0.012, 0.058, 0.0135, -2.5),
                                    (0.012, 0.053, 0.0132, 4.0), (0.034, 0.041, 0.0120, 11.0)):
        a = math.radians(lean)
        direction = Vector((math.sin(a), -0.10, math.cos(a)))
        capsule(bm, Vector((x, -0.002, PALM_HEIGHT - 0.016)), direction, length, radius, flat=0.92)
    ctx.add("Fingers", bm, ["skin"], sharp_angle=None)


def thumb(ctx):
    """A thick thumb from the palm's lower side, set well out and a little forward."""
    bm = bmesh.new()
    capsule(bm, Vector((-0.036, -0.006, 0.026)), Vector((-0.80, -0.22, 0.62)), 0.044, 0.0150, flat=0.95)
    ctx.add("Thumb", bm, ["skin"], sharp_angle=None)


def cuff(ctx):
    """A short leather cuff hiding where the hand ends, with a rolled rim around its top."""
    bm = bmesh.new()
    made = bmesh.ops.create_cone(bm, cap_ends=True, segments=20, radius1=0.052, radius2=0.056, depth=0.040)
    verts = made["verts"]
    bmesh.ops.scale(bm, vec=Vector((1.0, 0.62, 1.0)), verts=verts)
    bmesh.ops.translate(bm, vec=Vector((0.0, 0.0, -0.012)), verts=verts)
    ring = bmesh.ops.create_cone(bm, cap_ends=True, segments=20, radius1=0.060, radius2=0.060, depth=0.012)["verts"]
    bmesh.ops.scale(bm, vec=Vector((1.0, 0.64, 1.0)), verts=ring)
    bmesh.ops.translate(bm, vec=Vector((0.0, 0.0, 0.010)), verts=ring)
    for face in bm.faces:
        face.material_index = 1 if all(v in ring for v in face.verts) else 0
    edges = list({e for v in ring for e in v.link_edges})
    bmesh.ops.bevel(bm, geom=edges, offset=0.004, segments=2, profile=0.5, affect="EDGES", clamp_overlap=True)
    ctx.add("Cuff", bm, ["leather", "leather_light"], sharp_angle=None)


def build(ctx):
    palm(ctx)
    fingers(ctx)
    thumb(ctx)
    cuff(ctx)
