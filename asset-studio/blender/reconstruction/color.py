"""Color every low-poly face from the approved turnaround and map it into the palette atlas.

Each face samples several points from an unobstructed orthographic view. The samples vote for a palette slot, and
declared details can use evidence from alternate views. The ramp position follows part-relative height and slope
with the Studio's ramp (`core.color_math.ramp_coordinates`), per vertex so the faces of a slot share UVs.
"""

import functools
import math

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

from core.color_math import ramp_coordinates, srgb_to_lab

from .parts import RING_PALETTE_INDEX, vertex_array

# Camera directions (object to camera) of the turnaround views in the rig frame: the front looks at -Y.
VIEWS = {"front": Vector((0, -1, 0)), "left": Vector((1, 0, 0)), "back": Vector((0, 1, 0)), "right": Vector((-1, 0, 0))}
BACKGROUND = 232  # a pixel with every channel at or above this is the white sheet
# A part's height ramp reaches full contrast over twice the Studio's span: the approved sources were built so, which
# shades parts under 0.14 m (fangs, eyes, hinges, clasps) flatter than a Studio export would.
RAMP_SPAN = 0.16


def _horizontal(view, p):
    """Picture x (increasing to the right) of rig-frame points seen from `view`."""
    return {"front": p[..., 0], "left": p[..., 1], "back": -p[..., 0], "right": -p[..., 1]}[view]


def _load_views(folder):
    images, boxes = {}, {}
    for n in VIEWS:
        im = bpy.data.images.load(f"{folder}/{n}.png")
        im.colorspace_settings.name = "Non-Color"
        w, h = im.size
        pixels = np.empty(w * h * 4, np.float32)
        im.pixels.foreach_get(pixels)
        a = pixels.reshape(h, w, 4)[::-1, :, :3] * 255
        bpy.data.images.remove(im)
        images[n] = a
        ys, xs = np.nonzero((a < BACKGROUND).any(axis=2))
        boxes[n] = (xs.min(), ys.min(), xs.max() + 1, ys.max() + 1)
    return images, boxes


def _register(images, boxes, points):
    """Per view: scale from the figure's height, horizontal offset from the box centers, refined by silhouette overlap."""
    zmin, zmax = points[:, 2].min(), points[:, 2].max()
    reg = {}
    for n in VIEWS:
        x0, y0, x1, y1 = boxes[n]
        s = (y1 - y0) / (zmax - zmin)
        u = _horizontal(n, points)
        off = (x0 + x1) / 2 - s * (u.min() + u.max()) / 2
        mask = (images[n] < BACKGROUND).any(axis=2)
        py = np.clip(np.round(y0 + (zmax - points[:, 2]) * s).astype(int), 0, mask.shape[0] - 1)
        best = (-1.0, 0)
        for dx in range(-12, 13):
            px = np.clip(np.round(off + dx + s * u).astype(int), 0, mask.shape[1] - 1)
            sil = np.zeros_like(mask)
            sil[py, px] = True
            best = max(best, ((sil & mask).sum() / max((sil | mask).sum(), 1), dx))
        reg[n] = (s, off + best[1], y0, zmax)
    return reg


def _occluders(objects):
    """One BVH tree over every low-poly part, which hides faces from the views."""
    verts, polys, base = [], [], 0
    for o in objects:
        verts.append(vertex_array(o.data))
        polys += [[base + i for i in p.vertices] for p in o.data.polygons]
        base += len(verts[-1])
    return BVHTree.FromPolygons(np.vstack(verts).tolist(), polys)


def _material(config, atlas_png):
    img = bpy.data.images.load(str(atlas_png))
    img.name = config["name"].lower() + "_palette"
    img.pack()
    mat = bpy.data.materials.new(f"{config['name']} | Palette")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = img
    uv = nt.nodes.new("ShaderNodeUVMap")
    uv.uv_map = "Palette"
    nt.links.new(uv.outputs["UV"], tex.inputs["Vector"])
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.85
    bsdf.inputs["Metallic"].default_value = 0.0
    return mat


def _region_test(spec):
    """A face-detail slot (eye, brow, mouth) is only allowed on the front of the face, where the turnaround draws it;
    elsewhere the sheet's darker skin shading would match it. `half_width` bounds `|x|`; as `[inner, outer]` it is a
    band either side of the middle, for paired details such as tusks or cheek paint beside a face of the same tone."""
    front = VIEWS["front"]
    inner, outer = spec["half_width"] if isinstance(spec["half_width"], (list, tuple)) else (0.0, spec["half_width"])
    return lambda c, n: (spec["z"][0] < c.z < spec["z"][1] and inner <= abs(c.x) < outer
                         and n.dot(front) > spec["facing"])


def _sample_view(point, normal, view, images, reg, tree):
    """Median of the foreground pixels around one visible point."""
    if tree.ray_cast(point + normal * 0.004, VIEWS[view], 10.0)[0] is not None:
        return None
    scale, offset, top, height = reg[view]
    x = round(float(offset + scale * _horizontal(view, np.array(point[:]))))
    y = round(float(top + (height - point.z) * scale))
    im = images[view]
    if not (0 <= x < im.shape[1] and 0 <= y < im.shape[0]):
        return None
    patch = im[max(y - 1, 0):y + 2, max(x - 1, 0):x + 2].reshape(-1, 3)
    foreground = patch[(patch < BACKGROUND).any(axis=1)]
    return np.median(foreground, axis=0) if len(foreground) else None


def _samples(points, normal, images, reg, tree):
    """Collect alternate evidence only from unobstructed views with enough projected area."""
    primary = []
    views = []
    for view in sorted(VIEWS, key=lambda name: -normal.dot(VIEWS[name])):
        facing = normal.dot(VIEWS[view])
        if facing < 0.05:
            break
        center = _sample_view(points[0], normal, view, images, reg, tree)
        if center is None:
            continue
        corners = [rgb for point in points[1:] if (rgb := _sample_view(point, normal, view, images, reg, tree)) is not None]
        colors = [center, *corners]
        if not primary:
            primary = colors
        if facing >= 0.25 and len(colors) > 1:
            views.append(colors)
    return primary, views


def _matching_slots(colors, slot_labs, allowed):
    dist = ((slot_labs[None, ...] - srgb_to_lab(colors)[:, None, None, :]) ** 2).sum(-1).min(-1)
    dist[:, ~allowed] = np.inf
    return dist.argmin(axis=1)


def _label_faces(me, slots, lab_of, regions, under, sample, detail_slots=()):
    """Each face's slot (an index into `slots`) and whether the turnaround showed it.

    Agreement across the face can replace the center sample. Declared details can also use a smaller area of
    consistent coverage from an unobstructed view. `under` assigns a slot to downward-facing faces directly.
    """
    slot_labs = np.array([lab_of[s] for s in slots])
    labels = np.zeros(len(me.polygons), int)
    if len(slots) == 1:
        return labels, np.ones(len(labels), bool)
    detail_mask = np.array([slot in detail_slots for slot in slots])
    seen = np.zeros(len(me.polygons), bool)
    for p in me.polygons:
        c, nrm = p.center, p.normal
        if under and nrm.z < -under["facing"]:
            labels[p.index], seen[p.index] = slots.index(under["slot"]), True
            continue
        points = [c, *(c.lerp(me.vertices[i].co, 2 / 3) for i in p.vertices)]
        allowed = np.array([slot not in regions or regions[slot](c, nrm) for slot in slots])
        if not allowed.any():
            continue
        detailed = allowed & detail_mask
        colors, views = sample(points, nrm)
        if not colors:
            continue
        matches = _matching_slots(colors, slot_labs, allowed)
        coverage = np.bincount(matches, minlength=len(slots))
        confident = coverage.max() >= max(3, len(colors) - 1)
        label = coverage.argmax() if confident else matches[0]
        if views:
            votes = np.max([np.bincount(_matching_slots(view, slot_labs, allowed), minlength=len(slots))
                            for view in views], axis=0)
            # A split primary vote can be shading or a misregistered contour. Require a strong
            # alternate view and at least one supporting primary sample to overrule its center.
            if not confident and votes.max() >= 3 and coverage[votes.argmax()] > 0:
                label = votes.argmax()
            votes[~detailed] = 0
            if votes.max() >= 2:
                label = votes.argmax()
        labels[p.index], seen[p.index] = label, True
    return labels, seen


def _neighbours(me):
    """Each face's edge-adjacent faces."""
    bm = bmesh.new()
    bm.from_mesh(me)
    neighbours = [np.array([g.index for e in f.edges for g in e.link_faces if g is not f], int) for f in bm.faces]
    bm.free()
    return neighbours


def _settle(neighbours, labels, seen, slots, details):
    """Grow visible colors into occluded areas in layers, then suppress isolated specks."""
    # Unobserved zeroes are placeholders. Counting them as votes makes hidden patches take the first swatch.
    frontier = set(np.flatnonzero(seen))
    seen = seen.copy()
    ordinary = np.array([s not in details for s in slots])
    while frontier:
        upcoming = {g for f in frontier for g in neighbours[f] if not seen[g]}
        frontier = set()
        for f in upcoming:
            nb = neighbours[f]
            votes = labels[nb[seen[nb]]]
            votes = votes[ordinary[votes]]
            if votes.size:
                labels[f] = np.bincount(votes).argmax()
                frontier.add(f)
        if frontier:
            seen[list(frontier)] = True

    for _ in range(3):
        new = labels.copy()
        for f, nb in enumerate(neighbours):
            if not nb.size:
                continue
            cnt = np.bincount(labels[nb], minlength=len(slots))
            if cnt[labels[f]] == 0 and ordinary[labels[f]] and cnt[ordinary].max() >= 2:
                new[f] = int(np.argmax(cnt * ordinary))
        labels = new
    return labels


def _absorb_islands(neighbours, labels, slots, details, min_faces, detail_borders):
    """Relabel each connected same-slot island under `min_faces` faces with the slot bordering it most, leaving
    face-detail slots alone. An island with an authored border requirement also needs that slot on its boundary."""
    required = {slots.index(slot): slots.index(border) for slot, border in detail_borders.items()
                if slot in slots and border in slots}
    for _ in range(4):
        changed, done = False, np.zeros(len(labels), bool)
        for start in range(len(labels)):
            if done[start]:
                continue
            label, island, border, stack = labels[start], [], [], [start]
            done[start] = True
            while stack:
                f = stack.pop()
                island.append(f)
                for g in neighbours[f]:
                    if labels[g] != label:
                        border.append(labels[g])
                    elif not done[g]:
                        done[g] = True
                        stack.append(g)
            too_small = len(island) < min_faces and slots[label] not in details
            detached = label in required and required[label] not in border
            if border and (too_small or detached):
                labels[island] = np.bincount(border).argmax()
                changed = True
        if not changed:
            break
    return labels


def _shade(me, smooth_angle):
    """Smooth shading with hard edges past `smooth_angle` degrees replaces the reconstruction's custom normals."""
    if "custom_normal" in me.attributes:
        me.attributes.remove(me.attributes["custom_normal"])
    me.polygons.foreach_set("use_smooth", np.ones(len(me.polygons), bool))
    me.set_sharp_from_angle(angle=math.radians(smooth_angle))


def _soften_facets(me, labels, soft_labels, smooth_angle):
    """Smooth isolated small facets in a soft swatch when the surrounding faces form one coherent surface."""
    sharp = me.attributes.get("sharp_edge")
    if sharp is None:
        return
    bm = bmesh.new()
    bm.from_mesh(me)
    areas = {face: face.calc_area() for face in bm.faces}
    # The surrounding facets can curve across an organic surface while still agreeing on its broad direction.
    same_surface = math.cos(math.radians(45))
    hard_edge = math.cos(math.radians(smooth_angle))
    for face in bm.faces:
        label = labels[face.index]
        if label not in soft_labels or not all(edge.is_manifold for edge in face.edges):
            continue
        adjacent = {neighbour for edge in face.edges for neighbour in edge.link_faces if neighbour != face}
        if any(labels[neighbour.index] != label for neighbour in adjacent):
            continue
        if areas[face] >= 0.35 * np.median([areas[neighbour] for neighbour in adjacent]):
            continue
        normal = sum((neighbour.normal * areas[neighbour] for neighbour in adjacent), Vector()).normalized()
        if face.normal.dot(normal) < hard_edge and all(neighbour.normal.dot(normal) > same_surface for neighbour in adjacent):
            for edge in face.edges:
                sharp.data[edge.index].value = False
    bm.free()


def _write_uvs(me, cells, labels):
    """The `Palette` UV layer, alone: each face's slot cell (`cells`, by slot index) at its vertices' ramp positions."""
    if "Palette" not in me.uv_layers:
        me.uv_layers.new(name="Palette")
    for layer in [layer for layer in me.uv_layers if layer.name != "Palette"]:
        me.uv_layers.remove(layer)
    t = ramp_coordinates(vertex_array(me)[:, 2], vertex_array(me, "normal")[:, 2], full_span=RAMP_SPAN)
    vertex = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", vertex)
    totals = np.empty(len(me.polygons), np.int32)
    me.polygons.foreach_get("loop_total", totals)
    cell = np.repeat(labels, totals)  # loops are stored face by face
    u, top, bottom = (np.array([c[key] for c in cells])[cell] for key in ("u", "v_top", "v_bot"))
    v = top + t[vertex] * (bottom - top)
    me.uv_layers["Palette"].data.foreach_set("uv", np.column_stack([u, 1.0 - v]).astype(np.float32).ravel())


def map_palette(me, cells, labels, mat, smooth_angle, soft_labels=()):
    """Shade a labelled mesh and give it the palette's UVs (`cells`, by label) and material: the last step of `paint`,
    and all a procedural prop needs, since its faces already name their slots."""
    _shade(me, smooth_angle)
    if soft_labels:
        _soften_facets(me, labels, soft_labels, smooth_angle)
    _write_uvs(me, cells, labels)
    me.materials.clear()
    me.materials.append(mat)


def label(config, procedural, atlas_png, atlas):
    """Map each procedural `LP_` part into the palette by the slots its faces were built with; returns the face count
    per part and slot like `paint`."""
    mat = _material(config, atlas_png)
    report = {}
    for part, data in procedural.items():
        slots = config["slots"][part]
        labels = np.array([slots.index(s) for s in data["slots"]])
        report[part] = {slots[i]: int(c) for i, c in enumerate(np.bincount(labels, minlength=len(slots)))}
        map_palette(bpy.data.objects["LP_" + part].data, [atlas[s] for s in slots], labels, mat,
                    config.get("smooth_angle", 35))
    return report


def _clip_facet(points, sides):
    """Trim a 3D surface facet to the mark outline's front-projected half planes."""
    for normal, limit in sides:
        distances = [normal.dot(p) - limit for p in points]
        clipped = []
        for i, a in enumerate(points):
            j = (i + 1) % len(points)
            da, db = distances[i], distances[j]
            if da <= 0:
                clipped.append(a)
            if da * db < 0:
                clipped.append(a.lerp(points[j], da / (da - db)))
        points = clipped
        if len(points) < 3:
            return []
    return points


def _assign_facet_slots(me, overrides, slots, labels):
    """Give selected facets explicit palette slots using points in the registered rig frame."""
    tree = BVHTree.FromPolygons(vertex_array(me).tolist(), [p.vertices[:] for p in me.polygons])
    assigned = {}
    for slot, anchors in overrides.items():
        label = slots.index(slot)
        for point in anchors:
            _, _, facet, _ = tree.find_nearest(Vector(point), 0.002)
            if facet is None or assigned.get(facet, label) != label:
                raise ValueError(f"Invalid or conflicting facet slot on {me.name} at {point}")
            assigned[facet] = labels[facet] = label


def _project_marks(me, marks, slots, labels):
    """Lay each mark over the visible front facets so a decal never cuts through a crease."""
    bm = bmesh.new()
    bm.from_mesh(me)
    tree = BVHTree.FromBMesh(bm)
    projected = {face: labels[face.index] for face in bm.faces}
    start = min(v.co.y for v in bm.verts) - 0.1
    front = VIEWS["front"]
    offset = 0.0015 * front
    facets = []
    for loops in bm.calc_loop_triangles():
        a, b, c = (loop.vert.co.copy() for loop in loops)
        if (b - a).cross(c - a).dot(front) > 1e-10:
            facets.append((a, b, c))

    for mark in marks:
        cx, cz = mark["center"]
        rx, rz = mark["radii"]
        label = slots.index(mark["slot"])
        origin = Vector((cx, 0, cz))
        outline = [Vector((cx + rx * math.cos(angle), 0, cz + rz * math.sin(angle)))
                   for angle in np.linspace(0, math.tau, 20, endpoint=False)]
        for p in [origin, *outline]:
            if tree.ray_cast(Vector((p.x, start, p.z)), -front)[0] is None:
                raise ValueError(f"Front mark extends beyond {me.name} at {(p.x, p.z)}")
        sides = []
        for a, b in zip(outline, outline[1:] + outline[:1]):
            normal = (b - a).cross(front)
            sides.append((normal, normal.dot(a)))

        vertices = {}
        for facet in facets:
            if (all(p.x < cx - rx for p in facet) or all(p.x > cx + rx for p in facet)
                    or all(p.z < cz - rz for p in facet) or all(p.z > cz + rz for p in facet)):
                continue
            patch = _clip_facet(facet, sides)
            if not patch:
                continue
            center = sum(patch, Vector()) / len(patch)
            hit = tree.ray_cast(Vector((center.x, start, center.z)), -front)[0]
            if hit is None or abs(hit.y - center.y) > 1e-5:
                continue
            face = []
            for point in patch:
                key = tuple(round(axis, 6) for axis in point)
                if key not in vertices:
                    vertices[key] = bm.verts.new(point + offset)
                face.append(vertices[key])
            face = list(dict.fromkeys(face))
            if len(face) >= 3:
                projected[bm.faces.new(face)] = label
        if not vertices:
            raise ValueError(f"Front mark has no visible facets on {me.name} at {(cx, cz)}")
    labels = np.array([projected[face] for face in bm.faces], dtype=int)
    bm.to_mesh(me)
    bm.free()
    return labels


def paint(config, views_folder, atlas_png, atlas, colors):
    """Assign palette slots and UVs to every `LP_` part; returns the face count per part and slot. `colors` gives each
    slot's base color, the color the turnaround is matched against; `shades` (value multipliers, default `[1]`) also
    matches each slot's lit and shadowed tones, so a palette of albedo colors matches the shaded sheet. `undersides`
    (`{part: {"slot", "facing"}}`) gives faces turned down past `facing` a slot outright, since no view of the
    turnaround shows a belly from below. `min_island` absorbs small same-slot islands into their surroundings.
    `detail_slots` preserves small details and seeks evidence from multiple unobstructed views.
    `detail_borders` discards a detail island whose required neighboring slot is absent.
    `emissive_slots` gives selected faces a second material that also uses their palette color as emission.
    `front_fill` restores a base slot within a front region before `front_marks` projects clean details over it."""
    images, boxes = _load_views(views_folder)
    dense = [o for o in bpy.data.objects if o.name.startswith("REF_")]
    reg = _register(images, boxes, np.vstack([vertex_array(o.data) for o in dense]))
    low = [o for o in bpy.data.objects if o.name.startswith("LP_")]
    regions = {slot: _region_test(spec) for slot, spec in config.get("regions", {}).items()}
    declared_details = set(config.get("detail_slots", ()))
    details = set(config.get("detail_slots", regions))
    detail_borders = config.get("detail_borders", {})
    soft_slots = set(config.get("soft_slots", ()))
    fills = config.get("front_fill", {})
    facet_slots = config.get("facet_slots", {})
    shades = np.asarray(config.get("shades", [1.0]), float)
    lab_of = {slot: srgb_to_lab(np.clip(np.outer(shades, rgb), 0, 255)) for slot, rgb in colors.items()}
    sample = functools.partial(_samples, images=images, reg=reg, tree=_occluders(low))
    mat = _material(config, atlas_png)
    emissive_slots = set(config.get("emissive_slots", ()))
    if emissive_slots:
        glow = mat.copy()
        glow.name = f"{config['name']} | Emissive Palette"
        nodes = glow.node_tree.nodes
        bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
        tex = next(n for n in nodes if n.type == "TEX_IMAGE")
        glow.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = 1.0
    report = {}
    for o in low:
        part = o.name[3:]
        slots = config["slots"][part]
        marks = config.get("front_marks", {}).get(part, ())
        sample_regions = {**regions, **{mark["slot"]: lambda _center, _normal: False for mark in marks}}
        rings = o.data.attributes.get(RING_PALETTE_INDEX)
        if rings is not None:
            labels = np.empty(len(o.data.polygons), dtype=np.int32)
            rings.data.foreach_get("value", labels)
            o.data.attributes.remove(rings)
        else:
            labels, seen = _label_faces(o.data, slots, lab_of, sample_regions, config.get("undersides", {}).get(part),
                                        sample, declared_details)
            neighbours = _neighbours(o.data)
            labels = _settle(neighbours, labels, seen, slots, details)
            labels = _absorb_islands(neighbours, labels, slots, details, config.get("min_island", 1), detail_borders)
        if fill := fills.get(part):
            contains, base_label = _region_test(fill), slots.index(fill["slot"])
            for face in o.data.polygons:
                if contains(face.center, face.normal):
                    labels[face.index] = base_label
        if overrides := facet_slots.get(part):
            _assign_facet_slots(o.data, overrides, slots, labels)
        if marks:
            labels = _project_marks(o.data, marks, slots, labels)
        report[part] = {slots[i]: int(c) for i, c in enumerate(np.bincount(labels, minlength=len(slots)))}
        soft_labels = {i for i, slot in enumerate(slots) if slot in soft_slots}
        map_palette(o.data, [atlas[s] for s in slots], labels, mat, config.get("smooth_angle", 35), soft_labels)
        if emissive_slots.intersection(slots):
            mask = np.isin(labels, [i for i, slot in enumerate(slots) if slot in emissive_slots])
            if mask.any():
                o.data.materials.append(glow)
                o.data.polygons.foreach_set("material_index", mask.astype(np.int32))
    return report
