"""Register an image-to-3D reconstruction in the rig frame and reduce each part to its triangle budget.

The reconstruction (Tripo, multiview, separate parts) faces +X with z in [-0.5, 0.5]; the KayKit rigs face -Y with the
feet on z = 0. Parts keep their dense copy as `REF_<part>` (the shape reference for limb rings and occlusion-free
sampling) and get a low-poly copy `LP_<part>`.
"""

import math

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

from .chains import polyline

RING_PALETTE_INDEX = "ring_palette_index"


def vertex_array(me, attribute="co"):
    """Every vertex's `co` (or another vector such as `normal`) of mesh `me` as an (n, 3) float array."""
    values = np.empty(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get(attribute, values)
    return values.reshape(-1, 3).astype(float)


def import_parts(path, config):
    """Import the reconstruction, register it to the rig frame and join the pieces each named part lists."""
    bpy.ops.import_scene.gltf(filepath=str(path))
    pieces = [o for o in bpy.data.objects if o.type == "MESH"]
    for o in pieces:
        o.data.transform(o.matrix_world)
        o.matrix_world = Matrix.Identity(4)
        o.parent = None
    for o in [o for o in bpy.data.objects if o.type != "MESH"]:
        bpy.data.objects.remove(o)
    names = {i: part for part, indices in config["parts"].items() for i in indices}
    by_index = {int(o.name.rsplit("_", 1)[-1]): o for o in pieces}
    if set(by_index) != set(names):
        raise ValueError(f"reconstruction.json parts must name every piece exactly once: pieces {sorted(by_index)}")

    # Rotate the +X front to -Y, scale to the authored height, feet at z = 0, centered on the reference parts.
    points = {o: vertex_array(o.data) for o in pieces}
    zmin = min(p[:, 2].min() for p in points.values())
    zmax = max(p[:, 2].max() for p in points.values())
    anchors = [by_index[i] for part in config["center_on"] for i in config["parts"][part]]
    c = Vector(np.mean([points[o].mean(axis=0) for o in anchors], axis=0))
    xf = (Matrix.Translation(Vector(config.get("offset", (0, 0, 0)))) @ Matrix.Scale(config["height"] / (zmax - zmin), 4)
          @ Matrix.Rotation(math.radians(-90), 4, "Z") @ Matrix.Translation(Vector((-c.x, -c.y, -zmin))))
    for o in pieces:
        o.data.transform(xf)

    dense = bpy.data.collections.new("REF_Dense")
    bpy.context.scene.collection.children.link(dense)
    for part, indices in config["parts"].items():
        objs = [by_index[i] for i in indices]
        bpy.ops.object.select_all(action="DESELECT")
        for o in objs:
            o.select_set(True)
        bpy.context.view_layer.objects.active = objs[0]
        if len(objs) > 1:
            bpy.ops.object.join()
        o = bpy.context.view_layer.objects.active
        o.name = o.data.name = "REF_" + part
        for col in o.users_collection:
            col.objects.unlink(o)
        dense.objects.link(o)
        bm = bmesh.new()
        bm.from_mesh(o.data)
        if (box := config.get("drop_islands", {}).get(part)) is not None:
            # Loose shells a part should not keep, such as the chain links hanging from the minotaur's shackles, which
            # would swing stiffly with the forearm: every island whose center lies inside the box goes. Islands are
            # found before welding, which joins shells that merely touch.
            low, high = Vector(box["min"]), Vector(box["max"])
            drop = []
            for island in _islands(bm):
                verts = {v for f in island for v in f.verts}
                center = sum((v.co for v in verts), Vector()) / len(verts)
                if all(low[k] <= center[k] <= high[k] for k in range(3)):
                    drop += island
            bmesh.ops.delete(bm, geom=drop, context="FACES")
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
        bm.to_mesh(o.data)
        bm.free()


def create_parts(procedural):
    """An `LP_` part per procedural part (`{part: {"verts", "faces", "slots"}}`, already in the rig frame)."""
    for part, data in procedural.items():
        me = bpy.data.meshes.new("LP_" + part)
        me.from_pydata(data["verts"], [], data["faces"])
        me.update()
        bpy.context.scene.collection.objects.link(bpy.data.objects.new(me.name, me))


def scale_parts(config):
    """Adjust part proportions in the registered frame, after projecting color and before binding the rig."""
    for part, spec in config.get("part_scales", {}).items():
        pivot = Vector(spec["pivot"])
        scale = Matrix.Diagonal((*spec["scale"], 1))
        bpy.data.objects["LP_" + part].data.transform(Matrix.Translation(pivot) @ scale @ Matrix.Translation(-pivot))


def _islands(bm):
    """The faces of each connected island of a bmesh."""
    islands, seen = [], set()
    for face in bm.faces:
        if face in seen:
            continue
        stack, island = [face], []
        seen.add(face)
        while stack:
            f = stack.pop()
            island.append(f)
            for e in f.edges:
                for g in e.link_faces:
                    if g not in seen:
                        seen.add(g)
                        stack.append(g)
        islands.append(island)
    return islands


def _collapse(obj, target, symmetric=False):
    # Two passes: a single collapse from ~10^5 triangles to a few hundred leaves more slivers.
    for step in (0.06, None):
        tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
        ratio = step if step and tris * step > target * 3 else target / tris
        m = obj.modifiers.new("dec", "DECIMATE")
        m.decimate_type = "COLLAPSE"
        m.ratio = min(1.0, ratio)
        m.use_collapse_triangulate = True
        if symmetric:
            m.use_symmetry = True
            m.symmetry_axis = "X"
        with bpy.context.temp_override(object=obj, active_object=obj):
            bpy.ops.object.modifier_apply(modifier=m.name)


def _collapse_islands(obj, target, keep=0.02):
    """Collapse each island on its own share of the budget and drop the small enclosed ones.

    Overlapping pieces (a slime's flange lobes) collapsed together spend the budget where they intersect and shatter
    into shards; double-walled pieces hide small closed shells inside that no one sees.
    """
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    islands = [i for i in _islands(bm) if len(i) >= keep * len(bm.faces)]
    total = sum(len(i) for i in islands)
    pieces = []
    for island in islands:
        one = bmesh.new()
        index = {}
        for f in island:
            for v in f.verts:
                if v not in index:
                    index[v] = one.verts.new(v.co)
            one.faces.new([index[v] for v in f.verts])
        me = bpy.data.meshes.new(obj.name + "_island")
        one.to_mesh(me)
        one.free()
        piece = bpy.data.objects.new(me.name, me)
        bpy.context.scene.collection.objects.link(piece)
        _collapse(piece, max(8, round(target * len(island) / total)))
        pieces.append(piece)
    bm.free()
    out = bmesh.new()
    for piece in pieces:
        out.from_mesh(piece.data)
        bpy.data.objects.remove(piece)
    out.to_mesh(obj.data)
    out.free()


def decimate(config):
    """Collapse each dense part to its budget, symmetric where the design is and island by island for the parts in
    `by_island`."""
    low = bpy.data.collections.new("LOW")
    bpy.context.scene.collection.children.link(low)
    for part, target in config["budgets"].items():
        ref = bpy.data.objects["REF_" + part]
        lo = ref.copy()
        lo.data = ref.data.copy()
        lo.name = lo.data.name = "LP_" + part
        low.objects.link(lo)
        if part in config.get("by_island", ()):
            _collapse_islands(lo, target)
        else:
            _collapse(lo, target, part in config.get("symmetric", ()))


def rebuild_rings(config, chains):
    """Replace limb parts with ring loops along their joint chains, so elbows and knees deform on clean loops.

    A station can have authored half-width and half-depth for a clean hand or shoe silhouette. The other stations
    follow the dense part by raycast. The first and last rings are capped.
    """
    for part, spec in config.get("rings", {}).items():
        chain = chains[spec["chain"]]
        if "heights" in spec:  # legs: stations by height, from the top joint down
            top, bottom = chain[0].z, chain[-1].z
            fractions = [(top - z) / (top - bottom) for z in spec["heights"]]
        else:
            fractions = spec["fractions"]
        sides = spec.get("sides", 8)
        angles = [2 * math.pi * k / sides for k in range(sides)]
        directions = [(math.cos(angle), math.sin(angle)) for angle in angles]
        profiles = spec.get("radii", [None] * len(fractions))
        width_axis = Vector(spec["width_axis"]) if "width_axis" in spec else None
        ref = bpy.data.objects["REF_" + part]
        bm_ref = bmesh.new()
        bm_ref.from_mesh(ref.data)
        tree = BVHTree.FromBMesh(bm_ref)
        bm = bmesh.new()
        prev, loops = None, []
        for f, profile in zip(fractions, profiles, strict=True):
            c, d = polyline(chain, f)
            u = d.orthogonal() if width_axis is None else width_axis - d * width_axis.dot(d)
            if u.length_squared < 1e-8:
                raise ValueError(f"rings for {part}: width_axis is parallel to the chain at {f:.3f}")
            u.normalize()
            v = d.cross(u).normalized()
            if profile is not None:
                width, depth = profile
                offsets = [u * (x * width) + v * (y * depth) for x, y in directions]
                prev = [offset.length for offset in offsets]
            else:
                dirs = [u * x + v * y for x, y in directions]
                radii = []
                for k, r in enumerate(dirs):
                    hit = tree.ray_cast(c, r, 0.4)
                    radii.append((hit[0] - c).length if hit[0] is not None else (prev[k] if prev else 0.05))
                offsets = [r * radius for r, radius in zip(dirs, radii)]
                prev = radii
            loops.append([bm.verts.new(c + offset) for offset in offsets])
        strip_slots = spec.get("strip_slots")
        palette = bm.faces.layers.int.new(RING_PALETTE_INDEX) if strip_slots else None
        indices = [config["slots"][part].index(slot) for slot in strip_slots] if strip_slots else []
        for index, (a, b) in enumerate(zip(loops, loops[1:])):
            for k in range(sides):
                face = bm.faces.new((a[k], a[(k + 1) % sides], b[(k + 1) % sides], b[k]))
                if palette is not None:
                    face[palette] = indices[index]
        start_cap, end_cap = bm.faces.new(loops[0]), bm.faces.new(loops[-1])
        if palette is not None:
            start_cap[palette], end_cap[palette] = indices[0], indices[-1]
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(bpy.data.objects["LP_" + part].data)
        bm.free()
        bm_ref.free()


def post_scale(config):
    """Optional post-painting scale/offset on named `LP_` parts around a rig-frame pivot (e.g. enlarging a head)."""
    for spec in config.get("post_scale", ()):
        pivot = Vector(spec["pivot"])
        s = spec["scale"]
        sx, sy, sz = (s, s, s) if isinstance(s, (int, float)) else s
        delta = Vector(spec.get("translate", (0.0, 0.0, 0.0)))
        xf = (Matrix.Translation(pivot + delta)
              @ Matrix.Diagonal((sx, sy, sz, 1.0))
              @ Matrix.Translation(-pivot))
        for part in spec["parts"]:
            bpy.data.objects["LP_" + part].data.transform(xf)
