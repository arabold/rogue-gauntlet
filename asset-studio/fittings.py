"""Wearable armor studies on the character rig, rendered by Godot without publishing game assets."""

import argparse
import copy
import json
import os
import shutil
from collections import namedtuple
from functools import lru_cache
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

from core import cloth, export, kit
from prefabs.anatomy import adventurer_parts
from prefabs.creatures import characters
from core.paths import work_root
from core import publication

STUDIO = Path(__file__).resolve().parent
OUTPUT = STUDIO / "catalogs/costumes"
CACHE = work_root(STUDIO) / "armor"
SHOTS = ("front", "three_quarter", "side", "back", "walking", "attack", "game_context")
NEUTRAL = {"skin": [104, 112, 122], "skin_dark": [104, 112, 122],
           "skin_light": [104, 112, 122], "nail": [104, 112, 122],
           "pants": [62, 68, 78], "sole": [62, 68, 78]}
REFERENCE_KNIGHT = STUDIO.parent / "assets/kaykit-adventurers/Knight.glb"
MOTION_FRAMES = 24


def studies():
    """List current authored costumes; legacy builtins and draft experiments are excluded."""
    result = {}
    for path in sorted((STUDIO / "costumes").glob("*/costume.json")):
        spec = json.loads(path.read_text())
        if spec.get("status") in ("draft", "legacy") or path.parent.name == "gorget_study":
            continue
        under = characters.load("heroes/hero_base")["underlayer"] if "item" in spec else []
        result["costume_" + path.parent.name] = dict(torso=spec["body"]["torso"], body=spec["body"], colors=spec["colors"],
            outfit=spec["outfit"], under=under, item=spec.get("item"), source=str(path.relative_to(STUDIO)),
            status=spec.get("status","needs_visual_review"),
            review=spec.get("review","Costume study: torso, articulated waist, belt and thigh plates. No limb armor."))
    return result


def recipe(study):
    """Use the production character assembler, layered hosts and coverage culling on a featureless dummy, wearing
    the garments the costume goes over (`under`: a suit goes over the class heroes' tunic)."""
    return dict(template="knight", head={"form": {}}, body={"torso":study["torso"],
        "arms":{"hand":"mitten","scale":1.25}, "legs":{"foot":"bare"}, **copy.deepcopy(study.get("body",{}))},
        outfit=copy.deepcopy([*study.get("under", []), *study["outfit"]]), colors={**study["colors"], **NEUTRAL})


def lineup_path(key):
    """Review images are disposable; final catalog images require explicit publication."""
    folder = CACHE / "reviews" / key
    folder.mkdir(parents=True, exist_ok=True)
    return folder / "lineup.png"


def source_path(key):
    return STUDIO / studies()[key]["source"]


def published_path(key):
    return OUTPUT / key.removeprefix("costume_") / "lineup.png"


def publish_costume(key, refresh=True):
    """Publish the current reviewed wearable, still and motion to the final catalog."""
    spec = studies()[key]
    folder = lineup_path(key).parent
    files = ("costume.glb", "lineup.png", "lineup.gif")
    publication.publish(folder, published_path(key).parent, key,
        publication.fingerprint(STUDIO, source_path(key)), files, spec)
    if refresh:
        catalog()


def publish_costumes(keys):
    """Refresh the catalog once, including partial success without masking a publication error."""
    completed=False
    try:
        for key in keys:
            publish_costume(key,refresh=False)
            completed=True
    except Exception as error:
        if completed:
            try:
                catalog()
            except Exception as refresh_error:
                error.add_note(f"Catalog refresh also failed: {refresh_error}")
        raise
    if completed:
        catalog()


def build(keys):
    """Stage fully skinned GLBs with the shared character palette, crease normals and animation clips."""
    CACHE.mkdir(parents=True, exist_ok=True)
    records = []
    available = studies()
    for key in keys:
        spec = available[key]
        pieces, colors = characters.build(recipe(spec))
        if not all(np.isfinite(p.verts).all() for p in pieces.values()):
            raise ValueError(f"{key}: non-finite geometry")
        path = CACHE / f"{key}.glb"
        export.export(str(path), key, pieces, colors, template="knight",
                      materials={"mail": dict(metallic=.45, roughness=.5, crease=55),
                                 "scale": dict(metallic=.35, roughness=.5, crease=48)})
        # The wearable GLB contains the coordinated outfit and rig, without the fitting dummy.
        wearable = {name: p for name, p in pieces.items()
                    if name not in {"Head", "Body", "ArmLeft", "ArmRight", "LegLeft", "LegRight"}}
        costume_path = lineup_path(key).parent / "costume.glb"
        export.export(str(costume_path), key, wearable, colors, template="knight")
        publication.stage_stamp(lineup_path(key).parent, publication.fingerprint(STUDIO, source_path(key)))
        records.append(dict(key=key, source=spec["source"], torso=spec["torso"],
                            triangles=sum(len(p.faces) for p in pieces.values()),
                            review=spec["review"], status=spec.get("status","needs_visual_review"),
                            glb=path, label=f"{key} - {spec['torso']} dummy", output=lineup_path(key)))
        print(f"{key}: staged {records[-1]['triangles']} triangles")
    return records


def render(records):
    """Render each record's staged `glb` from every `SHOTS` view in Godot and compose its sheet at `output`, in
    temporary storage."""
    from items.workflow import run_godot
    manifest = CACHE / "jobs.json"
    manifest.write_text(json.dumps([[str(r["glb"]), str(CACHE / r["key"])] for r in records]))
    result = run_godot(["--script", str(STUDIO / "godot/render_armor_fittings.gd"), "--", str(manifest)], headless=False)
    if result.count("ARMOR_SHOT ") != len(records) * len(SHOTS):
        raise ValueError("Godot did not render every fitting view:\n" + result)
    compose(records)
    for record in records:
        shutil.rmtree(CACHE / record["key"])
    manifest.unlink()
    print(f"Temporary armor reviews: {CACHE / 'reviews'}")


def compose(records):
    """Compose temporary review lineups without publishing catalog output."""
    for record in records:
        key = record["key"]
        columns = 4
        rows = (len(SHOTS) + columns - 1) // columns
        strip = Image.new("RGB", (columns * 360, rows * 388 + 10), (20, 23, 31))
        draw = ImageDraw.Draw(strip)
        for i, shot in enumerate(SHOTS):
            x, y = (i % columns) * 360, (i // columns) * 388
            with Image.open(CACHE / key / f"{shot}.png") as frame:
                strip.paste(frame.convert("RGB").resize((360, 360)), (x, y + 28))
            draw.text((x + 10, y + 10), shot.replace("_", " "), fill="white")
        draw.text((10, strip.height - 16), record["label"], fill="white")
        strip.save(record["output"])


def catalog():
    """Refresh the current source/status index and overview without a new GPU render."""
    OUTPUT.mkdir(parents=True,exist_ok=True)
    specs = studies()
    current = [key for key in specs if (published_path(key).parent / "manifest.json").exists()]
    if not current:
        raise ValueError("No published costumes; use armor publish <costume_key>")
    shared = publication.shared_hashes(STUDIO)
    receipts = {key: publication.read(published_path(key).parent,
        publication.fingerprint(STUDIO, source_path(key), shared)) for key in current}
    sheet = Image.new("RGB", (5 * 280, ((len(current) + 4) // 5) * 310), (20, 23, 31))
    draw = ImageDraw.Draw(sheet)
    for i, key in enumerate(current):
        x, y = (i % 5) * 280, (i // 5) * 310
        with Image.open(published_path(key)) as strip:
            sheet.paste(strip.crop((360, 28, 720, 388)).resize((280, 280)), (x, y))
        draw.text((x + 8, y + 286), key, fill="white")
    sheet.save(OUTPUT / "overview.png")
    updated = {}
    for key in current:
        receipt = receipts[key]
        spec = receipt["metadata"]
        updated[key] = dict(key=key, source=spec["source"], torso=spec["torso"],
            status=spec.get("status", "needs_visual_review") if receipt["source_current"] else "needs_visual_review",
            source_current=receipt["source_current"], inputs=receipt["inputs"], review=spec["review"])
    # One current plate-family sheet makes the approved reference and new silhouettes easy to compare.
    families = {
        "travel_family":(("costume_ranger","Ranger"),("costume_scout","Scout"),
                         ("costume_arcanist","Arcanist"),("costume_adventurer","Adventurer")),
        "plate_family":(("costume_knight_plate","Paladin (approved)"),("costume_knight","Practical knight"),
                        ("costume_maiden","Maiden"),("costume_dark_knight","Dark knight"),
                        ("costume_segmented","Segmented steel")),
        "mail_family":(("costume_chain_mail","Chain mail"),("costume_crusader","Crusader"),("costume_scale","Silver scale")),
        "field_family":(("costume_segmented","Segmented plate"),("costume_brigandine","Brigandine"),
                        ("costume_gambeson","Gambeson")),
    }
    for filename,family in families.items():
        if not all(published_path(key).exists() for key,_ in family):
            continue
        family_sheet = Image.new("RGB",(len(family)*360,776),(20,23,31))
        labels = ImageDraw.Draw(family_sheet)
        for column,(key,title) in enumerate(family):
            with Image.open(published_path(key)) as source:
                for row,(offset,view) in enumerate(((360,"three-quarter"),(720,"side"))):
                    family_sheet.paste(source.crop((offset,28,offset+360,388)),(column*360,row*388+28))
                    labels.text((column*360+10,row*388+10),title+" | "+view,fill="white")
        family_sheet.save(OUTPUT/(filename+".png"))
    (OUTPUT / "status.json").write_text(json.dumps([updated[k] for k in current], indent=2) + "\n")
    lines = ["# Published costumes", "",
        "Final wearable GLBs, Godot lineups and walk/attack animations. Source recipes remain under `costumes/`.", "",
        "Build and review in OS temporary storage: `studio.py armor compare costume_knight`. "
        "After visual review, publish explicitly: `studio.py armor publish costume_knight`. "
        "`armor catalog` recomposes published outputs only. Changed inputs require fresh review; old final artifacts remain visible with `source_current: false`.", "",
        "Only published outputs appear in this index. Legacy studies and one-off comparisons are excluded.", "",
        "[Plate family](plate_family.png) · [Field family](field_family.png) · [Mail family](mail_family.png) · [Travel family](travel_family.png)", "",
        "![Costumes](overview.png)", "", "| Costume | Source | Status | Review focus |", "| --- | --- | --- | --- |"]
    for key in current:
        preview = os.path.relpath(published_path(key), OUTPUT)
        preview = str(Path(preview).parent)
        lines.append(f"| [{key}]({preview}/lineup.png) · [motion]({preview}/lineup.gif) · [GLB]({preview}/costume.glb) | [{specs[key]['source']}]({'../../' + specs[key]['source'].split(':')[0]}) | {updated[key]['status'].replace('_',' ')} | {specs[key]['review']} |")
    (OUTPUT / "README.md").write_text("\n".join(lines) + "\n")


def compose_comparison(key, frames):
    """Pair reference and studio at one shared world scale; retain one still sheet and one motion review."""
    target = lineup_path(key).parent
    sheet = Image.new("RGB", (1440, 4*388), (20,23,31))
    draw = ImageDraw.Draw(sheet)
    for i, shot in enumerate(SHOTS):
        for member, label in enumerate(("Original knight", "Studio costume")):
            x, y = (i % 2)*720 + member*360, (i//2)*388
            suffix = "original" if member == 0 else "studio"
            with Image.open(frames/f"{shot}_{suffix}.png") as source:
                sheet.paste(source.convert("RGB").resize((360,360)), (x,y+28))
            draw.text((x+8,y+10), shot.replace("_"," ")+" | "+label,fill="white")
    sheet.save(target/"comparison.png")
    captures = json.loads((frames/"captures.json").read_text())
    animation, solo_animation, durations = [], [], []
    for capture in captures:
        if not capture["label"].startswith("motion_"):
            continue
        frame = Image.new("RGB", (840,458), (20,23,31))
        labels = ImageDraw.Draw(frame)
        for i, (member,label) in enumerate((("original","Original knight"),("studio","Studio costume"))):
            with Image.open(frames/f"{capture['label']}_{member}.png") as source:
                frame.paste(source.convert("RGB").resize((420,420)),(i*420,30))
            labels.text((i*420+10,10),label+" | "+capture["clip"]+f"  {capture['time']:.2f}s",fill="white")
        animation.append(frame)
        solo = Image.new("RGB", (420,458), (20,23,31))
        solo.paste(frame.crop((420,0,840,458)),(0,0))
        solo_animation.append(solo)
        durations.append(max(20,round(capture["duration"]*1000/MOTION_FRAMES)))
    animation[0].save(target/"comparison.gif",save_all=True,append_images=animation[1:],
                      duration=durations,loop=0,disposal=2,optimize=False)
    solo_animation[0].save(target/"lineup.gif",save_all=True,append_images=solo_animation[1:],
                          duration=durations,loop=0,disposal=2,optimize=False)
    publication.render_stamp(target, publication.fingerprint(STUDIO, source_path(key)),
        ("costume.glb", "lineup.png", "lineup.gif"))
    print(f"Matched comparison: {target/'comparison.png'} and {target/'comparison.gif'}")


def package_costume(key, destination=None):
    """Export a portable art review bundle with the wearable GLB and current animated previews."""
    source = lineup_path(key).parent
    destination = Path(destination).resolve() if destination else source/"export"
    marker = destination/"manifest.json"
    if destination.exists() and any(destination.iterdir()):
        if not marker.exists() or json.loads(marker.read_text()).get("costume") != key:
            raise ValueError(f"Export destination contains unrelated files: {destination}")
    destination.mkdir(parents=True,exist_ok=True)
    files = {"costume.glb":source/"costume.glb", "preview.gif":source/"lineup.gif",
             "lineup.png":source/"lineup.png", "comparison.png":source/"comparison.png",
             "comparison.gif":source/"comparison.gif"}
    for name, path in files.items():
        shutil.copy2(path,destination/name)
    marker.write_text(json.dumps({"costume":key,"kind":"rigged_3d_art", "files":list(files),
        "preview":"Walk and overhead attack, rendered in Godot; GLB contains the wearable without the dummy."},indent=2)+"\n")
    print(f"Exported costume and animated previews: {destination}")
    return destination


def compare(key):
    """Use the actual original model with source materials and identical animation timestamps."""
    from items.workflow import run_godot
    frames = CACHE / (key+"_comparison")
    frames.mkdir(parents=True,exist_ok=True)
    manifest = CACHE / "comparison_jobs.json"
    manifest.write_text(json.dumps([[str(CACHE/f"{key}.glb"),str(frames),str(REFERENCE_KNIGHT)]]))
    result = run_godot(["--script",str(STUDIO/"godot/render_armor_comparison.gd"),"--",str(manifest)],headless=False)
    expected = 2*(len(SHOTS)+2*MOTION_FRAMES)
    if result.count("ARMOR_COMPARISON ") != expected:
        raise ValueError("Godot did not capture the complete matched comparison:\n"+result)
    compose_comparison(key,frames)
    shutil.rmtree(frames)
    manifest.unlink()


def character_review(key, empty_hands=False):
    """Stage the associated dressed character and replace its current Godot still and motion previews."""
    from studio import Character
    from items.workflow import run_godot
    spec = json.loads(source_path(key).read_text())
    if not spec.get("character"):
        raise ValueError("Costume has no associated character recipe")
    character = Character(spec["character"])
    recipe, pieces, colors = character.build()
    hat = [p for name,p in pieces.items() if name.lower().rstrip("0123456789") in ("crown","helmet")]
    cape = [p for name,p in pieces.items() if name.lower().rstrip("0123456789") == "cape"]
    worn = {name:p for name,p in pieces.items() if name.lower().rstrip("0123456789") not in ("crown","helmet","cape")}
    review_root=(work_root(STUDIO)/"characters"/character.key).resolve()
    if not review_root.is_relative_to(work_root(STUDIO)) or review_root.is_relative_to(STUDIO.parent):
        raise ValueError("Character review outputs must stay in external temporary storage")
    review_root.mkdir(parents=True,exist_ok=True)
    output=review_root/"character.glb"
    export.export(str(output),character.title,worn,colors,template=recipe.get("template","skeleton"),
        scale=recipe.get("scale",1),hat=kit.Piece.merge(*hat) if hat else None,
        cape=kit.Piece.merge(*cape) if cape else None,
        weapons={} if empty_hands else character.weapons(recipe),materials=recipe.get("materials"))
    frames = review_root/"frames"
    frames.mkdir(parents=True,exist_ok=True)
    manifest = review_root/"render-job.json"
    manifest.write_text(json.dumps([[str(output),str(frames)]]))
    result = run_godot(["--script",str(STUDIO/"godot/render_costume_character.gd"),"--",str(manifest)],headless=False)
    if result.count("COSTUME_CHARACTER ") != len(SHOTS)+2*MOTION_FRAMES:
        raise ValueError("Godot did not capture complete dressed character review:\n"+result)
    sheet = Image.new("RGB",(1440,786),(20,23,31))
    draw = ImageDraw.Draw(sheet)
    for i,shot in enumerate(SHOTS):
        x,y = (i%4)*360,(i//4)*388
        with Image.open(frames/(shot+".png")) as image:
            sheet.paste(image.convert("RGB").resize((360,360)),(x,y+28))
        draw.text((x+10,y+10),shot.replace("_"," "),fill="white")
    draw.text((10,770),character.key,fill="white")
    sheet.save(review_root/"lineup.png")
    captures = json.loads((frames/"captures.json").read_text())
    images,durations = [],[]
    for capture in captures:
        if not capture["label"].startswith("motion_"):
            continue
        image = Image.new("RGB",(420,458),(20,23,31))
        with Image.open(frames/(capture["label"]+".png")) as frame:
            image.paste(frame.convert("RGB").resize((420,420)),(0,30))
        ImageDraw.Draw(image).text((10,10),character.name+" | "+capture["clip"],fill="white")
        images.append(image)
        durations.append(max(20,round(capture["duration"]*1000/MOTION_FRAMES)))
    images[0].save(review_root/"lineup.gif",save_all=True,append_images=images[1:],
                   duration=durations,loop=0,disposal=2,optimize=False)
    shutil.rmtree(frames)
    manifest.unlink()
    print(f"Dressed character review (external temporary storage): {review_root}")


Suit = namedtuple("Suit", "worn torso colors looks skin")


@lru_cache(maxsize=None)
def _hero_parts():
    """The bare class hero's own piece names (body, limbs, head parts), built once."""
    return frozenset(characters.build(characters.load("heroes/hero_base"))[0])


def suit(spec):
    """The costume `spec` as a body armor suit over the class hero body (`heroes/hero_base` and its tunic),
    which every class shares, so a suit fitted here fits every class hero: a `Suit` of the pieces the hero wears
    (`worn`: the torso and, by the costume's `limbs`, a KayKit class's own arms, legs and hips), the `torso` alone for
    the display model, `colors`, `looks` and the hero pieces it is weighted from (`skin`).

    The item's `colors` recolor the suit's own slots over the costume's palette (the Mithril Hauberk's silver mail).
    Its `limb_colors` dress the class's limbs in the suit's slots, a KayKit swatch to a suit slot
    (`{"knight_03": "armor"}`), on KayKit's shading (`adventurer_parts.tinted`); swatches not named keep KayKit's colors.
    """
    base = characters.load("heroes/hero_base")
    item = spec["item"]
    pieces, colors = characters.build({**base, "outfit": copy.deepcopy(spec["outfit"]),
                                       "colors": {**base["colors"], **spec["colors"], **item.get("colors", {})}})
    torso = {name: piece for name, piece in pieces.items() if name not in _hero_parts()}
    worn, looks = dict(torso), {}
    if spec.get("limbs"):
        for limb in adventurer_parts.LIMBS:
            worn.update(adventurer_parts.limbs(spec["limbs"], limb))
            limb_colors, limb_looks = adventurer_parts.limb_colors(spec["limbs"], limb)
            colors, looks = {**limb_colors, **colors}, {**looks, **limb_looks}
    for swatch, slot in item.get("limb_colors", {}).items():
        if swatch not in looks or slot not in colors:
            raise ValueError(f"limb color {swatch} = {slot!r} needs one of the suit's limb swatches and a suit slot")
        colors[swatch], looks[swatch] = tuple(colors[slot]), adventurer_parts.tinted(looks[swatch], colors[slot])
    return Suit(worn, torso, colors, looks, {name: pieces[name] for name in _hero_parts()})


def write_worn(path, title, suit):
    """Write `suit` as the hero wears it: one skinned node on the hero rig, weighted from the hero body under it and
    carrying the heroes' shoulder hinges, so the game can move it onto any class hero's skeleton. A cape hangs on cloth
    bones of its own. No props, no clips."""
    export.export(str(path), title, suit.worn, suit.colors, template="knight", fixed_hinges=characters.shared_hinges(),
                  groups={name: "Armor" for name in suit.worn}, skin=suit.skin, props=False, clips=False,
                  materials=suit.looks)
    for piece in suit.worn.values():
        if getattr(piece, "garment_type", None) == "cape":
            cloth.hang_cape(path, piece.verts)


def suit_review(keys):
    """Stage each costume's body armor suit on the bare class hero (`heroes/hero_base`) as the game dresses it, the
    suit's torso and KayKit limbs in place of the hero's, for `render` to review before `equip` writes it into the
    game."""
    records = []
    for key in keys:
        built = suit(json.loads(source_path(key).read_text()))
        path = CACHE / f"{key}_suit.glb"
        export.export(str(path), key, {**built.skin, **built.worn}, built.colors, template="knight",
                      fixed_hinges=characters.shared_hinges(), materials=built.looks)
        records.append(dict(key=key, glb=path, label=f"{key} - suit on the class hero",
                            output=lineup_path(key).with_name("suit.png")))
    return records


def inventory_torso(suit):
    """Open the shoulder bridge and tunic under the cape, keeping the authored trims and mounted pauldrons."""
    import manifold3d as mf
    from items.solid import Assembly

    neck = mf.Manifold.cylinder(.65, .158, circular_segments=20).rotate((-90, 0, 0)).translate((0, .87, 0))
    arms = mf.Manifold.cylinder(1.4, .15, circular_segments=16, center=True).rotate((0, 90, 0)).translate((0, 1.05, 0))
    pieces = []
    for name, piece in suit.torso.items():
        if name.rstrip("0123456789") in {"CostumeShoulderCloth", "CostumeTunic", "CostumeChest", "CostumeBack"}:
            piece = Assembly().add(piece).cut(neck, "lining").cut(arms, "lining").build(loose=True)
        pieces.append(piece)
    return kit.Piece.merge(*pieces)


def equip(key):
    """Write costume `key` as a body armor suit for the class heroes (`suit`), at its `item.glb` path under `assets/`:

    - `assets/custom-heroes/armor/<id>.glb`: what the hero wears (`write_worn`). Its limbs replace the hero's
      (`HiddenModelParts: Arms, Legs`).
    - `item.glb`: its display model for floors and inventory icons, grounded with lined openings and the attached
      shoulder armor, without the hero’s limbs.
    """
    from core.export import export_static, import_settings
    from items import item_kinds, model

    spec = json.loads(source_path(key).read_text())
    target = spec.get("item", {}).get("glb", "")
    if not target.startswith("res://assets/custom-items/armor/body/") or not target.endswith(".glb"):
        raise ValueError(f"{key}: set item.glb to res://assets/custom-items/armor/body/<id>.glb")
    display = STUDIO.parent / target[len("res://"):]
    worn = STUDIO.parent / "assets/custom-heroes/armor" / display.name
    for folder in (display.parent, worn.parent):
        folder.mkdir(parents=True, exist_ok=True)
    built = suit(spec)
    title = "".join(word.capitalize() for word in display.stem.split("_"))
    write_worn(worn, title, built)
    item_kinds.finish(worn, f"suits/{display.stem}", sorted({str(s) for piece in built.worn.values() for s in piece.slots}))
    import_settings(str(worn), "knight")
    raw = CACHE / f"{display.stem}_display.glb"
    CACHE.mkdir(parents=True, exist_ok=True)
    display_mesh = inventory_torso(built)
    slots = export_static(str(raw), title, display_mesh, {**built.colors, "lining": (37, 30, 38)},
                          materials=built.looks)
    model.place(raw, display, {"pivot": "ground"})
    item_kinds.finish(display, f"suits/{display.stem}", slots)
    print(f"{key}: {worn.relative_to(STUDIO.parent)}, {display.relative_to(STUDIO.parent)} "
          f"({sum(len(p.faces) for p in built.worn.values())} triangles worn, "
          f"{len(display_mesh.faces)} shown)")


def main(argv):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("command", choices=("list", "catalog", "build", "lineup", "compare", "export", "character", "publish",
                                            "suit", "equip"))
    parser.add_argument("targets", nargs="*")
    parser.add_argument("--all", action="store_true")
    parser.add_argument("-o", "--out", help="export: output bundle directory (default: temporary review/export)")
    parser.add_argument("--empty-hands", action="store_true", help="character: omit held weapons to expose the costume")
    args = parser.parse_args(argv)
    available = studies()
    if args.command == "catalog":
        catalog()
        return
    if args.command == "list":
        print("\n".join(available))
        return
    suits = args.command in ("suit", "equip")
    keys = [k for k in available if available[k]["item"] or not suits] if args.all else args.targets
    if not keys or set(keys) - available.keys():
        parser.error("choose known armor studies or --all; use armor list")
    if suits and not all(available[k]["item"] for k in keys):
        parser.error(f"{args.command} needs costumes with an item (body armor suits)")
    if args.command in ("compare","export") and len(keys)!=1:
        parser.error("compare/export requires one authored costume study")
    if args.command == "character":
        if len(keys)!=1:
            parser.error("character requires one authored costume study")
        character_review(keys[0], args.empty_hands)
        return
    if args.command == "publish":
        publish_costumes(keys)
        return
    if args.command == "suit":
        render(suit_review(keys))
        return
    if args.command == "equip":
        for key in keys:
            equip(key)
        return
    records = build(keys)
    if args.command in ("lineup", "compare", "export"):
        render(records)
    if args.command in ("compare","export"):
        compare(keys[0])
    if args.command == "export":
        package_costume(keys[0], args.out)
