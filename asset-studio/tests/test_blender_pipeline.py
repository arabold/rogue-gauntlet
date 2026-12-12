"""Blender-authored sources: material-slot ingestion, provenance, concept scoring and host fit.

The Blender runner tests need the pinned Blender (`asset-studio/blender/blender.json`) and skip without it; every
other test reads committed files only.
"""
import json
from pathlib import Path
import shutil
import sys
import tempfile
from textwrap import dedent
import unittest

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from core import blender, concept_score, hosts, kit
from core.export import _Writer
from core.mesh import read_glb
from items import model
from items.source_surface import material_piece

STUDIO = Path(__file__).resolve().parents[1]
SHAMAN = STUDIO / "objects/headgear/shaman_antler_headdress"


def _blender_ready():
    try:
        return blender.version(blender.binary()).startswith(blender.pinned())
    except (ValueError, OSError):
        return False


def _triangle_glb(path, material):
    """One triangle with normals and a single material named `material`."""
    w = _Writer()
    position = w.add(np.array([[0, 0, 0], [1, 0, 0], [0, 1, 0]], np.float32), "VEC3", 5126, 34962, bounds=True)
    normal = w.add(np.array([[0, 0, 1]] * 3, np.float32), "VEC3", 5126, 34962)
    indices = w.add(np.array([0, 1, 2], np.uint32), "SCALAR", 5125, 34963)
    w.g["meshes"] = [{"primitives": [{"attributes": {"POSITION": position, "NORMAL": normal}, "indices": indices,
                                       "material": 0}]}]
    w.g["materials"] = [{"name": material, "pbrMetallicRoughness": {"baseColorFactor": [1, 1, 1, 1]}}]
    w.save(str(path))


def _clip_glb(path, reverse):
    """Three materials and a two-channel clip; `reverse` writes the clip's data and channels in the opposite order, as
    Blender's exporter does from one run to the next."""
    w = _Writer()
    position = w.add(np.array([[0, 0, 0], [1, 0, 0], [0, 1, 0]], np.float32), "VEC3", 5126, 34962, bounds=True)
    w.g["meshes"] = [{"primitives": [{"attributes": {"POSITION": position}, "material": 0}]}]
    w.g["materials"] = [{"name": name, "pbrMetallicRoughness": {"metallicFactor": metallic, "roughnessFactor": roughness}}
                        for name, metallic, roughness in (("cloth", 0, 0.5), ("steel", 1, 0.5), ("gem", 0, 0.2))]
    channels = []
    for target, kind, values in (CLIP[::-1] if reverse else CLIP):
        times = w.add(np.array([[0], [1]], np.float32), "SCALAR", 5126, bounds=True)
        channels.append((target, times, w.add(np.array(values, np.float32), kind, 5126)))
    w.g["animations"] = [{"name": "Idle", "samplers": [{"input": t, "output": o} for _, t, o in channels],
                          "channels": [{"sampler": i, "target": {"node": 0, "path": target}}
                                       for i, (target, _, _) in enumerate(channels)]}]
    w.save(str(path))


CLIP = [("translation", "VEC3", [[0, 0, 0], [0, 1, 0]]), ("rotation", "VEC4", [[0, 0, 0, 1], [0, 0, 0.6, 0.8]])]


def _disk(size, radius, center):
    yy, xx = np.mgrid[:size, :size]
    return (yy - center[1]) ** 2 + (xx - center[0]) ** 2 <= radius ** 2


class MaterialSlotIngestionTest(unittest.TestCase):
    def test_slots_come_from_material_names_and_authored_normals_survive(self):
        piece = material_piece(SHAMAN / "source.glb")
        self.assertEqual(set(piece.slots), {"leather", "leather_light", "leather_dark", "bone", "bone_dark", "socket",
                                            "feather", "feather_tip"})
        self.assertEqual(piece.normals.shape, (len(piece.faces), 3, 3))
        self.assertTrue(np.allclose(np.linalg.norm(piece.normals, axis=2), 1.0))
        # Faceted parts keep their flat authored normals: every corner of a facet points the facet's way.
        tri = piece.verts[piece.faces]
        facet = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
        facet /= np.linalg.norm(facet, axis=1, keepdims=True)
        agree = np.einsum("fcj,fj->fc", piece.normals, facet)
        self.assertGreater(np.mean(agree > 0.999), 0.5)

    def test_names_that_are_not_slots_are_rejected(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "source.glb"
            _triangle_glb(path, "trim.001")
            with self.assertRaisesRegex(ValueError, "not a palette slot"):
                material_piece(path)
            _triangle_glb(path, "trim")
            self.assertEqual(list(material_piece(path, {"trim": "gold"}).slots), ["gold"])


class ModelProvenanceTest(unittest.TestCase):
    def test_a_changed_script_or_host_marks_the_committed_model_stale(self):
        with tempfile.TemporaryDirectory() as tmp:
            tmp = Path(tmp)
            script, glb, host = tmp / "source.py", tmp / "source.glb", tmp / "host.glb"
            script.write_text("def build(ctx):\n    pass\n")
            shutil.copy2(SHAMAN / "source.glb", glb)
            shutil.copy2(hosts.path("adventurer_heads"), host)
            sidecar = tmp / "source.json"
            sidecar.write_text(__import__("json").dumps(blender.provenance(script, host, glb)))
            self.assertEqual(blender.stale(sidecar, script, host, glb), [])
            script.write_text("def build(ctx):\n    ctx.origin.z = 1\n")
            self.assertEqual(blender.stale(sidecar, script, host, glb), ["source.py changed since `item model`"])
            self.assertEqual(len(blender.stale(tmp / "missing.json", script, host, glb)), 1)


class CharacterExportFinishTest(unittest.TestCase):
    def test_non_metal_surfaces_turn_matte_while_metal_and_gloss_keep_theirs(self):
        with tempfile.TemporaryDirectory() as tmp:
            glb = Path(tmp) / "model.glb"
            _clip_glb(glb, reverse=False)
            blender.finish_export(glb)
            g, _ = model.read(glb)
            self.assertEqual([m["pbrMetallicRoughness"]["roughnessFactor"] for m in g["materials"]], [0.85, 0.5, 0.2])

    def test_the_recipe_scale_grows_the_scene_root(self):
        with tempfile.TemporaryDirectory() as tmp:
            glb = Path(tmp) / "model.glb"
            _clip_glb(glb, reverse=False)
            blender.finish_export(glb, [1.25, 1.15, 1.25])
            g, _ = model.read(glb)
            self.assertEqual(g["nodes"][g["scenes"][0]["nodes"][0]]["scale"], [1.25, 1.15, 1.25])

    def test_exports_that_differ_only_in_order_finish_byte_identical_with_their_motion(self):
        with tempfile.TemporaryDirectory() as tmp:
            first, second = Path(tmp) / "first.glb", Path(tmp) / "second.glb"
            _clip_glb(first, reverse=False)
            _clip_glb(second, reverse=True)
            self.assertNotEqual(first.read_bytes(), second.read_bytes())
            blender.finish_export(first)
            blender.finish_export(second)
            self.assertEqual(first.read_bytes(), second.read_bytes())
            g, _, acc = read_glb(str(second))
            clip = g["animations"][0]
            motion = {c["target"]["path"]: acc(clip["samplers"][c["sampler"]]["output"]).tolist() for c in clip["channels"]}
            self.assertEqual(motion, {target: np.array(values, np.float32).tolist() for target, _, values in CLIP})


class ScriptedModelsTest(unittest.TestCase):
    def test_committed_scripted_models_are_current(self):
        """`item build` refuses a scripted model whose script, host or Blender helpers changed since `item model`."""
        from items import workflow
        for recipe in sorted((STUDIO / "objects").glob("*/*/item.json")):
            if "model" not in json.loads(recipe.read_text()):
                continue
            item = workflow.Item(f"{recipe.parent.parent.name}/{recipe.parent.name}")
            with self.subTest(item=item.key):
                self.assertEqual(item.model_staleness(item.recipe()), [])


class ConceptScoreTest(unittest.TestCase):
    def test_one_shared_scale_exposes_a_view_modeled_too_large(self):
        size = 300
        concept = _disk(size, 100, (150, 150))
        fits = []
        for radius in (50, 60):  # the second view's form is 20% larger than in the other views
            crop = _disk(2 * radius + 2, radius, (radius, radius))
            rgba = np.dstack([np.repeat(crop[..., None], 3, axis=2).astype(np.uint8) * 200, crop.astype(np.uint8) * 255])
            fits.append((rgba, crop))
        free = [concept_score.align(rgba, m, concept)[3] for rgba, m in fits]
        self.assertGreater(min(f["iou"] for f in free), 0.95)  # rescaling each view on its own hides the error
        shared = concept_score.align(fits[1][0], fits[1][1], concept, scale=free[0]["scale"])[3]
        self.assertLess(shared["iou"], 0.8)


class HostFitTest(unittest.TestCase):
    @staticmethod
    def _ball(center, radius):
        theta, phi = np.meshgrid(np.linspace(0, 2 * np.pi, 24, endpoint=False), np.linspace(0.1, np.pi - 0.1, 12))
        points = np.column_stack([np.sin(phi).ravel() * np.cos(theta).ravel(), np.cos(phi).ravel(),
                                  np.sin(phi).ravel() * np.sin(theta).ravel()]) * radius + center
        points = np.vstack([points, center + [0, radius, 0], center - [0, radius, 0]])
        return kit.hull(list(points), "metal")

    def test_shells_that_enclose_the_head_hide_it_and_smaller_ones_show_it(self):
        verts, _ = hosts.read("adventurer_heads")["barbarian"]
        center = (verts.min(axis=0) + verts.max(axis=0)) / 2
        enclosing = self._ball(center, 1.0)
        self.assertEqual(hosts.show_through("adventurer_heads", enclosing.verts, enclosing.faces)["barbarian"]["vertices"], 0)
        small = self._ball(center, 0.3)
        shown = hosts.show_through("adventurer_heads", small.verts, small.faces)["barbarian"]
        self.assertGreater(shown["vertices"], 100)
        self.assertGreater(shown["depth"], 0.1)


@unittest.skipUnless(_blender_ready(), "needs the pinned Blender")
class BlenderRunnerTest(unittest.TestCase):
    def _job(self, tmp, script):
        path = Path(tmp) / "source.py"
        path.write_text(script)
        return {"script": str(path), "host": str(hosts.path("adventurer_heads")), "palette": {"metal": [160, 165, 175]},
                "glb": str(Path(tmp) / "out.glb"), "report": str(Path(tmp) / "report.json")}

    def test_only_model_parts_are_exported_with_slot_materials(self):
        with tempfile.TemporaryDirectory() as tmp:
            job = self._job(tmp, "import bmesh\n\ndef build(ctx):\n    bm = bmesh.new()\n"
                                 "    bmesh.ops.create_cube(bm, size=0.2)\n    ctx.add('Block', bm, ['metal'])\n")
            report = blender.run(job, tmp)
            g, _ = model.read(job["glb"])
            self.assertEqual([n["name"] for n in g["nodes"]], ["Block"])
            self.assertEqual([m["name"] for m in g["materials"]], ["metal"])
            self.assertEqual(report["objects"][0]["open_edges"], 0)

    def test_a_failing_script_fails_the_job_without_output(self):
        with tempfile.TemporaryDirectory() as tmp:
            job = self._job(tmp, "def build(ctx):\n    raise RuntimeError('broken model')\n")
            with self.assertRaisesRegex(ValueError, "broken model"):
                blender.run(job, tmp)
            self.assertFalse(Path(job["glb"]).exists())

    def test_cleanup_preserves_detail_and_only_reduces_uniform_fans(self):
        with tempfile.TemporaryDirectory() as tmp:
            script = Path(tmp) / "cleanup_test.py"
            script.write_text(dedent("""
                import json, sys
                from pathlib import Path
                import bpy
                import numpy as np
                job = json.loads(Path(sys.argv[-1]).read_text())
                studio = Path(job["studio"])
                sys.path[:0] = [str(studio / "blender"), str(studio)]
                from reconstruction.color import _settle
                from reconstruction.finish import _clean

                links = [np.array([j for j in (i-1, i+1) if 0 <= j < 8]) for i in range(8)]
                filled = _settle(links, np.array([1]+[0]*6+[2]), np.array([True]+[False]*6+[True]),
                                  ["base", "skin", "eye"], {"eye"})
                cells = {s: dict(u=u, v_top=0, v_bot=1) for s,u in [("skin", .25), ("eye", .75)]}
                def fan(protect, hinge):
                    me = bpy.data.meshes.new("Fan")
                    me.from_pydata([(0,0,0), (1,0,0), (1,.1,0), (0,1,0), (-1,0,0), (0,-1,0)], [],
                                   [(0,i,i%5+1) for i in range(1,6)])
                    me.update()
                    obj = bpy.data.objects.new("Fan", me)
                    obj.vertex_groups.new(name="body").add(list(range(6)),1,"REPLACE")
                    if hinge:
                        obj.vertex_groups.new(name="hinge").add([0],.5,"REPLACE")
                    uv = me.uv_layers.new(name="Palette")
                    for i, loop in enumerate(uv.data):
                        loop.uv = (.75 if i < 3 else .25, .5)
                    _clean(obj, cells, {"max_area": .05, "angle": 5}, protect)
                    return [len(me.vertices), sum(l.uv.x > .5 for l in me.uv_layers.active.data)]
                Path(job["report"]).write_text(json.dumps(dict(filled=filled.tolist(), detail=fan({"eye"}, False),
                                                               flat=fan(set(), False), hinge=fan(set(), True))))
                """))
            job = {"studio": str(STUDIO), "report": str(Path(tmp) / "report.json")}
            result = blender.run(job, tmp, script)
            self.assertEqual(result["filled"], [1]*7+[2])
            self.assertEqual(result["detail"], [6, 3])
            self.assertEqual(result["flat"], [5, 0])
            self.assertEqual(result["hinge"], [6, 0])

    def test_horn_cut_places_the_swatch_boundary_on_new_edges(self):
        with tempfile.TemporaryDirectory() as tmp:
            script = Path(tmp) / "cut_test.py"
            script.write_text(dedent("""
                import json, sys, bpy
                from pathlib import Path
                job = json.loads(Path(sys.argv[-1]).read_text())
                studio = Path(job["studio"])
                sys.path[:0] = [str(studio / "blender"), str(studio)]
                from reconstruction.finish import _clean
                me = bpy.data.meshes.new("Horns")
                me.from_pydata([(x,0,z) for x in (-1,0,1) for z in (0,2)], [],
                               [(0,2,3),(0,3,1),(2,4,5),(2,5,3)])
                me.update()
                obj = bpy.data.objects.new("Horns", me)
                uv = me.uv_layers.new(name="Palette")
                for loop in uv.data:
                    loop.uv = (.25, .5)
                cells = {s: dict(u=u, v_top=0, v_bot=1) for s,u in [("skin", .25), ("horn", .75)]}
                rule = {"cut":dict(slope=.5, height=1, lower=-1, above="horn", below="skin")}
                counts = []
                for _ in range(2):
                    _clean(obj, cells, rule, set())
                    counts.append(len(me.vertices))
                areas = [0., 0.]
                for f in me.polygons:
                    horn = me.uv_layers.active.data[f.loop_start].uv.x > .5
                    areas[int(horn)] += f.area
                    for i in f.vertices:
                        x, y, z = me.vertices[i].co
                        assert (z + .5*abs(x) - 1) * (1 if horn else -1) >= -1e-5
                Path(job["report"]).write_text(json.dumps(dict(counts=counts, areas=areas)))
                """))
            result = blender.run({"studio": str(STUDIO), "report": str(Path(tmp) / "out.json")}, tmp, script)
            self.assertEqual(*result["counts"])
            np.testing.assert_allclose(result["areas"], [1.5, 2.5], atol=1e-5)

    def test_front_mark_keeps_its_outline_across_a_crease(self):
        with tempfile.TemporaryDirectory() as tmp:
            script = Path(tmp) / "project_mark.py"
            script.write_text(dedent("""\
                import json
                from pathlib import Path
                import sys

                import bpy
                import numpy as np

                job = json.loads(Path(sys.argv[-1]).read_text())
                studio = Path(job["studio"])
                sys.path[:0] = [str(studio / "blender"), str(studio)]
                from reconstruction.color import _assign_facet_slots, _project_marks

                def skin_depth(x):
                    return 0.5 + abs(x - 0.12) * 0.8

                mesh = bpy.data.meshes.new("Creased face")
                verts = [(x, skin_depth(x), z) for x in (-1, .12, 1) for z in (-1, 1)]
                mesh.from_pydata(verts, [], [(0, 2, 3), (0, 3, 1), (2, 4, 5), (2, 5, 3)])
                mesh.update()
                slots = ["skin", "crease", "brow"]
                labels = np.zeros(4, dtype=int)
                _assign_facet_slots(mesh, {"crease": [list(mesh.polygons[0].center)]}, slots, labels)
                face_labels = labels.tolist()
                marks = [{"slot": "brow", "center": [0, 0], "radii": [.42, .11]}]
                labels = _project_marks(mesh, marks, slots, labels)
                mesh.calc_loop_triangles()
                area, clearance = 0.0, float("inf")
                for triangle in mesh.loop_triangles:
                    if labels[triangle.polygon_index] != slots.index("brow"):
                        continue
                    a, b, c = [mesh.vertices[i].co for i in triangle.vertices]
                    area += abs((b - a).cross(c - a).y) / 2
                    samples = (a, b, c, (a + b) / 2, (b + c) / 2, (a + c) / 2, (a + b + c) / 3)
                    clearance = min(clearance, *(skin_depth(p.x) - p.y for p in samples))
                report = {"area": area, "clearance": clearance, "face_labels": face_labels}
                Path(job["report"]).write_text(json.dumps(report))
                """))
            job = {"studio": str(STUDIO), "report": str(Path(tmp) / "report.json")}
            report = blender.run(job, tmp, script)
            self.assertEqual(report["face_labels"], [1, 0, 0, 0])
            self.assertAlmostEqual(report["area"], 10 * .42 * .11 * np.sin(np.pi / 10), places=6)
            self.assertGreater(report["clearance"], 0)

    def test_paint_uses_face_coverage_and_supported_details(self):
        with tempfile.TemporaryDirectory() as tmp:
            script = Path(tmp) / "paint_coverage.py"
            script.write_text(dedent("""\
                import json
                from pathlib import Path
                import sys

                import bpy
                import numpy as np

                job = json.loads(Path(sys.argv[-1]).read_text())
                studio = Path(job["studio"])
                sys.path[:0] = [str(studio / "blender"), str(studio)]
                from reconstruction.color import _absorb_islands, _label_faces, _shade, _soften_facets
                from core.color_math import srgb_to_lab

                mesh = bpy.data.meshes.new("Paint triangle")
                mesh.from_pydata([(0, 0, 0), (1, 0, 0), (0, 0, 1)], [], [(0, 1, 2)])
                mesh.update()
                swatches = {"skin": [220, 165, 110], "cloth": [110, 45, 65], "iris": [240, 165, 35]}
                skin, cloth, iris = swatches.values()
                labs = {slot: srgb_to_lab([rgb]) for slot, rgb in swatches.items()}

                def stray_center(points, normal):
                    return [cloth, skin, skin, skin], []

                def view_with_iris(points, normal):
                    return [skin] * 4, [[iris, iris, skin, skin]]

                def ambiguous(points, normal):
                    return [cloth, skin, cloth, skin], [[skin] * 4]

                alternate, _ = _label_faces(mesh, list(swatches), labs, {}, None, ambiguous)
                broad, _ = _label_faces(mesh, list(swatches), labs, {}, None, stray_center)
                detail, _ = _label_faces(mesh, list(swatches), labs, {}, None, view_with_iris, {"iris"})
                links = [[1], [0, 2], [1, 3], [2, 4], [3, 5], [4]]
                islands = _absorb_islands([np.array(link) for link in links], np.array([1, 2, 0, 0, 2, 0]),
                                          ["scale", "iris", "pupil"], {"iris", "pupil"}, 2, {"pupil": "iris"})

                mesh = bpy.data.meshes.new("Small shading outlier")
                verts = [(-.04, 0, 0), (.04, 0, 0), (0, .025, .006), (0, 0, -.5), (.5, 0, .5), (-.5, 0, .5)]
                mesh.from_pydata(verts, [], [(0, 1, 2), (1, 0, 3), (2, 1, 4), (0, 2, 5)])
                mesh.update()
                crease_edges = [edge.index for edge in mesh.edges if max(edge.vertices) < 3]
                _shade(mesh, 35)
                sharp = mesh.attributes["sharp_edge"]
                before = sum(sharp.data[index].value for index in crease_edges)
                _soften_facets(mesh, np.array([0, 1, 0, 0]), {0}, 35)
                boundary = sum(sharp.data[index].value for index in crease_edges)
                _soften_facets(mesh, np.zeros(4, dtype=int), {0}, 35)
                after = sum(sharp.data[index].value for index in crease_edges)
                report = {"alternate": int(alternate[0]), "coverage": int(broad[0]), "detail": int(detail[0]), "islands": islands.tolist(),
                          "before": before, "boundary": boundary, "after": after}
                Path(job["report"]).write_text(json.dumps(report))
                """))
            job = {"studio": str(STUDIO), "report": str(Path(tmp) / "report.json")}
            report = blender.run(job, tmp, script)
            self.assertEqual(report["alternate"], 0)
            self.assertEqual(report["coverage"], 0)
            self.assertEqual(report["detail"], 2)
            self.assertEqual(report["islands"], [1, 2, 0, 0, 0, 0])
            self.assertGreater(report["before"], 0)
            self.assertEqual(report["boundary"], report["before"])
            self.assertEqual(report["after"], 0)


if __name__ == "__main__":
    unittest.main()
