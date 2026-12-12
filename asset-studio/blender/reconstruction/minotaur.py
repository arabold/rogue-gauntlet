"""Fit the Minotaur's authored facial details to the reconstructed head in rest space."""
import bmesh
import bpy
import numpy as np

from prefabs.creatures import minotaur
from .color import map_palette


def _seat_cheeks(bm):
    # Tuck the remaining snout edge just under the bevel so it cannot break through the new silhouette.
    for v in bm.verts:
        if v.co.z < 3.125 and abs(v.co.x) < .30:
            v.co.x *= 1 - .075 * min(1, max(0, (-v.co.y - .76) / .05))


def _fit_strap(strap):
    for v in strap.vertices:
        x, y, z = v.co
        t = max(0, min(1, (-y - .27) / .14, (x + .6) / .42, (.9 - x) / .35, (2.62 - z) / .31))
        v.co.y -= .077 * t
    strap.update()


def rebuild(parts, atlas):
    # The front strap shares the shoulder plate mesh. Seat it outside the expanded chest,
    # tapering the adjustment into the plate and keeping the rear strap untouched.
    strap = parts["Pauldron"].data
    if not strap.get("strap_fitted"):
        _fit_strap(strap)
        strap["strap_fitted"] = True
    head, ring = parts["Head"], parts["Ring"]
    bm = bmesh.new()
    bm.from_mesh(head.data)
    uv = bm.loops.layers.uv["Palette"]
    # The old nose is open behind the ring. Trim inside the replacement shell, retaining the brow ridge.
    bmesh.ops.bisect_plane(bm, geom=[*bm.verts, *bm.edges, *bm.faces], plane_co=(0, -.855, 0),
                           plane_no=(0, 1, 0), clear_inner=True, dist=1e-5)
    if not head.data.get("snout_trimmed"):
        _seat_cheeks(bm)
    for f in bm.faces:
        if any(abs(f.loops[0][uv].uv.x - atlas[s]["u"]) < 1e-5 for s in ("dark", "muzzle")):
            for loop in f.loops:
                loop[uv].uv.x = atlas["hide"]["u"]
    bm.to_mesh(head.data)
    head.data["snout_trimmed"] = True
    bm.free()

    def install(name, bm, slots, angle):
        obj = parts.get(name)
        if not obj:
            obj = ring.copy()
            obj.name = head.name.removesuffix("Head") + name
            ring.users_collection[0].objects.link(obj)
            parts[name] = obj
        mesh = bpy.data.meshes.new(obj.name)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        bm.to_mesh(mesh)
        bm.free()
        mesh.update()
        old = obj.data
        obj.data = mesh
        if not old.users:
            bpy.data.meshes.remove(old)
        mesh.name = obj.name
        obj.vertex_groups.new(name="head").add(list(range(len(mesh.vertices))), 1, "REPLACE")
        names = sorted(set(slots))
        map_palette(mesh, [atlas[s] for s in names], np.array([names.index(s) for s in slots]),
                    head.data.materials[0], angle)

    for name, builder in (("Muzzle", minotaur.muzzle), ("Ring", minotaur.ring)):
        vertices, faces, slots = builder()
        bm = bmesh.new()
        verts = [bm.verts.new(p) for p in vertices]
        for face in faces:
            bm.faces.new([verts[i] for i in face])
        install(name, bm, slots, 31)
    for sign, side in ((1, "L"), (-1, "R")):
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1)
        for v in bm.verts:
            x, y, z = v.co
            v.co = (sign*(.203 + .048*x), -.751 + .047*y, 3.170 + .054*z)
        install("Eye_"+side, bm, ["dark"]*len(bm.faces), 60)
