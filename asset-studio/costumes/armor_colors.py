"""Stage tier colors from the fitted suits without duplicating Blender scenes."""

import argparse
import json
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))

# Source atlas cell -> target row, column, light and dark ends of the gradient.
# Only the named cells change. Skin, straps and unlisted accents keep the original UVs.
PLATE_FINISHES = {"blacksteel_full_plate": "blacksteel", "bloodiron_full_plate": "bloodiron"}
COLORS = {
    "studded_leather_t2": {(0, 4): (0, 7, 0.12, 0.84), (2, 1): (3, 4, 0.69, 0.99), (0, 2): (0, 4, 0.2, 0.88)},
    "astral_vestments_t2": {
        (3, 2): (0, 7, 0.09, 0.93),
        (1, 3): (3, 4, 0.60, 0.97),
        (1, 1): (0, 2, 0.14, 0.82),
    },
    "scale_mail_t2": {(0, 1): (1, 1, 0.44, 0.98), (2, 6): (0, 4, 0.37, 0.89)},
    "steel_plate_t2": {(0, 1): (0, 5, 0.20, 0.91), (1, 2): (1, 1, 0.37, 0.92), (2, 3): (3, 4, 0.61, 0.99)},
    "nightweave_armor_t4": {
        (0, 0): (1, 3, 0.48, 0.98),
        (2, 0): (1, 4, 0.55, 0.98),
        (1, 0): (3, 1, 0.29, 0.92),
    },
    "astral_vestments_t4": {
        (3, 2): (2, 6, 0.22, 0.93),
        (1, 3): (1, 5, 0.03, 0.78),
        (1, 1): (1, 0, 0.07, 0.82),
    },
    "mithril_hauberk_t4": {
        (1, 2): (0, 0, 0.10, 0.97),
        (1, 0): (0, 1, 0.24, 0.96),
        (3, 2): (2, 3, 0.33, 0.98),
    },
    "steel_plate_t4": {(0, 1): (0, 0, 0.31, 0.98), (1, 2): (3, 1, 0.25, 0.93), (2, 3): (1, 3, 0.40, 0.96)},
}


def stage(output):
    """Reopen each original so color changes never accumulate between tiers."""
    import bpy
    from blender.wearable import export, export_display
    from blender.metal_finish import metal_finish

    for key in (*COLORS, *PLATE_FINISHES):
        colors = COLORS.get(key, {})
        base = "gilded_full_plate" if key in PLATE_FINISHES else key.rsplit("_", 1)[0]
        bpy.ops.wm.open_mainfile(filepath=str(HERE / base / (base + ".blend")))
        torso = list(bpy.data.collections["COL_Torso"].objects)
        limbs = list(bpy.data.collections["COL_Limbs"].objects)
        if key in PLATE_FINISHES:
            metal_finish(torso + limbs, PLATE_FINISHES[key], cells=((0, 1), (1, 2)))
        used = set()
        for part in torso + limbs:
            for loop in part.data.uv_layers.active.data:
                u, v = loop.uv
                cell = (int((1 - v) * 4), int(u * 8))
                if cell in colors:
                    used.add(cell)
                    row, col, light, dark = colors[cell]
                    shade = light + (dark - light) * ((1 - v) * 4 - cell[0])
                    loop.uv = ((col + 0.48) / 8, 1 - (row + shade) / 4)
        if used != colors.keys():
            raise ValueError(f"{key}: unmatched palette cells {colors.keys() - used}")
        export(torso + limbs, output / (key + ".glb"), key, bpy.data.objects["ARM_Hero"])
        export_display(torso, limbs, output / (key + "_display.glb"), key + "Display")


def main():
    from core import blender
    from core.wearables import ROOT, link_shared_atlas

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    parser.add_argument("--install", action="store_true")
    args = parser.parse_args()
    output = args.output.resolve()
    blender.run({"output": str(output)}, output, script=Path(__file__).resolve())
    if args.install:
        for key in (*COLORS, *PLATE_FINISHES):
            link_shared_atlas(output / (key + ".glb"), ROOT / f"assets/custom-heroes/armor/{key}.glb")
            link_shared_atlas(
                output / (key + "_display.glb"), ROOT / f"assets/custom-items/armor/body/{key}.glb"
            )


if __name__ == "__main__":
    if "bpy" in sys.modules:
        stage(Path(json.loads(Path(sys.argv[-1]).read_text())["output"]))
    else:
        main()
