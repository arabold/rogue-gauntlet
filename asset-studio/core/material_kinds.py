"""What each face of an environment tile or prop is made of, baked into the GLB for the game's surface shader.

The game finishes a dungeon surface by its material kind: stone takes relief and damp, wood a grain, polished metal
its gloss (`scenes/levels/lighting/MaterialKind.cs`, `MaterialKindProfile`). `core.export.export_static` writes each
face's kind as a second UV set (glTF `TEXCOORD_1`, Godot's UV2): `u = kind / 255`, `v = 0`. Only environment exports
carry it; characters, monsters and items export without one.

A face's kind comes from its slot. Slots whose name does not settle it carry the kind in the name, `slot@kind`, which
survives every merge and union and is stripped before the slot's color and look are resolved: KayKit geometry reused
in Studio builds gets it where it is loaded (`prefabs/decor.py`, `tiles/kaykit.py`), since one atlas cell is wall stone
in a wall and iron in a keyring (`tagged`). Every other slot resolves through the table its exporter hands
`export_static`: world props' `items/world_surface.KINDS`, other props' `items/designs.MATERIAL_KINDS`, a tile recipe's
`materials` (`"kind"`) over `named`. An environment export fails, naming the asset and slot, when a slot resolves to
none.
"""

# Mirrors `MaterialKind` in scenes/levels/lighting/MaterialKind.cs, name for name (snake_case) and value for value; the
# values are baked into assets, so they are never renumbered. `tests/test_material_kinds.py` fails on any drift.
KINDS = {
    "none": 0, "stone": 1, "stone_polished": 2, "brick": 3, "earth": 4, "wood": 5, "iron_band": 6, "iron_cast": 7,
    "metal_polished": 8, "gold": 9, "cloth": 10, "leather": 11, "rope": 12, "bone": 13, "wax": 14, "paper": 15,
    "ceramic": 16, "crystal": 17, "plant": 18, "slime": 19, "pitch": 20, "flame": 21,
    "glass": 22, "food": 23, "stone_rough": 24, "rock": 25,
}
SEPARATOR = "@"
# Tile slot words that name their material, by the slot's first word (`stone_light`, `plank_warm`, `moss_dark`). A
# recipe's own `kind` wins: `floor_bricks` names its bricks `stone`.
NAMED = {
    "stone": "stone", "rock": "rock", "pebble": "rock", "ground": "earth", "plank": "wood", "timber": "wood",
    "wood": "wood", "iron": "iron_cast", "carpet": "cloth", "moss": "plant", "grass": "plant", "fern": "plant",
    "algae": "plant", "slime": "slime", "crystal": "crystal",
}


def check(kind):
    """`kind` when it is a known kind name; otherwise fails, listing them."""
    if kind not in KINDS:
        raise ValueError(f"Unknown material kind {kind!r}; expected one of {sorted(KINDS, key=KINDS.get)}")
    return kind


def tag(slot, kind):
    """`slot` carrying `kind` in its name: `kaykit_01@iron_band`."""
    return f"{split(slot)[0]}{SEPARATOR}{check(kind)}"


def tagged(piece, kinds, owner):
    """`piece` with each slot carrying its kind from `kinds` (`{slot: kind}`); fails, naming `owner`, on a slot of
    none."""
    slots = {str(s) for s in piece.slots}
    unknown = sorted(slots - set(kinds))
    if unknown:
        raise ValueError(f"{owner}: no material kind for slots {unknown}")
    return piece.recolored({slot: tag(slot, kinds[slot]) for slot in slots})


def split(slot):
    """`(slot name, kind or None)` of a slot that may carry its kind in its name."""
    name, _, kind = str(slot).partition(SEPARATOR)
    return name, kind or None


def named(slot):
    """The kind a tile slot's name says (`NAMED`, by its first word), or None."""
    return NAMED.get(slot) or NAMED.get(str(slot).split("_")[0])


def carrier(kind):
    """The `TEXCOORD_1` u a face of `kind` carries."""
    return KINDS[check(kind)] / 255.0
