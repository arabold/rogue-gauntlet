"""Finish named parts in bind space, after palette projection and skinning. Also works on saved sources."""
import math
from collections import Counter

import bmesh
import bpy
import numpy as np
from mathutils.bvhtree import BVHTree

from .color import map_palette


def _slot(face, uv, cells):
    """Check all corners against the recipe before editing a packed atlas."""
    for slot, cell in cells.items():
        if all(abs(loop[uv].uv.x - cell["u"]) < 1e-5 and
               cell["v_top"] - 1e-5 <= 1 - loop[uv].uv.y <= cell["v_bot"] + 1e-5 for loop in face.loops):
            return slot
    raise ValueError(f"Face {face.index} doesn't match its recipe palette")


def _patches(labels):
    """Connected regions and their shared perimeter with each neighbouring region."""
    owners, patches = {}, []
    for face, slot in labels.items():
        if face in owners:
            continue
        stack, patch = [face], []
        owners[face] = len(patches)
        while stack:
            current = stack.pop()
            patch.append(current)
            for edge in current.edges:
                for other in edge.link_faces:
                    if other not in owners and labels[other] == slot:
                        owners[other] = owners[face]
                        stack.append(other)
        patches.append(patch)
    areas = [sum(f.calc_area() for f in patch) for patch in patches]
    total = sum(areas)
    for i, patch in enumerate(patches):
        border = Counter()
        for face in patch:
            for edge in face.edges:
                for other in edge.link_faces:
                    if owners[other] != i:
                        border[owners[other]] += edge.calc_length()
        if not border or not total:
            continue
        target, length = border.most_common(1)[0]
        if length >= 0.8 * sum(border.values()) and areas[target] > 4 * areas[i]:
            yield patch, labels[patches[target][0]], areas[i] / total


def _simplify(bm, uv, degrees, locked):
    """Dissolve independent, nearly planar triangle fans inside one color with constant skin weights."""
    bm.normal_update()
    threshold = math.cos(math.radians(degrees))
    deform = bm.verts.layers.deform.active
    remove, reserved = [], set()
    for v in bm.verts:
        if v in reserved or not v.is_manifold or not v.link_faces or not deform:
            continue
        if any(not e.smooth or e.seam or not e.is_contiguous for e in v.link_edges):
            continue
        faces = list(v.link_faces)
        if any(f in locked or len(f.verts) != 3 or f.normal.dot(v.normal) < threshold for f in faces):
            continue
        if len({f.material_index for f in faces}) != 1:
            continue
        neighbours = {e.other_vert(v) for e in v.link_edges}
        if any(dict(n[deform]) != dict(v[deform]) for n in neighbours):
            continue
        coords = {l.vert: l[uv].uv for f in faces for l in f.loops}
        # Atlas rows can share a U coordinate. Keep every discontinuity at a shared vertex.
        if any(l[uv].uv != coords[l.vert] for f in faces for l in f.loops):
            continue
        # A linear ramp survives retriangulation. Preserve local highlights and dark creases.
        offsets = np.array([n.co - v.co for n in neighbours])
        delta = np.array([coords[n].y - coords[v].y for n in neighbours])
        gradient = np.linalg.lstsq(offsets, delta, rcond=0.15)[0]
        if np.max(np.abs(offsets @ gradient - delta)) > 0.035:
            continue
        remove.append(v)
        reserved.update(neighbours)
    if not remove:
        return 0
    before = len(bm.verts)
    existing = {f for f in bm.faces if len(f.verts) > 3}
    bmesh.ops.dissolve_verts(bm, verts=remove)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3 and f not in existing])
    return before - len(bm.verts)


def _clean(obj, cells, rule, protected):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    uv = bm.loops.layers.uv["Palette"]
    cut = rule.get("cut")
    if cut:
        for sign in (-1, 1):
            bmesh.ops.bisect_plane(bm, geom=[*bm.verts, *bm.edges, *bm.faces], dist=1e-5,
                                   plane_co=(0, 0, cut["height"]), plane_no=(sign * cut["slope"], 0, 1))
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    labels = {f: _slot(f, uv, cells) for f in bm.faces}
    # Projected marks are separate surface patches. Remove only the named overlay before fitting its replacement.
    overlay = rule.get("remove_mark")
    removed_marks = [f for f, slot in labels.items() if slot == overlay]
    if removed_marks:
        for f in removed_marks:
            del labels[f]
        bmesh.ops.delete(bm, geom=removed_marks, context="FACES")
    # Compress along the plane normal. Flattening the old spikes entirely folds their side walls.
    compression = rule.get("compress")
    if compression and not obj.data.get("profile_compressed"):
        height, slope, fraction = compression
        for v in bm.verts:
            x, _, z = v.co
            excess = max(0, z + slope * abs(x) - height)
            shift = excess * (1 - fraction) / (1 + slope ** 2)
            v.co.z -= shift
            v.co.x -= math.copysign(slope * shift, x)
        obj.data["profile_compressed"] = True
        bm.normal_update()
    original = labels.copy()
    for face, slot in labels.items():
        x, y, z = face.calc_center_median()
        if cut and z > cut["lower"]:
            labels[face] = cut["above" if z + cut["slope"] * abs(x) > cut["height"] else "below"]
        for region in rule.get("regions", []):
            if slot in region["from"] and all(lo <= v <= hi for v, (lo, hi) in zip((abs(x), y, z), region["bounds"])):
                labels[face] = region["slot"]
    for band in rule.get("bands", []):
        for face in labels:
            if band["z"][0] <= face.calc_center_median().z < band["z"][1]:
                labels[face] = band["slot"]
    changes = Counter()
    for patch, target, fraction in _patches(labels):
        source = labels[patch[0]]
        if fraction <= rule.get("max_area", 0) and not {source, target} & protected:
            labels.update(dict.fromkeys(patch, target))
    for f, old in original.items():
        new = labels[f]
        if old == new:
            continue
        changes[f"{old} -> {new}"] += 1
        for loop in f.loops:
            p = loop[uv].uv
            p.x = cells[new]["u"]
            p.y += cells[old]["v_top"] - cells[new]["v_top"]
    locked = {f for f, slot in labels.items() if slot in protected}
    removed = 0
    if rule.get("angle"):
        # Removing one fan can make a neighbouring fan eligible. Finish the same rule in one run.
        while count := _simplify(bm, uv, rule["angle"], locked):
            removed += count
    if changes or removed or removed_marks or cut or compression:
        bm.to_mesh(obj.data)
    bm.free()
    return {"faces": dict(changes), "overlay_faces_removed": len(removed_marks), "vertices_removed": removed}


def _loft(bm, rings, axis):
    """Join parallel octagons in rest space. Each row supplies a center and two transverse radii."""
    previous = None
    for x, y, z, a, b in rings:
        ring = []
        for i in range(8):
            u, v = a * math.cos(i * math.pi / 4), b * math.sin(i * math.pi / 4)
            ring.append(bm.verts.new((x, y + u, z + v) if axis == "x" else (x + u, y + v, z)))
        if previous is None:
            bm.faces.new(ring)
        else:
            for i in range(8):
                bm.faces.new((previous[i-1], previous[i], ring[i], ring[i-1]))
        previous = ring
    bm.faces.new(previous)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bmesh.ops.triangulate(bm, faces=list(bm.faces))


def _support(arm, config, cells, name, spec, parts):
    """A low-poly volume seated inside moving shells, in the same rest coordinates as its host."""
    host = parts[spec["host"]]
    key = f"SM_{config['name']}_{name}"
    if old := bpy.data.objects.get(key):
        if not old.get("joint_support"):
            raise ValueError(f"Refusing to replace {key}")
        bpy.data.objects.remove(old, do_unlink=True)
    mesh = bpy.data.meshes.new(key)
    bm = bmesh.new()
    if "rings" in spec:
        _loft(bm, spec["rings"], spec.get("axis", "z"))
    else:
        bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1)
        for v in bm.verts:
            if spec.get("socket"):
                # Recess the front hemisphere inside the skull rim. Keep the back enclosed.
                x, y, z = v.co
                v.co.y = .58 * y * y if y < 0 else y
            v.co = [x * r + c for x, r, c in zip(v.co, spec["radii"], spec["center"])]
            if spec.get("socket"):
                v.co.y += (abs(v.co.x) - abs(spec["center"][0])) * .65
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    palette = [cells[spec["slot"]]]
    labels = np.zeros(len(mesh.polygons), int)
    if pupil := spec.get("pupil"):
        palette.append(cells[pupil["slot"]])
        axis = np.array(pupil["direction"])
        labels = np.array([int(np.dot(f.normal, axis) > .84 * np.linalg.norm(axis)) for f in mesh.polygons])
    map_palette(mesh, palette, labels,
                host.data.materials[0], config.get("smooth_angle", 35))
    obj = bpy.data.objects.new(key, mesh)
    host.users_collection[0].objects.link(obj)
    obj["joint_support"] = True
    obj.parent = arm
    obj.matrix_parent_inverse = host.matrix_parent_inverse
    obj.matrix_basis = host.matrix_basis
    for bone, weight in spec["weights"].items():
        if bone not in arm.data.bones:
            raise ValueError(f"Unknown support bone {bone}")
        obj.vertex_groups.new(name=bone).add(list(range(len(mesh.vertices))), weight, "REPLACE")
    obj.modifiers.new("Armature", "ARMATURE").object = arm
    parts[name] = obj


def _contacts(arm, parts, pairs, clips):
    """Report sampled frames without surface intersection. Containment also needs visual review."""
    scene = bpy.context.scene
    previous, frame = arm.animation_data.action, scene.frame_current
    missing = {}
    try:
        for clip in clips:
            action = bpy.data.actions[clip]
            arm.animation_data.action = action
            for t in range(math.floor(action.frame_range[0]), math.ceil(action.frame_range[1]) + 1):
                scene.frame_set(t)
                dg = bpy.context.evaluated_depsgraph_get()
                trees = {}
                for name in {n for pair in pairs for n in pair}:
                    obj = parts[name].evaluated_get(dg)
                    trees[name] = BVHTree.FromPolygons([obj.matrix_world @ v.co for v in obj.data.vertices],
                                                       [p.vertices[:] for p in obj.data.polygons])
                for a, b in pairs:
                    if not trees[a].overlap(trees[b]):
                        missing.setdefault(f"{a}/{b}", {}).setdefault(clip, []).append(t)
    finally:
        arm.animation_data.action = previous
        scene.frame_set(frame)
    return missing


def audit(config, atlas, arm, clips):
    """Read-only survey of small islands, open boundaries and authored motion contacts."""
    prefix = f"SM_{config['name']}_"
    parts = {o.name[len(prefix):]: o for o in bpy.data.objects if o.name.startswith(prefix)}
    report = {}
    for name, slots in config["slots"].items():
        bm = bmesh.new()
        bm.from_mesh(parts[name].data)
        row = report[name] = {"vertices": len(bm.verts), "open_edges": sum(e.is_boundary for e in bm.edges)}
        if len(slots) > 1:
            cells = {s: atlas[s] for s in slots}
            uv = bm.loops.layers.uv["Palette"]
            try:
                labels = {f: _slot(f, uv, cells) for f in bm.faces}
            except ValueError as error:
                # Some artist-edited parts use continuous UVs. Never quantize them as palette noise.
                row["skipped"] = str(error)
                bm.free()
                continue
            row["patches"] = [
                {"slot": labels[patch[0]], "surround": target, "faces": len(patch), "area": round(area, 6),
                 "point": [round(x, 4) for x in patch[0].calc_center_median()]}
                for patch, target, area in _patches(labels) if area <= 0.005]
        bm.free()
    if pairs := config.get("contacts"):
        report["misses"] = _contacts(arm, parts, pairs, clips)
    return report


def finish(config, atlas, arm, clips):
    prefix = f"SM_{config['name']}_"
    parts = {o.name[len(prefix):]: o for o in bpy.data.objects if o.name.startswith(prefix)}
    protected = set(config.get("detail_slots", config.get("regions", {}))) | set(config.get("emissive_slots", []))
    report = {}
    for name, rule in config.get("cleanup", {}).items():
        cells = {s: atlas[s] for s in config["slots"][name]}
        marks = {m["slot"] for m in config.get("front_marks", {}).get(name, [])}
        report[name] = _clean(parts[name], cells, rule, protected | marks | set(rule.get("protect", [])))
    if config.get("face") == "imp":
        from . import imp
        imp.rebuild(parts, atlas)
    if config.get("face") == "minotaur":
        from . import minotaur
        minotaur.rebuild(parts, atlas)
    for name, spec in config.get("supports", {}).items():
        _support(arm, config, atlas, name, spec, parts)
    if pairs := config.get("contacts"):
        report["misses"] = _contacts(arm, parts, pairs, clips)
    return report
