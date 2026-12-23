"""Material kinds for the KayKit monsters: `studio.py kaykit` bakes them into the downloaded models in place.

KayKit's skeletons ship finished, so they have no recipe, rig or export here. `characters/kaykit.json` names each
model and the kind of every cell of its texture that it uses, and `actor_kinds` writes them as it does for the Studio's
own monsters. Only vertex data changes: skins, clips, node names and textures stay KayKit's. Run it again after
replacing a model with a new download; baking a baked model changes nothing.

The glowing eyes take kind `none`: they are a white metal whose color is all emission, and any non-metal kind would
light them white.
"""

import json
from pathlib import Path

import numpy as np

from core import actor_kinds

STUDIO = Path(__file__).resolve().parents[1]
TABLE = STUDIO / "characters/kaykit.json"


def packs():
    """`(model path, columns, kinds, cell_of)` for every model in the table, ready for `actor_kinds.bake`."""
    for pack in json.loads(TABLE.read_text()):
        across, down = pack["grid"]

        def cell_of(uv, _width, across=across, down=down):
            column, row = (np.clip((uv[:, axis] * size).astype(int), 0, size - 1) for axis, size in ((0, across), (1, down)))
            return row * across + column

        columns = {int(row) * across + int(column): f"{column},{row}"
                   for column, row in (cell.split(",") for cell in pack["cells"])}
        for model in pack["models"]:
            yield STUDIO.parent / pack["folder"] / model, columns, {**pack["cells"], **pack["materials"]}, cell_of


def main():
    for path, columns, kinds, cell_of in packs():
        actor_kinds.bake(path, path.stem, columns, kinds, cell_of)
        print(f"baked {path.relative_to(STUDIO.parent)}")
