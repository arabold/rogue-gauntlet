"""Export Studio pieces onto the dungeon pack's own texture and material, so props share the world's palette.

The pack's dungeon props are UV-mapped onto one 8x4 grid of vertical gradient swatches
(`assets/kaykit-dungeon-remastered/dungeon_texture.png`, byte-identical to the Studio's
`rigs/item_palette.png`) with a single plain material, matte as the project imports it (metallic 0, roughness 0.85). The
pack paints all its props with a handful of those swatches (`core.export.DUNGEON_SWATCHES`), and every Studio material slot
maps onto one of them (`SLOTS`), so props never invent a shade of their own. The shade inside a swatch is the characters' ramp
(`core.export.gradient_coordinates`: height, darker on faces turned down) over the v range measured on the pack's
tables, barrels, crates and beds, from about 0.1 at a model's top to 0.86 at its foot. Flames and glowing brews get an
emissive copy of the material, and polished metal (gold, silver, steel, copper) a reflective one.
"""

from core import material_kinds
from core.export import KAYKIT_SAMPLER, MATTE_ROUGHNESS, dungeon_atlas, export_static

# The stretch of a swatch's ramp a slot spans by default: KayKit's props run from about .1 at their top to .86 at their foot.
RAMP = (0.04, 0.94)
# Solid iron (bodies, bars, chains, cages, rails, wheels) is cast iron: the pack's dark stone swatch, which continues
# its iron swatch's ramp darker; frames take its darker half. Bands (hoops, straps, collars, hinge leaves, plates) keep
# the pack's own lighter iron as accents. Fasteners (bolts, rivets, hubs) take cast iron's light top, so they stand out
# by the ramp alone; pipe bolts take the dark foot of the pipes' own swatch, studs darker than the pipe they hold.
CAST_IRON = 'stone_dark'
# Polished metal gets a reflective copy of the material. Metal stops lighting its own color and shows its dim surroundings
# instead, so these slots sit on the light top of their swatches to stay as bright as the pack's matte props.
POLISHED = {'gold', 'trim', 'silver', 'steel', 'copper'}
POLISH = {'metallic': 0.4, 'roughness': 0.35}
# Studio material slot -> (pack swatch, what it is made of (`core.material_kinds`)[, ramp stretch]), the stretch where a
# slot needs its own part of the swatch's ramp. The kind is baked into props the game places. Swatches mean several
# materials (the dark wood swatch is wood, leather and soil), so the slot decides its kind, never its swatch.
SLOTS = {
    'wood': ('wood', 'wood'), 'wood_dark': ('wood_dark', 'wood'), 'bark': ('wood_dark', 'wood'),
    'wood_light': ('wood_light', 'wood'), 'endgrain': ('wood_light', 'wood'),
    'stone': ('stone', 'stone'), 'stone_dark': ('stone_dark', 'stone'), 'stone_light': ('stone_light', 'stone'),
    # Carved grooves, recesses, cracks and chips in light stone: the very same stone. Light and shadow draw them.
    'stone_cut': ('stone', 'stone'), 'marble_cut': ('stone', 'stone_polished'),
    'marble': ('stone', 'stone_polished'), 'marble_dark': ('stone_dark', 'stone_polished'),
    # Rock is the cave walls' slate: the stone swatch's dark stretch.
    'rock': ('stone', 'rock', (0.5, 0.95)), 'rock_dark': ('stone_dark', 'rock'),
    # The Cathedral's black stone and its pale ribs, on the stretches its gothic walls use (`tilesets/dungeon/wall_gothic.json`).
    'gothic_figure': ('stone', 'stone', (.45, .92)),
    'gothic': (CAST_IRON, 'stone', (.12, .6)), 'gothic_dark': (CAST_IRON, 'stone', (.5, .85)), 'gothic_rib': ('stone_light', 'stone', (.35, .8)),
    'iron': (CAST_IRON, 'iron_cast', (0.2, 0.96)), 'iron_dark': (CAST_IRON, 'iron_cast', (0.45, 0.96)),
    # The Anchor's chain and its like: the bands' iron on its darker half, so chains stand out from a black floor.
    'chain': ('stone', 'iron_band', (.22, .9)),
    'band': ('stone', 'iron_band'), 'bolt': (CAST_IRON, 'iron_cast', (0.0, 0.1)),
    'steel': ('silver', 'metal_polished', (0.0, 0.5)), 'pot': (CAST_IRON, 'iron_cast'), 'pot_inner': ('black', 'pitch'),
    'copper': ('wood_light', 'metal_polished', (0.0, 0.5)), 'gold': ('gold', 'gold', (0.05, 0.45)),
    'trim': ('gold', 'gold', (0.05, 0.45)), 'silver': ('silver', 'metal_polished', (0.0, 0.5)),
    'wax': ('cream', 'wax'), 'wick': ('wood_dark', 'cloth'), 'flame': ('gold', 'flame'), 'coal': ('black', 'pitch'),
    'cloth_red': ('red', 'cloth'), 'cloth_blue': ('blue', 'cloth'), 'cloth_green': ('green', 'cloth'),
    'linen': ('tan', 'cloth'), 'leather': ('wood_dark', 'leather'),
    'parchment': ('cream', 'paper'), 'parchment_dark': ('tan', 'paper'), 'ink': ('wood_dark', 'paper'),
    'straw': ('yellow', 'plant'), 'straw_dark': ('rust', 'plant'), 'hay': ('yellow', 'plant'),
    'soil': ('wood_dark', 'earth'), 'sand': ('tan', 'earth'), 'rope': ('tan', 'rope'),
    'bone': ('cream', 'bone'), 'socket': ('black', 'pitch'),
    # Spider eggs, a shade warmer than the silk they sit in, and what shows dark through or inside the silk.
    'egg': ('tan', 'bone', (0.0, .4)), 'egg_inner': ('wood_light', 'bone', (.1, .7)), 'egg_glow': ('gold', 'none', (.25, .6)), 'egg_ember': ('gold', 'none', (.5, .9)),
    # Spun silk: torn edges, and the felted skin that the pale threads of `items/spider_silk.py` are wound over.
    'silk': ('cream', 'cloth', (.25, .85)), 'silk_dark': ('cream', 'cloth', (.3, .7)),
    'web_inner': ('wood_dark', 'cloth', (.3, .95)), 'husk': ('wood_dark', 'chitin', (.35, .95)), 'tail': ('pink', 'skin', (0.0, .2)),
    # The great nests: eyes in a burrow, blind pups, sleeping bats and their droppings.
    'crag': ('stone', 'rock', (.0, .5)), 'burrow_eye': ('gold', 'none', (.3, .7)), 'pup': ('pink', 'skin', (0.0, .45)),
    'bat_skin': ('lavender', 'leather', (.68, .98)), 'bat_wing': ('wood_dark', 'leather', (0.0, .6)), 'bat_finger': ('wood', 'leather', (.5, .95)), 'bat_fur': (CAST_IRON, 'leather', (.1, .8)),
    'bat_eye': ('gold', 'none', (.1, .3)), 'guano': ('cream', 'earth', (.1, .75)),
    'clay': ('wood_light', 'ceramic'), 'clay_worn': ('wood_light', 'ceramic'), 'clay_dark': ('wood', 'ceramic'),
    'glaze': ('blue', 'ceramic'), 'glaze_light': ('tan', 'ceramic'),
    # A glowing brew keeps its own material in the game whatever its kind; none says so.
    'liquid': ('teal', 'none'), 'ocean': ('blue', 'paper'), 'land': ('tan', 'paper'),
    # Blood is drawn by the game's own surface; the swatch is a stand-in.
    'blood': ('red', 'none'),
    'crust': ('wood_light', 'food'), 'crumb': ('tan', 'food'), 'cheese': ('yellow', 'food'), 'rind': ('gold', 'food'),
    # The Cathedral's black roses.
    'thorn': (CAST_IRON, 'plant', (.6, .98)), 'thorn_leaf': (CAST_IRON, 'plant', (.35, .8)), 'rose': ('red', 'plant', (.5, .92)),
    'herb': ('green', 'plant'), 'lavender': ('lavender', 'plant'), 'leaf': ('green', 'plant'),
    # Moss on old stone: green's deep half. A stuffed crocodile's hide is its darkest stretch.
    'moss': ('green', 'plant', (.5, .94)), 'hide': ('green', 'leather', (.72, .98)),
    # Sewer fixtures: the slimy wall's drain pipe and slime.
    'pipe': ('wood_dark', 'iron_cast'), 'pipe_bolt': ('wood_dark', 'iron_cast', (0.78, 0.96)),
    'slime': ('green', 'slime'),
    # Mines: pyrite, crystals and the lantern's warm core.
    'ore_gold': ('gold', 'gold'), 'ore_crystal': ('crystal', 'crystal'), 'ore_crystal_blue': ('blue', 'crystal'),
    'amethyst': ('lavender', 'crystal'),
    'lantern_glow': ('gold', 'flame'),
}
EMISSIVE = {'flame', 'liquid', 'lantern_glow', 'egg_glow', 'egg_ember', 'burrow_eye', 'bat_eye'}
# What each slot is made of, the table a prop the game places hands `export`.
KINDS = {slot: spec[1] for slot, spec in SLOTS.items()}


def export(path, name, piece, crease=40.0, slot_crease=None, height_range=None, shared_atlas=None, kinds=None, parts=None):
    """Write `piece` as a GLB on the pack's texture: its one material, plus emissive and polished copies where needed.

    The ramp spans the piece's own height unless `height_range` fixes it, so parts exported apart (a pendulum's blade
    and the shaft it hangs from) shade as one. `kinds` (`KINDS`) bakes each face's material kind, for props the game
    places; creatures built from these slots, such as the gelatinous cube, export without. A slot may carry its own kind
    (`slot@kind`, `core.material_kinds`) where its swatch is borrowed from another material.
    """
    pieces = [piece, *(parts or {}).values()]
    slots = [material_kinds.split(s)[0] for p in pieces for s in p.slots]
    missing = sorted(set(slots) - set(SLOTS))
    if missing:
        raise ValueError(f'No dungeon swatch for slots {missing}')
    slot_crease = slot_crease or {}
    materials = {
        slot: {
            'swatch': SLOTS[slot][0],
            'range': SLOTS[slot][2] if len(SLOTS[slot]) > 2 else RAMP,
            **(POLISH if slot in POLISHED else {'metallic': 0.0, 'roughness': MATTE_ROUGHNESS}),
            'crease': float(slot_crease.get(slot, crease)),
            # Flames and glowing brews shade down the ramp like everything else rather than flat.
            **({'emissive': True, 'flat': False} if slot in EMISSIVE else {}),
        }
        for slot in set(slots)
    }
    atlas = shared_atlas if shared_atlas is not None else dungeon_atlas(embed=True)
    # Sampled like the pack's own props.
    return export_static(path, name, piece, materials=materials, crease=crease, height_range=height_range,
                         parts=parts, shared_atlas=atlas, sampler=KAYKIT_SAMPLER, kinds=kinds)
