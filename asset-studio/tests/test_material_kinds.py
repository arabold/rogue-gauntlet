"""Material kinds baked into environment exports: the table the game shares, each slot's kind and the `TEXCOORD_1`
carrier.

Run: ./.venv/bin/python -m unittest discover -s asset-studio/tests -v
Exports go to a temporary folder; no Godot run is needed.
"""

import re
import shutil
import sys
import tempfile
import unittest
from pathlib import Path

import numpy as np

STUDIO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(STUDIO))
from core import kit, material_kinds
from core.export import dungeon_atlas, export_static
from core.mesh import read_glb
from items import borrowed_parts, world_surface
from prefabs import decor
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

    def test_every_world_slot_is_made_of_a_kind(self):
        self.assertEqual(set(world_surface.KINDS), set(world_surface.SWATCHES))
        for kind in world_surface.KINDS.values():
            material_kinds.check(kind)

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


if __name__ == "__main__":
    unittest.main()
