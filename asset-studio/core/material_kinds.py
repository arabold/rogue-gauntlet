"""What each face of an environment tile or prop is made of, baked into the GLB for the game's surface shader.

The game finishes a dungeon surface by its material kind: stone takes relief and damp, wood a grain, polished metal
its gloss (`scenes/levels/lighting/MaterialKind.cs`, `MaterialKindProfile`). `core.export.export_static` writes each
face's kind as a second UV set (glTF `TEXCOORD_1`, Godot's UV2): `u = kind / 255`, and `v` 1 on a face that stands in
water, 0 elsewhere. Monsters and items carry it too, with the coordinates of their grain (`core/actor_kinds.py`,
`items/item_kinds.py`); bare heroes export without one.

Standing in water is not a material: dressed stone, rock, earth and moss can all stand in it. A kind name carries it
as a flag, `stone+wet`, wherever a kind name is valid (a tile recipe's `kind`, the slot tables, `slot@kind`), and the
game keeps such faces damp in any realm (`dungeon_surface.gdshader`'s `standing_*`). A slot whose kind comes from its
exporter's table carries the flag alone, `slot@+wet` (`standing`), so a builder can mark the faces in water whatever
they are made of.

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
    "glass": 22, "food": 23, "stone_rough": 24, "rock": 25, "skin": 26, "fur": 27, "scale": 28, "chitin": 29, "eye": 30,
    "iridescent": 31,
}
SEPARATOR = "@"
# The flag a kind name carries when its faces stand in water: `stone+wet`.
WET = "+wet"
# Tile slot words that name their material, by the slot's first word (`stone_light`, `plank_warm`, `moss_dark`). A
# recipe's own `kind` wins: `floor_bricks` names its bricks `stone`.
NAMED = {
    "stone": "stone", "rock": "rock", "pebble": "rock", "ground": "earth", "plank": "wood", "timber": "wood",
    "wood": "wood", "iron": "iron_cast", "carpet": "cloth", "moss": "plant", "grass": "plant", "fern": "plant",
    "algae": "plant", "slime": "slime", "crystal": "crystal",
}


def parse(kind):
    """`(kind name or None, wet)` of a kind that may carry the standing-in-water flag: `stone+wet` is
    `("stone", True)`, a bare `+wet` `(None, True)`."""
    name, wet = (kind[:-len(WET)], True) if str(kind).endswith(WET) else (kind, False)
    return name or None, wet


def check(kind):
    """`kind` when it is a known kind name, with or without the flag; otherwise fails, listing them."""
    if parse(kind)[0] not in KINDS:
        raise ValueError(f"Unknown material kind {kind!r}; expected one of {sorted(KINDS, key=KINDS.get)}, each "
                         f"optionally with {WET}")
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


def standing(piece, where=None):
    """A copy of `piece` whose faces (`where`, a per-face mask, or all) stand in water: each keeps its kind, or the
    one its exporter's table gives it, and gains the flag."""
    import copy
    import numpy as np
    slots = np.array(piece.slots, object)
    faces = np.ones(len(slots), bool) if where is None else np.asarray(where, bool)
    wet = {}
    for slot in {str(s) for s in slots[faces]}:
        name, kind = split(slot)
        wet[slot] = f"{name}{SEPARATOR}{parse(kind)[0] or ''}{WET}"
    marked = copy.copy(piece)
    marked.slots = np.array([wet[str(s)] if f else s for s, f in zip(slots, faces)], object)
    return marked


def resolve(slot, kinds):
    """The kind a face of `slot` is finished by: its own, else `kinds[slot name]`, with the flag either carries; None
    when neither names a kind."""
    name, own = split(slot)
    kind, wet = parse(own) if own else (None, False)
    table, table_wet = parse(kinds[name]) if kinds.get(name) else (None, False)
    kind = kind or table
    return None if kind is None else f"{kind}{WET if wet or table_wet else ''}"


def split(slot):
    """`(slot name, kind or None)` of a slot that may carry its kind in its name."""
    name, _, kind = str(slot).partition(SEPARATOR)
    return name, kind or None


def named(slot):
    """The kind a tile slot's name says (`NAMED`, by its first word), or None."""
    return NAMED.get(slot) or NAMED.get(str(slot).split("_")[0])


def carrier(kind):
    """The `TEXCOORD_1` `(u, v)` a face of `kind` carries: the kind's value over 255, and 1 when it stands in water."""
    name, wet = parse(check(kind))
    return KINDS[name] / 255.0, 1.0 if wet else 0.0
