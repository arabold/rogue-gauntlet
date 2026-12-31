"""Prepares the hand-painted pieces of the menus (slots, frames, plaques, cards, the hero's niche and arch) for the UI kit.

The pieces were painted by Google's Gemini image model from captures of our own menu design, one at a time, with this
brief: "Redraw ONLY <the piece> as one clean, isolated, production-ready game UI asset, seen flat and front-on, in the
same hand-painted carved style. No text, no items, no characters, no shadow, no glow. Everything outside is
transparent." (asset-studio/core/ai.py, GeminiProvider.edit_image). Asking again paints something new, so unlike the
pieces of ui_kit.py the PNGs in assets/ui-kit/ are the source; this script only turns such originals into them: it
trims, dims and scales each to the size the menu shows it at (nine-slices keep their corners 1:1).

Icons, buttons and the hero's niche and arch are low poly like the game's models. Each was painted from its older, finer
self beside a picture of those models: "chunky toy-like shapes built from a few large flat facets with crisp straight
edges, each facet ONE flat matte color. No gradients, no texture, no engraved lines, no outline." Frames, dividers and the
header stay ornamental on purpose.

Every icon of the game comes from here too, so they stay one family: sheets of 4 x 4, painted from the four attribute
icons with "Paint sixteen NEW icons in exactly this style, material, color and lighting [...] Bold simple silhouettes
with few, thick details: each must be recognised at 24 pixels," then redrawn low poly, "at most eight facets". They are split, brought to one gold and given one dark
edge. An `icon_*` is gold; a `mark_*` is the same picture in pale grey, for what the game colors itself: elements
and conditions.

Run it on a folder of originals named as below:
    ./.venv/bin/python asset-studio/ui/painted_kit.py <originals> [out_dir]
"""
import argparse
from pathlib import Path

import numpy as np
from PIL import Image, ImageChops, ImageEnhance, ImageFilter

OUT = Path(__file__).resolve().parents[2] / 'assets' / 'ui-kit'

# original: (piece, width, height, brightness, saturation); without a height it follows from the width, and the other way
# around; the low-poly pieces give both.
PIECES = [
    ('slot', 'gear_slot', 160, None, 1, 1),
    ('slot_sel', 'gear_slot_selected', 180, None, 1, 1),
    ('panel', 'item_panel', 420, None, 1, 1),
    ('primary', 'plaque_primary', 391, 94, 1, 1),
    ('normal', 'plaque_normal', 315, 94, 1, 1),
    ('normal', 'plaque_disabled', 315, 94, .75, .3),
    ('primary', 'plaque_primary_large', 624, 150, 1, 1),
    ('normal', 'plaque_normal_large', 388, 116, 1, 1),
    ('quiet', 'plaque_quiet', 271, 78, 1, 1),
    ('oval', 'hero_niche', 560, 1028, .85, 1),
    ('arch', 'hero_arch', 1000, 1092, 1, 1),
    ('ribbon', 'curse_ribbon', None, 48, 1, 1),
    ('pennant', 'menu_pennant', 420, None, .62, 1),
    ('corner', 'menu_corner', 340, None, 1, 1),
    ('divider', 'scroll_divider', 960, None, 1, 1),
    ('meter', 'vitals_frame', None, 26, 1, 1),
    ('card', 'run_card', None, 236, .8, 1),
    ('card_sel', 'run_card_selected', None, 236, 1, 1),
    ('flag', 'title_pennant', 264, None, .85, 1),
]
# Pieces that take the focus get an outline of their own, as ui_kit.py draws them.
FOCUSED = ['plaque_primary', 'plaque_normal', 'plaque_primary_large', 'plaque_normal_large']
FOCUS_PAD = 12
FOCUS_TONE = (255, 232, 176)
ICON_SIZE, ICON_ART = 96, 86
GOLD_RAMP = [(0, (70, 42, 20)), (.35, (142, 98, 52)), (.7, (222, 184, 122)), (1, (255, 240, 204))]
# sheet: the name of each cell in reading order, None for a drawing not used.
ICON_SHEETS = {
    'icons_a': ['icon_damage', 'icon_armor', 'icon_mana', 'icon_healing', 'icon_crit', 'icon_movement', None, 'icon_slowness',
                None, 'icon_cast', 'icon_rage', 'icon_burst', 'icon_smoke', 'icon_charge', 'icon_dodge', 'icon_map'],
    'icons_b': ['icon_pouch', 'icon_menu', None, None, 'icon_key', None, 'icon_drink', 'icon_trade',
                None, None, 'icon_music', None, 'icon_voice', None, 'icon_eye', None],
    'icons_c': ['mark_fire', 'mark_frost', 'mark_shock', 'mark_earth', 'icon_blast', 'icon_piercing', None, 'icon_triple',
                None, None, 'icon_clarity', 'icon_enchant', 'icon_haste', 'icon_identify', 'icon_invisibility', 'icon_remove_curse'],
    'icons_d': [None, 'icon_teleport', 'icon_weakness', 'icon_protection', 'icon_mind_vision', None, 'icon_stone_skin', None,
                None, 'mark_ward', 'icon_unread', None, None, None, None, None],
    'icons_e': ['mark_skull', 'icon_summon', 'icon_chest', 'icon_door', 'icon_interface', 'icon_technique', 'icon_audio', 'icon_poison',
                'icon_lockpick', 'icon_confusion', 'icon_blindness', None, 'icon_book', 'icon_seeker', 'icon_bolt', 'icon_effects'],
}
ATTRIBUTES = ['attribute_strength', 'attribute_dexterity', 'attribute_vitality', 'attribute_intelligence']
# Upright drawings too slim for a square: laid across it, they get as large as the others.
SLANTED = ['icon_damage']
# Icons that conditions show as well, in a color of their own.
MARKED = ['healing', 'slowness', 'rage', 'invisibility', 'weakness', 'mind_vision', 'stone_skin', 'poison', 'confusion', 'blindness']


def adjust(image, brightness, saturation):
    """Dims or fades the paint and keeps the outline."""
    alpha = image.getchannel('A')
    painted = ImageEnhance.Brightness(image.convert('RGB')).enhance(brightness)
    painted = ImageEnhance.Color(painted).enhance(saturation).convert('RGBA')
    painted.putalpha(alpha)
    return painted


def resize(image, width=None, height=None):
    width = width or round(image.width * height / image.height)
    height = height or round(image.height * width / image.width)
    return image.resize((width, height), Image.LANCZOS)


def shorten(image, width, height):
    """A plaque at `height`, brought to `width` by its middle alone, so that its two ends keep their shape."""
    image = resize(image, height=height)
    end = min(width // 3, height)
    result = Image.new('RGBA', (width, height))
    middle = image.crop((end, 0, image.width - end, height)).resize((width - 2 * end, height), Image.LANCZOS)
    for x, part in ((0, image.crop((0, 0, end, height))), (end, middle), (width - end, image.crop((image.width - end, 0, image.width, height)))):
        result.paste(part, (x, 0))
    return result


def highlight(image):
    """The highlight of a focused piece: a fine bright line around its outline and a faint halo, FOCUS_PAD px larger."""
    alpha = Image.new('L', (image.width + 2 * FOCUS_PAD, image.height + 2 * FOCUS_PAD))
    alpha.paste(image.getchannel('A').point(lambda value: 255 if value > 127 else 0), (FOCUS_PAD, FOCUS_PAD))
    line = ImageChops.subtract(alpha.filter(ImageFilter.MaxFilter(5)), alpha).filter(ImageFilter.GaussianBlur(.6))
    halo = ImageChops.subtract(alpha.filter(ImageFilter.GaussianBlur(5)), alpha).point(lambda value: value * 3 // 5)
    outline = Image.new('RGBA', alpha.size, FOCUS_TONE + (0,))
    outline.putalpha(ImageChops.lighter(line, halo))
    return outline


def split(sheet, names, columns):
    """The named drawings of a sheet of equal cells, each trimmed."""
    cell = sheet.width // columns
    for index, name in enumerate(names):
        if name is None:
            continue
        x, y = index % columns * cell, index // columns * cell
        icon = sheet.crop((x, y, x + cell, y + cell))
        if name in SLANTED:
            icon = icon.rotate(-45, Image.BICUBIC, expand=True)
        yield name, icon.crop(icon.getchannel('A').point(lambda value: 255 if value > 40 else 0).getbbox())


def finish_icon(icon, pale):
    """Centres an icon on its square in the kit's one gold, or in `pale` grey to be tinted, on a thin dark edge that keeps
    it legible over the game and over an item."""
    side = max(icon.size)
    square = Image.new('RGBA', (side, side))
    square.paste(icon, ((side - icon.width) // 2, (side - icon.height) // 2))
    art = Image.new('RGBA', (ICON_SIZE, ICON_SIZE))
    art.paste(resize(square, ICON_ART), ((ICON_SIZE - ICON_ART) // 2,) * 2)
    alpha, light = art.getchannel('A'), art.convert('L')
    if pale:
        painted = light.point(lambda value: min(255, round(255 * (value / 225) ** .6))).convert('RGB')
    else:
        # Mostly one gold by brightness, so that wood and stone do not stand out; a rest of the paint keeps it alive.
        steps, tones = zip(*GOLD_RAMP)
        ramp = [round(np.interp(value / 235, steps, [tone[band] for tone in tones])) for band in range(3) for value in range(256)]
        painted = Image.blend(art.convert('RGB'), Image.merge('RGB', [light] * 3).point(ramp), .7)
    edge = alpha.filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.GaussianBlur(1.6)).point(lambda value: value * 7 // 10)
    result = Image.new('RGBA', art.size, (22, 12, 6, 0))
    result.putalpha(edge)
    painted.putalpha(alpha)
    return Image.alpha_composite(result, painted)


def trim(band):
    """The gold scrolls along the carved header band's lower edge, without the wood above them."""
    image = band.convert('RGBA')
    pixels = image.load()
    for y in range(image.height):
        for x in range(image.width):
            r, g, b, a = pixels[x, y]
            gold, dark = r > 185 and r - b > 75, r + g + b < 190
            if y < 78 or y < 92 and not (gold or dark):
                pixels[x, y] = (r, g, b, 0)
            elif r - b < 75 and not dark:
                # The wood between the scrolls, as brown as the plank they now hang on.
                pixels[x, y] = (int(r * .75), int(g * .68), int(b * .62), a)
    return image.crop((0, 80, image.width, image.height))


def save_icons(load, save):
    for name, icon in split(load('icons').convert('RGBA'), ATTRIBUTES, 2):
        save(name, finish_icon(icon, False))
    for sheet, names in ICON_SHEETS.items():
        for name, icon in split(load(sheet).convert('RGBA'), names, 4):
            kind, subject = name.split('_', 1)
            save(name, finish_icon(icon, kind == 'mark'))
            if subject in MARKED:
                save(f'mark_{subject}', finish_icon(icon, True))


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('originals', type=Path)
    parser.add_argument('out', type=Path, nargs='?', default=OUT)
    parser.add_argument('--icons', action='store_true', help='only the icons')
    args = parser.parse_args()

    def load(name):
        return Image.open(args.originals / f'{name}.png')

    def save(name, image):
        image.save(args.out / f'{name}.png', optimize=True)
        print(name, image.size)

    if args.icons:
        return save_icons(load, save)
    for original, piece, width, height, brightness, saturation in PIECES:
        fit = shorten if piece.startswith('plaque_') else resize
        image = fit(adjust(load(original).convert('RGBA'), brightness, saturation), width, height)
        save(piece, image)
        if piece in FOCUSED:
            save(piece + '_focus', highlight(image))
    save_icons(load, save)
    save('menu_trim', trim(Image.open(OUT / 'header_band.png')))
    # The two opaque pictures: the wall behind the menu, and the plank its tabs are carved into.
    save('menu_backdrop', ImageEnhance.Brightness(load('back').convert('RGB')).enhance(1.45).resize((1920, 1080), Image.LANCZOS))
    plank = load('band').convert('RGB').resize((1920, 823), Image.LANCZOS).crop((0, 330, 1920, 450))
    save('menu_plank', ImageEnhance.Brightness(plank).enhance(.8))


if __name__ == '__main__':
    main()
