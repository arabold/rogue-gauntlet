"""Cut parts of a character's Blender source down to short points, for a palette variant (started by `core/palette_variants.py`).

    blender -b --factory-startup source.blend --python-exit-code 1 --python blender/variant_trim.py -- job.json

Each trim names a palette column (`column`, counted in slot widths across the atlas) and a height (`above`, Blender
units with +Z up): every connected piece of the faces painted in that column above that height is one part, such as one
horn. A part is cut across at `keep` of the way from where its painted faces begin to its tip, taking whatever is past
the cut whatever its color, and the cut is closed by a cone `point` times the cut's radius tall, painted in the column's
color, so the part ends in a short point. The edited scene is saved as `blend` for the base's exporter; the base's
source is never changed.
"""

import json
import sys

import bmesh
import bpy
from mathutils import Vector


def _flood(seeds, admits):
    """The faces reached from `seeds` across shared edges through faces that `admits`."""
    found, stack = set(), list(seeds)
    while stack:
        face = stack.pop()
        if face in found:
            continue
        found.add(face)
        stack += [other for edge in face.edges for other in edge.link_faces if other not in found and admits(other)]
    return found


def _centroid(points):
    points = list(points)
    if not points:
        raise ValueError("a trimmed part has no geometry beside its cut")
    return sum(points, Vector()) / len(points)


def _trim_part(bm, uv, piece, painted, keep, point):
    """Cut one part across and close it with a cone in the part's color."""
    verts = {v for face in piece for v in face.verts}
    edge = [v.co for v in verts if any(face not in painted for face in v.link_faces)]
    root = _centroid(edge)
    tip = max(verts, key=lambda v: (v.co - root).length).co.copy()
    chord = (tip - root).normalized()
    start = min((p - root).dot(chord) for p in edge)
    depth = start + keep * ((tip - root).dot(chord) - start)
    reach = (tip - root).length

    # The cut follows the part's own direction there: from the cross-section just below it to the one just above.
    def along(p):
        return (p - root).dot(chord)

    # The part's whole surface around the cut, whatever its color, but none of the skull its root sits in: faces past
    # just below the cut and nearer the tip than the root is.
    nearby = {v for face in _flood(piece, lambda f: any(along(v.co) > depth - 0.04 for v in f.verts)
                                   and (f.calc_center_median() - tip).length < reach) for v in face.verts}
    below = _centroid(v.co for v in nearby if depth - 0.04 <= along(v.co) <= depth - 0.005)
    above = _centroid(v.co for v in nearby if depth + 0.005 <= along(v.co) <= depth + 0.04)
    axis, centre = (above - below).normalized(), (above + below) / 2

    def offset(p):
        d = p - centre
        return (d - axis * d.dot(axis)).length

    ring = [v.co for v in nearby if abs((v.co - centre).dot(axis)) < 0.03]
    radius = sum(offset(p) for p in ring) / len(ring)
    # Past the cut the part and nothing else: faces near it whose corners pass the plane, within the part's reach, so a
    # skull rising beside the part's root is never taken with it.
    bound = (centre + tip) / 2, (tip - centre).length / 2 + 1.6 * radius
    region = _flood(piece, lambda f: any((v.co - centre).dot(axis) > 0 for v in f.verts)
                    and (f.calc_center_median() - bound[0]).length < bound[1])
    color = next(loop[uv].uv.copy() for face in piece for loop in face.loops)
    geometry = [*region, *{e for f in region for e in f.edges}, *{v for f in region for v in f.verts}]
    cut = [e for e in bmesh.ops.bisect_plane(bm, geom=geometry, plane_co=centre, plane_no=axis, clear_outer=True)["geom_cut"]
           if isinstance(e, bmesh.types.BMEdge)]
    rim = {v for e in cut for v in e.verts}
    if not rim or max(offset(v.co) for v in rim) > 1.6 * radius:
        raise ValueError("a trim's cut runs outside its part; move it further along (raise `keep`)")
    caps = bmesh.ops.edgeloop_fill(bm, edges=cut)["faces"]
    if len(caps) != 1:
        raise ValueError(f"a trim's cut left {len(caps)} openings instead of one; move it further along")
    cone = bmesh.ops.poke(bm, faces=caps)
    for face in cone["faces"]:
        face.smooth = True
        for loop in face.loops:
            loop[uv].uv = color
    for apex in cone["verts"]:
        apex.co += axis * point * sum((e.other_vert(apex).co - apex.co).length for e in apex.link_edges) / len(apex.link_edges)


def trim(job):
    for obj in bpy.data.collections[job["collection"]].objects:
        if obj.type != "MESH":
            continue
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        uv = bm.loops.layers.uv.active
        to_world = obj.matrix_world
        for entry in job["trims"]:
            def column(face):
                return int(sum(loop[uv].uv.x for loop in face.loops) / len(face.loops) * job["columns"])
            painted = {f for f in bm.faces if column(f) == entry["column"] and (to_world @ f.calc_center_median()).z > entry["above"]}
            pieces = []
            while painted - {f for piece in pieces for f in piece}:
                seed = next(iter(painted - {f for piece in pieces for f in piece}))
                pieces.append(_flood([seed], lambda f: f in painted))
            for piece in pieces:
                _trim_part(bm, uv, piece, painted, entry["keep"], entry["point"])
        bm.to_mesh(obj.data)
        bm.free()
    bpy.ops.wm.save_as_mainfile(filepath=job["blend"])


if __name__ == "__main__":
    trim(json.loads(open(sys.argv[sys.argv.index("--") + 1]).read()))
