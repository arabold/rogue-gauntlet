"""Material kinds baked into environment exports: the table the game shares, each slot's kind and the `TEXCOORD_1`
carrier.

Run: ./.venv/bin/python -m unittest discover -s asset-studio/tests -v
Exports go to a temporary folder; no Godot run is needed.
"""

import json
import re
import shutil
import sys
import tempfile
import unittest
import unittest.mock
from pathlib import Path

import numpy as np

STUDIO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(STUDIO))
from core import actor_kinds, kaykit_actors, kit, material_kinds
from core.export import dungeon_atlas, export_static
from core.mesh import read_glb
from items import borrowed_parts, item_kinds
from prefabs import decor
from studio import Character
from tiles import kaykit, workflow

GAME_ENUM = STUDIO.parent / "scenes/levels/lighting/MaterialKind.cs"


def snake(name):
    return re.sub(r"(?<!^)(?=[A-Z])", "_", name).lower()


def baked(path):
    """Each corner's `TEXCOORD_1` of a GLB's first mesh, in face order across its primitives, or None without one."""
    g, _, acc = read_glb(path)
    primitives = g["meshes"][0]["primitives"]
    if any("TEXCOORD_1" not in p["attributes"] for p in primitives):
        return None
    return np.vstack([acc(p["attributes"]["TEXCOORD_1"])[acc(p["indices"]).ravel()] for p in primitives])


def two_blocks(first, second):
    """Two blocks side by side, of slots `first` and `second`."""
    block = kit.bevel_box((.5, .5, .5), .02, second)
    return kit.Piece.merge(kit.bevel_box((.5, .5, .5), .02, first), kit.Piece(block.verts + [1, 0, 0], block.faces, second))


class MaterialKindTest(unittest.TestCase):
    def setUp(self):
        self.tmp = Path(tempfile.mkdtemp())
        self.addCleanup(shutil.rmtree, self.tmp)

    def test_kinds_mirror_the_game_enum(self):
        values = re.findall(r"^\s*(\w+)\s*=\s*(\d+)\s*,", GAME_ENUM.read_text(), re.MULTILINE)
        self.assertEqual({snake(name): int(value) for name, value in values}, material_kinds.KINDS)

    def test_an_environment_export_bakes_each_faces_kind_without_splitting_materials(self):
        piece = two_blocks("stone", material_kinds.tag("kaykit_01", "iron_band"))
        path = self.tmp / "blocks.glb"
        export_static(str(path), "blocks", piece, shared_atlas=dungeon_atlas(embed=True), kinds={"stone": "stone"})
        g, _, _ = read_glb(path)
        # Both slots share one look, so one material draws them whatever they are made of.
        self.assertEqual(len(g["materials"]), 1)
        carriers = baked(path)
        half = len(carriers) // 2
        np.testing.assert_allclose(carriers[:half], [[material_kinds.KINDS["stone"] / 255, 0]] * half, atol=1e-7)
        np.testing.assert_allclose(carriers[half:], [[material_kinds.KINDS["iron_band"] / 255, 0]] * half, atol=1e-7)

    def test_a_kind_name_carries_the_standing_in_water_flag(self):
        self.assertEqual(material_kinds.parse("stone_rough+wet"), ("stone_rough", True))
        self.assertEqual(material_kinds.parse("stone"), ("stone", False))
        self.assertEqual(material_kinds.carrier("earth+wet"), (material_kinds.KINDS["earth"] / 255, 1.0))
        self.assertEqual(material_kinds.carrier("earth"), (material_kinds.KINDS["earth"] / 255, 0.0))
        # A flag on the slot or on the table's kind both reach the face; the slot's own kind wins.
        self.assertEqual(material_kinds.resolve("bank@+wet", {"bank": "earth"}), "earth+wet")
        self.assertEqual(material_kinds.resolve("bank", {"bank": "earth+wet"}), "earth+wet")
        self.assertEqual(material_kinds.resolve("kaykit_00@stone+wet", {"kaykit_00": "rock"}), "stone+wet")
        for bad in ("stone+damp", "+wet", "wet"):
            with self.assertRaises(ValueError):
                material_kinds.check(bad)

    def test_faces_standing_in_water_carry_v_one_and_others_zero(self):
        piece = two_blocks("stone", "stone")
        half = len(piece.faces) // 2
        wet = material_kinds.standing(piece, np.arange(len(piece.faces)) >= half)
        path = self.tmp / "blocks.glb"
        export_static(str(path), "blocks", wet, shared_atlas=dungeon_atlas(embed=True), kinds={"stone": "stone"})
        corners = baked(path)
        stone = material_kinds.KINDS["stone"] / 255
        np.testing.assert_allclose(corners[:3 * half], [[stone, 0]] * 3 * half, atol=1e-7)
        np.testing.assert_allclose(corners[3 * half:], [[stone, 1]] * 3 * half, atol=1e-7)
        # Without kinds the flag is stripped with the rest of the tag.
        plain, flagged = self.tmp / "plain.glb", self.tmp / "flagged.glb"
        export_static(str(plain), "blocks", piece, shared_atlas=dungeon_atlas(embed=True))
        export_static(str(flagged), "blocks", wet, shared_atlas=dungeon_atlas(embed=True))
        self.assertEqual(plain.read_bytes(), flagged.read_bytes())

    def test_a_slot_of_no_kind_fails_naming_the_asset_and_slot(self):
        with self.assertRaisesRegex(ValueError, r"blocks: no material kind for slots \['wood'\]"):
            export_static(str(self.tmp / "blocks.glb"), "blocks", two_blocks("stone", "wood"),
                          shared_atlas=dungeon_atlas(embed=True), kinds={"stone": "stone"})

    def test_an_export_without_kinds_writes_none_and_reads_a_tagged_slot_as_its_name(self):
        plain, tagged = self.tmp / "plain.glb", self.tmp / "tagged.glb"
        atlas = dungeon_atlas(embed=True)
        export_static(str(plain), "block", kit.bevel_box((.5, .5, .5), .02, "kaykit_01"), shared_atlas=atlas)
        export_static(str(tagged), "block", kit.bevel_box((.5, .5, .5), .02, material_kinds.tag("kaykit_01", "stone")),
                      shared_atlas=atlas)
        self.assertIsNone(baked(plain))
        self.assertEqual(plain.read_bytes(), tagged.read_bytes())

    def test_reused_kaykit_geometry_carries_its_kinds(self):
        wall, _ = kaykit.load("wall")
        self.assertEqual({material_kinds.split(s)[1] for s in wall.slots}, {"stone"})
        # One swatch, two materials: the spellbook's brown is leather, the mug's wood.
        self.assertEqual({str(s) for s in decor.load("spellbook").slots if str(s).startswith("decor_browndark")},
                         {"decor_browndark@leather"})
        self.assertEqual({str(s) for s in decor.load("mug").slots if str(s).startswith("decor_browndark")},
                         {"decor_browndark@wood"})

    def test_tile_slots_take_the_recipes_kind_over_their_name(self):
        family = workflow.Family("dungeon/floor_bricks")
        data = family.recipe()
        kinds = family.kinds(family.looks(data, family.colors(data)))
        self.assertEqual((kinds["stone_light"], kinds["grout"]), ("brick", "stone"))
        self.assertEqual(workflow.Family.kinds({"plank_warm": {}, "band": {}}), {"plank_warm": "wood"})

    def test_borrowed_bedding_is_cloth(self):
        source, keep, kind, offset = borrowed_parts.PARTS["barracks/bed_bedding"]
        target = self.tmp / "bed_bedding.glb"
        borrowed_parts.extract(source, target, keep, kind, offset)
        g, _, acc = read_glb(target)
        carriers = acc(g["meshes"][0]["primitives"][0]["attributes"]["TEXCOORD_1"])
        np.testing.assert_allclose(carriers, [[material_kinds.KINDS["cloth"] / 255, 0]] * len(carriers), atol=1e-7)


class ActorKindTest(unittest.TestCase):
    """Monster exports: every face takes its palette slot's kind, and a slot without one stops the export."""

    def setUp(self):
        self.tmp = Path(tempfile.mkdtemp())
        self.addCleanup(shutil.rmtree, self.tmp)
        folder = STUDIO / "characters/beasts/rat"
        self.recipe = json.loads((folder / "character.json").read_text())
        self.columns = actor_kinds.slots(folder, self.recipe)
        self.model = Path(shutil.copy2(folder / "source.glb", self.tmp / "rat.glb"))

    def test_every_face_takes_the_kind_of_its_palette_slot(self):
        actor_kinds.bake(self.model, "rat", self.columns, self.recipe["kinds"])
        g, _, acc = read_glb(str(self.model))
        for primitive in g["meshes"][0]["primitives"]:
            streams = {key: acc(index) for key, index in primitive["attributes"].items()}
            columns = np.rint((streams["TEXCOORD_0"][:, 0] * 128 - actor_kinds.CENTER) / actor_kinds.PITCH).astype(int)
            expected = [material_kinds.KINDS[self.recipe["kinds"][self.columns[c]]] for c in columns.tolist()]
            np.testing.assert_array_equal(np.rint(streams["TEXCOORD_1"][:, 0] * 255), expected)
            self.assertEqual(len(streams["TEXCOORD_2"]), len(streams["POSITION"]))

    def test_baking_again_changes_nothing(self):
        actor_kinds.bake(self.model, "rat", self.columns, self.recipe["kinds"])
        once = baked(self.model)
        actor_kinds.bake(self.model, "rat", self.columns, self.recipe["kinds"])
        np.testing.assert_array_equal(baked(self.model), once)

    def test_a_slot_without_a_kind_fails_by_name(self):
        kinds = {slot: kind for slot, kind in self.recipe["kinds"].items() if slot != "eyes"}
        with self.assertRaisesRegex(ValueError, "rat.*eyes"):
            actor_kinds.bake(self.model, "rat", self.columns, kinds)

    def test_every_shipped_studio_monster_carries_kinds(self):
        recipes = [p for p in (STUDIO / "characters").glob("*/*/character.json") if "kinds" in json.loads(p.read_text())]
        self.assertGreater(len(recipes), 30)
        for path in recipes:
            with self.subTest(monster=path.parent.name):
                key = f"{path.parent.parent.name}/{path.parent.name}"
                g, _, _ = read_glb(str(Character(key).glb))
                for mesh in g["meshes"]:
                    for primitive in mesh["primitives"]:
                        self.assertLessEqual({"TEXCOORD_1", "TEXCOORD_2"}, set(primitive["attributes"]))

    def test_shipped_kaykit_monsters_match_their_table(self):
        models = list(kaykit_actors.packs())
        self.assertTrue(models)
        for path, columns, kinds, cell_of in models:
            with self.subTest(monster=path.stem):
                files = [path] + [path.with_suffix(".bin")] * (path.suffix == ".gltf")
                copies = [Path(shutil.copy2(file, self.tmp / file.name)) for file in files]
                actor_kinds.bake(copies[0], path.stem, columns, kinds, cell_of)
                for copy, file in zip(copies, files):
                    self.assertEqual(copy.read_bytes(), file.read_bytes())


class ItemKindTest(unittest.TestCase):
    """Items take each palette slot's kind from one table, the most specific entry first."""

    def test_the_most_specific_entry_names_a_slots_kind(self):
        table = {"slots": {"steel": "metal_polished", "surface": "wood"}, "families": {"suits": {"surface": "cloth"}},
                 "items": {"suits/guard": {"surface_ivory": "bone"}}}
        with unittest.mock.patch.object(item_kinds, "TABLE", table):
            self.assertEqual(item_kinds.kind_of("weapons/sword", "steel_dark"), "metal_polished")
            self.assertEqual(item_kinds.kind_of("suits/mage", "surface_ivory"), "cloth")
            self.assertEqual(item_kinds.kind_of("suits/guard", "surface_ivory"), "bone")
            self.assertIsNone(item_kinds.kind_of("weapons/sword", "mystery"))

    def test_shipped_items_match_their_table(self):
        with tempfile.TemporaryDirectory() as folder:
            # Side by side as shipped, since a recolored tier reads the model it recolors.
            for path in item_kinds.shipped():
                with self.subTest(item=path.stem):
                    copy = Path(folder) / path.relative_to(item_kinds.REPO)
                    if not copy.parent.exists():
                        shutil.copytree(path.parent, copy.parent, ignore=shutil.ignore_patterns("*.import"))
                    item_kinds.refresh(copy)
                    self.assertEqual(copy.read_bytes(), path.read_bytes())


if __name__ == "__main__":
    unittest.main()
