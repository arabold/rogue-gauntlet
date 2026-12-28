"""
Palette variants: a monster tier that reuses a landed model in new colors (`studio.py variant <family/name>`).

A variant's recipe, `characters/<family>/<name>/variant.json`, names the landed `base` character and the new color of
each palette slot it changes:

    {"base": "beasts/rat", "colors": {"coat": [96, 70, 50], "muzzle": [124, 96, 74]}}

The base's exported palette atlas paints each slot as one 20 px column holding the slot's gradient (light, base,
shadow). The variant retints those columns onto its colors, keeping each pixel's lightness, saturation and hue offset
relative to the slot's base color, so the gradients and the contrast between slots stay as the model was built; slots
it leaves out keep their colors. The atlas is written beside the base's as `<name>_palette.png`, and the variant's
Godot scene draws its model with it (a material override), so the model, its UVs, weights and clips stay shared.

A variant may also cut parts the base wears down to short points, when such a part is painted in a slot of its own:

    "trim": [{"slot": "horn", "above": 1.75, "keep": 0.35, "point": 1.4}]

cuts each connected piece of the faces painted in `slot` whose centre lies higher than `above` (the base's source units,
up being +Z) across at `keep` of the way from where its paint begins to its tip, and closes it with a cone `point` times
the cut's radius tall in the slot's color (`blender/variant_trim.py`). The slot's lower faces (the kobold's teeth) stay.
The trim runs on the base's Blender source in a fresh headless Blender and the base's own exporter writes the result
beside the base's model as `<name>.glb`, with the same rig, clips and scale, for the variant's scene to instance instead.

A KayKit monster has no recipe here, so its variant names the pack's own texture and recolors cells of its grid instead
("column,row", as in `characters/kaykit.json`), each keeping its gradient around the cell's middle color:

    {"texture": "assets/kaykit-skeletons/skeleton_texture.png", "grid": [8, 4], "cells": {"1,1": [150, 152, 164]}}
"""

from pathlib import Path
import colorsys
import json
import shutil
import tempfile

from PIL import Image

STUDIO = Path(__file__).resolve().parent.parent
REPO = STUDIO.parent
CHARACTERS = STUDIO / "characters"
MONSTERS = REPO / "assets" / "custom-monsters"
SLOT_WIDTH = 20


def _base_color(value) -> tuple:
    """A recipe palette entry's base color: an RGB list, or a ramp's `base`."""
    return tuple(value["base"] if isinstance(value, dict) else value)


def base_slots(base: str) -> list[tuple[str, tuple]]:
    """The base character's palette slots in atlas order, each with its base color."""
    folder = CHARACTERS / base
    reconstruction, surface = folder / "reconstruction.json", folder / "surface.json"
    if reconstruction.exists():
        palette = json.loads(reconstruction.read_text())["palette"]
        return [(slot, _base_color(value)) for slot, value in palette.items()]
    if surface.exists():
        data = json.loads(surface.read_text())
        return [(slot, tuple(data["colors"][slot])) for slot in data["slots"]]
    raise SystemExit(f"{base}: no reconstruction.json or surface.json palette to recolor")


def base_atlas(base: str) -> Path:
    """The palette atlas the base character exports beside its model."""
    family, name = base.split("/")
    for candidate in (MONSTERS / family / f"{name}_palette.png", MONSTERS / family / f"{name}_surface_palette.png"):
        if candidate.exists():
            return candidate
    raise SystemExit(f"{base}: no exported palette atlas in {MONSTERS / family}")


def _hls(rgb) -> tuple:
    return colorsys.rgb_to_hls(*(c / 255 for c in rgb[:3]))


def retint(pixel, base, target) -> tuple:
    """`pixel` of a slot whose base color is `base`, moved onto `target` with its place in the slot's gradient kept."""
    hp, lp, sp = _hls(pixel)
    hb, lb, sb = _hls(base)
    ht, lt, st = _hls(target)
    # Shades scale toward black with the target's lightness, highlights toward white over the room the target leaves.
    if lp <= lb:
        light = lp * lt / lb if lb > 0 else lt
    else:
        light = lt + (lp - lb) * (1 - lt) / (1 - lb) if lb < 1 else lt
    # Hue and saturation follow the pixel's shift from the base, by the shorter way round the hue circle. A near-grey
    # base has no reliable hue, so its pixels' hue shifts fade out and their saturation changes stay modest.
    saturation = min(1.0, st * min(max(sp / sb, 0.6), 1.6)) if sb > 0.01 else st
    shift = ((hp - hb + 0.5) % 1.0) - 0.5
    hue = (ht + shift * min(1.0, sb / 0.25)) % 1.0
    r, g, b = colorsys.hls_to_rgb(hue, min(1.0, max(0.0, light)), saturation)
    return round(r * 255), round(g * 255), round(b * 255)


def _retint_box(pixels, xs: range, ys: range, base, target, skip=None) -> None:
    """Retints every pixel of a box in place, except the color `skip`."""
    shades = {skip: skip}
    for x in xs:
        for y in ys:
            pixel = pixels[x, y]
            if pixel not in shades:
                shades[pixel] = retint(pixel, base, target)
            pixels[x, y] = shades[pixel]


def recolor(atlas: Image.Image, slots: list[tuple[str, tuple]], colors: dict) -> Image.Image:
    """`atlas` with each slot named in `colors` retinted; unknown slot names are an error."""
    names = [slot for slot, _ in slots]
    unknown = sorted(set(colors) - set(names))
    if unknown:
        raise SystemExit(f"unknown palette slots {unknown}; the base has {names}")
    out = atlas.convert("RGB").copy()
    pixels = out.load()
    for index, (slot, base) in enumerate(slots):
        if slot not in colors:
            continue
        # The last slot's column runs on to the atlas padding, which stays black either way.
        right = SLOT_WIDTH * (index + 1) if index < len(slots) - 1 else min(out.width, SLOT_WIDTH * (index + 1) + 4)
        _retint_box(pixels, range(SLOT_WIDTH * index, right), range(out.height), base, tuple(colors[slot]), skip=(0, 0, 0))
    return out


def recolor_cells(texture: Image.Image, grid: tuple[int, int], cells: dict) -> Image.Image:
    """`texture` with each grid cell named in `cells` ("column,row") retinted around its middle color."""
    out = texture.convert("RGB").copy()
    pixels = out.load()
    width, height = out.width // grid[0], out.height // grid[1]
    for cell, target in cells.items():
        column, row = map(int, cell.split(","))
        if not (0 <= column < grid[0] and 0 <= row < grid[1]):
            raise SystemExit(f"cell {cell} lies outside the {grid[0]} x {grid[1]} grid")
        left, top = column * width, row * height
        base = pixels[left + width // 4, top + height // 2]
        _retint_box(pixels, range(left, left + width), range(top, top + height), base, target)
    return out


def trim_parts(base: str, name: str, trims: list[dict]) -> Path:
    """Writes the base's model with the parts `trims` names cut down to short points, as `<name>.glb`."""
    from core import actor_kinds
    from core.blender import BLENDER, export_character, run
    recipe = json.loads((CHARACTERS / base / "character.json").read_text())
    if recipe.get("builder") != "blender_source":
        raise SystemExit(f"{base}: trimming needs a character built from a Blender source")
    slots = [slot for slot, _ in base_slots(base)]
    for entry in trims:
        if entry["slot"] not in slots:
            raise SystemExit(f"unknown palette slot {entry['slot']!r}; the base has {slots}")
    family = base.split("/")[0]
    out = MONSTERS / family / f"{name}.glb"
    with tempfile.TemporaryDirectory() as folder:
        blend = Path(folder) / f"{name}.blend"
        job = {"collection": recipe["blender"]["collection"], "blend": str(blend),
               "columns": Image.open(base_atlas(base)).width / SLOT_WIDTH,
               "trims": [{**entry, "column": slots.index(entry["slot"])} for entry in trims]}
        run(job, folder, BLENDER / "variant_trim.py", CHARACTERS / base / recipe["source"], outputs=("blend",))
        # The exporter keeps its job and log beside its target, so it writes into the work folder first.
        model = Path(folder) / f"{name}.glb"
        export_character(blend, model, {**recipe["blender"], "idle": recipe["roles"]["Idle"], "clips": recipe["clips"]},
                         recipe.get("scale", 1))
        actor_kinds.finish(model, name, CHARACTERS / base, recipe)
        shutil.move(model, out)
    return out


def build(key: str) -> list[Path]:
    """Writes the variant `key`'s palette atlas beside its base's, and its model when it trims parts."""
    recipe_path = CHARACTERS / key / "variant.json"
    if not recipe_path.exists():
        raise SystemExit(f"{key}: no {recipe_path.relative_to(REPO)}")
    recipe = json.loads(recipe_path.read_text())
    family, name = key.split("/")
    if "texture" in recipe:
        out = MONSTERS / family / f"{name}_palette.png"
        out.parent.mkdir(parents=True, exist_ok=True)
        recolor_cells(Image.open(REPO / recipe["texture"]), recipe["grid"], recipe["cells"]).save(out)
        return [out]
    base = recipe["base"]
    atlas = base_atlas(base)
    out = atlas.with_name(f"{name}_palette.png")
    recolor(Image.open(atlas), base_slots(base), recipe.get("colors", {})).save(out)
    written = [out]
    if recipe.get("trim"):
        written.append(trim_parts(base, name, recipe["trim"]))
    return written


def keys() -> list[str]:
    """Every palette variant as `family/name`, sorted."""
    return sorted(f"{p.parent.parent.name}/{p.parent.name}" for p in CHARACTERS.glob("*/*/variant.json"))


def main(argv):
    import argparse
    ap = argparse.ArgumentParser(prog="studio.py variant", description=__doc__,
                                 formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("targets", nargs="*", help="family/name of each variant")
    ap.add_argument("--all", action="store_true", help="every variant")
    args = ap.parse_args(argv)
    targets = keys() if args.all else args.targets
    if not targets:
        ap.error("name a variant or pass --all")
    for key in targets:
        print(f"{key}: {', '.join(str(path.relative_to(REPO)) for path in build(key))}")
