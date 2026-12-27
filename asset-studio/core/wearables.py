"""Stage a Blender wearable and install its atlas-linked game exports."""

import argparse
import json
import os
from pathlib import Path
import struct

from core import blender
from items import item_kinds


ROOT = Path(__file__).resolve().parents[2]
ATLAS = ROOT / "assets/kaykit-dungeon-remastered/dungeon_texture.png"


def link_shared_atlas(source, destination, kinds=None):
    """Keep the Blender review files portable and share the atlas in the game exports, finished by material kind: the
    table's for the model, or the look's own `kinds` by cell."""
    glb = source.read_bytes()
    json_size, = struct.unpack_from("<I", glb, 12)
    document = json.loads(glb[20:20 + json_size])
    binary = glb[28 + json_size:]
    images = document["images"]
    if len(images) != 1 or images[0]["name"] != ATLAS.stem:
        raise ValueError(f"{source.name} must use the packed dungeon atlas as its only image")
    image_view = images[0]["bufferView"]
    document["images"] = [{"name": ATLAS.stem, "uri": Path(os.path.relpath(ATLAS, destination.parent)).as_posix()}]
    views = document["bufferViews"]
    new_binary = bytearray()
    views.pop(image_view)
    for accessor in document["accessors"]:
        if "bufferView" in accessor and accessor["bufferView"] > image_view:
            accessor["bufferView"] -= 1
    for view in views:
        new_binary += bytes(-len(new_binary) % 4)
        start = view.get("byteOffset", 0)
        view["byteOffset"] = len(new_binary)
        new_binary += binary[start:start + view["byteLength"]]
    new_binary += bytes(-len(new_binary) % 4)
    document["buffers"][0]["byteLength"] = len(new_binary)
    metadata = json.dumps(document, separators=(",", ":")).encode()
    metadata += b" " * (-len(metadata) % 4)
    chunks = struct.pack("<I4s", len(metadata), b"JSON") + metadata
    chunks += struct.pack("<I4s", len(new_binary), b"BIN\0") + new_binary
    destination.write_bytes(struct.pack("<4sII", b"glTF", 2, 12 + len(chunks)) + chunks)
    if kinds:
        item_kinds.finish_look(destination, kinds)
    else:
        item_kinds.finish_atlas(destination)


def main(source):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("workdir", type=Path, help="Staging directory")
    parser.add_argument("--install", action="store_true")
    options = parser.parse_args()
    work = options.workdir.resolve()
    folder = source.parent
    recipe = json.loads((folder / "wearable.json").read_text())
    targets = recipe["exports"]
    if options.install and recipe.get("studio_only"):
        parser.error(f"{folder.name} is not a game item; its parts dress others (costumes/looks.py)")
    blender.run({"output": str(work)}, work, script=folder / "source.py", source=folder / recipe["source"])
    if options.install:
        for name, relative in targets.items():
            link_shared_atlas(work / name, ROOT / relative)
    print(work)
