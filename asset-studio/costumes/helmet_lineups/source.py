"""Author two helmet families in the shared adventurer hat frame."""

import json
from pathlib import Path
import sys

import bpy

sys.path[:0] = [str(Path(__file__).resolve().parent), str(Path(__file__).resolve().parents[2])]

from blender.metal_finish import metal_finish
from blender.wearable import Wearable, export
from forms import ZONE
from hoods import emberfall, tideveil, recolor
from cathedral import cathedral
from bascinet import bascinet
from ironward import kettle, nasal
from sallet import sallet
from veilguard import half_helm, leather_cap, spellward, trail_hood, veil_mask


HOST = Path(__file__).resolve().parents[2] / "rigs/hosts/adventurer_heads.glb"
SWATCHES = {
    "mulberry": (1, 4, 0.51, 0.98),
    "wine": (1, 4, 0.91, 0.99),
    "lagoon": (2, 0, 0.57, 0.99),
    "pine": (2, 0, 0.88, 0.99),
    "gunmetal": (0, 1, 0.71, 0.97),
    "pewter": (1, 2, 0.18, 0.70),
    "champagne": (3, 1, 0.33, 0.76),
    "warm iron": (0, 5, 0.12, 0.83),
    "blue iron": (1, 2, 0.38, 0.92),
    "forest": (3, 4, 0.80, 0.99),
    "forest teal": (3, 3, 0.89, 0.99),
    "charcoal plum": (0, 1, 0.75, 0.95),
    "iron": (1, 2, 0.25, 0.87),
    "steel": (1, 2, 0.09, 0.75),
    "pale": (1, 0, 0.26, 0.79),
    "slate": (1, 2, 0.53, 0.96),
    "dark steel": (0, 1, 0.49, 0.95),
    "shadow": (0, 3, 0.72, 0.99),
    "bronze": (1, 1, 0.55, 0.96),
    "gold": (3, 1, 0.23, 0.90),
    "leather": (0, 2, 0.32, 0.93),
    "binding": (0, 7, 0.47, 0.92),
    "thread": (3, 0, 0.35, 0.79),
    "green": (3, 4, 0.76, 0.98),
    "teal": (2, 0, 0.75, 0.98),
    "plum": (1, 3, 0.70, 0.98),
    "violet": (1, 3, 0.41, 0.93),
    "moonstone": (2, 6, 0.15, 0.72),
}

MODELS = {
    "emberfall_hood": emberfall,
    "tideveil_hood": tideveil,
    "ironward_kettle": kettle,
    "ironward_nasal_helm": nasal,
    "ironward_sallet": sallet,
    "ironward_bascinet": bascinet,
    "ironward_cathedral_helm": cathedral,
    "veilguard_leather_cap": leather_cap,
    "veilguard_trail_hood": trail_hood,
    "veilguard_half_helm": half_helm,
    "veilguard_mask": veil_mask,
    "veilguard_spellward_helm": spellward,
}


def model_recipe(key):
    """Keep the measured hero heads available in the source without exporting them."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(HOST))
    references = bpy.data.collections.new("Fit References")
    bpy.context.scene.collection.children.link(references)
    for obj in list(bpy.context.scene.objects):
        for prior in list(obj.users_collection):
            prior.objects.unlink(obj)
        references.objects.link(obj)
        obj.hide_set(True)
        obj.hide_render = True
    wearable = Wearable(None, SWATCHES, (ZONE,))
    MODELS[key](wearable)
    bpy.ops.object.select_all(action="DESELECT")
    for part in wearable.parts[ZONE]:
        part.select_set(True)
    bpy.context.view_layer.objects.active = wearable.parts[ZONE][0]
    bpy.context.preferences.filepaths.save_version = 0
    return wearable.parts[ZONE]


def run(job):
    """Build or export one or more helmets with a single Blender process."""
    for recipe in job["recipes"]:
        source, output = Path(recipe["source"]), Path(recipe["output"])
        if job["model"]:
            parts = model_recipe(recipe["base"])
        else:
            bpy.ops.wm.open_mainfile(filepath=str(source))
            parts = list(bpy.data.collections[f"COL_{ZONE}"].objects)
        if recipe["swatch"]:
            if "metal" in recipe["swatch"]:
                metal_finish(parts, recipe["swatch"]["metal"])
            else:
                recolor(parts, recipe["base"], SWATCHES, recipe["swatch"])
        if job["model"]:
            bpy.ops.wm.save_as_mainfile(filepath=str(output / (recipe["key"] + ".blend")))
        bpy.context.view_layer.update()
        for part in parts:
            part.data.calc_loop_triangles()
        count = sum(len(part.data.loop_triangles) for part in parts)
        if not 0 < count <= 2500:
            raise ValueError(f"{recipe['key']}: {count} triangles outside the headgear budget")
        print(f"{recipe['key']}: {count} triangles", flush=True)
        name = "".join(word.title() for word in recipe["key"].split("_"))
        export(parts, output / "helmet.glb", name + "Worn")
        export(parts, output / "helmet_display.glb", name + "Display", ground=True)


if __name__ == "__main__":
    run(json.loads(Path(sys.argv[-1]).read_text()))
