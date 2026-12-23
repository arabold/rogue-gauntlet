"""Concept reconstruction inputs: turnaround splitting and reconstruction.json checks (no Blender, no paid calls)."""
from collections import Counter
import copy
import json
from pathlib import Path
import sys
import unittest

import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from core import mesh, reconstruction

STUDIO = Path(__file__).resolve().parents[1]


class SplitSheetTest(unittest.TestCase):
    def test_figures_come_out_in_view_order_at_one_height(self):
        # Four figures of different heights; the bottom-left one reaches above the sheet's midline.
        sheet = Image.new("RGB", (800, 800), "white")
        draw = ImageDraw.Draw(sheet)
        figures = {"front": (100, 60, 220, 360, (200, 0, 0)), "left": (520, 80, 600, 340, (0, 200, 0)),
                   "back": (110, 392, 210, 700, (0, 0, 200)), "right": (540, 440, 610, 690, (200, 200, 0))}
        for x0, y0, x1, y1, color in figures.values():
            draw.rectangle([x0, y0, x1, y1], fill=color)
        views = reconstruction.split_sheet(sheet, size=256, height=200)
        self.assertEqual(list(views), list(reconstruction.VIEWS))
        for name, (*_, color) in figures.items():
            a = np.asarray(views[name])
            ys, _ = np.nonzero((a < reconstruction.BACKGROUND).any(axis=2))
            self.assertAlmostEqual(ys.max() - ys.min() + 1, 200, delta=2)
            self.assertTrue(np.all(np.abs(a[128, 128].astype(int) - color) < 30), name)


class CutOutTest(unittest.TestCase):
    """Transparent image-model output: the alpha is the subject, whatever the model left under the clear pixels."""

    BONE = (246, 244, 238)  # pale enough that a paper test takes it for background

    def cut_out(self, size, boxes):
        rng = np.random.default_rng(1)
        pixels = np.dstack([rng.integers(60, 240, (size[1], size[0], 3)), np.zeros((size[1], size[0]))]).astype(np.uint8)
        for (x0, y0, x1, y1), color in boxes:
            pixels[y0:y1, x0:x1] = (*color, 255)
        return Image.fromarray(pixels, "RGBA")

    def test_a_turnaround_cut_out_keeps_its_pale_figure(self):
        boxes = [((100, 60, 220, 360), (200, 0, 0)), ((520, 80, 600, 340), self.BONE),
                 ((110, 420, 210, 700), (0, 0, 200)), ((540, 440, 610, 690), (200, 200, 0))]
        views = reconstruction.split_sheet(self.cut_out((800, 800), boxes), size=256, height=200)
        for name, (_, color) in zip(reconstruction.VIEWS, boxes):
            a = np.asarray(views[name]).astype(int)
            self.assertTrue(np.all(np.abs(a[128, 128] - color) < 4), name)
            self.assertTrue(np.all(a[4, 4] == 255), name)

    def test_concept_views_split_by_alpha(self):
        views = mesh.split_views(self.cut_out((600, 300), [((40, 40, 240, 260), self.BONE),
                                                           ((360, 60, 520, 260), (90, 60, 30))]), 2)
        self.assertEqual([v.mask.sum() for v in views], [200 * 220, 160 * 200])


class ConfigCheckTest(unittest.TestCase):
    def setUp(self):
        self.config = json.loads((STUDIO / "characters/nymph/nymph/reconstruction.json").read_text())

    def test_the_authored_configs_are_complete(self):
        for key in ("minotaur/minotaur", "demon/demon", "demon/imp", "kobold/kobold", "undead/zombie_walker",
                    "nymph/nymph", "slime/acid_blob", "bat/giant_bat", "mimic/chest_mimic", "snake/snake", "medusa/medusa",
                    "bosses/forsaken_warden", "orc/orc_spearman", "orc/orc_shaman", "orc/orc_captain",
                    "grasper/sewer_tentacle", "ant/soldier_ant"):
            config = json.loads((STUDIO / "characters" / key / "reconstruction.json").read_text())
            self.assertEqual(reconstruction.check_config(config), [], key)

    def test_invalid_repairs_fail_before_editing_the_source(self):
        config = json.loads((STUDIO / "characters/minotaur/minotaur/reconstruction.json").read_text())
        config["supports"]["ChestCore"]["weights"]["chest"] = 0.5
        config["cleanup"]["Legs"]["bands"][0]["slot"] = "brass"
        config["contacts"].append(["Torso", "Unknown"])
        problems = " ".join(reconstruction.check_config(config))
        self.assertIn("ChestCore", problems)
        self.assertIn("Legs", problems)
        self.assertIn("Unknown", problems)

    def test_detail_rules_reject_unsafe_replacements(self):
        config = json.loads((STUDIO / "characters/medusa/medusa/reconstruction.json").read_text())
        config["cleanup"]["Head"]["remove_mark"] = "skin"
        config["cleanup"]["Head"]["cut"] = {"above": "missing"}
        config["supports"]["TopEye_L"]["pupil"]["direction"] = [0, 0, 0]
        problems = " ".join(reconstruction.check_config(config))
        for message in ("projected mark", "cleanup cut", "invalid pupil"):
            self.assertIn(message, problems)

    def test_outlines_need_a_convex_shape_in_a_part_slot(self):
        config = json.loads((STUDIO / "characters/undead/ghost/reconstruction.json").read_text())
        self.assertEqual([], reconstruction.check_config(config))
        head = next(rule for rule in config["cleanup"].values() if rule.get("outlines"))
        outline = {key: value for key, value in head["outlines"][0].items() if key not in ("center", "radii", "points")}
        square = [[0, 0], [1, 0], [1, 1], [0, 1]]
        star = [[0, 1], [.59, -.81], [-.95, .31], [.95, .31], [-.59, -.81]]
        for bad, message in ((outline, "either points or center"),
                             ({**outline, "points": square, "center": [0, 0], "radii": [1, 1]}, "either points or center"),
                             ({**outline, "points": square, "slot": "missing"}, "part slot"),
                             ({**outline, "points": [[0, 0], [1, 0], [.2, .2], [0, 1]]}, "not convex"),
                             ({**outline, "points": star}, "not convex"),
                             ({**outline, "points": [[0, 0], [1, 1], [2, 2]]}, "not convex"),
                             ({**outline, "points": [[0, 0], *square]}, "not convex")):
            with self.subTest(outline=bad):
                head["outlines"] = [bad]
                self.assertIn(message, " ".join(reconstruction.check_config(config)))
        for good in (square, square[::-1], [[0, 0], [.5, 0], *square[1:]]):
            head["outlines"] = [{**outline, "points": good}]
            self.assertEqual([], reconstruction.check_config(config))

    def test_fitted_rings_need_depth_and_ordered_sections(self):
        config = json.loads((STUDIO / "characters/demon/imp/reconstruction.json").read_text())
        self.assertEqual([], reconstruction.check_config(config))
        brow = config["supports"]["Brow_L"]
        for rings in ([], [[0, 0, 0, 1, 1]], [[0, 0, 0, 1, 0], [1, 0, 0, 1, 1]],
                      [[0, 0, 0, 1, 1], [0, 1, 0, 1, 1]], [[0, 0, 0, 1, 1], [1, 0, 0, 1, 1], [0, 0, 0, 1, 1]]):
            with self.subTest(rings=rings):
                brow["rings"] = rings
                self.assertIn("invalid support Brow_L", " ".join(reconstruction.check_config(config)))

    def test_compression_cannot_flatten_or_invert_spikes(self):
        config = json.loads((STUDIO / "characters/demon/demon/reconstruction.json").read_text())
        self.assertEqual([], reconstruction.check_config(config))
        for fraction in (-1, 0, 1, 2):
            config["cleanup"]["Torso"]["compress"][2] = fraction
            self.assertIn("compression fraction", " ".join(reconstruction.check_config(config)))

    def test_gaps_are_named_before_blender_runs(self):
        broken = copy.deepcopy(self.config)
        del broken["budgets"]["Hair"]
        broken["slots"]["Head"].append("freckles")
        broken["parts"]["Clasp"].append(0)
        broken["props"] = {"Club": {"prefab": "club", "frame": "staff", "slots": {"wood": "oak"}}}
        problems = " | ".join(reconstruction.check_config(broken))
        self.assertIn("budgets", problems)
        self.assertIn("freckles", problems)
        self.assertIn("two parts", problems)
        for gap in ("unknown prefab club", "unknown frame staff", "oak, missing"):
            self.assertIn(gap, problems)

    def test_invalid_limb_profiles_and_part_scales_fail_before_blender(self):
        broken = copy.deepcopy(self.config)
        broken["rings"]["Arm_L"]["radii"] = [[0.1, 0.1]]
        broken["rings"]["Leg_L"]["radii"] = [None] * 6 + [[0.1, 0]]
        broken["rings"]["Leg_L"]["width_axis"] = [0, 0, 0]
        broken["rings"]["Arm_L"]["strip_slots"] = ["unknown"]
        broken["part_scales"] = {"Head": {"pivot": [0, 0, 1], "scale": [1.2, 1.1, -1]}}
        broken["soft_slots"] = ["unknown"]
        broken["detail_borders"] = {"eye": "eye"}
        problems = " | ".join(reconstruction.check_config(broken))
        self.assertIn("rings for Arm_L need one radii entry per station", problems)
        self.assertIn("rings for Leg_L need one radii entry per station", problems)
        self.assertIn("rings for Leg_L need a nonzero three-axis width_axis", problems)
        self.assertIn("rings for Arm_L need one part palette slot between each pair of stations", problems)
        self.assertIn("part_scales for Head need a three-axis pivot and three positive scale factors", problems)
        self.assertIn("soft_slots missing from the palette", problems)
        self.assertIn("detail_borders needs distinct palette slots", problems)

    def test_procedural_parts_arrive_in_the_rig_frame_with_their_slots(self):
        config = json.loads((STUDIO / "characters/grasper/sewer_tentacle/reconstruction.json").read_text())
        body = reconstruction.procedural(config)["Body"]
        verts, faces, slots = np.array(body["verts"]), np.array(body["faces"]), np.array(body["slots"])
        self.assertLess(verts[:, 2].min(), 0)  # the base runs on under the water line
        self.assertGreater(verts[:, 2].max(), 3)  # and the tentacle rises up the rig's Z
        suckers = verts[faces[slots == "sucker"].ravel()]
        self.assertLess(suckers[:, 1].max(), 0)  # on the front, which faces -Y like every rig
        broken = copy.deepcopy(config)
        broken["procedural"]["Body"]["kind"] = "kraken"
        broken["budgets"] = {"Body": 900}
        problems = " | ".join(reconstruction.check_config(broken))
        self.assertIn("unknown design kraken", problems)
        self.assertIn("budgets", problems)


    def test_a_match_tone_snaps_faces_while_the_game_keeps_the_albedo(self):
        socket = {"base": [44, 38, 34], "match": [130, 118, 97]}
        self.assertEqual(reconstruction.base_color(socket), [44, 38, 34])
        self.assertEqual(reconstruction.match_color(socket), [130, 118, 97])
        self.assertEqual(reconstruction.match_color([10, 20, 30]), [10, 20, 30])
        broken = copy.deepcopy(self.config)
        broken["palette"]["skin"] = {"base": [150, 178, 166], "light": [200, 210, 200]}
        self.assertIn("palette skin", " | ".join(reconstruction.check_config(broken)))


class FaceTest(unittest.TestCase):
    def test_minotaur_muzzle_and_ring_are_closed_and_fit_the_budget(self):
        from prefabs.creatures import minotaur
        folder = STUDIO / "characters/minotaur/minotaur"
        recipe = json.loads((folder / "reconstruction.json").read_text())
        triangles = sum(recipe["budgets"].values()) - recipe["budgets"]["Ring"]
        triangles += 80 * (len(recipe["supports"]) + 2)  # Joint volumes and eyes.
        for builder in (minotaur.muzzle, minotaur.ring):
            points, faces, slots = builder()
            self.assertEqual(len(faces), len(slots))
            self.assertLessEqual(set(slots), set(recipe["palette"]))
            edges = Counter((a, b) for face in faces for a, b in zip(face, face[1:] + face[:1]))
            for (a, b), count in edges.items():
                self.assertNotEqual(a, b)
                self.assertEqual((count, edges[b, a]), (1, 1))
            self.assertEqual(len(points) - len(edges) // 2 + len(faces), 2)
            triangles += sum(len(face) - 2 for face in faces)
        self.assertLessEqual(triangles, json.loads((folder / "character.json").read_text())["triangle_budget"])


class PropTest(unittest.TestCase):
    def test_props_mount_on_the_verified_hand_slot_frames(self):
        from core.rig import Rig
        from items import executioner
        config = {"props": {
            "Sword": {"prefab": "executioner_sword", "frame": "sword",
                      "slots": {s: "steel" for s in ("brass", "edge", "iron", "leather", "steel")}},
            "Shield": {"prefab": "warden_shield", "frame": "shield",
                       "slots": {s: "steel" for s in ("crimson", "gem", "gold", "iron", "leather")}}}}
        placed = reconstruction.props(config, "large")
        rest = Rig.load("large").rest
        # Independent canonical mounts: the blade turned about the slot's Y, the shield on the slot's own axes.
        expected = {"Sword": ("handslot.r", np.diag([-1., 1., -1.]), [0, .03330930517626057, 0], executioner.executioner_sword()),
                    "Shield": ("handslot.l", np.eye(3), [0, .01701178596925984, .15588533878326416], executioner.warden_shield())}
        for name, (bone, rotation, offset, piece) in expected.items():
            self.assertEqual(placed[name]["bone"], bone)
            world = np.asarray(placed[name]["verts"]) @ reconstruction.GLTF_TO_BLENDER  # back to glTF Y-up
            inverse = np.linalg.inv(rest[bone])
            np.testing.assert_allclose(world @ inverse[:3, :3].T + inverse[:3, 3], piece.verts @ rotation.T + offset, atol=1e-5)
            self.assertEqual(len(placed[name]["slots"]), len(placed[name]["faces"]))

    def test_executioner_has_a_broad_squared_blade_and_closed_fittings(self):
        from items import executioner, solid
        sword = executioner.executioner_sword()
        self.assertGreater(np.ptp(sword.verts[sword.verts[:, 1] > 1][:, 0]), .55)
        tip = sword.verts[np.isclose(sword.verts[:, 1], sword.verts[:, 1].max())]
        self.assertGreater(np.ptp(tip[:, 0]), .4)
        report = solid.inspect(sword.verts, sword.faces)
        for key in ("boundary_edges", "nonmanifold_edges", "inconsistent_edges", "duplicate_faces"):
            self.assertEqual(report[key], 0)


if __name__ == "__main__":
    unittest.main()
