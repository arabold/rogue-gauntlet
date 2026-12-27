"""Restyle finished armor and helmets from poor to regal: colors, torn hems, patches and rust, embroidery and inlay.

Each look in `grade_styles.py` reopens its model, takes parts away, borrows others from another suit (all share the hero's
rig, so a part fits every suit) and reshapes some. Art is cut into the faces it crosses and only recolors them."""

import json
import re
from math import atan2, cos, degrees, radians, sin
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))

from costumes import grade_styles as styles

ASSETS = HERE.parents[1] / "assets"
KINDS = json.loads((HERE.parent / "items/material_kinds.json").read_text())["atlas"]
# Models that have no Blender source of their own.
SHIPPED = {
    "wizard_hat": "custom-items/armor/helmet/hedgewitch_hat.glb", "bear_hood": "custom-items/armor/helmet/bear_hood.glb",
}
# The source of the helmet that no item wears unchanged.
CATHEDRAL = HERE / "helmet_lineups/ironward_cathedral_helm/ironward_cathedral_helm.blend"
# How far a torn edge is raised from notch to notch.
RAGS = (0, .60, .10, 1, .25, 0, .75, .15, .45, .05, .90)
CHIPS = (0, 0, 1, 0, 0, 0, .7, 0, 0)
# Rows and bands stop this many degrees beside the front, where a suit is open and its edges climb.
OPEN = 36
# A band ends where the edge it follows jumps by more than this.
JUMP = .07
STEP = 3


def turn_of(point):
    """The angle of a point around the body: 0 in front, 90 on its left, 180 behind."""
    return degrees(atan2(point.x, -point.y)) % 360


class Piece:
    """One part while its art is cut in. A place on it is an angle and a height; seen from above, the height is the
    distance inward, as minus the radius, so the same art runs along a hat's brim."""

    def __init__(self, obj, center=(0, 0), top=False):
        import bmesh
        from mathutils import Vector

        self.obj, self.center, self.top = obj, Vector((*center, 0)), top
        self.bm = bmesh.new()
        self.bm.from_mesh(obj.data)
        self.uv = self.bm.loops.layers.uv.active
        self._measure()

    def height(self, point):
        return -point.to_2d().length if self.top else point.z

    def _measure(self):
        """Find the outer edge all around: the lowest height at which any edge crosses each direction."""
        self.edge = [None] * (360 // STEP)
        for edge in self.bm.edges:
            a, b = (vert.co - self.center for vert in edge.verts)
            start, end = turn_of(a), turn_of(b)
            turn = (end - start + 180) % 360 - 180
            if abs(turn) > 120:
                continue
            first, last = sorted((start, start + turn))
            for index in range(int(first // STEP), int(last // STEP) + 2):
                angle = index * STEP
                if not first - 1e-3 <= angle <= last + 1e-3:
                    continue
                s, c = sin(radians(angle)), -cos(radians(angle))
                da, db = a.x * c - a.y * s, b.x * c - b.y * s
                point = a if abs(da - db) < 1e-9 else a.lerp(b, min(1, max(0, da / (da - db))))
                low, slot = self.height(point), index % len(self.edge)
                self.edge[slot] = low if self.edge[slot] is None else min(low, self.edge[slot])

    def hem(self, angle):
        """The height of the outer edge at an angle, or None beside the piece."""
        at = angle % 360 / STEP
        low, high = self.edge[int(at) % len(self.edge)], self.edge[(int(at) + 1) % len(self.edge)]
        if low is None or high is None:
            return low if high is None else high
        return low + (high - low) * (at - int(at))

    def _outer(self, face, point):
        if self.top:
            return face.normal.z > .15
        # A dome's crown faces up, not out.
        return point.x * face.normal.x + point.y * face.normal.y > .05 * point.to_2d().length or face.normal.z > .5

    def _faces(self, angles, heights):
        """The outer faces that reach into a window of angles and heights."""
        middle, half = sum(angles) / len(angles), (max(angles) - min(angles)) / 2
        found = []
        for face in self.bm.faces:
            points = [vert.co - self.center for vert in face.verts]
            if not self._outer(face, sum(points, points[0] * 0) / len(points)):
                continue
            turns = [(turn_of(p) - middle + 180) % 360 - 180 for p in points]
            if min(turns) < half and max(turns) > -half and max(turns) - min(turns) < 180 \
                    and min(map(self.height, points)) < max(heights) and max(map(self.height, points)) > min(heights):
                found.append(face)
        return found

    def _cut(self, faces, at, normal):
        import bmesh

        geometry = set(faces)
        for face in faces:
            geometry.update(face.edges, face.verts)
        result = bmesh.ops.bisect_plane(self.bm, geom=list(geometry), dist=1e-4, plane_co=at, plane_no=normal)
        return [item for item in result["geom"] if isinstance(item, bmesh.types.BMFace)]

    def _paint(self, faces, color):
        u, row, light, dark = color
        for face in faces:
            for loop in face.loops:
                v = (1 - loop[self.uv].uv.y) * 4 % 1
                loop[self.uv].uv = (u, 1 - (row + light + (dark - light) * v) / 4)

    def ink(self, outline, color):
        """Cut a convex outline of `(angle, height)` into the outer faces and color its inside."""
        from mathutils import Vector

        def point(a, h):
            radius, z = (-h, 0) if self.top else (.5, h)
            return Vector((radius * sin(radians(a)), -radius * cos(radians(a)), z)) + self.center

        faces = self._faces([a for a, _ in outline], [h for _, h in outline])
        middle = point(sum(a for a, _ in outline) / len(outline), sum(h for _, h in outline) / len(outline))
        planes = []
        for a, b in zip(outline, outline[1:] + outline[:1]):
            start, end = point(*a), point(*b)
            out = Vector((0, 0, 1)) if self.top else ((start + end) / 2 - self.center) * Vector((1, 1, 0))
            normal = (end - start).cross(out).normalized()
            planes.append((start, normal if (middle - start).dot(normal) > 0 else -normal))
        self._stencil(faces, planes, color)

    def _stencil(self, faces, planes, color):
        for at, normal in planes:
            faces = self._cut(faces, at, normal)
        self._paint([face for face in faces if all((face.calc_center_median() - at).dot(normal) > 0 for at, normal in planes)], color)

    def draw(self, shape, angle, height, size, turn, color):
        """Draw a unit outline around a place, sized in metres."""
        c, s = cos(radians(turn)), sin(radians(turn))
        wide = degrees(size / (max(.12, -height) if self.top else .486))
        self.ink([(angle + (x * c - y * s) * wide, height + (x * s + y * c) * size) for x, y in shape], color)

    def mark(self, color, shape, angle, above, size, turn):
        """Draw above the outer edge."""
        if (low := self.hem(angle)) is not None:
            self.draw(shape, angle, low + above, size, turn, color)

    def spot(self, color, shape, angle, height, size, turn):
        self.draw(shape, angle, height, size, turn, color)

    def _around(self, count):
        gap = 0 if self.top else OPEN
        return [angle for index in range(count) if gap <= (angle := 360 * (index + .5) / count) <= 360 - gap]

    def row(self, color, shape, above, size, count):
        """Repeat an outline along the outer edge."""
        for angle in self._around(count):
            near = [self.hem(angle + side) for side in (-STEP * 2, STEP * 2)]
            if None not in near and abs(near[0] - near[1]) < JUMP:
                self.mark(color, shape, angle, above, size, 0)

    def stars(self, color, shape, height, size, count):
        for angle in self._around(count):
            self.draw(shape, angle, height, size, 0, color)

    def band(self, color, above, width, step=12):
        """A line of even width along the outer edge."""
        for middle in self._around(360 // step):
            a, b = middle - step / 2, middle + step / 2
            low, high = self.hem(a), self.hem(b)
            if low is not None and high is not None and abs(low - high) < JUMP:
                self.ink([(a, low + above), (b, high + above), (b, high + above + width), (a, low + above + width)], color)

    def tear(self, amount, lifts=RAGS, step=9):
        """Draw the outer edge in by uneven notches, both layers of the cloth together."""
        from mathutils import Vector

        reach = max(.10, amount * 1.6)
        count = round(360 / step)
        for index in range(count // 2):
            near = [f for f in self.bm.faces if any(self.height(v.co - self.center) < (self.hem(turn_of(v.co - self.center)) or -9) + reach * .5 for v in f.verts)]
            self._cut(near, self.center, Vector((cos(radians(index * step)), sin(radians(index * step)), 0)))
        for vert in self.bm.verts:
            point = vert.co - self.center
            angle, height = turn_of(point), self.height(point)
            low = self.hem(angle)
            if low is None or height >= low + reach:
                continue
            at = angle / step
            i = int(at)
            lift = lifts[i % count % len(lifts)] * (i + 1 - at) + lifts[(i + 1) % count % len(lifts)] * (at - i)
            lift *= amount * min(1, (low + reach - height) / reach)
            if self.top:
                vert.co.x, vert.co.y = (vert.co.xy - self.center.xy) * (1 + lift / height) + self.center.xy
            else:
                vert.co.z += lift
        self._measure()

    def cone(self, above, stretch, lean=0):
        """Stretch or crush everything above a height, leaning it back."""
        for vert in self.bm.verts:
            if (over := vert.co.z - above) > 0:
                vert.co.z = above + over * stretch
                vert.co.y += over * lean
        self._measure()

    def brim(self, inner, lift, lobes=0, turn=0, wide=1):
        """Widen a hat's brim outside a radius and bend its rim up, evenly or in lobes."""
        for vert in self.bm.verts:
            radius = vert.co.to_2d().length
            if radius > inner and vert.co.z < .75:
                out = (radius - inner) / .45
                wave = (1 + cos(radians(lobes * (turn_of(vert.co) - turn)))) / 2 if lobes else 1
                vert.co.x, vert.co.y = vert.co.xy * (1 + (wide - 1) * min(1, out))
                vert.co.z += lift * wave * out * out
        self._measure()

    def chip(self, amount):
        self.tear(amount, CHIPS)

    def paint(self, color):
        self._paint(self.bm.faces, color)

    def finish(self):
        import bmesh

        bmesh.ops.triangulate(self.bm, faces=[face for face in self.bm.faces if len(face.verts) > 4])
        self.bm.to_mesh(self.obj.data)
        self.bm.free()


def source_cell(u, v, roles):
    """The key of a face corner's cell and its place from light to dark."""
    named = [cell for cells in roles.values() for cell in cells]
    if any(isinstance(cell, float) for cell in named):
        return min((cell for cell in named if isinstance(cell, float)), key=lambda cell: abs(cell - u)), min(1, max(0, ((1 - v) - .05) / .42))
    return (int((1 - v) * 4), int(u * 8)), (1 - v) * 4 % 1


class Palette:
    """The cells of the shared texture a look draws, and what each is made of. A cell is the same color across, so a
    second material draws it from the right half: its key counts sixteen columns."""

    def __init__(self):
        self.kinds = {}

    def _slot(self, row, column, kind):
        for key in (f"{column * 2},{row}", f"{column * 2 + 1},{row}"):
            if self.kinds.setdefault(key, kind) == kind:
                return key
        raise ValueError(f"palette cell {column},{row} already has two materials, not {kind}")

    def own(self, model, row, column):
        """Keep a cell the model draws itself, with its material; returns the place across the texture."""
        table = KINDS.get(styles.FINISHED_AS.get(model, model), {})
        return self._u(self._slot(row, column, table[f"{column},{row}"]))

    def swatch(self, name):
        row, column, light, dark, kind = styles.SWATCHES[name]
        return self._u(self._slot(row, column, kind)), row, light, dark

    def _u(self, key):
        return (int(key.split(",")[0]) + (.96 if int(key.split(",")[0]) % 2 == 0 else .32)) / 16


def recolor(parts, model, colors, palette):
    """Move each role's faces to its swatch on the shared texture."""
    roles = styles.ROLES[model]
    for part in parts:
        loops = part.data.uv_layers.active.data
        for face in part.data.polygons:
            for index in face.loop_indices:
                loop = loops[index]
                cell, shade = source_cell(*loop.uv, roles)
                role = next((role for role, cells in roles.items() if cell in cells), None)
                if role in colors:
                    u, row, light, dark = palette.swatch(colors[role])
                    loop.uv = (u, 1 - (row + light + (dark - light) * shade) / 4)
                elif isinstance(cell, float):
                    raise ValueError(f"{model}: no color for the role {role} ({cell})")
                else:
                    loop.uv = (palette.own(model, *cell), loop.uv.y)


def named(part, target):
    target = target.removeprefix("top:")
    return part.name.endswith(target) or part.name.startswith(target)


def side(part):
    return 1 if re.search("LeftShoulder|LeftPauldron|IronShoulder", part.name) else -1 if re.search("RightShoulder|RightPauldron", part.name) else 0


def borrow(model, targets, colors, palette, material, rig, uv_name, place=None):
    """Copy parts of another suit. `place` stands them elsewhere as (position, size, turns in degrees)."""
    import bpy
    from mathutils import Euler, Matrix, Vector

    with bpy.data.libraries.load(str(HERE / model / (model + ".blend"))) as (source, target):
        target.objects = [name for name in source.objects if any(name.endswith(t) for t in targets)]
    parts = list(target.objects)
    if len(parts) < len(targets):
        raise ValueError(f"{model} has only {[part.name for part in parts]} of {targets}")
    recolor(parts, model, colors, palette)
    for part in parts:
        bpy.context.scene.collection.objects.link(part)
        part.parent = rig
        for modifier in part.modifiers:
            if modifier.type == "ARMATURE":
                modifier.object = rig
        part.data.uv_layers.active.name = uv_name
        part.data.materials.clear()
        part.data.materials.append(material)
        if place:
            at, size, turns = place
            points = [vert.co for vert in part.data.vertices]
            middle = sum(points, Vector()) / len(points)
            part.data.transform(Matrix.Translation(at) @ Euler([radians(t) for t in turns]).to_matrix().to_4x4() @ Matrix.Scale(size, 4) @ Matrix.Translation(-middle))
    return parts


def crown(color, height, radius, points, tall, back=.02):
    """A ring of points standing on a head, wider at the top."""
    import bpy
    import bmesh

    mesh = bpy.data.meshes.new("Crown")
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    u, row, light, dark = color

    def ring(scale, z, deep):
        return [bm.verts.new((sin(radians(360 * i / (points * 2))) * (radius * scale - deep), back - cos(radians(360 * i / (points * 2))) * (radius * scale - deep),
                              height + (z if i % 2 else z * .45))) for i in range(points * 2)]

    foot, tip, tip_in, foot_in = ring(1, 0, 0), ring(1.10, tall, 0), ring(1.10, tall, .045), ring(1, 0, .045)
    for lower, upper in ((foot, tip), (tip, tip_in), (tip_in, foot_in), (foot_in, foot)):
        for i in range(points * 2):
            j = (i + 1) % (points * 2)
            face = bm.faces.new((lower[i], lower[j], upper[j], upper[i]))
            for loop in face.loops:
                shade = 1 - min(1, max(0, (loop.vert.co.z - height) / tall))
                loop[uv].uv = (u, 1 - (row + light + (dark - light) * shade) / 4)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("Crown", mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def plume(color, tall, lift, count=7):
    """A comb of blunt tufts over a helmet, from the brow to the neck."""
    import bpy
    import bmesh

    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    u, row, light, dark = color
    outline = []
    for i in range(count * 2 + 1):
        angle = radians(-58 + 150 * i / (count * 2))
        outline.append((angle, .16 * tall * (1 if i % 2 else .74) * (.55 + .45 * sin(3.14159 * (i + 1) / (count * 2 + 2)))))
    rings = []
    for angle, height in outline:
        rings.append([bm.verts.new((x, .02 + sin(angle) * (.53 + h), lift + .52 + cos(angle) * (.55 + h))) for x, h in ((-.055, -.04), (-.075, height * .6), (0, height), (.075, height * .6), (.055, -.04))])
    for a, b in zip(rings, rings[1:]):
        for i in range(5):
            j = (i + 1) % 5
            face = bm.faces.new((a[i], a[j], b[j], b[i]))
            for loop, shade in zip(face.loops, [(1, .45, 0, .45, 1)[k] for k in (i, j, j, i)]):
                loop[uv].uv = (u, 1 - (row + light + (dark - light) * shade) / 4)
    for end in (rings[0], rings[-1]):
        for loop in bm.faces.new(end).loops:
            loop[uv].uv = (u, 1 - (row + dark) / 4)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("Plume")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("Plume", mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def grow(part, size, lift=0):
    """Enlarge a part around its foot."""
    from mathutils import Matrix, Vector

    points = [vert.co for vert in part.data.vertices]
    middle = sum(points, Vector()) / len(points)
    foot = Vector((middle.x, middle.y, min(p.z for p in points)))
    part.data.transform(Matrix.Translation(foot + Vector((0, 0, lift))) @ Matrix.Scale(size, 4) @ Matrix.Translation(-foot))


def restyle(parts, rig, name):
    """Give a model the look `name`; returns its parts and the material of each cell they draw."""
    model, tier, colors, *own = styles.LOOKS[name]
    inks = {**styles.INKS, "inlay": styles.ACCENT.get(tier), **(own[0] if own else {})}
    build = styles.BUILDS.get(name, {})
    palette, material = Palette(), parts[0].data.materials[0]
    art = [*styles.ART[model].get(tier, []), *build.get("art", [])]
    away = [t for target, operation, *_ in art if operation == "drop" for t in ([target] if isinstance(target, str) else target)] + list(build.get("drop", ()))
    parts = [part for part in parts if not any(named(part, target) for target in away)]
    recolor(parts, model, colors, palette)
    for source, targets, own_colors, *place in build.get("add", []):
        if source == "CREST":
            parts.append(plume(palette.swatch(targets), own_colors, *place))
            parts[-1].data.uv_layers.active.name = parts[0].data.uv_layers.active.name
            parts[-1].data.materials.append(material)
            continue
        parts += borrow(source, targets, own_colors, palette, material, rig, parts[0].data.uv_layers.active.name, *place)
    for color, *measures in build.get("crown", []):
        parts.append(crown(palette.swatch(color), *measures))
        parts[-1].data.uv_layers.active.name = parts[0].data.uv_layers.active.name
        parts[-1].data.materials.append(material)
    for target, measures in build.get("grow", {}).items():
        for part in parts:
            if named(part, target):
                grow(part, *measures)
    for part in parts:
        pieces = {}
        for target, operation, *measures in art:
            targets = (target,) if isinstance(target, str) else target
            if operation == "drop" or not any(named(part, t) for t in targets):
                continue
            top = targets[0].startswith("top:")
            if top not in pieces:
                for other in pieces.values():
                    other.finish()
                pieces = {top: Piece(part, (.42 * side(part), 0), top)}
            if operation not in ("tear", "chip", "cone", "brim"):
                measures[0] = palette.swatch(inks.get(measures[0], measures[0]))
            getattr(pieces[top], operation)(*measures)
        for piece in pieces.values():
            piece.finish()
    return parts, palette.kinds


def load(model):
    """Open a model's parts, and the rig they hang on if it is a suit."""
    import bpy
    import bmesh

    if model == "cathedral_helm":
        bpy.ops.wm.open_mainfile(filepath=str(CATHEDRAL))
        return list(bpy.data.collections["COL_Headgear"].objects), None
    if model not in SHIPPED:
        bpy.ops.wm.open_mainfile(filepath=str(HERE / model / (model + ".blend")))
        return [*bpy.data.collections["COL_Torso"].objects, *bpy.data.collections["COL_Limbs"].objects], bpy.data.objects["ARM_Hero"]
    # The shared texture comes with any suit.
    bpy.ops.wm.open_mainfile(filepath=str(HERE / "steel_plate" / "steel_plate.blend"))
    material = bpy.data.collections["COL_Torso"].objects[0].data.materials[0]
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    bpy.ops.import_scene.gltf(filepath=str(ASSETS / SHIPPED[model]), bone_heuristic="BLENDER")
    rig = next((obj for obj in bpy.context.scene.objects if obj.type == "ARMATURE"), None)
    whole = next(obj for obj in bpy.context.scene.objects if obj.type == "MESH" and "Icosphere" not in obj.name)
    mesh = whole.data
    if rig is None:
        mesh.transform(whole.matrix_world)
        whole.parent = None
        whole.matrix_world.identity()
    while len(mesh.uv_layers) > 1:
        mesh.uv_layers.remove(mesh.uv_layers[-1])
    mesh.materials.clear()
    mesh.materials.append(material)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    for face in bm.faces:
        face.material_index, face.smooth = 0, True
    bm.to_mesh(mesh)
    bm.free()
    if "custom_normal" in mesh.attributes:
        mesh.attributes.remove(mesh.attributes["custom_normal"])
    mesh.set_sharp_from_angle(angle=radians(38))
    bpy.ops.object.select_all(action="DESELECT")
    whole.select_set(True)
    bpy.context.view_layer.objects.active = whole
    bpy.ops.mesh.separate(type="LOOSE")
    parts = [obj for obj in bpy.context.selected_objects if obj.type == "MESH"]
    for part in parts:
        # The coats are far denser than any other suit.
        if (faces := len(part.data.polygons)) > 900:
            thin = part.modifiers.new("Thin", "DECIMATE")
            thin.ratio = .5
            bpy.context.view_layer.objects.active = part
            bpy.ops.object.modifier_move_to_index(modifier="Thin", index=0)
            bpy.ops.object.modifier_apply(modifier="Thin")
        part.name = f"F{faces}z{min(v.co.z for v in part.data.vertices):.1f}"
    return parts, rig


def snug(parts, amount):
    """Draw a helmet in toward the hero's head where it stands further off than a hood needs to."""
    if not amount:
        return

    from mathutils import Vector

    from costumes.headgear import SKULL, fit

    # Over the crown the skull is measured outward from its middle, as (upward angle, distance).
    dome = [(atan2(height - .50, radius), Vector((radius, height - .50)).length) for height, radius in SKULL if height > .50]
    dome.insert(0, (0, fit(.50, 0)))

    def reach(away):
        rise = atan2(away.z, away.to_2d().length)
        return next(near + (far - near) * (rise - low) / (high - low) for (low, near), (high, far) in zip(dome, dome[1:]) if rise <= high + 1e-6)

    for part in parts:
        for vertex in part.data.vertices:
            point = vertex.co
            middle = Vector((0, 0, min(point.z, .50)))
            away = point - middle
            gap = away.length - (fit(point.z, 0) if point.z < .50 else reach(away))
            # The collar below stays on the shoulders.
            share = max(0, min(1, (point.z + .05) / .15))
            # What lies too close is let out a little, so the head never shows through.
            vertex.co = point - away.normalized() * max(-.03, min(amount, (gap - .05) / 2)) * share


def stage(output, names):
    """Restyle each model, worn and as a pickup, with the material of every palette cell it draws."""
    from blender.wearable import export, export_display

    for name in names:
        parts, rig = load(styles.LOOKS[name][0])
        limbs = {part.name for part in parts if part.users_collection[0].name == "COL_Limbs"}
        parts, kinds = restyle(parts, rig, name)
        snug(parts, styles.SNUG.get(styles.LOOKS[name][0], 0))
        print("GRADE", name, sum(len(p.vertices) - 2 for part in parts for p in part.data.polygons), "triangles")
        export(parts, output / (name + ".glb"), name, rig)
        display = output / (name + "_display.glb"), name + "Display"
        if rig:
            export_display([part for part in parts if part.name not in limbs], [part for part in parts if part.name in limbs], *display)
        else:
            export(parts, *display, ground=True)
        (output / (name + ".json")).write_text(json.dumps(kinds))


if __name__ == "__main__":
    job = json.loads(Path(sys.argv[-1]).read_text())
    stage(Path(job["output"]), job["names"])
