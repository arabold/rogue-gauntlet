"""Replace the reconstructed lower face with a continuous jaw and recessed mouth."""
import math

import bmesh
import numpy as np

from .color import map_palette


def rebuild(parts, atlas):
    head = parts["Head"]
    if head.data.get("hollow_jaw"):
        return
    bm = bmesh.new()
    bm.from_mesh(head.data)
    # Retain the nose, eye sockets and brow line. Weld split corners along the cut alone.
    z = 1.36
    bmesh.ops.bisect_plane(bm, geom=[*bm.verts, *bm.edges, *bm.faces], clear_inner=True,
                           plane_co=(0, 0, z), plane_no=(0, 0, 1), dist=1e-6)
    rim = [v for v in bm.verts if abs(v.co.z - z) < 1e-5]
    bmesh.ops.remove_doubles(bm, verts=rim, dist=.0016)
    rim = {v for v in rim if v.is_valid}
    edges = [e for e in bm.edges if all(v in rim for v in e.verts)]
    # The reconstructed ears leave a short break on either side of the skull.
    for side in (-1, 1):
        ends = [v for v in rim if side * v.co.x > 0 and sum(e in edges for e in v.link_edges) == 1]
        if ends:
            if len(ends) != 2:
                raise ValueError("Check the Imp's jaw seam before bridging")
            edges.append(bm.edges.new(ends))

    def ring(width, depth, offset, height, rise=0):
        row = []
        for i in range(-16, 16):
            angle = i * math.pi / 16
            lift = rise * min(1, abs(i / 4)) ** 2
            row.append(bm.verts.new((width * math.sin(angle), offset - depth * math.cos(angle), height + lift)))
        return row

    upper = ring(.351, .369, .012, 1.305, .034)
    lower = ring(.327, .337, -.004, 1.177, .117)
    chin = ring(.278, .287, -.025, 1.13, .037)
    base = ring(.161, .176, -.075, 1.06)
    # The cut also clips two tiny folds below the eyes. Cap those independently.
    outer = {max(rim, key=lambda v: v.co.y)}
    while neighbours := {e.other_vert(v) for v in outer for e in v.link_edges if e in edges} - outer:
        outer.update(neighbours)
    bmesh.ops.holes_fill(bm, edges=[e for e in edges if e.verts[0] not in outer])
    # Round the cheek transition and tuck the old tooth remnants behind it.
    for v in rim:
        x, y, _ = v.co
        if y < -.18:
            cheek = .012 - .37 * math.sqrt(max(0, 1 - (x / .356) ** 2))
            v.co.y = cheek if v in outer else cheek + .035
    border = [bm.edges.new((upper[i-1], upper[i])) for i in range(32)]
    bmesh.ops.bridge_loops(bm, edges=[e for e in edges if e.verts[0] in outer] + border)
    for top, bottom in ((upper, lower), (lower, chin), (chin, base)):
        for i in range(32):
            if top is upper and 12 < i <= 20:
                continue
            bm.faces.new((top[i-1], bottom[i-1], bottom[i], top[i]))
    bm.faces.new(base[::-1])

    # Share the lip vertices with the cheeks. Keep the roof above the tips and the back behind them.
    lip = upper[12:21] + lower[12:21][::-1]
    back = [bm.verts.new((v.co.x * .79, -.13, 1.25 + (v.co.z - 1.25) * .72)) for v in lip]
    for i in range(len(lip)):
        bm.faces.new((lip[i-1], back[i-1], back[i], lip[i])).material_index = 1
    bm.faces.new(back[::-1]).material_index = 1
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    if any(not e.is_manifold for e in bm.edges if any(v.co.z < z - 1e-5 for v in e.verts)):
        raise ValueError("Open edge in Imp jaw")
    bm.to_mesh(head.data)
    bm.free()
    head.vertex_groups["head"].add(list(range(len(head.data.vertices))), 1, "REPLACE")
    labels = np.array([f.material_index for f in head.data.polygons])
    for f in head.data.polygons:
        f.material_index = 0
    map_palette(head.data, [atlas["skin"], atlas["pupil"]], labels, head.data.materials[0], 35)
    head.data["hollow_jaw"] = True
