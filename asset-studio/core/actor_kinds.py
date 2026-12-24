"""What each face of a monster or item is made of, baked into its exported model for the game's actor surface shader.

Every creature recipe (`character.json`) names the material kind (`core.material_kinds`) of each palette slot under
`kinds`. `bake` is the last step of every creature export. It finds each face's slot from the palette column its UVs
point at and writes two vertex streams:

- `TEXCOORD_1` (Godot's UV2): `u` the kind over 255, as on environment meshes. `v` stays 0: a monster never stands in
  water for good.
- `TEXCOORD_2` (Godot's CUSTOM0): where the face lies on the unposed body, in metres, projected along its dominant axis.
  The grain is laid out by it, so it moves with the body instead of swimming through it as a world-anchored one would.

Slot names come from `reconstruction.json`'s palette or `surface.json`'s slots, in column order. Art with neither names
its columns in the recipe, `"palette_slots": {"skin": 0, "membrane": [25, 50]}`, one or an inclusive range. A material that draws a picture instead of
palette columns takes one kind, named by the material. An export fails, naming the asset, on a face whose slot has no
kind, so a repainted monster cannot lose its materials unnoticed. Items name theirs in one table (`items/item_kinds.py`).
"""

import io
import json
import struct
from pathlib import Path

import numpy as np

from core import export, material_kinds
from core.mesh import read_glb

# The Studio's palette atlases: columns of this pitch, sampled at their centers.
PITCH, CENTER = 20, 12


def slots(folder, recipe):
    """`{palette column: slot name}` of the character in `folder`."""
    if "palette_slots" in recipe:
        named = {name: columns if isinstance(columns, list) else [columns, columns]
                 for name, columns in recipe["palette_slots"].items()}
        return {column: name for name, (first, last) in named.items() for column in range(first, last + 1)}
    reconstruction, surface = Path(folder) / "reconstruction.json", Path(folder) / "surface.json"
    if reconstruction.is_file():
        names = json.loads(reconstruction.read_text())["palette"]
    elif surface.is_file():
        names = json.loads(surface.read_text())["slots"]
    else:
        names = ()
    return dict(enumerate(names))


def _width(g, binary, material):
    """Pixels across the material's base color texture, read from the PNG header."""
    texture = material.get("pbrMetallicRoughness", {}).get("baseColorTexture")
    if texture is None:
        return None
    image = g["images"][g["textures"][texture["index"]]["source"]]
    if "bufferView" not in image:
        return 0  # a shared texture beside the model, read by its grid (`grid`)
    view = g["bufferViews"][image["bufferView"]]
    start = view.get("byteOffset", 0)
    if binary[start:start + 4] != b"\x89PNG":
        raise ValueError(f"{material.get('name')}: expected a PNG palette")
    return int.from_bytes(binary[start + 16:start + 20], "big")


def _palette_column(uv, width):
    """The Studio palette column of each face centre."""
    return np.rint((uv[:, 0] * width - CENTER) / PITCH).astype(int)


def grid(across, down, names):
    """`(columns, cell_of)` for `bake` of a model on a texture of `across` by `down` cells, whose kinds are named by
    cell, `"column,row"`. Other entries of `names`, such as materials, are left alone."""
    def cell_of(uv, _width):
        column, row = (np.clip((uv[:, axis] * size).astype(int), 0, size - 1) for axis, size in ((0, across), (1, down)))
        return row * across + column

    cells = [name for name in names if "," in name]
    return {int(row) * across + int(column): name for name in cells for column, row in [name.split(",")]}, cell_of


def _face_kinds(name, material, width, uv, columns, kinds, cell_of):
    """The kind value of each face (`uv`: its corners) of one primitive."""
    if material.get("name") in kinds:
        return np.full(len(uv), material_kinds.carrier(kinds[material["name"]])[0])
    if width is None:
        raise ValueError(f"{name}: material {material.get('name')!r} has no palette; name its kind")
    cells = cell_of(uv.mean(1), width)
    values, missing = np.zeros(len(uv)), {}
    for cell in np.unique(cells).tolist():
        slot = columns.get(cell)
        if slot not in kinds:
            missing[slot or f"cell {cell}"] = int((cells == cell).sum())
            continue
        values[cells == cell] = material_kinds.carrier(kinds[slot])[0]
    if missing:
        raise ValueError(f"{name}: no material kind for slots {missing} of {material.get('name')!r}")
    return values


def _grain(position, tri):
    """Each corner's place on the unposed body, projected along its face's dominant axis; and that axis per face."""
    corners = position[tri]
    normal = np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0])
    axis = np.abs(normal).argmax(1)
    planes = np.array([[2, 1], [0, 2], [0, 1]])[axis]
    return np.take_along_axis(corners, np.repeat(planes[:, None], 3, 1), 2), axis


def _load(path):
    """A model's glTF header, binary and accessor reader: a GLB, or a `.gltf` with one `.bin` beside it."""
    path = Path(path)
    if path.suffix != ".gltf":
        return read_glb(str(path))
    header = path.read_bytes()
    uri = json.loads(header)["buffers"][0]["uri"]
    packed = io.BytesIO(struct.pack("<4sII", b"glTF", 2, 0) + struct.pack("<I4s", len(header), b"JSON") + header
                        + bytes(8) + (path.parent / uri).read_bytes())
    return read_glb(packed)


def _save(writer, path):
    path = Path(path)
    if path.suffix != ".gltf":
        writer.save(str(path))
        return
    buffer = writer.g["buffers"][0]
    buffer["byteLength"] = len(writer.bin)
    (path.parent / buffer["uri"]).write_bytes(writer.bin)
    path.write_text(json.dumps(writer.g, indent=2) + "\n")


def _metres(node):
    """The uniform scale a node puts on its children, from its `scale` or `matrix`."""
    if "matrix" in node:
        return float(np.linalg.norm(node["matrix"][:3]))
    return float(np.mean(node.get("scale", [1, 1, 1])))


def _same_faces(name, other):
    """The texture coordinates of each primitive's faces in the model `other`, which draws the same triangles as the
    one being baked; reading one that does not fails, naming `name`."""
    g, _, acc = _load(other)

    def read(mesh, primitive, corners):
        source = g["meshes"][mesh]["primitives"][primitive]
        tri = acc(source["indices"]).reshape(-1, 3).astype(int)
        if tri.shape[0] != len(corners) or not np.allclose(acc(source["attributes"]["POSITION"])[tri], corners, atol=1e-4):
            raise ValueError(f"{name}: its faces are not those of {Path(other).stem}, which it recolors")
        return acc(source["attributes"]["TEXCOORD_0"])[tri]

    return read


def bake(path, name, columns, kinds, cell_of=_palette_column, cells_from=None, extras=None):
    """Write the kind and grain streams into the model at `path`, in place. `columns` is `slots`, `kinds` maps slots
    (and picture materials) to kind names; `cell_of` finds the key into `columns` of face centres. A recolored copy
    reads its faces' cells from the model it recolors, `cells_from`. `extras` lands in the file's `asset.extras`.
    Vertices shared by faces of different kind or projection split."""
    for kind in kinds.values():
        material_kinds.check(kind)
    g, binary, acc = _load(path)
    if extras:
        g["asset"]["extras"] = extras
    recolored = _same_faces(name, cells_from) if cells_from else None
    writer = export._Writer()
    writer.g, writer.bin = g, bytearray(binary)
    # World metres per unit: the uniform scale a recipe or rig puts on the scene's root.
    roots = [g["nodes"][i] for i in g["scenes"][g.get("scene", 0)]["nodes"]]
    metres = max(_metres(node) for node in roots)
    for m, mesh in enumerate(g["meshes"]):
        for p, primitive in enumerate(mesh["primitives"]):
            attributes = primitive["attributes"]
            material = g["materials"][primitive["material"]]
            data = {key: acc(index) for key, index in attributes.items() if key not in ("TEXCOORD_1", "TEXCOORD_2")}
            tri = acc(primitive["indices"]).reshape(-1, 3).astype(int)
            # An untextured material is one color, so it has no coordinates to read.
            uv = recolored(m, p, data["POSITION"][tri]) if recolored else data.get("TEXCOORD_0", np.zeros((len(data["POSITION"]), 2)))[tri]
            values = _face_kinds(name, material, _width(g, binary, material), uv, columns, kinds, cell_of)
            grain, axis = _grain(data["POSITION"].astype(float) * metres, tri)
            corner = np.column_stack([tri.ravel(), np.repeat(axis, 3), np.repeat(np.rint(values * 255), 3)]).astype(int)
            _, first, inverse = np.unique(corner, axis=0, return_index=True, return_inverse=True)
            source = tri.ravel()[first]
            for key, array in data.items():
                old = g["accessors"][attributes[key]]
                new = attributes[key] = writer.add(array[source], old["type"], old["componentType"], 34962,
                                                   bounds=key == "POSITION")
                if old.get("normalized"):
                    g["accessors"][new]["normalized"] = True
            attributes.pop("TEXCOORD_1", None), attributes.pop("TEXCOORD_2", None)
            carrier = np.column_stack([np.repeat(values, 3)[first], np.zeros(len(first))])
            attributes["TEXCOORD_1"] = writer.add(carrier, "VEC2", 5126, 34962)
            attributes["TEXCOORD_2"] = writer.add(grain.reshape(-1, 2)[first], "VEC2", 5126, 34962)
            wide = 5125 if len(source) > 65535 else 5123
            primitive["indices"] = writer.add(inverse.ravel(), "SCALAR", wide, 34963)
    _drop_unused(writer)
    _save(writer, path)


def _drop_unused(writer):
    """Remove the accessors and buffer views nothing refers to any more."""
    g = writer.g
    owners = [(primitive["attributes"], key) for mesh in g["meshes"] for primitive in mesh["primitives"]
              for key in primitive["attributes"]]
    owners += [(primitive, "indices") for mesh in g["meshes"] for primitive in mesh["primitives"]]
    owners += [(skin, "inverseBindMatrices") for skin in g.get("skins", []) if "inverseBindMatrices" in skin]
    owners += [(sampler, key) for animation in g.get("animations", []) for sampler in animation["samplers"]
               for key in ("input", "output")]
    used = list(dict.fromkeys(owner[key] for owner, key in owners))
    moved = {old: new for new, old in enumerate(used)}
    for owner, key in owners:
        owner[key] = moved[owner[key]]
    accessors = [g["accessors"][i] for i in used]
    sparse = [part for a in accessors if "sparse" in a for part in (a["sparse"]["indices"], a["sparse"]["values"])]
    holders = [h for h in [*accessors, *sparse, *g.get("images", [])] if "bufferView" in h]
    views, binary = g["bufferViews"], bytes(writer.bin)
    g["accessors"], g["bufferViews"], writer.bin = accessors, [], bytearray()
    kept = {}
    for holder in holders:
        old = holder["bufferView"]
        if old not in kept:
            view = views[old]
            start = view.get("byteOffset", 0)
            kept[old] = writer._view(binary[start:start + view["byteLength"]])
            g["bufferViews"][-1] = {**view, "buffer": 0, "byteOffset": g["bufferViews"][-1]["byteOffset"]}
        holder["bufferView"] = kept[old]


def finish(path, name, folder, recipe):
    """`bake` for the character authored in `folder`; every creature export ends with it."""
    kinds = recipe.get("kinds")
    if not kinds:
        raise ValueError(f"{name}: name the material kind of each palette slot under `kinds`")
    bake(path, name, slots(folder, recipe), kinds)
