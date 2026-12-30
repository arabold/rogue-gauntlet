"""`studio.py reconstruct`: the scripted path from an approved concept to a rigged Blender source.

    reconstruct turnaround <key> [--count N] [--provider P] [--transparent]
                                               draft four-view sheets from reference.png (paid image calls)
    reconstruct views <key> [--image SHEET]    install a selected sheet and split it into the four views
    reconstruct tripo <key>                    run the multiview image-to-3D job (spends Tripo credits)
    reconstruct parts <key>                    render a sheet identifying the reconstruction's pieces
    reconstruct build <key>                    build the rigged Blender source from reconstruction.json (from the
                                               Tripo job, or from its procedural parts without one)
    reconstruct audit <key>                    inspect a saved source for small patches and open edges
    reconstruct cleanup <key> [--apply]        preview bind-space repairs, optionally install the result
    reconstruct palette <key>                  recolor the saved source from reconstruction.json's palette

Selected inputs (sheet, views, prompts, `reconstruction.json`, the source) live in the character folder; drafts, the
reconstruction GLB, part sheets and Blender logs live in the OS temporary work root. Paid steps never run implicitly.
See the character workflow guide for when to use it and how to write `reconstruction.json`.
"""

import argparse
import json
import math
import shutil
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

from core import ai, blender, character_workflow, mesh, tripo
from core.paths import work_root

STUDIO = Path(__file__).resolve().parents[1]
JOBS = STUDIO / "blender" / "reconstruction"
VIEWS = ("front", "left", "back", "right")  # sheet order: top left, top right, bottom left, bottom right
BACKGROUND = 232
FRAMES = STUDIO / "rigs" / "large" / "attachment_frames.json"  # verified hand-slot mounts of the large rig
PROP_PREFABS = ("executioner_sword", "warden_shield")  # functions of `items.executioner`
GLTF_TO_BLENDER = np.array([[1, 0, 0], [0, 0, -1], [0, 1, 0]])  # glTF's Y-up to Blender's Z-up


class Source:
    """One character's authoring folder and its temporary reconstruction workspace."""

    def __init__(self, key):
        self.key = key
        self.dir = STUDIO / "characters" / key
        # The approved concept: reference.png, or the image a provenance names, such as a concept shared by a group.
        concept = "reference.png"
        if (self.dir / "provenance.json").is_file():
            concept = json.loads((self.dir / "provenance.json").read_text()).get("concept", {}).get("image", concept)
        if not (self.dir / concept).is_file():
            raise SystemExit(f"{key}: no approved concept {concept} in {self.dir}")
        self.work = work_root() / "characters" / key / "reconstruction"
        self.work.mkdir(parents=True, exist_ok=True)
        self.glb = self.work / "reconstruction.glb"

    def json(self, name):
        path = self.dir / name
        if not path.is_file():
            raise SystemExit(f"{self.key}: missing {path.relative_to(STUDIO)}")
        return json.loads(path.read_text())


def split_sheet(sheet, size=1024, height=880, margin=0.86):
    """The four figures of a 2 x 2 turnaround as square views at one shared figure height.

    Image models rarely keep the four figures at one scale or inside their quadrants (a blossom crossed the midline),
    so figures are the four largest connected silhouettes, ordered by row and column, and each is scaled to `height`,
    or lower when the widest figure would otherwise fill more than `margin` of the view.
    """
    cut = mesh.cut_out(sheet)
    im = Image.fromarray(cut[0]) if cut else sheet.convert("RGB")
    mask = cut[1] if cut else (np.asarray(im) < BACKGROUND).any(axis=2)
    lab, _ = ndimage.label(ndimage.binary_dilation(mask, iterations=12))
    sizes = ndimage.sum(mask, lab, range(1, lab.max() + 1))
    keep = np.argsort(sizes)[::-1][:4] + 1
    if len(keep) < 4:
        raise ValueError("A turnaround sheet needs four separate figures")
    objects = ndimage.find_objects(lab)
    boxes = []
    for k in keep:
        ys, xs = objects[k - 1]
        yy, xx = np.nonzero(mask[ys, xs] & (lab[ys, xs] == k))
        boxes.append((xs.start + xx.min(), ys.start + yy.min(), xs.start + xx.max() + 1, ys.start + yy.max() + 1))
    h = mask.shape[0]
    boxes.sort(key=lambda b: (round((b[1] + b[3]) / h - 0.5), (b[0] + b[2]) / 2))
    height = min(height, margin * size / max((x1 - x0) / (y1 - y0) for x0, y0, x1, y1 in boxes))
    views = {}
    for name, (x0, y0, x1, y1) in zip(VIEWS, boxes):
        crop = im.crop((x0, y0, x1, y1))
        s = height / (y1 - y0)
        crop = crop.resize((round(crop.width * s), round(crop.height * s)), Image.LANCZOS)
        canvas = Image.new("RGB", (size, size), "white")
        canvas.paste(crop, ((size - crop.width) // 2, (size - crop.height) // 2))
        views[name] = canvas
    return views


def base_color(entry):
    """A palette entry is an RGB triple, shaded by the Studio's standard ramp, or a dict around its `base`: with `light`
    and `shadow` for a ramp that also shifts hue, such as a slime's lime crown over its emerald base, and with `match`
    for a slot the turnaround draws in another tone than the game should show (see `match_color`)."""
    return entry["base"] if isinstance(entry, dict) else entry


def match_color(entry):
    """The tone the turnaround is matched against: a dict entry's `match`, else its albedo. A concept that draws a
    skull's eye sockets mid-grey matches them as such, while the game shades them dark."""
    return entry.get("match", entry["base"]) if isinstance(entry, dict) else entry


def check_config(config):
    """Problems in a `reconstruction.json`, found before Blender runs: every part needs a budget, palette slots that
    exist and a weight rule, and every named joint and chain point must be defined."""
    def vector(values, size, positive=False):
        return (isinstance(values, list) and len(values) == size
                and all(type(v) in (int, float) and math.isfinite(v) and (not positive or v > 0) for v in values))

    def convex(points):
        """Whether the shape is where the inner sides of all its edges meet, as the cleanup cuts it. That leaves out
        flat shapes, repeated points and outlines that cross themselves, such as a star, though it never turns back."""
        sides = [[(b[0] - a[0]) * (p[1] - a[1]) - (b[1] - a[1]) * (p[0] - a[0]) for p in points]
                 for a, b in zip(points, points[1:] + points[:1])]
        flat = 1e-12
        return (all(min(edge) >= -flat and max(edge) > flat for edge in sides)
                or all(max(edge) <= flat and min(edge) < -flat for edge in sides))

    problems = []
    built = config.get("procedural", {})
    if built and "parts" in config:
        problems.append("a config either reconstructs its parts or builds them procedurally, not both")
    reconstructed = config.get("parts", {})
    parts = set(reconstructed) | set(built)
    pieces = [i for indices in reconstructed.values() for i in indices]
    if len(pieces) != len(set(pieces)):
        problems.append("a reconstruction piece is listed under two parts")
    if gap := set(reconstructed) ^ set(config.get("budgets", {})):
        problems.append(f"budgets must name exactly the reconstructed parts: {sorted(gap)}")
    for label, mapping in (("slots", config["slots"]), ("rig.weights", config["rig"]["weights"])):
        if set(mapping) != parts:
            problems.append(f"{label} must name exactly the parts: {sorted(parts ^ set(mapping))}")
    if built:
        from items.creatures import KINDS
        problems += [f"procedural part {p} names unknown design {d.get('kind')}" for p, d in built.items()
                     if d.get("kind") not in KINDS]
    problems += [f"palette {name} needs a base, and light only with shadow" for name, entry in config["palette"].items()
                 if isinstance(entry, dict) and ("base" not in entry or ("light" in entry) != ("shadow" in entry))]
    unknown = {s for slots in config["slots"].values() for s in slots} - set(config["palette"])
    if unknown:
        problems.append(f"slots missing from the palette: {sorted(unknown)}")
    for field in ("emissive_slots", "detail_slots", "soft_slots"):
        if unknown := set(config.get(field, ())) - set(config["palette"]):
            problems.append(f"{field} missing from the palette: {sorted(unknown)}")
    for slot, border in config.get("detail_borders", {}).items():
        if slot == border or {slot, border} - set(config["palette"]):
            problems.append(f"detail_borders needs distinct palette slots for {slot} and {border}")
    for part, marks in config.get("front_marks", {}).items():
        for mark in marks:
            if (mark["slot"] not in config["slots"].get(part, ()) or not vector(mark.get("center"), 2)
                    or not vector(mark.get("radii"), 2, positive=True)):
                problems.append(f"front_marks for {part} need a part palette slot, X/Z center and positive radii")
    for part, overrides in config.get("facet_slots", {}).items():
        for slot, anchors in overrides.items():
            if (slot not in config["slots"].get(part, ()) or not isinstance(anchors, list)
                    or not all(vector(p, 3) for p in anchors)):
                problems.append(f"facet_slots for {part} need a part palette slot and three-axis anchor points")
    problems += [f"center_on names unknown part {p}" for p in config.get("center_on", ()) if p not in parts]
    for part, rings in config.get("rings", {}).items():
        if part not in reconstructed:
            problems.append(f"rings name unknown reconstructed part {part}")
        stations = rings.get("heights", rings.get("fractions", []))
        if "radii" in rings:
            radii = rings["radii"]
            if (not isinstance(radii, list) or len(radii) != len(stations)
                    or any(p is not None and not vector(p, 2, positive=True) for p in radii)):
                problems.append(f"rings for {part} need one radii entry per station, either null or two positive radii")
        if "width_axis" in rings and (not vector(rings["width_axis"], 3) or not any(rings["width_axis"])):
            problems.append(f"rings for {part} need a nonzero three-axis width_axis")
        if "strip_slots" in rings:
            strips = rings["strip_slots"]
            if not isinstance(strips, list) or not strips or len(strips) != len(stations) - 1 or any(
                    slot not in config["slots"].get(part, ()) for slot in strips):
                problems.append(f"rings for {part} need one part palette slot between each pair of stations")
    for part, spec in config.get("part_scales", {}).items():
        if part not in parts:
            problems.append(f"part_scales names unknown part {part}")
        if not vector(spec.get("pivot"), 3) or not vector(spec.get("scale"), 3, positive=True):
            problems.append(f"part_scales for {part} need a three-axis pivot and three positive scale factors")
    problems += [f"by_island names unknown part {p}" for p in config.get("by_island", ()) if p not in parts]
    problems += [f"drop_islands names unknown part {p}" for p in config.get("drop_islands", {}) if p not in parts]
    for field in ("undersides", "front_fill"):
        problems += [f"{field} gives {p} slot {u['slot']} outside its slots" for p, u in config.get(field, {}).items()
                     if u["slot"] not in config["slots"].get(p, ())]
    kind = config["rig"].get("kind", "humanoid")
    if kind not in ("humanoid", "creature", "authored"):
        problems.append(f"rig.kind must be humanoid, creature or authored, not {kind}")
    if kind == "authored":
        bones = config["rig"].get("bones", {})
        problems += [f"rig.bones {b} names unknown parent {s['parent']}" for b, s in bones.items()
                     if s.get("parent") and s["parent"] not in bones]
        used = {b for rule in config["rig"]["weights"].values()
                for b in ([rule] if isinstance(rule, str) else rule if isinstance(rule, list)
                          else rule.get("blend", rule.get("split", [])))}
        problems += [f"rig.weights names unknown bone {b}" for b in sorted(used - set(bones))]
        keyed = {b for action in config["rig"].get("actions", {}).values()
                 for b in [b for _, poses in action["keys"] for b in poses]
                 + [b for wave in action.get("waves", []) for b in wave["bones"]]}
        problems += [f"rig.actions names unknown bone {b}" for b in sorted(keyed - set(bones))]
    for chain, points in config.get("chains", {}).items():
        problems += [f"chain {chain} needs joint {p}.l" for p in points if f"{p}.l" not in config.get("joints", {})]
    frames = json.loads(FRAMES.read_text())["frames"]
    for name, prop in config.get("props", {}).items():
        if name in parts:
            problems.append(f"prop {name} shares a part's name")
        if prop["prefab"] not in PROP_PREFABS:
            problems.append(f"prop {name} names unknown prefab {prop['prefab']}")
        if prop["frame"] not in frames:
            problems.append(f"prop {name} names unknown frame {prop['frame']}")
        problems += [f"prop {name} maps to {s}, missing from the palette" for s in prop["slots"].values()
                     if s not in config["palette"]]
    for name, rule in config.get("cleanup", {}).items():
        slots = set(config["slots"].get(name, []))
        if name not in parts or set(rule.get("protect", [])) - slots:
            problems.append(f"cleanup {name} needs a known part and protected slots")
        if not 0 <= rule.get("max_area", 0) < 1 or not 0 <= rule.get("angle", 0) < 90:
            problems.append(f"cleanup {name} needs a fractional max_area and an angle below 90 degrees")
        if "remove_mark" in rule and rule["remove_mark"] not in {
                m["slot"] for m in config.get("front_marks", {}).get(name, [])}:
            problems.append(f"cleanup {name} can remove only a projected mark")
        if "compress" in rule and (not vector(rule["compress"], 3) or rule["compress"][1] < 0
                                   or not 0 < rule["compress"][2] < 1):
            problems.append(f"cleanup {name} needs a height, nonnegative slope and compression fraction")
        if cut := rule.get("cut"):
            if ({cut.get("above"), cut.get("below")} - slots
                    or not vector([cut.get(k) for k in ("height", "slope", "lower")], 3)):
                problems.append(f"invalid cleanup cut on {name}")
        for region in rule.get("regions", []):
            bounds = region.get("bounds", [])
            if (region.get("slot") not in slots or not region.get("from") or set(region["from"]) - slots
                    or len(bounds) != 3 or not all(vector(b, 2) and b[0] <= b[1] for b in bounds)):
                problems.append(f"invalid cleanup region on {name}")
        if "close" in rule and rule["close"] not in slots:
            problems.append(f"cleanup {name} closes its holes with a slot outside its slots")
        for outline in rule.get("outlines", []):
            points = outline.get("points")
            oval = vector(outline.get("center"), 2) and vector(outline.get("radii"), 2, positive=True)
            polygon = isinstance(points, list) and len(points) > 2 and all(vector(p, 2) for p in points)
            if (outline.get("slot") not in slots or set(outline.get("over", [])) - slots or bool(oval) == bool(polygon)
                    or not 0 <= outline.get("tone", 0) <= 1):
                problems.append(f"cleanup {name} needs outlines with a part slot and either points or center and radii")
            elif polygon and not convex(points):
                problems.append(f"cleanup {name} has an outline for {outline['slot']} that is not convex; split it into convex ones")
        for band in rule.get("bands", []):
            z = band.get("z")
            if band.get("slot") not in slots or not vector(z, 2) or z[0] >= z[1]:
                problems.append(f"cleanup {name} needs increasing z bounds and a part slot")
    supports = config.get("supports", {})
    for name, support in supports.items():
        weights = list(support.get("weights", {}).values())
        if pupil := support.get("pupil"):
            direction = pupil.get("direction")
            if (pupil.get("slot") not in config["palette"] or not vector(direction, 3)
                    or not any(direction)):
                problems.append(f"invalid pupil on {name}")
        if "rings" in support:
            rings = support["rings"]
            shape_ok = (isinstance(rings, list) and len(rings) >= 2 and support.get("axis", "z") in ("x", "z")
                        and not {"socket", "center", "radii"} & support.keys()
                        and all(vector(r, 5) and min(r[3:]) > 0 for r in rings))
            if shape_ok:
                axis = 0 if support.get("axis") == "x" else 2
                steps = [b[axis] - a[axis] for a, b in zip(rings, rings[1:])]
                shape_ok = min(steps) > 0 or max(steps) < 0
        else:
            shape_ok = vector(support.get("center"), 3) and vector(support.get("radii"), 3, positive=True)
        if (name in parts or name in config.get("props", {}) or support.get("host") not in parts
                or support.get("slot") not in config["palette"] or not shape_ok or not 1 <= len(weights) <= 4
                or not vector(weights, len(weights), positive=True) or not math.isclose(sum(weights), 1)):
            problems.append(f"invalid support {name}: check host, slot, dimensions and normalized weights")
    features = set()
    if config.get("face") == "imp":
        if config["name"] != "Imp" or not {"skin", "pupil"} <= set(config["slots"].get("Head", [])):
            problems.append("face needs the Imp head and mouth palette")
    elif "face" in config:
        if (config["face"] != "minotaur" or config["name"] != "Minotaur"
                or not {"Head", "Ring"} <= parts or not {"hide", "muzzle", "brass", "dark"} <= set(config["palette"])):
            problems.append("face needs the Minotaur head, ring and facial palette")
        features = {"Muzzle", "Eye_L", "Eye_R"}
    for pair in config.get("contacts", []):
        if len(pair) != 2 or pair[0] == pair[1] or set(pair) - parts - set(supports) - features:
            problems.append(f"contacts needs two distinct known parts: {pair}")
    return problems


def procedural(config):
    """The `procedural` parts of a config (`{part: design}`, a design of `items.creatures`): bodies the Studio builds
    from solids instead of reconstructing them from a turnaround, such as the sewer tentacle's tube and suckers. Each
    comes back in the Blender rig frame with its faces' palette slots, which must be among the part's `slots`."""
    from items.creatures import creature
    built = {}
    for part, design in config.get("procedural", {}).items():
        piece = creature(design)
        if unknown := {str(s) for s in piece.slots} - set(config["slots"][part]):
            raise SystemExit(f"procedural part {part}: add the slots {sorted(unknown)} to its slots")
        built[part] = {"verts": (piece.verts @ GLTF_TO_BLENDER.T).tolist(), "faces": piece.faces.tolist(),
                       "slots": [str(s) for s in piece.slots]}
    return built


def props(config, rig):
    """The `props` of a reconstruction: rigid equipment the Studio builds procedurally (`prefab` with `args`), mounted
    on the hand slot of its verified `frame` on the large rig and skinned to that bone alone, so the template clips
    swing it as KayKit's equipped weapons are swung. `slots` maps each prefab material to a palette slot. The meshes
    come back in the Blender frame of the unfitted template; the build moves each with its slot as the skeleton is
    fitted, keeping its authored size."""
    entries = config.get("props", {})
    if not entries:
        return {}
    if rig != "large":
        raise SystemExit("props mount on the large rig's verified attachment frames")
    from core.rig import Rig, _quat_matrix
    from items import executioner
    frames = json.loads(FRAMES.read_text())["frames"]
    rest = Rig.load("large").rest
    placed = {}
    for name, entry in entries.items():
        piece = getattr(executioner, entry["prefab"])(**entry.get("args", {}))
        unmapped = {str(s) for s in piece.slots} - set(entry["slots"])
        if unmapped:
            raise SystemExit(f"prop {name}: map the prefab materials {sorted(unmapped)} to palette slots")
        frame = frames[entry["frame"]]
        local = np.eye(4)
        local[:3, :3] = _quat_matrix(np.asarray(frame["rotation"], float))
        local[:3, 3] = frame["translation"]
        world = rest[frame["bone"]] @ local
        verts = (piece.verts @ world[:3, :3].T + world[:3, 3]) @ GLTF_TO_BLENDER.T
        placed[name] = {"bone": frame["bone"], "verts": verts.tolist(), "faces": piece.faces.tolist(),
                        "slots": [entry["slots"][str(s)] for s in piece.slots]}
    return placed


def turnaround(src, count=1, provider="gemini", transparent=False):
    """Draft 2048 x 2048 sheets from the approved concept and `turnaround.prompt.txt` with the provider's image editor
    (Nano Banana 3 by default). `transparent` asks for a cut-out, which `split_sheet` splits by its alpha; Tripo gets
    the views on white either way."""
    prompt = (src.dir / "turnaround.prompt.txt").read_text()
    editor = ai.get_provider(provider)
    size = {"size": "2048x2048"} if provider == "openai" else {}
    reference = Image.open(src.dir / "reference.png")
    for i in range(count):
        out = src.work / f"turnaround_{len(list(src.work.glob('turnaround_*.png'))) + 1}.png"
        editor.edit_image(prompt, [reference], aspect="1:1", transparent=transparent, **size).save(out)
        print(f"draft: {out}")


def views(src, image=None):
    if image:
        shutil.copy2(image, src.dir / "turnaround.png")
    folder = src.dir / "turnaround"
    folder.mkdir(exist_ok=True)
    for name, view in split_sheet(Image.open(src.dir / "turnaround.png")).items():
        view.save(folder / f"{name}.png")
    print(f"{src.key}: {folder.relative_to(STUDIO)}")


def reconstruct(src):
    settings = src.json("provenance.json")["reconstruction"]
    if settings["service"] != "Tripo":
        raise SystemExit(f"{src.key}: provenance names {settings['service']}; only Tripo runs from the Studio")
    record = tripo.multiview(src.dir / "turnaround", settings, src.glb)
    (src.work / "reconstruction.task.json").write_text(json.dumps(record, indent=1))


def parts(src):
    if not src.glb.is_file():
        raise SystemExit(f"{src.key}: run `reconstruct tripo` first")
    frames = src.work / "parts"
    shutil.rmtree(frames, ignore_errors=True)
    frames.mkdir()
    blender.run({"reconstruction": str(src.glb), "out": str(frames)}, src.work, JOBS / "part_sheet.py", timeout=1800)
    pieces = sorted({int(p.stem.split("_")[0]) for p in frames.glob("*.png")})
    tile, cols = 160, 4
    sheet = Image.new("RGB", (cols * tile * 3, ((len(pieces) + cols - 1) // cols) * (tile + 14)), "white")
    draw = ImageDraw.Draw(sheet)
    for i, piece in enumerate(pieces):
        x, y = (i % cols) * tile * 3, (i // cols) * (tile + 14)
        for j, view in enumerate(("front", "side", "top")):
            sheet.paste(Image.open(frames / f"{piece}_{view}.png").convert("RGB").resize((tile, tile)), (x + j * tile, y + 14))
        draw.text((x + 4, y), f"piece {piece}", fill=(0, 0, 0))
    out = src.work / "parts.png"
    sheet.save(out)
    print(f"{src.key}: {out}")


def palette_atlas(src, config):
    """The palette atlas of `config` saved to the work folder, and each slot's cell in it. Its layout depends only on
    the palette's slot count and order, so recoloring a palette keeps every face's UVs."""
    names = list(config["palette"])
    atlas = mesh.Atlas([base_color(config["palette"][n]) for n in names], slot_names=names,
                       looks={n: {"ramp": (v["light"], v["shadow"], v["base"])} for n, v in config["palette"].items()
                              if isinstance(v, dict) and "light" in v})
    atlas_png = src.work / "palette.png"
    atlas.image.save(atlas_png)
    return atlas_png, {n: {"u": float(atlas.u_coords[i]), "v_top": float(atlas.v_top[i]), "v_bot": float(atlas.v_bot[i])}
                       for i, n in enumerate(names)}


def repaint(src):
    """Replace the saved source's packed palette with the atlas of `reconstruction.json`'s current colors, without the
    reconstruction: geometry, slots, UVs, weights and clips stay as built. Refused when the slots changed."""
    config = src.json("reconstruction.json")
    if problems := check_config(config):
        raise SystemExit(f"{src.key}: reconstruction.json: " + "; ".join(problems))
    recipe = src.json("character.json")
    atlas_png, _ = palette_atlas(src, config)
    blend = src.dir / recipe["source"]
    blender.run({"blend": str(blend), "image": config["name"].lower() + "_palette", "atlas_png": str(atlas_png)},
                src.work, JOBS / "repaint.py", source=blend, outputs=("blend",))
    print(f"{src.key}: {blend.relative_to(STUDIO)} repainted")


def add_clips(src):
    """Add the clips `reconstruction.json` lists and the saved source lacks, without the reconstruction: everything
    already in the source stays as built."""
    config, recipe = src.json("reconstruction.json"), src.json("character.json")
    if problems := check_config(config):
        raise SystemExit(f"{src.key}: reconstruction.json: " + "; ".join(problems))
    blend = src.dir / recipe["source"]
    added = blender.run({"blend": str(blend), "arm": recipe["blender"]["rig_object"], "clips": config["rig"]["clips"], "config": config,
                         "template": str(character_workflow.rig_template(recipe["rig"])),
                         "report": str(src.work / "clips.json")},
                        src.work, JOBS / "clips.py", source=blend, outputs=("blend",))["added"]
    print(f"{src.key}: {blend.relative_to(STUDIO)}: added {', '.join(added) or 'nothing'}")


def cleanup(src, apply=False, audit=False):
    """Stage a finished copy before replacing any editable source."""
    config, recipe = src.json("reconstruction.json"), src.json("character.json")
    if problems := check_config(config):
        raise SystemExit("; ".join(problems))
    if not audit and not any(config.get(k) for k in ("cleanup", "supports", "contacts", "face")):
        raise SystemExit("Declare cleanup, supports or contacts in reconstruction.json first")
    source = src.dir / recipe["source"]
    candidate = src.work / "candidate.blend"
    _, atlas = palette_atlas(src, config)
    report_path = src.work / ("audit.json" if audit else "cleanup.json")
    job = {"audit": audit, "config": config, "atlas": atlas, "arm": recipe["blender"]["rig_object"],
           "clips": recipe["clips"], "report": str(report_path), "blend": str(candidate)}
    report = blender.run(job, src.work, JOBS / "cleanup.py", source=source, outputs=() if audit else ("blend",))
    if audit:
        print(report_path, sum(len(row.get("patches", [])) for row in report.values() if isinstance(row, dict)),
              "small patches")
        for part, row in report.items():
            if isinstance(row, dict) and "skipped" in row:
                print(f"  {part} skipped: {row['skipped']}")
        if report.get("misses"):
            print("  Missing contacts:", ", ".join(report["misses"]))
        return
    print(candidate, json.dumps(report, indent=2))
    if apply:
        if report.get("misses"):
            raise SystemExit("Review missed contacts before applying")
        shutil.copy2(candidate, source)


def build(src):
    config = src.json("reconstruction.json")
    if problems := check_config(config):
        raise SystemExit(f"{src.key}: reconstruction.json: " + "; ".join(problems))
    built = procedural(config)
    if not built and not src.glb.is_file():
        raise SystemExit(f"{src.key}: run `reconstruct tripo` first")
    recipe = src.json("character.json")
    atlas_png, cells = palette_atlas(src, config)
    job = {"config": config, "clips": recipe.get("clips", []), "reconstruction": str(src.glb), "procedural": built, "views": str(src.dir / "turnaround"),
           "atlas_png": str(atlas_png), "atlas": cells, "report": str(src.work / "build.json"),
           "colors": {n: match_color(v) for n, v in config["palette"].items()},
           "template": str(character_workflow.rig_template(recipe["rig"]) or ""),
           "props": props(config, recipe["rig"]),
           "blend": str(src.dir / recipe["source"])}
    result = blender.run(job, src.work, JOBS / "build.py", outputs=("blend",), timeout=1800)
    print(f"{src.key}: {src.dir.relative_to(STUDIO) / recipe['source']}, {sum(result['triangles'].values())} triangles")
    for part, slots in sorted(result["slots"].items()):
        print(f"  {part}: {slots}")


def main(argv):
    ap = argparse.ArgumentParser(prog="studio.py reconstruct", description=__doc__,
                                 formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("command", choices=["turnaround", "views", "tripo", "parts", "build", "clips", "palette", "cleanup", "audit"])
    ap.add_argument("key", help="family/name, e.g. nymph/nymph")
    ap.add_argument("--count", type=int, default=1, help="turnaround: drafts to request")
    ap.add_argument("--provider", choices=["gemini", "openai"], default="gemini",
                    help="turnaround: image model (gemini: Nano Banana 3, openai: gpt-image-2)")
    ap.add_argument("--transparent", action="store_true",
                    help="turnaround: draw the figures on a transparent background (gemini)")
    ap.add_argument("--image", help="views: the selected sheet to install as turnaround.png")
    ap.add_argument("--apply", action="store_true", help="cleanup: install the candidate as the source")
    args = ap.parse_args(argv)
    src = Source(args.key)
    {"turnaround": lambda: turnaround(src, args.count, args.provider, args.transparent),
     "views": lambda: views(src, args.image), "tripo": lambda: reconstruct(src), "parts": lambda: parts(src),
     "audit": lambda: cleanup(src, audit=True),
     "cleanup": lambda: cleanup(src, args.apply), "build": lambda: build(src), "clips": lambda: add_clips(src),
     "palette": lambda: repaint(src)}[args.command]()
