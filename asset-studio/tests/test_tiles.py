"""Regression checks for modular tiles: the seam contract, footprints and the build/export guards.

Run: ./.venv/bin/python -m unittest discover -s asset-studio/tests -v
Builds and exports go to a temporary repository; no Godot run is needed.
"""

import contextlib
import io
import json
import shutil
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from core import kit, material_kinds
from items import solid
from tiles import dressing, floors, kaykit, overlays, walls, workflow
from tiles.geometry import clip, rect


def build(family_key, recipe):
    """Every piece of a recipe, built in memory: {stem: (piece, mesh)}."""
    family = workflow.Family(family_key)
    return {stem: (piece, family.build_piece(recipe, piece, variant)) for piece, variant, stem in family.tiles(recipe)}


class TileGeometryTest(unittest.TestCase):
    def test_clip_marks_flush_cuts_but_keeps_joints_lying_on_the_tile_edge(self):
        poly, joints = clip(rect(1.5, 0, 2.5, .4), [True] * 4, (-2, -2), (2, 2))
        self.assertAlmostEqual(poly[:, 0].max(), 2.0)
        self.assertEqual(sorted(joints), [False, True, True, True])
        _, joints = clip(rect(1.5, 0, 2.0, .4), [True] * 4, (-2, -2), (2, 2))
        self.assertTrue(all(joints), "A cell ending exactly on the tile edge is still grouted there")
        self.assertEqual(clip(rect(2.0, 0, 2.5, .4), [True] * 4, (-2, -2), (2, 2)), (None, None))

    def test_every_dungeon_family_is_closed_on_its_footprint_and_seamless(self):
        for key in workflow.families():
            with self.subTest(key):
                recipe = workflow.Family(key).recipe()
                pieces = build(key, recipe)
                for stem, (piece, mesh) in pieces.items():
                    report = solid.inspect(mesh.verts, mesh.faces)
                    # Dressed walls keep KayKit's open panels (a carving may remove some open accent
                    # bricks, never add defects); everything else is closed.
                    source = workflow.kaykit_source(recipe.get("design", {}), piece) if recipe["style"] in workflow.DERIVED else None
                    allowed = solid.inspect(source.verts, source.faces) if source is not None else {}
                    for defect, count in getattr(mesh, "authored", {}).items():
                        allowed[defect] = allowed.get(defect, 0) + count  # KayKit decor keeps its own topology.
                    for defect in ("boundary_edges", "nonmanifold_edges", "inconsistent_edges", "duplicate_faces"):
                        self.assertLessEqual(report[defect], allowed.get(defect, 0), f"{stem} {defect}")
                    self.assertLessEqual(len(mesh.faces), recipe["budget"]["triangles"], stem)
                self.assertEqual(workflow.seam_report(recipe, pieces)["errors"], [])

    def test_seam_check_rejects_a_floor_whose_edge_drifts(self):
        pieces = {f"t{v}": ("large", floors.planks({}, "large", v, "test/planks")) for v in "AB"}
        pieces["s"] = ("small", floors.planks({}, "small", "A", "test/planks"))
        self.assertEqual(workflow.floor_seams(pieces)["errors"], [])
        broken = pieces["tB"][1]
        lifted = broken.verts.copy()
        edge = np.isclose(lifted[:, 0], 2.0) & (lifted[:, 1] > .04)
        lifted[edge, 1] += .02
        pieces["tB"] = ("large", type(broken)(lifted, broken.faces, broken.slots))
        self.assertTrue(any("tB" in e for e in workflow.floor_seams(pieces)["errors"]))

    def test_small_and_large_tiles_share_one_seam_and_mixed_variants_differ(self):
        large = floors.flagstones({"layout": "running"}, "large", "A", "test/bricks")
        small = floors.flagstones({"layout": "running"}, "small", "A", "test/bricks")
        other = floors.flagstones({"layout": "running"}, "large", "B", "test/bricks")
        self.assertEqual(workflow.floor_seams({"l": ("large", large), "s": ("small", small), "o": ("large", other)})["errors"], [])
        again = floors.flagstones({"layout": "running"}, "large", "A", "test/bricks")
        np.testing.assert_array_equal(large.verts, again.verts)
        self.assertFalse(len(large.verts) == len(other.verts) and np.allclose(large.verts, other.verts),
                         "Variants must differ inside the tile")

    def test_wall_pieces_share_one_symmetric_end_and_fill_the_kaykit_footprint(self):
        design = {"courses": 7}
        pieces = {p: (p, walls.masonry(design, p, "A", "test/wall")) for p in walls.PIECES}
        self.assertEqual(workflow.wall_seams(pieces)["errors"], [])
        for piece, (_, mesh) in pieces.items():
            lo, hi = workflow.FOOTPRINT[piece]
            np.testing.assert_allclose(mesh.verts.min(0), lo, atol=1e-4)
            np.testing.assert_allclose(mesh.verts.max(0), hi, atol=1e-4)
        wall = pieces["wall"][1]
        skewed = wall.verts.copy()
        skewed[np.isclose(skewed[:, 0], 2.0) & (skewed[:, 2] > .4), 2] -= .03
        pieces["wall"] = ("wall", type(wall)(skewed, wall.faces, wall.slots))
        self.assertTrue(workflow.wall_seams(pieces)["errors"], "A one-sided end must fail the mirrored-end check")

    def test_built_walls_hang_decor_on_kaykits_face_unless_a_recipe_allows_relief(self):
        face, panel = workflow.kaykit_face()
        self.assertAlmostEqual(face, .33, delta=.01, msg="The game hangs wall decor 0.17 inside KayKit's 0.5 trim")
        masonry = {"kind": "wall", "style": "masonry"}
        self.assertEqual(workflow.face_report(masonry, {"wall": ("wall", kaykit.load("wall")[0])})["errors"], [])
        # Masonry stones standing out to the trim would swallow a tapestry.
        stones = {"wall": ("wall", walls.masonry({"courses": 7}, "wall", "A", "test/wall"))}
        self.assertTrue(workflow.face_report(masonry, stones)["errors"])
        self.assertEqual(workflow.face_report({**masonry, "design": {"face_relief": .2}}, stones)["errors"], [],
                         "An explicit relief lets a family leave KayKit's face on purpose")
        dressed = {"wall": ("wall", dressing.dressed({"vines": 2}, "wall", "A", "test/moss"))}
        self.assertEqual(workflow.face_report({"kind": "wall", "style": "dressed"}, dressed)["errors"], [])

    def test_cave_mount_spans_stay_clear_of_every_timber(self):
        recipe = workflow.Family("dungeon/wall_cave").recipe()
        timber = set(recipe.get("design", {}).get("wood_tones", ["wood", "wood_cut"]))
        (_, (y0, y1)) = workflow.FACE_BAND["wall"]
        for stem, (piece, mesh) in build("dungeon/wall_cave", recipe).items():
            spans = getattr(mesh, "extras", {}).get("mount_spans")
            if spans is None:
                continue
            with self.subTest(stem):
                wood = mesh.faces_where(np.isin([str(s) for s in mesh.slots], list(timber))).verts
                wood = wood[(wood[:, 1] > y0) & (wood[:, 1] < y1)][:, [0, 2]]
                for x0, z0, x1, z1 in spans:
                    start, direction = np.array([x0, z0]), np.array([x1 - x0, z1 - z0])
                    length = np.linalg.norm(direction)
                    direction /= length
                    along = (wood - start) @ direction
                    across = np.abs((wood - start) @ np.array([-direction[1], direction[0]]))
                    inside = (across < .5) & (along > 0) & (along < length)
                    self.assertFalse(inside.any(), f"span {[x0, z0, x1, z1]} covers timber at {wood[inside][:3]}")
                if piece in ("wall", "wall_half"):
                    self.assertTrue(spans, "Plain walls take decor between their end posts")

    def test_gothic_walls_share_one_seam_and_keep_kaykits_thickness(self):
        self.assert_one_wall("wall_gothic", "wall_gothic_window", "wall_gothic_candles", "wall_gothic_buttress",
                             proud=("wall_gothic_buttress",))

    def test_waterworks_walls_share_one_seam_and_keep_kaykits_thickness(self):
        self.assert_one_wall("wall_waterworks", "wall_waterworks_outfall", "wall_waterworks_slimy",
                             "wall_waterworks_mossy", "wall_waterworks_overgrown",
                             proud=("wall_waterworks_outfall", "wall_waterworks_slimy", "wall_waterworks_mossy",
                                    "wall_waterworks_overgrown"))

    def assert_one_wall(self, *names, proud):
        """Decor hangs flush on the walls, and features join plain pieces and junctions without a step. The `proud`
        families stand out past the face on purpose and take no decor."""
        combined = {}
        for name in names:
            key = f"dungeon/{name}"
            recipe = workflow.Family(key).recipe()
            pieces = build(key, recipe)
            combined.update(pieces)
            if name in proud:
                continue
            for stem, faces in workflow.face_report(recipe, pieces)["faces"].items():
                self.assertLessEqual(faces[1], .33, f"{stem} stands proud of the face decor hangs on")
                self.assertGreaterEqual(faces[0], .25, f"{stem} sits behind KayKit's panel")
        self.assertEqual(workflow.wall_seams(combined)["errors"], [])

    def test_dressing_keeps_the_kaykit_wall_and_its_ends_untouched(self):
        design = {"patches": 2, "grass": 3, "vines": 2, "cap_moss": 2, "slime": 2, "pools": 2}
        pieces = {p: (p, dressing.dressed(design, p, "A", "test/moss")) for p in walls.PIECES}
        self.assertEqual(workflow.source_seams(pieces, {})["errors"], [])
        wall, source = pieces["wall"][1], kaykit.load("wall")[0]
        np.testing.assert_array_equal(wall.verts[: len(source.verts)], source.verts)
        self.assertGreater(len(wall.faces), len(source.faces) + 200, "Growth must actually be added")
        grown = wall.verts[len(source.verts):]
        self.assertLess(np.abs(grown[:, 0]).max(), 2.0 - dressing.END_MARGIN + .25)
        moved = kit.Piece(wall.verts + [0, 0, 0], wall.faces, wall.slots)
        moved.verts[np.isclose(moved.verts[:, 0], 2.0) & (moved.verts[:, 1] > 1)] += [0, 0, .05]
        self.assertTrue(workflow.source_seams({"wall": ("wall", moved)}, {})["errors"])

    def test_carved_niche_is_a_sealed_recess_in_kaykits_panel(self):
        source = kaykit.load("wall")[0]
        slots = {"wall": "recess", "back": "recess_dark", "soot": "soot"}
        carved = dressing.carve(source, [{"side": 1, "outline": dressing.arch(0.0, 1.2, .85, 1.15), "depth": .22}], slots)
        before, after = solid.inspect(source.verts, source.faces), solid.inspect(carved.verts, carved.faces)
        for defect in ("nonmanifold_edges", "inconsistent_edges", "duplicate_faces"):
            self.assertEqual(after[defect], 0, defect)
        self.assertLessEqual(after["boundary_edges"], before["boundary_edges"], "The panel must stay joined to its neighbors")
        recess = carved.verts[carved.faces[carved.slots == "recess_dark"]].reshape(-1, 3)
        self.assertAlmostEqual(recess[:, 2].max(), .25 - .22, places=5)
        self.assertEqual(workflow.source_seams({"wall": ("wall", carved)}, {})["errors"], [])

    def test_decor_prefabs_keep_kaykit_colors_and_stand_on_the_floor(self):
        from prefabs import decor
        colors, _ = decor.palette()
        for name in decor.DECOR:
            with self.subTest(name):
                piece = decor.load(name)
                self.assertAlmostEqual(piece.verts[:, 1].min(), 0.0, places=5)
                slots = [material_kinds.split(s) for s in piece.slots]
                self.assertTrue({slot for slot, _ in slots} <= set(colors), "every face keeps a source color")
                self.assertTrue(all(kind for _, kind in slots), "every face says what it is made of")
        book = decor.load("book_teal")
        self.assertGreater(len(set(map(str, book.slots))), 1, "covers and pages stay separate colors")

    def test_palette_reproduces_kaykit_swatch_gradients_exactly(self):
        from core import mesh
        from PIL import Image
        gradient = kaykit.gradients()["kaykit_04"]
        atlas = mesh.Atlas([gradient[16]], looks={"kaykit_04": {"gradient": gradient}}, slot_names=["kaykit_04"])
        texture = np.asarray(Image.open(kaykit.SOURCE / "dungeon_texture.png").convert("RGB"), float)
        image = np.asarray(atlas.image.convert("RGB"), float)
        for t in (.1, .3, .5, .7, .9):
            u, v = atlas.gradient_uv(np.array(0), np.array(t))
            ours = image[int(v * image.shape[0]), int(u * image.shape[1])]
            theirs = texture[int(t * texture.shape[0] / 4), int(4.4 * texture.shape[1] / 8)]  # Swatch row 0, column 4.
            self.assertLessEqual(np.abs(ours - theirs).max(), 6, f"plank swatch at t={t}")

    def test_alcove_contents_fit_their_shelves_and_a_crypt_holds_one_skull(self):
        shape = dressing.ALCOVE
        levels = [shape["sill"] + shape["board"] + k * shape["spacing"] for k in range(3)]
        undersides = [levels[1] - shape["board"], levels[2] - shape["board"], shape["top"]]
        for key in ("dungeon/wall_crypt", "dungeon/wall_alcove"):
            family = workflow.Family(key)
            recipe = family.recipe()
            for piece, variant, stem in family.tiles(recipe):
                with self.subTest(stem):
                    from tiles.geometry import rng
                    r = rng(key, variant, piece, "overgrowth")
                    _, extras = dressing.carved(recipe["design"], piece, variant, r, kaykit.load(piece)[0], {"wall": "w", "back": "b"})
                    placed = [p for p in extras if hasattr(p, "decor") and p.decor != "keyring_hanging"]
                    contents = recipe["design"]["alcove"]["contents"]
                    shelved = contents[(ord(variant) - ord("A")) % len(contents)] in dressing.SHELVED
                    for part in placed:
                        base, top = part.verts[:, 1].min(), part.verts[:, 1].max()
                        ceiling = min(u for u in undersides if u > base + .05) if shelved else shape["top"]
                        self.assertLessEqual(top, ceiling + 1e-6, f"{part.decor} pokes into the board or arch above it")
                    if key.endswith("crypt"):
                        self.assertEqual(sum(p.decor == "skull" for p in placed), 1)

    def test_mine_cave_accent_families_share_wall_cave_seam_and_export_empty_mount_spans(self):
        base_recipe = workflow.Family("dungeon/wall_cave").recipe()
        combined = {"wall_cave_A": ("wall", workflow.Family("dungeon/wall_cave").build_piece(base_recipe, "wall", "A"))}
        for name in ("wall_cave_crystal", "wall_cave_crumbled", "wall_cave_timbered", "wall_cave_ore"):
            key = f"dungeon/{name}"
            recipe = workflow.Family(key).recipe()
            pieces = build(key, recipe)
            for stem, (piece, mesh) in pieces.items():
                self.assertEqual(mesh.extras.get("mount_spans"), [], f"{stem} should not accept wall decor")
                combined[stem] = (piece, mesh)
        self.assertEqual(workflow.wall_seams(combined)["errors"], [])

    def test_catacomb_family_preserves_kaykit_seams_and_builds_distinct_variants(self):
        recipe = workflow.Family("dungeon/wall_catacomb").recipe()
        pieces = build("dungeon/wall_catacomb", recipe)
        self.assertEqual(workflow.source_seams(pieces, recipe["design"])["errors"], [])
        wall_stems = [stem for stem, (piece, _) in pieces.items() if piece == "wall"]
        self.assertEqual(len(wall_stems), 6)
        tri_counts = {len(pieces[stem][1].faces) for stem in wall_stems}
        self.assertGreaterEqual(len(tri_counts), 5, "Catacomb variants should carry distinct carved geometry")

    def test_rug_ends_stay_off_the_cell_edge_and_runs_align_by_border(self):
        pieces = {p: (p, overlays.carpet({}, p, "A", "test/rug")) for p in overlays.BORDERS}
        self.assertEqual(workflow.overlay_seams(pieces)["errors"], [])
        edge = pieces["edge"][1]
        self.assertGreater(edge.verts[:, 2].min(), -2.0 + .1, "The border side of a rug is inset from the cell")
        self.assertAlmostEqual(edge.verts[:, 2].max(), 2.0, places=5)

    def test_shore_pool_families_keep_natural_diagonal_edges_within_cell(self):
        lo, hi = np.array(workflow.WITHIN["pool"][0]), np.array(workflow.WITHIN["pool"][1])
        for key in ("dungeon/floor_lake", "dungeon/floor_lava"):
            with self.subTest(key):
                family = workflow.Family(key)
                recipe = family.recipe()
                # Seams and closedness are already checked across every family in test_every_dungeon_family_...;
                # check shore-specific bounds, diagonal headland geometry, and center shoal outcrop here.
                built = {(piece, variant): family.build_piece(recipe, piece, variant)
                         for piece, variant in (("corner", "A"), ("edge", "A"), ("inner_corner", "A"), ("runner_end", "A"), ("center", "A"), ("center", "B"))}
                for (piece, variant), mesh in built.items():
                    self.assertTrue((mesh.verts.min(0) >= lo - 1e-4).all(), f"{key} {piece}_{variant} below pool bounds")
                    self.assertTrue((mesh.verts.max(0) <= hi + 1e-4).all(), f"{key} {piece}_{variant} above pool bounds")
                corner = built[("corner", "A")]
                dry_headland = corner.verts[(corner.verts[:, 1] > 0.02) & (corner.verts[:, 0] < -0.5) & (corner.verts[:, 2] < -0.5)]
                self.assertGreater(len(dry_headland), 10, f"{key} corner should carry a diagonal dry headland")
                inner = built[("inner_corner", "A")]
                inner_tip = inner.verts[(inner.verts[:, 1] > 0.02) & (inner.verts[:, 0] < -1.4) & (inner.verts[:, 2] < -1.4)]
                self.assertGreaterEqual(len(inner_tip), 3, f"{key} inner_corner should carry a NW dry corner tip")
                self.assertGreater(len(built[("center", "B")].faces), len(built[("center", "A")].faces),
                                   f"{key} center_B should include its shoal rock")

    def test_dungeon_palette_exports_external_texture_uri_and_maps_swatches(self):
        from core import mesh
        from core.export import dungeon_atlas, export_static
        family = workflow.Family("dungeon/floor_lake")
        data = family.recipe()
        piece = family.build_piece(data, "corner", "A")
        looks = family.looks(data, family.colors(data))
        with tempfile.TemporaryDirectory() as tmp:
            glb = Path(tmp) / "floor_lake_corner_A.glb"
            export_static(str(glb), "floor_lake_corner_A", piece, materials=looks, crease=30.0,
                          height_range=workflow.HEIGHT_RANGE["pool"],
                          shared_atlas=dungeon_atlas(export_dir=data["export"]["folder"]))
            g, _, acc = mesh.read_glb(str(glb))
        self.assertEqual(len(g["images"]), 1)
        img = g["images"][0]
        self.assertEqual(img["name"], "dungeon_texture")
        self.assertEqual(img["uri"], "../../kaykit-dungeon-remastered/dungeon_texture.png")
        self.assertNotIn("bufferView", img)
        prim = g["meshes"][0]["primitives"][0]
        uv = acc(prim["attributes"]["TEXCOORD_0"])
        bank_uv = uv[acc(prim["indices"]).ravel()]
        self.assertTrue(np.any(np.isclose(bank_uv[:, 0], 5.4 / 8.0, atol=1e-4)))
        flat_bank = bank_uv[np.isclose(bank_uv[:, 0], 5.4 / 8.0, atol=1e-4)]
        self.assertGreaterEqual(flat_bank[:, 1].min(), 0.0)
        self.assertLessEqual(flat_bank[:, 1].max(), 0.25)

    def test_lake_rim_and_bank_top_sample_the_cave_floor_they_continue(self):
        from core import mesh
        from core.export import dungeon_atlas, export_static

        def level_corners(key, piece, height):
            """Atlas v of every exported corner lying level at `height`."""
            family = workflow.Family(key)
            data = family.recipe()
            colors = family.colors(data)
            with tempfile.TemporaryDirectory() as tmp:
                glb = Path(tmp) / "tile.glb"
                export_static(str(glb), "tile", family.build_piece(data, piece, "A"), colors,
                              materials=family.looks(data, colors), crease=30.0, height_range=workflow.HEIGHT_RANGE[data["kind"]],
                              shared_atlas=dungeon_atlas(export_dir=data["export"]["folder"]))
                g, _, acc = mesh.read_glb(str(glb))
            corners = []
            for prim in g["meshes"][0]["primitives"]:
                index = acc(prim["indices"]).ravel()
                position, normal, uv = (acc(prim["attributes"][name])[index] for name in ("POSITION", "NORMAL", "TEXCOORD_0"))
                corners.append(uv[np.isclose(position[:, 1], height, atol=1e-6) & (normal[:, 1] > .999), 1])
            return np.concatenate(corners)

        lake = workflow.Family("dungeon/floor_lake").recipe()
        # The cave ground's seam band lies level at the lake rim's height, so tiles meeting there must sample one texel row.
        cave = level_corners("dungeon/floor_cave", "large", lake["design"]["rim_top"])
        rim = level_corners("dungeon/floor_lake", "corner", lake["design"]["rim_top"])
        self.assertGreater(len(cave), 100)
        self.assertGreater(len(rim), 100)
        self.assertTrue(np.allclose(rim, np.median(cave), atol=1e-6), "lake rim or bank top strays from the cave floor's shade")

    def test_dungeon_palette_supports_semantic_swatches_without_rgb_colors(self):
        from core import kit, mesh
        from core.export import dungeon_atlas, export_static
        with tempfile.TemporaryDirectory() as tmp:
            glb = Path(tmp) / "semantic.glb"
            piece = kit.Piece.merge(kit.bevel_box((1, 1, 1), 0.05, "wood"),
                                    kit.bevel_box((0.5, 0.5, 0.5), 0.02, "stone_light", center=(0, 1, 0)))
            export_static(str(glb), "semantic", piece,
                          materials={"stone_light": {"swatch": "kaykit_05", "range": [0.2, 0.8]}},
                          shared_atlas=dungeon_atlas(export_dir="res://assets/custom-tiles"))
            g, _, acc = mesh.read_glb(str(glb))
            self.assertEqual(g["images"][0]["uri"], "../kaykit-dungeon-remastered/dungeon_texture.png")
            uv = acc(g["meshes"][0]["primitives"][0]["attributes"]["TEXCOORD_0"])
            # "wood" resolves implicitly via DUNGEON_SWATCHES ((0, 4), 0.45) -> u = 4.45/8
            self.assertTrue(np.any(np.isclose(uv[:, 0], 4.45 / 8.0, atol=1e-4)))
            # "stone_light" explicit kaykit_05 -> u = 5.4/8
            self.assertTrue(np.any(np.isclose(uv[:, 0], 5.4 / 8.0, atol=1e-4)))

    def test_dungeon_palette_refuses_to_snap_a_distant_color(self):
        from core import kit
        from core.export import dungeon_atlas, export_static
        atlas = dungeon_atlas(export_dir="res://assets/custom-tiles")
        banner = kit.bevel_box((0.3, 0.4, 0.1), 0.02, "cloth")
        with tempfile.TemporaryDirectory() as tmp:
            glb = Path(tmp) / "banner.glb"
            # A dark muted purple is nearest the blue cell; snapping it there would recolor it unnoticed.
            with self.assertRaisesRegex(ValueError, r"cloth: RGB \(72, 68, 113\) is delta E 1\d\.\d"):
                export_static(str(glb), "banner", banner, {"cloth": (72, 68, 113)}, shared_atlas=atlas)
            export_static(str(glb), "banner", banner, {"cloth": (72, 68, 113)},
                          materials={"cloth": {"swatch": "kaykit_13", "range": [0.4, 0.65]}}, shared_atlas=atlas)
            # A color on the sheet still snaps without a name.
            export_static(str(glb), "banner", banner, {"cloth": (97, 39, 135)}, shared_atlas=atlas)

    def test_borrowed_skeleton_decor_keeps_its_kaykit_gradient(self):
        from core import mesh
        from core.color_math import srgb_to_lab
        from core.export import dungeon_atlas, export_static
        from items import model
        from prefabs import decor
        colors, materials = decor.palette()
        atlas = dungeon_atlas(export_dir="res://assets/custom-tiles/dungeon")
        export_dir = workflow.REPO / "assets/custom-tiles/dungeon"
        with tempfile.TemporaryDirectory() as tmp:
            # The skeleton minion's skull samples KayKit's skeleton sheet, keeping its pale bone and dark sockets.
            skull = Path(tmp) / "skull.glb"
            export_static(str(skull), "skull", decor.load("skull"), colors, materials=materials, shared_atlas=atlas)
            g, _, _ = mesh.read_glb(str(skull))
            self.assertEqual([image["uri"] for image in g["images"]], ["../../kaykit-skeletons/skeleton_texture.png"])
            _, _, bone = model.geometry(skull, base_dir=export_dir)
            lightness = srgb_to_lab(bone)[:, 0]
            self.assertGreater(lightness.max(), 88)
            self.assertLess(lightness.min(), 35)

    def test_shore_basin_outline_leaves_every_dry_bay_walkable(self):
        from tiles import pools

        def inside(polygons, points):
            """Whether each point lies in the basin, and its distance from the basin's outline."""
            return (np.logical_xor.reduce([kit._inside(points, polygon) for polygon in polygons]),
                    np.min([kit._outline_distance(points, polygon) for polygon in polygons], axis=0))

        limit = pools.TOP - pools.WALK_DEPTH
        for key in ("dungeon/floor_lake", "dungeon/floor_lava"):
            family = workflow.Family(key)
            recipe = family.recipe()
            for piece in ("edge", "corner", "inner_corner", "runner", "runner_end"):
                with self.subTest(key=key, piece=piece):
                    built = family.build_piece(recipe, piece, "A")
                    # The ground: the bank and, where the recipe names the floor it continues, its dry rim.
                    terrain = [recipe["design"]["bank_slot"], recipe["design"].get("floor", {}).get("slot")]
                    bank = built.verts[built.faces][np.isin(built.slots, terrain)]
                    bank = bank.reshape(-1, 3)
                    within = np.all(np.abs(bank[:, [0, 2]]) < pools.HALF - .05, axis=1)
                    dry = bank[within & (bank[:, 1] > limit + .03)][:, [0, 2]]
                    sunk = bank[within & (bank[:, 1] < limit - .08)][:, [0, 2]]
                    # The outline is simplified within .04, so the bank right at it may fall either side.
                    hit, near = inside(built.extras["basin_outline"], dry)
                    self.assertFalse((hit & (near > .05)).any(), "dry bank lies inside the basin")
                    hit, near = inside(built.extras["basin_outline"], sunk)
                    self.assertFalse((~hit & (near > .05)).any(), "sunken bank lies outside the basin")

    def test_bridge_families_keep_walkable_deck_within_cell_and_match_open_seams(self):
        from tiles import bridges
        lo, hi = np.array(workflow.WITHIN["bridge"][0]), np.array(workflow.WITHIN["bridge"][1])
        for key in ("dungeon/floor_bridge_plank", "dungeon/floor_bridge_stone"):
            with self.subTest(key):
                family = workflow.Family(key)
                recipe = family.recipe()
                pieces = build(key, recipe)
                self.assertEqual(workflow.open_seams(pieces, bridges.OPEN_ENDS, np.arange(-1.40, 1.05, .008))["errors"], [])
                for stem, (piece, mesh) in pieces.items():
                    self.assertTrue((mesh.verts.min(0) >= lo - 1e-4).all(), f"{stem} below bridge bounds")
                    self.assertTrue((mesh.verts.max(0) <= hi + 1e-4).all(), f"{stem} above bridge bounds")
                    tri = mesh.verts[mesh.faces]
                    centers = tri.mean(1)
                    deck_tris = tri[(np.abs(centers[:, 0]) <= 1.1) & (np.abs(centers[:, 2]) <= 1.1)]
                    self.assertGreater(len(deck_tris), 0, f"{stem} missing central walkable deck")
                    self.assertLessEqual(deck_tris[:, :, 1].max(), bridges.DECK_TOP + 1e-4, f"{stem} obstructs central deck")


class TileWorkflowTest(unittest.TestCase):
    """Build, freshness and export ownership in an isolated repository."""

    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.repo = Path(temp.name).resolve()
        work = self.repo.parent / (self.repo.name + "-tiles-work")
        self.addCleanup(shutil.rmtree, work, True)
        stack = contextlib.ExitStack()
        self.addCleanup(stack.close)
        stack.enter_context(patch.object(workflow, "REPO", self.repo))
        stack.enter_context(patch.object(workflow, "TILESETS", self.repo / "asset-studio/tilesets"))
        stack.enter_context(patch.object(workflow, "EXPORT_ROOT", self.repo / "assets/custom-tiles"))
        stack.enter_context(patch.object(workflow, "work_root", return_value=work))
        stack.enter_context(patch.object(workflow.publication, "fingerprint", return_value="test-inputs"))
        stack.enter_context(patch.object(workflow.Family, "inputs", return_value={"builders": "test"}))
        stack.enter_context(contextlib.redirect_stdout(io.StringIO()))
        self.recipe = {"version": 1, "name": "Test planks", "kind": "floor", "style": "planks",
                       "colors": {"plank": [150, 92, 60], "plank_light": [162, 102, 66], "plank_dark": [134, 80, 52],
                                  "plank_warm": [156, 88, 54], "grout": [62, 40, 30]},
                       "materials": {"grout": {"kind": "pitch"}},
                       "pieces": {"large": ["A"], "small": ["A"]}, "budget": {"triangles": 1200},
                       "export": {"folder": "res://assets/custom-tiles/test"}}
        self.path = self.repo / "asset-studio/tilesets/test/floor_test.json"
        self.path.parent.mkdir(parents=True)
        self.path.write_text(json.dumps(self.recipe))

    def test_build_stages_named_tiles_and_rejects_stale_inputs(self):
        family = workflow.Family("test/floor_test")
        report = family.build()
        self.assertEqual(sorted(p.name for p in family.staged.glob("*.glb")),
                         ["floor_test_large_A.glb", "floor_test_small_A.glb"])
        self.assertEqual(report["errors"], [])
        self.assertEqual(len(family.models()), 2)
        self.path.write_text(json.dumps({**self.recipe, "name": "Changed"}))
        with self.assertRaisesRegex(ValueError, "build again"):
            family.models()

    def test_export_copies_into_the_tile_tree_and_protects_foreign_models(self):
        family = workflow.Family("test/floor_test")
        family.build()
        target = self.repo / "assets/custom-tiles/test"
        target.mkdir(parents=True)
        (target / "floor_test_large_A.glb").write_bytes(b"someone else's art")
        with self.assertRaisesRegex(ValueError, "Existing model differs"):
            family.export(no_import=True)
        family.export(no_import=True, force=True)
        self.assertEqual((target / "floor_test_large_A.glb").read_bytes(),
                         (family.staged / "floor_test_large_A.glb").read_bytes())
        family.export(no_import=True)  # Owned by the receipt now: a rebuild may replace it.

    def test_recipes_cannot_export_outside_custom_tiles(self):
        self.path.write_text(json.dumps({**self.recipe, "export": {"folder": "res://assets/custom-items/x"}}))
        with self.assertRaises(ValueError):
            workflow.Family("test/floor_test").recipe()


if __name__ == "__main__":
    unittest.main()
