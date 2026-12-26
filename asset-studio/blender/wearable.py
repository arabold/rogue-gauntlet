"""Shared Blender authoring and export for costumes on the hero bind."""

from math import cos, copysign, pi, radians, sin
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Vector

from core.color_math import ramp_coordinates


ROOT = Path(__file__).resolve().parents[2]
ATLAS = ROOT / "assets/kaykit-dungeon-remastered/dungeon_texture.png"


def collection(name):
    result = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(result)
    return result


def use_collection(obj, target):
    for existing in list(obj.users_collection):
        existing.objects.unlink(obj)
    target.objects.link(obj)


def material():
    atlas = bpy.data.images.load(str(ATLAS))
    atlas.name = "dungeon_texture"
    atlas.pack()
    result = bpy.data.materials.new("Dungeon palette")
    result.use_nodes = True
    nodes = result.node_tree.nodes
    texture = nodes.new("ShaderNodeTexImage")
    texture.image = atlas
    texture.extension = "EXTEND"
    shader = nodes.get("Principled BSDF")
    result.node_tree.links.new(texture.outputs["Color"], shader.inputs["Base Color"])
    shader.inputs["Roughness"].default_value = .85
    return result


def rigid(bone):
    return [(bone, 1)]


def outline(radius_x, radius_y, sides=12, square=.78):
    for index in range(sides):
        angle = 2 * pi * index / sides
        x, y = sin(angle), -cos(angle)
        yield (radius_x * copysign(abs(x) ** square, x),
               radius_y * copysign(abs(y) ** square, y))


class Wearable:
    """An editable set of parts with a shared atlas and game-compatible skin."""

    def __init__(self, rig, swatches, regions):
        self.rig = rig
        self.swatches = swatches
        self.parts = {region: [] for region in regions}
        self.groups = {region: collection("COL_" + region) for region in regions}
        self.palette = material()

    def mesh(self, name, zone, vertices, faces, slots, weights=None, crease=None):
        geometry = bpy.data.meshes.new(name)
        geometry.from_pydata(vertices, [], faces)
        bm = bmesh.new()
        bm.from_mesh(geometry)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        if any(not edge.is_manifold for edge in bm.edges):
            raise ValueError(f"{name} has an open or nonmanifold edge")
        if crease is not None:
            for face in bm.faces:
                face.smooth = True
            limit = radians(crease)
            for edge in bm.edges:
                edge.smooth = edge.calc_face_angle() < limit
        bm.to_mesh(geometry)
        bm.free()
        obj = bpy.data.objects.new("SM_" + name, geometry)
        self.groups[zone].objects.link(obj)
        self.parts[zone].append(obj)
        geometry.materials.append(self.palette)
        uv = geometry.uv_layers.new(name="Palette")
        heights = [geometry.vertices[loop.vertex_index].co.z for loop in geometry.loops]
        up_normals = [normal.vector.z for normal in geometry.corner_normals]
        shades = ramp_coordinates(heights, up_normals)
        for polygon, slot in zip(geometry.polygons, slots, strict=True):
            row, column, highlight, shadow = self.swatches[slot]
            for loop in polygon.loop_indices:
                shade = highlight + shades[loop] * (shadow - highlight)
                uv.data[loop].uv = ((column + .48) / 8, 1 - (row + shade) / 4)
        if weights:
            obj.parent = self.rig
            obj.matrix_parent_inverse = self.rig.matrix_world.inverted()
            for name in {name for vertex in weights for name, weight in vertex if weight}:
                group = obj.vertex_groups.new(name=name)
                for i, vertex in enumerate(weights):
                    weight = dict(vertex).get(name, 0)
                    if weight:
                        group.add([i], weight, "REPLACE")
            obj.modifiers.new("Hero skin", "ARMATURE").object = self.rig
        return obj


    def bands(self, name, zone, rings, slots, skin=None, crease=42, sockets=None):
        """Close a series of equal-vertex rings with crease-aware normals. A row's slot can be a list with a color for
        every side, so one surface changes color along its length. `sockets` sinks a side into a hollow of its own
        color, such as a skull's eyes: `{(row, side): (slot, depth)}`. A third entry keeps that share of the
        side's own color around it, for a slit or a hole. `skin` has the weights of each ring, or finds those of a point
        (`hang`)."""
        stride = len(rings[0])
        vertices = [point for row in rings for point in row]
        sides = [[row] * stride if isinstance(row, str) else row for row in slots]
        faces = [tuple(reversed(range(stride)))]
        colors = [sides[0][0]]
        for row in range(len(rings) - 1):
            for j in range(stride):
                a = row * stride + j
                b = row * stride + (j + 1) % stride
                faces.append((a, b, b + stride, a + stride))
                colors.append(sides[row][j])
        faces.append(tuple(range(len(vertices) - stride, len(vertices))))
        colors.append(sides[-1][0])
        if callable(skin):
            weights = [skin(vertex) for vertex in vertices]
        else:
            weights = [weight for weight in skin for _ in range(stride)] if skin else None
        for (row, side), (slot, depth, *margin) in (sockets or {}).items():
            index = 1 + row * stride + side
            rim = faces[index]
            corners = [Vector(vertices[i]) for i in rim]
            center = sum(corners, Vector()) / 4
            inward = sum((Vector(p) for ring in rings[row:row + 2] for p in ring), Vector()) / (2 * stride) - center
            if margin:
                border = tuple(range(len(vertices), len(vertices) + 4))
                vertices.extend(tuple(corner.lerp(center, margin[0])) for corner in corners)
                if weights:
                    weights.extend(weights[i] for i in rim)
                faces.extend((rim[i], rim[(i + 1) % 4], border[(i + 1) % 4], border[i]) for i in range(4))
                colors.extend([colors[index]] * 4)
                rim = border
            floor = tuple(range(len(vertices), len(vertices) + 4))
            vertices.extend(tuple(corner.lerp(center, margin[0] if margin else .3) + inward.normalized() * depth) for corner in corners)
            if weights:
                weights.extend(weights[i] for i in rim)
            faces[index], colors[index] = floor, slot
            for i in range(4):
                faces.append((rim[i], rim[(i + 1) % 4], floor[(i + 1) % 4], floor[i]))
                colors.append(slot)
        return self.mesh(name, zone, vertices, faces, colors, weights, crease=crease)

    def horn(self, name, zone, path, radii, slots, bone=None, sides=8, crease=42):
        """Sweep a round section along `path`: horns, tusks, spikes and crystals. A small last radius makes the tip.
        Headgear mounts whole on the head and names no `bone`."""
        points = [Vector(point) for point in path]
        across, rings = None, []
        for index, (point, radius) in enumerate(zip(points, radii, strict=True)):
            along = (points[min(index + 1, len(points) - 1)] - points[max(index - 1, 0)]).normalized()
            if across is None:
                across = along.cross(Vector((0, 1, 0)) if abs(along.y) < .9 else Vector((1, 0, 0)))
            across = (across - along * across.dot(along)).normalized()
            other = along.cross(across)
            rings.append([tuple(point + across * (radius * cos(2 * pi * side / sides))
                                + other * (radius * sin(2 * pi * side / sides))) for side in range(sides)])
        return self.bands(name, zone, rings, slots, [rigid(bone)] * len(rings) if bone else None, crease)


    def trunk(self, name, rows, slots, skin, zone="Torso"):
        rings = [[(x, y + depth, z) for x, y in outline(width, radius)]
                 for z, width, radius, depth in rows]
        return self.bands(name, zone, rings, slots, skin)


    def relief(self, name, zone, outline_points, material_slot, bone=None, edge=None, inset=.10, wall=.021):
        """Bevel a sculpted plate between a hidden back and a smaller outer face."""
        points = [Vector(point) for point in outline_points]
        center = sum(points, Vector()) / len(points)
        back = [(x, y + wall, z) for x, y, z in points]
        face = [tuple(point.lerp(center, inset) + Vector((0, -.014, 0))) for point in points]
        skin = [rigid(bone)] * 3 if bone else None
        return self.bands(name, zone, [back, points, face], [material_slot, edge or material_slot, material_slot],
                     skin, crease=None)

    def hang(self, drape):
        """Add the bones of a `core.cloth.Drape` to the suit and return its `weights`, a skin for `bands` and
        `lined_cloth`."""
        bpy.context.view_layer.objects.active = self.rig
        bpy.ops.object.mode_set(mode="EDIT")
        bones, into = self.rig.data.edit_bones, self.rig.matrix_world.inverted()
        for names, points in drape.chains():
            above = bones[drape.parent]
            for name, head, tail in zip(names, points, points[1:]):
                bone = bones.new(name)
                bone.head, bone.tail = into @ Vector(head), into @ Vector(tail)
                bone.parent, above = above, bone
        bpy.ops.object.mode_set(mode="OBJECT")
        return drape.weights

    def lined_cloth(self, name, rows, colors, skin, lining, thickness=.032, zone="Torso"):
        """Give curved cloth panels an inner surface and stitched, closed outer edges. A row's color can be a list with
        one for every column, for a panel with a border. `skin` has the weights of each point, or finds them (`hang`)."""
        width = len(rows[0])
        outer = [point for row in rows for point in row]
        count = len(outer)
        inner = [(x * (1 - thickness), y * (1 - thickness), z - .018) for x, y, z in outer]
        faces, slots = [], []
        for row, color in enumerate(colors):
            for column in range(width - 1):
                i = row * width + column
                face = (i, i + 1, i + width + 1, i + width)
                faces.extend([face, tuple(index + count for index in reversed(face))])
                slots.extend([color if isinstance(color, str) else color[column], lining])

        boundary = list(range(width))
        boundary += [row * width + width - 1 for row in range(1, len(rows))]
        boundary += list(range(count - 2, count - width - 1, -1))
        boundary += [row * width for row in range(len(rows) - 2, 0, -1)]
        for start, end in zip(boundary, boundary[1:] + boundary[:1]):
            faces.append((start, end, end + count, start + count))
            slots.append(lining)

        if callable(skin):
            weights = [skin(point) for point in outer] * 2
        else:
            weights = [entry for row in skin for entry in row] * 2 if skin else None
        self.mesh(name, zone, outer + inner, faces, slots, weights, crease=38)


def export_display(torso, limbs, target, name, layers=None):
    """Show the complete shoulder silhouette without sleeves or the underlying hero. `layers` names the closed shells to
    open at the neck and arms, if not `armor_display`'s own."""
    plates = [obj for obj in limbs if "Shoulder" in obj.name or "Pauldron" in obj.name]
    export(torso + plates, target, name, ground=True, torso_count=len(torso), layers=layers)


def export(objects, target, name, rig=None, ground=False, torso_count=0, layers=None):
    """Keep separate parts in the source and merge them into one draw surface for the game."""
    bpy.ops.object.select_all(action="DESELECT")
    matrix = Matrix.Identity(4)
    if ground:
        bottom = min((obj.matrix_world @ vert.co).z for obj in objects for vert in obj.data.vertices)
        matrix.translation.z = -bottom
    copies = []
    for original in objects:
        obj = original.copy()
        obj.data = original.data.copy()
        bpy.context.scene.collection.objects.link(obj)
        if rig is None:
            obj.parent=None
            obj.modifiers.clear()
            obj.vertex_groups.clear()
        obj.matrix_world = original.matrix_world
        obj.select_set(True)
        copies.append(obj)
    if torso_count:
        from blender.armor_display import LAYERS, hollow
        hollow(copies[:torso_count], layers or LAYERS)
    if ground:
        for obj in copies:
            obj.matrix_world = matrix @ obj.matrix_world
    combined = copies[0]
    bpy.context.view_layer.objects.active = combined
    bpy.ops.object.join()
    combined.name = name
    combined.data.name = name
    if rig:
        rig.select_set(True)
    bpy.ops.export_scene.gltf(filepath=str(target),export_format="GLB",use_selection=True,
                              export_yup=True,export_animations=False,export_normals=True)
    bpy.data.objects.remove(combined,do_unlink=True)


def load_rig(hero):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    # Use the shipped hero as the stable bind-pose donor.
    bpy.ops.import_scene.gltf(filepath=str(ROOT / "assets/custom-heroes" / f"{hero}.glb"),bone_heuristic="BLENDER")
    rig, = (obj for obj in bpy.context.scene.objects if obj.type=="ARMATURE")
    for obj in list(bpy.context.scene.objects):
        if obj != rig:
            bpy.data.objects.remove(obj,do_unlink=True)
    rig.animation_data_clear()
    rig.name="ARM_Hero"
    rig.show_in_front=True
    use_collection(rig,collection("COL_HeroBind"))
    return rig


def run_job(job, *, donor, stem, swatches, budgets, names, model, helmet=None):
    """Model a staged source or export the separately saved editable Blender file."""
    output = Path(job["output"])
    if job.get("model"):
        rig = load_rig(donor)
        wearable = Wearable(rig, swatches, budgets)
        model(wearable)
        bpy.ops.wm.save_as_mainfile(filepath=str(output / f"{stem}.blend"))
        parts = wearable.parts
    else:
        rig = bpy.data.objects["ARM_Hero"]
        parts = {region: list(bpy.data.collections["COL_" + region].objects) for region in budgets}

    bpy.context.view_layer.update()
    for region, objects in parts.items():
        for obj in objects:
            obj.data.calc_loop_triangles()
        count = sum(len(obj.data.loop_triangles) for obj in objects)
        if count > budgets[region]:
            raise ValueError(f"{region}: {count} triangles exceeds {budgets[region]}")
        print(f"{region}: {count} triangles")

    torso, limbs = parts["Torso"], parts["Limbs"]
    export(torso + limbs, output / "worn.glb", names[0], rig)
    export_display(torso, limbs, output / "body.glb", names[1])
    if helmet is not None:
        head = parts[helmet]
        export(head, output / "helmet.glb", names[2])
        export(head, output / "helmet_display.glb", names[3], ground=True)
