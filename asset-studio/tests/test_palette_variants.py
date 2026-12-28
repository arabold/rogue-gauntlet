"""Palette variants keep their base's shading, and a trimmed part leaves a closed, rigged model with the slot's other faces."""
from collections import Counter
from pathlib import Path
import shutil
import sys
import tempfile
import unittest
from unittest.mock import patch

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from core import blender, palette_variants as pv
from core.mesh import read_glb


def _blender_ready():
    try:
        return blender.version(blender.binary()).startswith(blender.pinned())
    except (ValueError, OSError):
        return False


def survey(path, column):
    """The model's clips, joints and open edges (by welded position), and the heights of faces painted in `column`."""
    g, _, acc = read_glb(str(path))
    primitive = g["meshes"][0]["primitives"][0]
    positions = acc(primitive["attributes"]["POSITION"])
    uvs = acc(primitive["attributes"]["TEXCOORD_0"])
    triangles = acc(primitive["indices"]).reshape(-1, 3)
    key = [tuple(np.round(p, 4)) for p in positions]
    edges = Counter(frozenset((key[a], key[b])) for t in triangles for a, b in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])))
    painted = np.floor(uvs[triangles].mean(1)[:, 0] * 256 / pv.SLOT_WIDTH).astype(int) == column
    return {"clips": sorted(a["name"] for a in g["animations"]), "joints": len(g["skins"][0]["joints"]),
            "open": sum(n == 1 for n in edges.values()), "heights": positions[triangles[painted]].mean(1)[:, 1]}


class PaletteVariantTest(unittest.TestCase):
    def test_a_recolor_matches_the_hand_made_summoned_snake(self):
        slots = pv.base_slots("snake/snake")
        summoned = Image.open(pv.MONSTERS / "snake" / "snake_summoned_palette.png").convert("RGB")
        colors = {slot: summoned.getpixel((i * pv.SLOT_WIDTH + 5, 64)) for i, (slot, _) in enumerate(slots)}
        out = np.asarray(pv.recolor(Image.open(pv.base_atlas("snake/snake")), slots, colors), int)
        self.assertLess(np.abs(out - np.asarray(summoned, int)).max(-1).mean(), 3)

    def test_a_recolored_cell_keeps_its_gradient_and_leaves_the_others_alone(self):
        texture = Image.new("RGB", (80, 40), (90, 120, 60))
        for y in range(20):
            for x in range(10, 20):
                texture.putpixel((x, y), (240 - 8 * y, 220 - 8 * y, 200 - 8 * y))
        out = np.asarray(pv.recolor_cells(texture, (8, 2), {"1,0": [120, 30, 40]}), int)
        cell = out[:20, 10:20]
        self.assertLessEqual(np.abs(cell[10, 0] - [120, 30, 40]).max(), 1)
        self.assertTrue((np.diff(cell[:, 0].sum(1)) < 0).all())
        rest = np.delete(out[:20], np.s_[10:20], 1)
        self.assertTrue((rest == [90, 120, 60]).all() and (out[20:] == [90, 120, 60]).all())

    @unittest.skipUnless(_blender_ready(), "needs the pinned Blender")
    def test_trimmed_horns_keep_the_teeth_rig_and_a_closed_head(self):
        horn = [slot for slot, _ in pv.base_slots("kobold/kobold")].index("horn")
        with tempfile.TemporaryDirectory() as folder:
            (Path(folder) / "kobold").mkdir()
            shutil.copy(pv.MONSTERS / "kobold" / "kobold_palette.png", Path(folder) / "kobold")
            with patch.object(pv, "MONSTERS", Path(folder)):
                out = pv.trim_parts("kobold/kobold", "trimmed", [{"slot": "horn", "above": 1.75, "keep": 0.35, "point": 1.4}])
            trimmed = survey(out, horn)
        base = survey(pv.MONSTERS / "kobold" / "kobold.glb", horn)
        self.assertLess(trimmed["heights"].max(), base["heights"].max() - 0.08)
        self.assertEqual((trimmed["heights"] <= 1.75).sum(), (base["heights"] <= 1.75).sum())
        self.assertLessEqual(trimmed["open"], base["open"])
        self.assertEqual((trimmed["clips"], trimmed["joints"]), (base["clips"], base["joints"]))


if __name__ == "__main__":
    unittest.main()
