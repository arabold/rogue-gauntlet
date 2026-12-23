"""
Kit characters as drop-in standard GLBs. The game expects the standard exact structure (`player.tscn`, enemy scenes,
`CharacterModel`): the `Rig` armature with its 41 joints, the standard clips baked into the model's own AnimationPlayer,
and props as nodes parented to bones (Godot imports them as `BoneAttachment3D`s, which `CharacterClass`
`AttachmentNodeNames` look up by name). So a character is not exported from scratch: a standard GLB (`TEMPLATES`) is
copied with its skeleton, skin, clips and prop nodes untouched, and only the meshes are ours:

- every kit piece becomes a mesh skinned to the template's skin, weights copied from the standard mannequin
  (`rig.transfer_weights`); positions stay in the rig's bind space, so size and orientation match standard exactly;
- headgear and capes go into the template's hat and cape prop nodes, rigid on `head` and `chest` like the standard
  (or are skinned like the rest where the template has no such node);
- the template's own props are emptied (the nodes stay, so equipment still finds its attachment point); hero
  templates keep their prop names (the class resources look them up), monster templates' are renamed after the
  character;
- weapons go into new nodes on `handslot.r` / `handslot.l`, placed like the player's equipment and counter-scaled
  by the rig scale, so a goblin's sword keeps its true size;
- `scale` sizes the whole character through the `Rig` node, which no clip animates;
- colors are one small palette texture, a flat swatch per material slot (`monster_mesh.Atlas`), and slots that are
  metal or glow get their own materials (`MATERIALS`; weapons keep each surface's metallic and roughness); normals
  are smooth within `crease` degrees and hard across sharper edges, the standard soft low-poly look.
"""

import io
import json
import os
import posixpath
import re
import struct
from functools import lru_cache

import numpy as np
from PIL import Image

from core.rig import body_skin, transfer_weights
from core import mesh as mm
from core.color_math import ramp_coordinates, srgb_to_lab

STUDIO_DIR = os.path.normpath(os.path.join(os.path.dirname(__file__), ".."))
REPO = os.path.normpath(os.path.join(STUDIO_DIR, ".."))
TEMPLATES = {name: os.path.join(STUDIO_DIR, "rigs", "templates", f"{name}.glb") for name in ("barbarian", "knight", "mage", "rogue", "rogue_hooded", "skeleton")}
# Surface looks and shading per material slot (everything else stays the standard matte default): metal shines, glows glow.
DEFAULT_MATERIALS = MATERIALS = {**{slot: dict(metallic=0.5, roughness=0.3, crease=45.0)
                for slot in ("gold", "gold_light", "gold_worn", "gold_dark", "metal", "metal_light", "metal_worn",
                             "metal_dark", "tarnish", "rivet")},
             **{slot: dict(metallic=0.45, roughness=0.4, crease=48.0)
                for slot in ("armor", "armor_light", "armor_worn", "armor_dark", "armor_lame", "armor_joint", "trim")},
             **{slot: dict(metallic=0.35, roughness=0.6, crease=48.0)
                for slot in ("iron", "iron_light", "iron_worn", "iron_dark", "rivet_iron")},
             **{slot: dict(metallic=0.25, roughness=0.6, crease=50.0) for slot in ("rust", "rust_dark")},
             **{slot: dict(emissive=True, crease=60.0) for slot in ("glow", "halo", "crystal")},
             **{slot: dict(metallic=0.08, roughness=0.10, crease=75.0) for slot in ("eye", "iris")},
             **{slot: dict(metallic=0.0, roughness=0.85, crease=50.0)
                for slot in ("bone", "bone_light", "bone_worn", "bone_dark", "tusk", "tusk_tip", "horn",
                             "leather", "leather_light", "leather_worn", "leather_dark", "stitch",
                             "hide", "hide_light", "hide_worn", "hide_dark", "dirt", "grime", "rope")},
             **{slot: dict(metallic=0.0, roughness=0.9, crease=62.0)
                for slot in ("skin", "skin_dark", "skin_light", "ear", "ear_dark", "lip", "mouth", "nostril", "socket", "ring", "makeup")},
             # hair, fur, feathers, wraps and cloth stay matte and shade smoothly along loops/folds:
             **{slot: dict(metallic=0.0, roughness=1.0, crease=60.0)
                for slot in ("brow", "hair", "beard", "fur", "fur_trim", "pelt", "pelt_dark", "feather",
                             "heraldry", "wrap", "wrap_dark", "cloth", "cloth_light", "cloth_worn", "cloth_dark", "rag",
                             "cloak", "cloak_dark")}}
# The same surface response as the approved dragon-scale shield.
MATERIALS.update({slot:dict(metallic=.12,roughness=.64,crease=48.0)
                  for slot in ("dragon","dragon_light","dragon_dark")})
MATERIALS.update({slot:dict(metallic=.45,roughness=.5,crease=55.0) for slot in ("mail","mail_dark")})
MATERIALS.update({slot:dict(MATERIALS["armor"]) for slot in ("steel_scale","steel_scale_light","steel_scale_dark")})
# Roughness of every surface without its own look: matte, like the game imports KayKit (`assets/kaykit_matte_import.gd`).
MATTE_ROUGHNESS = 0.85


def matte_roughness(metallic, roughness):
    """A KayKit surface's roughness as this project shades it. KayKit leaves non-metal surfaces semi-glossy (0.3-0.5),
    which shines like plastic under close point lights, so those turn matte; metal and deliberate gloss (its gems at
    0.2) keep theirs. The game's KayKit import script applies the same rule."""
    return MATTE_ROUGHNESS if metallic == 0 and .25 <= roughness < MATTE_ROUGHNESS else roughness
HEROES = ("barbarian", "knight", "mage", "rogue")
GENERATOR = "Rogue Gauntlet asset-studio"  # glTF asset.generator of every export (`character_kit` backs up others)  # templates whose prop node names the class resources look up
# where standard grips props: weapons in the right hand turned about Y, off-hand ones as they come (`Barbarian.glb`)
WEAPON_SLOTS = {"handslot.r": dict(translation=[0.0, 0.0333, 0.0], rotation=[0.0, 1.0, 0.0, 0.0]),
                "handslot.l": dict(translation=[0.0, 0.0333, 0.0])}


def _crease_of(spec, default=50.0):
    if not isinstance(spec, dict):
        return default
    if spec.get("shading") == "flat":
        return 0.0
    if spec.get("shading") == "smooth":
        return 180.0
    return float(spec.get("crease", default))


def corner_normals(verts, faces, crease=50.0, slots=None, slot_crease=None):
    """Per-corner normals (n faces, 3, 3): each the area-weighted mean of the faces around its point that turn less
    than their material's `crease` degrees from its own face, so curved surfaces shade smooth and sharp edges stay hard."""
    welded = np.unique(np.round(verts * 1e5).astype(np.int64), axis=0, return_inverse=True)[1].ravel()
    F = welded[faces]
    tri = verts[faces]
    fn = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
    unit = fn / np.maximum(np.linalg.norm(fn, axis=1, keepdims=True), 1e-12)
    order = np.argsort(F.ravel(), kind="stable")
    corner_v = F.ravel()[order]
    cuts = np.flatnonzero(np.diff(corner_v)) + 1
    out = np.zeros((len(faces) * 3, 3))
    if slots is not None and slot_crease:
        creases = np.array([slot_crease.get(str(s), crease) for s in slots], float)
        cos_face = np.cos(np.radians(creases))
    else:
        cos_face = np.full(len(faces), np.cos(np.radians(crease)), float)
    for group in np.split(order, cuts):
        f = group // 3
        thresh = np.maximum(cos_face[f, None], cos_face[None, f])
        near = (unit[f] @ unit[f].T) >= thresh
        out[group] = near.astype(float) @ fn[f]
    out = out.reshape(-1, 3, 3)
    return out / np.maximum(np.linalg.norm(out, axis=2, keepdims=True), 1e-12)


class _Writer:
    """A new GLB built from a template: template accessors are copied over on demand, new data appended."""

    def __init__(self, template=None):
        if template is None:
            self.src, self.src_bin = {}, b""
            self.g = {"asset": {"version": "2.0", "generator": GENERATOR}, "scene": 0,
                      "scenes": [{"nodes": [0]}], "nodes": [{"name": "Item", "mesh": 0}],
                      "meshes": [], "accessors": [], "bufferViews": []}
            self.bin, self._views, self._accessors = bytearray(), {}, {}
            return
        self.src, self.src_bin, _ = mm.read_glb(template)
        self.g = json.loads(json.dumps(self.src))
        self.g["bufferViews"], self.g["accessors"], self.bin = [], [], bytearray()
        self._views, self._accessors = {}, {}

    def _view(self, data, target=None):
        self.bin.extend(b"\x00" * (-len(self.bin) % 4))
        view = {"buffer": 0, "byteOffset": len(self.bin), "byteLength": len(data)}
        if target:
            view["target"] = target
        self.bin.extend(data)
        self.g["bufferViews"].append(view)
        return len(self.g["bufferViews"]) - 1

    def copy(self, i):
        """Template accessor `i` in the new file (its buffer view copied once)."""
        if i not in self._accessors:
            a = dict(self.src["accessors"][i])
            v = a["bufferView"]
            if v not in self._views:
                sv = self.src["bufferViews"][v]
                o = sv.get("byteOffset", 0)
                self._views[v] = self._view(bytes(self.src_bin[o:o + sv["byteLength"]]), sv.get("target"))
                if "byteStride" in sv:
                    self.g["bufferViews"][self._views[v]]["byteStride"] = sv["byteStride"]
            a["bufferView"] = self._views[v]
            self.g["accessors"].append(a)
            self._accessors[i] = len(self.g["accessors"]) - 1
        return self._accessors[i]

    def add(self, array, kind, component, target=None, bounds=False):
        """`array` as a new accessor of glTF `kind` ("VEC3"...) and `component` type (5126 float...)."""
        dtype = {5126: "<f4", 5125: "<u4", 5123: "<u2", 5121: "u1"}[component]
        arr = np.ascontiguousarray(array, dtype)
        a = {"bufferView": self._view(arr.tobytes(), target), "componentType": component, "count": len(arr),
             "type": kind}
        if bounds:
            a["min"], a["max"] = arr.min(0).tolist(), arr.max(0).tolist()
        self.g["accessors"].append(a)
        return len(self.g["accessors"]) - 1

    def save(self, path):
        self.g["buffers"] = [{"byteLength": len(self.bin)}]
        js = json.dumps(self.g, separators=(",", ":")).encode()
        js += b" " * (-len(js) % 4)
        self.bin.extend(b"\x00" * (-len(self.bin) % 4))
        os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
        with open(path, "wb") as f:
            f.write(struct.pack("<4sII", b"glTF", 2, 28 + len(js) + len(self.bin)))
            f.write(struct.pack("<I4s", len(js), b"JSON") + js)
            f.write(struct.pack("<I4s", len(self.bin), b"BIN\x00") + bytes(self.bin))


def resolve_palette(used, colors, looks=None):
    """Derive intermediate tints (_mid, _light, _dark, _worn) and organic ramps (ear, tusk, lip)."""
    slot_colors = dict(colors)
    resolved_looks = dict(looks or {})
    for s in list(used):
        if s not in slot_colors and s.endswith("_mid"):
            base_s = s[:-4]
            if base_s in slot_colors and "skin" in slot_colors:
                c1, c2 = np.array(slot_colors[base_s], float), np.array(slot_colors["skin"], float)
                slot_colors[s] = tuple(np.round(0.5 * c1 + 0.5 * c2).astype(int))
            elif base_s in slot_colors:
                slot_colors[s] = slot_colors[base_s]
            if s not in resolved_looks:
                resolved_looks[s] = dict(resolved_looks.get(base_s, {}))
        elif s not in slot_colors and s.endswith("_light"):
            base_s = s[:-6]
            if base_s in slot_colors:
                c = np.array(slot_colors[base_s], float)
                slot_colors[s] = tuple(np.round(np.clip(c * np.array([1.15, 1.14, 1.12]) + 8.0, 0, 255)).astype(int))
            if s not in resolved_looks:
                resolved_looks[s] = dict(resolved_looks.get(base_s, {}))
        elif s not in slot_colors and s.endswith("_worn"):
            base_s = s[:-5]
            if base_s in slot_colors:
                c = np.array(slot_colors[base_s], float)
                slot_colors[s] = tuple(np.round(np.clip(c * np.array([0.84, 0.81, 0.76]), 0, 255)).astype(int))
            if s not in resolved_looks:
                resolved_looks[s] = dict(resolved_looks.get(base_s, {}))
        elif s not in slot_colors and s.endswith("_dark"):
            base_s = s[:-5]
            if base_s in slot_colors:
                c = np.array(slot_colors[base_s], float)
                patina = np.clip(c * np.array([0.65, 0.58, 0.48]), 0, 255)
                slot_colors[s] = tuple(np.round(patina).astype(int))
            if s not in resolved_looks:
                resolved_looks[s] = dict(resolved_looks.get(base_s, {}))
    if "ear" in used and "skin" in slot_colors:
        ear_col = slot_colors.get("ear", slot_colors.get("skin_dark", slot_colors["skin"]))
        canal_col = slot_colors.get("ear_dark", slot_colors.get("canal", (
            int(ear_col[0] * 0.72), int(ear_col[1] * 0.68), int(ear_col[2] * 0.62)
        )))
        slot_colors["ear"] = ear_col
        resolved_looks["ear"] = {**resolved_looks.get("ear", {}), "ramp": (slot_colors["skin"], canal_col, ear_col)}
    if "tusk" in used and "tusk_tip" in slot_colors:
        resolved_looks["tusk"] = {**resolved_looks.get("tusk", {}), "ramp": (slot_colors["tusk_tip"], slot_colors["tusk"])}
    if "lip" in used and "skin" in slot_colors:
        mouth_color = slot_colors.get("lip", (54, 44, 34))
        skin_color = slot_colors["skin"]
        resolved_looks["lip"] = {**resolved_looks.get("lip", {}), "ramp": (mouth_color, skin_color)}
    return slot_colors, resolved_looks


def gradient_coordinates(triangles, normals, height_range=None):
    """Shared character/item ramp coordinates (`color_math.ramp_coordinates`) of triangle corners, y up.

    Modular tiles pass a fixed `height_range` so neighbors shade alike whatever their own extent.
    """
    up = np.asarray(normals).reshape(-1, 3, 3)[:, :, 1]
    return ramp_coordinates(np.asarray(triangles)[:, :, 1], up, height_range)


def surface_material(base, name, spec):
    """The same palette texture, PBR, and emission definition for static items and skinned characters.

    `texture` picks the glTF texture, by default the first."""
    spec = dict(spec or {})
    texture = {"index": int(spec.get("texture", 0))}
    pbr = dict(base["pbrMetallicRoughness"], baseColorTexture=texture)
    mat = dict(base, name=name, pbrMetallicRoughness=pbr)
    if "metallic" in spec:
        pbr["metallicFactor"], pbr["roughnessFactor"] = spec["metallic"], spec["roughness"]
    if spec.get("emissive"):
        mat["emissiveTexture"], mat["emissiveFactor"] = dict(texture), [1.0, 1.0, 1.0]
    if "alpha" in spec:
        alpha = float(spec["alpha"])
        if not 0 <= alpha <= 1:
            raise ValueError("Material alpha must be between zero and one")
        pbr["baseColorFactor"] = [1, 1, 1, alpha]
        if alpha < 1:
            mat["alphaMode"] = "BLEND"
    if spec.get("double_sided"):
        mat["doubleSided"] = True
    return mat


_SWATCH_RE = re.compile(r"^kaykit_(\d)(\d)$")
# A face borrowed from another KayKit gradient sheet: `kay_<sheet>_<row><col>`, as `prefabs/decor.py` names them.
_SOURCE_SWATCH_RE = re.compile(r"^kay_([a-z]+)_(\d)(\d)$")
# KayKit's 8x4 gradient sheets as game-tree paths: the dungeon sheet every Studio asset shares, then the other packs'
# sheets that borrowed parts keep sampling, such as the skeleton minion's skull.
DUNGEON_SHEET = "assets/kaykit-dungeon-remastered/dungeon_texture.png"
SOURCE_SHEETS = {"skeleton": "assets/kaykit-skeletons/skeleton_texture.png"}
DUNGEON_TEXTURE = os.path.join(REPO, DUNGEON_SHEET)
SHARED_TEXTURES = [os.path.join(REPO, path) for path in (DUNGEON_SHEET, *SOURCE_SHEETS.values())]
DUNGEON_GRID = (8, 4)
# Farthest (CIE76 delta E) a slot's RGB may sit from its nearest dungeon swatch stop and still snap onto it unnamed.
# Past a clearly visible difference the snapped shade changes hue or tone (KayKit's dark purple legacy books came out
# blue at 17.9), so the recipe names the cell it wants instead.
MAX_SWATCH_DELTA_E = 5.0
# A baked surface palette is sampled exactly: no mipmaps blending its narrow color columns, no wrapping past its edge.
PALETTE_SAMPLER = {"magFilter": 9729, "minFilter": 9729, "wrapS": 33071, "wrapT": 33071}
# KayKit's own props sample `dungeon_texture.png` mipmapped and repeating; world props sample it the same way.
KAYKIT_SAMPLER = {"magFilter": 9729, "minFilter": 9987}
# Canonical KayKit Dungeon Remastered 8x4 swatch coordinates: ((row, col), u_in_cell).
DUNGEON_SWATCHES = {
    "wood": ((0, 4), 0.45),
    "wood_light": ((0, 2), 0.45),
    "wood_dark": ((0, 7), 0.45),
    "stone": ((0, 1), 0.50),
    "stone_dark": ((0, 0), 0.45),
    "stone_light": ((0, 5), 0.45),
    "black": ((0, 3), 0.50),
    "rust": ((0, 6), 0.50),
    "silver": ((1, 0), 0.45),
    "tan": ((1, 1), 0.45),
    "teal": ((2, 0), 0.45),
    "green": ((2, 1), 0.55),
    "pink": ((2, 2), 0.30),
    "red": ((2, 3), 0.55),
    "yellow": ((2, 4), 0.55),
    "blue": ((2, 6), 0.55),
    "gold": ((2, 7), 0.50),
    "cream": ((3, 0), 0.52),
    "crystal": ((1, 5), 0.45),
    "lavender": ((1, 3), 0.45),
}


@lru_cache(maxsize=None)
def _read_file_bytes(path):
    with open(path, "rb") as f:
        return f.read()


def sample_swatch_column(texture, r, c, samples=32, grid=DUNGEON_GRID, u=0.4):
    """Sample one swatch's vertical gradient, top to bottom, inside an 8x4 KayKit atlas."""
    h, w = texture.shape[:2]
    rows = np.clip(((r + (np.arange(samples) + 0.5) / samples) * h / grid[1]).astype(int), 0, h - 1)
    x = min(int((c + u) * w / grid[0]), w - 1)
    return [tuple(int(v) for v in texture[y, x]) for y in rows]


class SharedAtlas:
    """External 8x4 KayKit swatch atlas (`dungeon_texture.png`) referenced via glTF image URI instead of baking a
    per-asset `surface_palette.png`, so studio assets share KayKit's exact colors, grain, and VRAM compression.

    `sources` are KayKit's other gradient sheets (`{sheet: SharedAtlas}`): a part borrowed from one of them keeps
    sampling its own cell there, so it looks exactly as KayKit draws it."""

    def __init__(self, texture_path, uri=None, grid=DUNGEON_GRID, name="dungeon_texture", embed=False, swatches=None,
                 sources=None):
        self.texture_path = str(texture_path)
        self.uri = None if embed else str(uri)
        self.grid = tuple(grid)
        self.name = str(name)
        self.embed = bool(embed)
        self.swatches = dict(DUNGEON_SWATCHES if swatches is None else swatches)
        self.sources = dict(sources or {})
        self._samples_lab = None

    @property
    def sheets(self):
        """This sheet, then its source sheets: `resolve`'s first value indexes this list."""
        return [self, *self.sources.values()]

    @property
    def uris(self):
        return {sheet.uri for sheet in self.sheets if sheet.uri is not None}

    def _ensure_samples(self):
        if self._samples_lab is not None:
            return
        img = np.asarray(Image.open(self.texture_path).convert("RGB"), float)
        rows, cols = self.grid[1], self.grid[0]
        table = np.zeros((rows, cols, 32, 3), float)
        for r in range(rows):
            for c in range(cols):
                table[r, c] = sample_swatch_column(img, r, c, samples=32, grid=self.grid, u=0.4)
        self._samples_lab = srgb_to_lab(table)

    def _parse_swatch(self, swatch):
        """`(sheet, row, col, u)` of a semantic swatch, a `kaykit_rc` dungeon cell or a `kay_<sheet>_rc` cell of a
        source sheet; None for any other name."""
        key = str(swatch)
        if key in self.swatches:
            (row, col), u = self.swatches[key]
            return 0, int(row), int(col), float(u)
        source = _SOURCE_SWATCH_RE.match(key)
        if source and source.group(1) in self.sources:
            sheet, cell = 1 + list(self.sources).index(source.group(1)), source.group(2, 3)
        elif dungeon := _SWATCH_RE.match(key):
            sheet, cell = 0, dungeon.groups()
        else:
            return None
        row, col = int(cell[0]), int(cell[1])
        if not (0 <= row < self.grid[1] and 0 <= col < self.grid[0]):
            raise ValueError(f"Swatch {swatch!r} out of {self.grid[0]}x{self.grid[1]} atlas bounds")
        return sheet, row, col, 0.4

    def resolve(self, slot, rgb=None, spec=None):
        """Returns `(sheet, row, col, u, t0, t1)` for `slot`, `sheet` indexing `sheets`: its explicit `swatch` and
        `range`, a swatch name as the slot's own name (a borrowed `kay_<sheet>_rc` face keeps its own cell and gradient
        positions), or the closest CIE Lab match. A color farther than `MAX_SWATCH_DELTA_E` from every swatch stop
        fails, since snapping it would silently change its look, so the recipe names a swatch."""
        spec = spec or {}
        cell = self._parse_swatch(spec.get("swatch", slot))
        if cell is None and "swatch" in spec:
            raise ValueError(f"{slot}: invalid swatch {spec['swatch']!r}; expected kaykit_<row><col>, "
                             f"kay_<sheet>_<row><col> or one of {sorted(self.swatches)}")
        if cell is not None:
            rng = spec.get("range", (0.0, 1.0))
            if len(rng) != 2 or not all(0.0 <= float(t) <= 1.0 for t in rng):
                raise ValueError(f"{slot}: swatch range {rng!r} must be [t0, t1] within [0, 1]")
            return (*cell, float(rng[0]), float(rng[1]))
        if rgb is None:
            raise ValueError(f"{slot}: provide a swatch or RGB color for shared atlas lookup")
        self._ensure_samples()
        target = srgb_to_lab(np.asarray(rgb, float))
        dist = np.linalg.norm(self._samples_lab - target, axis=-1)
        row, col, stop = (int(i) for i in np.unravel_index(np.argmin(dist), dist.shape))
        t_best = (stop + 0.5) / 32.0
        if dist[row, col, stop] > MAX_SWATCH_DELTA_E:
            raise ValueError(
                f"{slot}: RGB {tuple(int(v) for v in rgb)} is delta E {dist[row, col, stop]:.1f} from the nearest "
                f"dungeon swatch stop (kaykit_{row}{col} at t {t_best:.2f}); name a cell for it in the recipe's "
                f'materials, {{"swatch": "kaykit_<row><col>", "range": [t0, t1]}}')
        return (0, row, col, 0.4, max(0.04, t_best - 0.12), min(0.96, t_best + 0.12))

    def uv(self, slots, t, resolved):
        """Per-corner UVs (n_faces * 3, 2) inside the shared atlas cells."""
        if len(slots) == 0:
            return np.zeros((0, 2), float)
        t_arr = np.asarray(t, float).reshape(len(slots), 3)
        rc = np.array([resolved[str(s)] for s in slots], float)
        rows = rc[:, 1:2]
        cols = rc[:, 2:3]
        us = rc[:, 3:4]
        t0 = rc[:, 4:5]
        t1 = rc[:, 5:6]
        u = np.broadcast_to((cols + us) / self.grid[0], t_arr.shape)
        t_cell = np.clip(t0 + np.clip(t_arr, 0.0, 1.0) * (t1 - t0), 0.04, 0.96)
        v = (rows + t_cell) / self.grid[1]
        return np.column_stack([u.ravel(), v.ravel()])

    def image_entry(self, writer):
        """glTF image entry: embedded bufferView or external relative URI."""
        if self.embed:
            return {"name": self.name, "mimeType": "image/png", "bufferView": writer._view(_read_file_bytes(self.texture_path))}
        return {"name": self.name, "mimeType": "image/png", "uri": self.uri}


@lru_cache(maxsize=None)
def _cached_dungeon_atlas(folder):
    """The dungeon sheet and its source sheets, referenced relative to the game-tree `folder`, or embedded without one."""
    def sheet(path, name, **kwargs):
        uri = None if folder is None else posixpath.relpath(path, folder)
        return SharedAtlas(os.path.join(REPO, path), uri, name=name, embed=folder is None, **kwargs)
    sources = {key: sheet(path, f"{key}_texture", swatches={}) for key, path in SOURCE_SHEETS.items()}
    return sheet(DUNGEON_SHEET, "dungeon_texture", sources=sources)


def dungeon_atlas(export_dir=None, embed=False):
    """KayKit's shared 8x4 gradient sheets, embedded or referenced by relative image URIs.

    `export_dir` is the `res://` folder the GLB is exported to: the URIs are relative to it, as Godot resolves them, so
    they stay inside the game tree whatever checkout builds it.
    """
    if embed:
        return _cached_dungeon_atlas(None)
    folder = str(export_dir or "")
    if not folder.startswith("res://"):
        raise ValueError(f"export_dir must be the GLB's res:// folder, not {export_dir!r}")
    return _cached_dungeon_atlas(folder[len("res://"):].strip("/") or ".")


def _split_kinds(name, nodes, kinds):
    """`nodes` with every slot stripped of the kind it carries in its name, and, when `kinds` is given, each node's
    per-face `TEXCOORD_1` u (`{node: array}`): a slot's own kind, else `kinds[slot]`. Fails on a slot of neither."""
    from core import material_kinds
    stripped, face_kinds = [], None if kinds is None else {}
    for node, mesh_name, part in nodes:
        split = {slot: material_kinds.split(slot) for slot in {str(s) for s in part.slots}}
        if face_kinds is not None:
            resolved = {s: material_kinds.resolve(s, kinds) for s in split}
            missing = sorted({split[s][0] for s, kind in resolved.items() if kind is None})
            if missing:
                raise ValueError(f"{name}: no material kind for slots {missing}")
            carriers = {s: material_kinds.carrier(kind) for s, kind in resolved.items()}
            face_kinds[node] = np.array([carriers[str(s)] for s in part.slots], float).reshape(-1, 2)
        if any(kind is not None for _, kind in split.values()):
            part = part.recolored({s: slot for s, (slot, _) in split.items()})
        stripped.append((node, mesh_name, part))
    return stripped, face_kinds


def export_static(path, name, piece, colors=None, materials=None, crease=50.0, parts=None, height_range=None, extras=None,
                  shared_atlas=None, sampler=PALETTE_SAMPLER, kinds=None):
    """Export an item through the character surface model, without a skeleton or template geometry.

    `parts` adds further named nodes, `{node name: piece}`, sharing this file's palette and materials. They stay
    separate scene nodes so the game can show or hide them on their own, such as a fountain's liquid.
    Modular tiles pass a fixed `height_range` so neighbors shade alike; a piece's authored `uv_t`
    (positions on a slot's ramp, such as a source texture's own gradient) wins over computed shading.
    `extras` is data the game reads off the model, such as a wall piece's mount spans; it lands on the main mesh's
    glTF extras, which Godot imports as the mesh's `extras` metadata.
    When `shared_atlas` (`SharedAtlas`) is passed, UVs target that shared swatch sheet directly and no generated
    `surface_palette` image is written. `sampler` is the glTF texture sampler (`KAYKIT_SAMPLER` samples the shared
    sheet as KayKit's own props do). Glowing and painted slots shade flat mid-swatch unless their look sets `flat`
    false (a world prop's flames follow the height ramp like every other slot).
    A slot may carry its material kind in its name (`slot@kind`, `core.material_kinds`); the name is resolved without
    it. `kinds` (`{slot: kind}`, for slots that carry none) makes this an environment export: every face's kind is
    written as `TEXCOORD_1` (`u` the kind, `v` 1 where it stands in water), and a slot of no kind fails, naming the
    asset and slot. Without it no kind is written. Returns the slot names, one per palette column in order.
    """
    w = _Writer()
    nodes = [("Item", name, piece)] + [(node, node, part) for node, part in (parts or {}).items()]
    nodes, face_kinds = _split_kinds(name, nodes, kinds)
    used = sorted({str(s) for _, _, p in nodes for s in p.slots})
    palette, looks = resolve_palette(used, colors or {}, {**DEFAULT_MATERIALS, **(materials or {})})
    if shared_atlas is not None:
        resolved_swatches = {s: shared_atlas.resolve(s, palette.get(s), looks.get(s)) for s in used}
    else:
        atlas = mm.Atlas([palette[s] for s in used], pad=4, col_w=16, col_h=128, looks=looks, slot_names=used)
        indices = {s: i for i, s in enumerate(used)}
    slot_crease = {s: _crease_of(looks.get(s), crease) for s in used}
    # Surface groups follow physical shading, independent of the palette's color count, and are shared by every node.
    specs, slot_to_group = [], {}
    flat_slots = {s for s in used
                  if looks.get(s, {}).get("flat", bool(looks.get(s, {}).get("emissive")) or s in {"paint", "gem", "stitch", "rivet"})}
    if shared_atlas is not None:
        # One glTF texture per sheet in use, each sampled by its own materials.
        used_sheets = sorted({r[0] for r in resolved_swatches.values()})
        texture_of = {sheet: i for i, sheet in enumerate(used_sheets)}
    for s in dict.fromkeys(str(slot) for _, _, p in nodes for slot in p.slots):
        spec = looks.get(s, {})
        shading = {key: spec[key] for key in ("metallic", "roughness", "emissive", "alpha", "double_sided") if key in spec}
        if shared_atlas is not None:
            shading["texture"] = texture_of[resolved_swatches[s][0]]
        if shading not in specs:
            specs.append(shading)
        slot_to_group[s] = specs.index(shading)

    w.g["meshes"], w.g["nodes"] = [], []
    for node, mesh_name, part in nodes:
        tri = part.verts[part.faces]
        if part.normals is not None:
            normals = np.asarray(part.normals, float)
            if normals.shape != tri.shape or not np.isfinite(normals).all() or np.any(np.linalg.norm(normals, axis=2) < 1e-8):
                raise ValueError("Authored static corner normals must be finite, nonzero and match the triangles")
            normals = normals / np.linalg.norm(normals, axis=2, keepdims=True)
        else:
            normals = corner_normals(part.verts, part.faces, crease=crease, slots=part.slots, slot_crease=slot_crease)
        t = gradient_coordinates(tri, normals, height_range)
        if part.uv_t is not None:
            t = np.where(np.isfinite(part.uv_t), part.uv_t, t)
        if flat_slots:
            t[np.fromiter((str(s) in flat_slots for s in part.slots), dtype=bool, count=len(part.slots))] = 0.5
        if shared_atlas is not None:
            uv = shared_atlas.uv(part.slots, t, resolved_swatches)
        else:
            labels = np.repeat(np.array([indices[str(s)] for s in part.slots])[:, None], 3, axis=1)
            uv = atlas.gradient_uv(labels, t)
        attrs = {"POSITION": w.add(tri.reshape(-1, 3), "VEC3", 5126, 34962, bounds=True),
                 "NORMAL": w.add(normals.reshape(-1, 3), "VEC3", 5126, 34962),
                 "TEXCOORD_0": w.add(uv, "VEC2", 5126, 34962)}
        if face_kinds is not None:
            attrs["TEXCOORD_1"] = w.add(np.repeat(face_kinds[node], 3, axis=0), "VEC2", 5126, 34962)
        groups = np.fromiter((slot_to_group[str(s)] for s in part.slots), dtype=np.int64, count=len(part.slots))
        f = np.arange(len(tri) * 3).reshape(-1, 3)
        primitives = []
        for i in sorted(set(groups.tolist())):
            index = w.add(f[groups == i].ravel(), "SCALAR", 5125, 34963)
            primitives.append({"attributes": attrs, "indices": index, "material": i})
        w.g["meshes"].append({"name": mesh_name, "primitives": primitives, **({"extras": extras} if extras and node == "Item" else {})})
        w.g["nodes"].append({"name": node, "mesh": len(w.g["meshes"]) - 1})
    w.g["scenes"] = [{"nodes": list(range(len(w.g["nodes"])))}]
    if shared_atlas is not None:
        w.g["images"] = [shared_atlas.sheets[sheet].image_entry(w) for sheet in used_sheets]
    else:
        png = io.BytesIO()
        atlas.image.save(png, "PNG")
        w.g["images"] = [{"name": "surface_palette", "mimeType": "image/png", "bufferView": w._view(png.getvalue())}]
    w.g["samplers"] = [dict(sampler)]
    w.g["textures"] = [{"source": i, "sampler": 0} for i in range(len(w.g["images"]))]
    base = {"pbrMetallicRoughness": {"metallicFactor": 0, "roughnessFactor": MATTE_ROUGHNESS}}
    w.g["materials"] = [surface_material(base, f"{name}_{i}", spec) for i, spec in enumerate(specs)]
    w.save(path)
    return used


def export(path, name, pieces, colors, template="skeleton", scale=1.0, hat=None, cape=None, weapons=None,
           materials=None, crease=50.0, fixed_hinges=None, groups=None, skin=None, props=True, clips=True,
           shared_atlas=None):
    """
    Write the character `name` to `path` as a standard drop-in on the `template` GLB (a `TEMPLATES` key or a path).
    `pieces`: `{piece name: kit.Piece}` in the rest pose, skinned by their names (`Body`, `ArmLeft`...; anything else
    follows the nearest part of the mannequin); `hat` / `cape`: pieces placed rigidly in the template's hat and cape
    prop nodes; `weapons`: `{"handslot.r" | "handslot.l": (verts (n, 3, 3) triangles in the item's own frame,
    their colors (n, 3), their metallic and roughness (n, 2))}`; `colors`: slot -> RGB; `materials`: slot ->
    `dict(metallic, roughness)` or `dict(emissive=True)` over `MATERIALS`. Returns the bind-pose height of the
    character, unscaled. A piece may declare `bone` for an explicit rigid attachment (plate armor); otherwise
    weights are transferred from the mannequin. A rigid piece may also declare `hinge` (parent, follow,
    rotation share and mount pivot); its extra joint and baked clip channels are exported automatically.
    Unknown attachment bones fail validation. `fixed_hinges` (`{bone: hinge}`) installs hinge joints whether or not a
    piece uses them, so separately exported armor always finds its bones (a piece's hinge must then match).
    `groups` (`{piece name: node name}`) merges pieces into shared nodes after weighting, for fewer draw calls;
    unlisted pieces keep their own nodes. Wearable equipment the game moves onto a character exported apart is
    written with `skin` (the body pieces it is weighted from, so it bends with them), without the template's prop
    nodes (`props=False`) and without clips (`clips=False`); its joints and bind matrices stay the template's.
    """
    w = _Writer(TEMPLATES.get(template, template))
    g = w.g
    nodes = g["nodes"]
    index = {nd.get("name"): i for i, nd in enumerate(nodes)}
    gltf_skin = g["skins"][0]
    joint_of = {nodes[n]["name"]: j for j, n in enumerate(gltf_skin["joints"])}
    parent = {c: i for i, nd in enumerate(nodes) for c in nd.get("children", [])}
    rig = index["Rig"]
    worlds = _worlds(g)
    from core import hinges
    hinge_specs = hinges.specifications(pieces)
    for bone, spec in (fixed_hinges or {}).items():
        if bone in hinge_specs and not hinges.same(hinge_specs[bone], spec):
            raise ValueError(f"{bone}: a piece's hinge {hinge_specs[bone]} differs from the fixed hinge {spec}")
        hinge_specs[bone] = spec
    hinge_source = None
    if hinge_specs:
        from core.rig import Rig
        hinge_source = Rig(TEMPLATES.get(template,template))
        hinges.install(w,hinge_source,hinge_specs)
        joint_of = {nodes[n]["name"]:j for j,n in enumerate(gltf_skin["joints"])}

    # palette: every slot any piece, prop or weapon uses; a weapon's slots are its colors with their materials
    raw_colors, raw_looks = dict(colors or {}), {**MATERIALS, **(materials or {})}
    weapon_slots = {}
    for i, (bone, (_, rgb, mr)) in enumerate((weapons or {}).items()):
        weapon_slots[bone] = []
        for c, (m, r) in zip(np.asarray(rgb, np.uint8), np.asarray(mr, float)):
            key = f"weapon{i}:{tuple(int(v) for v in c)}:{m:.2f}:{r:.2f}"
            raw_colors[key], raw_looks[key] = tuple(int(v) for v in c), dict(metallic=float(m), roughness=float(r))
            weapon_slots[bone].append(key)
    used = sorted({str(s) for p in [*pieces.values(), hat, cape] if p is not None for s in p.slots} |
                  {k for k in raw_colors if k.startswith("weapon")})
    slot_colors, looks = resolve_palette(used, raw_colors, raw_looks)
    if shared_atlas is not None:
        resolved_swatches = {s: shared_atlas.resolve(s, slot_colors.get(s), looks.get(s)) for s in used}
        off_sheet = sorted(s for s, r in resolved_swatches.items() if r[0] != 0)
        if off_sheet:
            raise ValueError(f"Characters sample the dungeon sheet only; slots {off_sheet} resolve elsewhere")
    else:
        missing = [s for s in used if s not in slot_colors]
        if missing:
            raise ValueError(f"no color for slots {missing}")
        label = {s: i for i, s in enumerate(used)}
        atlas = mm.Atlas([slot_colors[s] for s in used], pad=4, col_w=16, col_h=128, looks=looks, slot_names=used)
    base = g["materials"][0]
    pbr = base.setdefault("pbrMetallicRoughness", {})
    pbr["roughnessFactor"] = matte_roughness(pbr.get("metallicFactor", 1), pbr.get("roughnessFactor", 1))
    material_specs = [None]  # 0: the template's material, made matte

    FLAT_SLOTS = {
        'paint', 'warpaint', 'scar', 'scars',
        'eye', 'iris', 'glint', 'pupil', 'bead', 'rings', 'makeup',
        'nostril', 'nostrils',
        'teeth', 'tooth',
        'rivet', 'rivets', 'buckle', 'buckles', 'stud', 'studs',
        'nail', 'gem', 'stitch',
    }

    def material(slot):
        spec = looks.get(str(slot))
        if shared_atlas is not None and spec is not None:
            pbr_spec = {k: spec[k] for k in ("metallic", "roughness", "emissive", "alpha", "double_sided") if k in spec}
            key = tuple(sorted(pbr_spec.items())) or None
        else:
            key = None if spec is None else tuple(sorted(spec.items()))
        if key not in material_specs:
            material_specs.append(key)
        return material_specs.index(key)

    def mesh(tri, slots, normals_from=None, bones=None, weights=None, uv_t=None):
        """A glTF mesh of triangles `tri` (n, 3, 3) with a slot per face; skinned when `bones` are given."""
        verts, faces = tri.reshape(-1, 3), np.arange(3 * len(tri)).reshape(-1, 3)
        if isinstance(normals_from, np.ndarray):
            N = normals_from.reshape(-1, 3)
        else:
            slot_crease = {s: _crease_of(looks.get(str(s)), crease) for s in used}
            N = corner_normals(*(normals_from or (verts, faces)), crease=crease, slots=slots, slot_crease=slot_crease).reshape(-1, 3)
        
        n_faces = len(tri)
        if n_faces == 0:
            uv = np.zeros((0, 2), float)
        else:
            t_val = gradient_coordinates(tri, N)

            # Check which slots are flat details
            is_flat = np.array([
                (str(s) in FLAT_SLOTS or
                 any(str(s).startswith(f"{p}_") or str(s).endswith(f"_{p}") for p in FLAT_SLOTS) or
                 looks.get(str(s), {}).get("emissive", False))
                for s in slots
            ], dtype=bool)

            t_val[is_flat] = 0.5

            if uv_t is not None:
                has_uv_t = np.isfinite(uv_t)
                if has_uv_t.any():
                    t_val = np.where(has_uv_t, uv_t, t_val)

            is_tusk = np.array([str(s) == "tusk" for s in slots], dtype=bool)
            if is_tusk.any():
                for sgn in [-1, 1]:
                    side_sel = is_tusk & ((tri[:, :, 0].mean(1) * sgn) > 0)
                    if side_sel.any():
                        y_side = tri[side_sel, :, 1]
                        y0, y1 = y_side.min(), y_side.max()
                        p_tusk = np.clip((y_side - y0) / max(y1 - y0, 1e-4), 0.0, 1.0)
                        t_val[side_sel] = np.clip(1.0 - p_tusk, 0.05, 0.95)

            is_lip = np.array([str(s) == "lip" for s in slots], dtype=bool)
            if is_lip.any():
                lip_tri = tri[is_lip]
                vx = lip_tri[:, :, 0]
                vy = lip_tri[:, :, 1]
                y_top = vy.max()
                y_bot = vy.min()
                y_span = max(y_top - y_bot, 1e-4)
                x_max = max(np.abs(vx).max(), 1e-4)
                y_c = y_top - 0.42 * y_span + 0.008 * (vx / x_max)**2 * (y_span / 0.04)
                dy = np.abs(vy - y_c)
                x_norm = np.clip(np.abs(vx) / x_max, 0.0, 1.0)
                h_local = np.maximum(0.55 * y_span * np.clip(1.0 - x_norm**2, 0.08, 1.0)**0.6, 1e-4)
                dist = np.clip(dy / h_local, 0.0, 1.0)
                dist_s = dist * dist * (3.0 - 2.0 * dist)
                t_val[is_lip] = np.clip(0.06 + 0.88 * dist_s, 0.05, 0.95)

            if shared_atlas is not None:
                uv = shared_atlas.uv(slots, t_val, resolved_swatches)
            else:
                label_indices = np.array([label[str(s)] for s in slots])
                lbl_expanded = np.repeat(label_indices[:, None], 3, axis=1)
                uv = atlas.gradient_uv(lbl_expanded, t_val)
        cols = [verts, N, uv]
        if bones is not None:
            J = np.vectorize(lambda b: joint_of.get(b, 0))(bones).astype(np.uint8)
            cols += [J, weights]
        rows = np.column_stack([np.round(c.astype(float), 6) for c in cols])
        uniq, inv = np.unique(rows, axis=0, return_inverse=True)
        attrs = {"POSITION": w.add(uniq[:, 0:3], "VEC3", 5126, 34962, bounds=True),
                 "NORMAL": w.add(uniq[:, 3:6], "VEC3", 5126, 34962),
                 "TEXCOORD_0": w.add(uniq[:, 6:8], "VEC2", 5126, 34962)}
        if bones is not None:
            attrs["JOINTS_0"] = w.add(uniq[:, 8:12], "VEC4", 5121, 34962)
            attrs["WEIGHTS_0"] = w.add(uniq[:, 12:16], "VEC4", 5126, 34962)
        faces_of = np.array([material(s) for s in slots])
        prims = []
        for mat in np.unique(faces_of):  # one primitive per material, all sharing the vertex data
            idx = w.add(inv.reshape(-1, 3)[faces_of == mat].ravel(), "SCALAR", 5125 if len(uniq) > 65535 else 5123,
                        34963)
            prims.append({"attributes": attrs, "indices": idx, "material": int(mat), "mode": 4})
        g["meshes"].append({"primitives": prims})
        return len(g["meshes"]) - 1

    g["meshes"] = []
    # The template's own character meshes go. Its prop nodes stay as attachment points, holding a speck of a mesh:
    # Godot only gives a prop node its named BoneAttachment3D when it has a mesh (the game strips them anyway).
    speck = None
    for i, nd in enumerate(nodes):
        if "skin" in nd:
            nodes[parent[i]]["children"].remove(i)
            nodes[i] = {"name": nd["name"] + "_unused"}
        elif "mesh" in nd and not props:
            del nd["mesh"]
        elif "mesh" in nd:
            if speck is None:
                speck = mesh(np.zeros((1, 3, 3)) + [[0.0, 0.0, 0.0], [1e-4, 0.0, 0.0], [0.0, 1e-4, 0.0]], [used[0]])
            nd["mesh"] = speck

    def into_node(node_i, piece):
        """`piece` (rest-pose world) as the mesh of a prop node, in that node's own frame."""
        M = np.linalg.inv(worlds[node_i])
        tri = piece.verts[piece.faces] @ M[:3, :3].T + M[:3, 3]
        norms_prop = None
        if getattr(piece, "normals", None) is not None:
            norms_prop = piece.normals @ M[:3, :3].T
        nodes[node_i]["mesh"] = mesh(tri, piece.slots, norms_prop if norms_prop is not None else (piece.verts @ M[:3, :3].T + M[:3, 3], piece.faces), uv_t=getattr(piece, "uv_t", None))

    pieces = dict(pieces)
    for kinds, piece in ((("_Hat", "_Helmet"), hat), (("_Cape",), cape)):
        if piece is not None:
            slot_node = next((i for i, nd in enumerate(nodes) if nd.get("name", "").endswith(kinds)
                              and i in parent and "children" not in nd), None)
            if slot_node is None:  # no such prop node on this template: worn like any other piece
                pieces[kinds[0][1:]] = piece
            else:
                into_node(slot_node, piece)
    if not template.startswith(tuple(HEROES)):  # a monster's props are its own, not the template skeleton's
        prefix = os.path.splitext(os.path.basename(TEMPLATES.get(template, template)))[0] + "_"
        for nd in nodes:
            if nd.get("name", "").startswith(prefix) and "mesh" in nd:
                nd["name"] = name + "_" + nd["name"][len(prefix):]

    own = body_skin(pieces if skin is None else skin)
    slot_crease = {s: _crease_of(looks.get(str(s)), crease) for s in used}
    merged = {}  # node name -> its weighted pieces' corners, merged after weighting
    for piece_name, piece in pieces.items():
        attachment = getattr(piece, "bone", None)
        if attachment is not None:
            if attachment not in joint_of:
                raise ValueError(f"{piece_name}: unknown attachment bone {attachment!r}")
            bones = np.full((len(piece.verts), 4), attachment, object)
            weights = np.zeros((len(piece.verts), 4))
            weights[:, 0] = 1.0
        else:
            bones, weights = transfer_weights(piece.verts, piece_name, faces=piece.faces, skin=own)
        corner = piece.faces.ravel()
        normals = piece.normals if getattr(piece, "normals", None) is not None else corner_normals(
            piece.verts, piece.faces, crease=crease, slots=piece.slots, slot_crease=slot_crease)
        uv_t = getattr(piece, "uv_t", None)
        merged.setdefault((groups or {}).get(piece_name, piece_name), []).append(
            (piece.verts[piece.faces], np.asarray(piece.slots), np.asarray(normals, float).reshape(-1, 3, 3),
             bones[corner], weights[corner], np.full((len(piece.faces), 3), np.nan) if uv_t is None else uv_t))
    for node_name, parts in merged.items():
        tri, slots, normals, bones, weights, uv_t = (np.concatenate(column) for column in zip(*parts))
        m = mesh(tri, slots, normals, bones, weights, uv_t=uv_t)
        nodes.append({"name": f"{name}_{node_name}", "mesh": m, "skin": 0})
        nodes[rig]["children"].insert(0, len(nodes) - 1)

    for bone, (tri, _, _) in (weapons or {}).items():
        side = "R" if bone.endswith(".r") else "L"
        nodes.append({"name": f"{name}_Weapon_{side}", "mesh": mesh(np.asarray(tri, float), weapon_slots[bone]),
                      "scale": [1.0 / scale] * 3, **WEAPON_SLOTS[bone]})
        nodes[index[bone]].setdefault("children", []).append(len(nodes) - 1)

    if abs(scale - 1.0) > 1e-6:
        nodes[rig]["scale"] = [float(scale)] * 3

    # skin and clips keep their template data
    if not hinge_specs:
        gltf_skin["inverseBindMatrices"] = w.copy(gltf_skin["inverseBindMatrices"])
    if not clips:
        g.pop("animations", None)
    for anim in g.get("animations", []):
        for s in anim["samplers"]:
            s["input"], s["output"] = w.copy(s["input"]), w.copy(s["output"])
    if hinge_specs and clips:
        hinges.bake(w,hinge_source,hinge_specs)

    if shared_atlas is not None:
        g["images"] = [shared_atlas.image_entry(w)]
    else:
        png = io.BytesIO()
        atlas.image.save(png, "PNG")
        g["images"] = [{"name": f"{name.lower()}_texture", "mimeType": "image/png", "bufferView": w._view(png.getvalue())}]
    g["textures"] = [{"sampler": 0, "source": 0}]
    g["materials"] = []
    for i, spec in enumerate(material_specs):
        mat = surface_material(base, f"{name.lower()}_material" + (f"_{i}" if i else ""), spec)
        g["materials"].append(mat)
    g["asset"] = dict(g.get("asset", {}), generator=GENERATOR)
    w.save(path)
    return float(max(p.verts[:, 1].max() for p in pieces.values()))


def _worlds(g):
    """Every node's rest world matrix."""
    from core.mesh import _node_worlds
    return _node_worlds(g)


def import_settings(glb, template="skeleton"):
    """
    Write `glb`'s Godot `.import` with the template's import parameters: the legacy glTF naming (props become bones
    with `BoneAttachment3D`s of their own names, as `CharacterClass.AttachmentNodeNames` expect) and the template's
    looping clips (glTF has no loop flag; the standard `.import`s set `Idle`, `Walking_B`... to loop). An existing
    file keeps its uid and paths; Godot fills them in on the first import otherwise.
    """
    src = TEMPLATES.get(template, template) + ".import"
    if not os.path.exists(src):
        raise ValueError(f"Missing Studio-local template import settings: {src}")
    text = open(src, encoding="utf-8").read() if os.path.exists(src) else ""
    if not text or "[params]" not in text:
        return []
    params = text[text.index("[params]"):]
    looping, clip, depth = [], None, 0
    sub = params[params.index("_subresources={"):params.index("\ngltf/")]
    for line in sub.splitlines()[1:]:
        s = line.strip()
        if s.endswith("{"):
            depth += 1
            if depth == 2:
                clip = s.split('"')[1]
        elif s.startswith("}"):
            depth -= 1
        elif s.startswith('"settings/loop_mode"') and not s.rstrip(",").endswith(" 0") and depth == 2:
            looping.append((clip, s.rstrip(",").split(":")[1].strip()))
    loops = ",\n".join(f'"{c}": {{\n"settings/loop_mode": {m}\n}}' for c, m in looping)
    params = params.replace(sub, '_subresources={\n"animations": {\n' + loops + "\n}\n}")
    target = glb + ".import"
    head = '[remap]\n\nimporter="scene"\nimporter_version=1\ntype="PackedScene"\n\n'
    if os.path.exists(target):
        old = open(target, encoding="utf-8").read()
        head = old[:old.index("[params]")]
    with open(target, "w", encoding="utf-8") as f:
        f.write(head + params)
    return [c for c, _ in looping]
