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

Every icon of the game comes from here too, so they stay one family: sheets of 4 x 4, redrawn together in four flat tones
(ICON_TONES): "exactly FOUR flat colors and nothing else: a highlight, a light mid tone, a dark mid tone and a deep shadow.
Every facet is filled with one of those colors. Light falls from the upper left: faces toward it take the highlight, every
hole or opening the deep shadow. Neighbouring parts must differ in tone so that each part reads by contrast alone. Merge or
drop any detail too small to need its own tone: chunky low poly shapes made of few large flat facets, each icon
recognisable at 24 pixels." The model still strays from the four, so this script snaps every pixel to the nearest and gives
each icon one dark edge. An `icon_*` is gold; a `mark_*` is the same picture in pale grey, for what the game colors itself:
elements and conditions.

Run it on a folder of originals named as below:
    ./.venv/bin/python asset-studio/ui/painted_kit.py <originals> [out_dir]
"""
import argparse
from pathlib import Path

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageEnhance, ImageFilter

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
# The quiet plaque in other colors, from its shade to its light: the plain buttons, without points at their sides.
RECOLORED = {
    'plaque_plain': [(52, 29, 18), (88, 53, 35), (146, 96, 66)],
    'plaque_plain_gold': [(150, 78, 22), (224, 154, 52), (255, 212, 108)],
}
FOCUS_PAD = 12
FOCUS_TONE = (255, 232, 176)
ICON_SIZE, ICON_ART = 96, 86
# The icons' only tones, from highlight to deep shadow: as they are painted, and in grey for what the game tints.
ICON_TONES = [(255, 239, 196), (227, 181, 103), (168, 112, 47), (87, 48, 15)]
MARK_TONES = [(255,) * 3, (214,) * 3, (150,) * 3, (84,) * 3]
# sheet: the name of each cell in reading order, None for an empty one.
ICON_SHEETS = {
    'icons_a': ['attribute_dexterity', 'attribute_intelligence', 'attribute_strength', 'attribute_vitality',
                'icon_armor', 'icon_audio', 'icon_blast', None,
                'icon_bolt', 'icon_book', 'icon_burst', 'icon_cast',
                'icon_charge', 'icon_chest', 'icon_clarity', 'icon_confusion'],
    'icons_b': ['icon_crit', 'icon_damage', 'icon_dodge', 'icon_door',
                'icon_drink', 'icon_effects', 'icon_enchant', 'icon_eye',
                'icon_haste', 'icon_healing', 'icon_identify', 'icon_interface',
                'icon_invisibility', 'icon_key', 'icon_lockpick', 'icon_mana'],
    'icons_c': ['icon_map', 'icon_menu', 'icon_mind_vision', 'icon_movement',
                'icon_music', 'icon_piercing', 'icon_poison', 'icon_pouch',
                'icon_protection', 'icon_rage', 'icon_remove_curse', 'icon_seeker',
                'icon_slowness', 'icon_smoke', 'icon_stone_skin', 'icon_summon'],
    'icons_d': ['icon_technique', 'icon_teleport', 'icon_trade', 'icon_triple',
                'icon_unread', 'icon_voice', 'icon_weakness', 'mark_earth',
                'mark_fire', 'mark_frost', 'mark_shock', 'mark_skull',
                'mark_ward', None, None, None],
}
# Icons that conditions show as well, in a color of their own.
MARKED = ['healing', 'slowness', 'rage', 'invisibility', 'weakness', 'mind_vision', 'stone_skin', 'poison', 'confusion']
# Icons drawn as another one struck through: what the hero has lost.
STRUCK = {'icon_map': 'icon_forgetfulness'}


def adjust(image, brightness, saturation):
    """Dims or fades the paint and keeps the outline."""
    alpha = image.getchannel('A')
    painted = ImageEnhance.Brightness(image.convert('RGB')).enhance(brightness)
    painted = ImageEnhance.Color(painted).enhance(saturation).convert('RGBA')
    painted.putalpha(alpha)
    return painted


def recolor(image, tones):
    """The piece in `tones`: its darkest paint, its plain face and its brightest."""
    light = np.asarray(image.convert('L')).astype(float)
    shown = np.asarray(image.getchannel('A')) > 127
    marks = np.percentile(light[shown], [2, 50, 98])
    paint = np.stack([np.interp(light, marks, [tone[band] for tone in tones]) for band in range(3)], -1)
    result = Image.fromarray(paint.round().astype('uint8')).convert('RGBA')
    # The quiet piece lets the wall through; a button to press does not.
    result.putalpha(Image.fromarray((np.asarray(image.getchannel('A')) / np.asarray(image.getchannel('A')).max() * 255).astype('uint8')))
    return result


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
    """The named drawings of a sheet of equal cells, each trimmed and with a hard outline."""
    cell = sheet.width // columns
    for index, name in enumerate(names):
        if name is None:
            continue
        x, y = index % columns * cell, index // columns * cell
        icon = sheet.crop((x, y, x + cell, y + cell))
        icon.putalpha(icon.getchannel('A').point(lambda value: 255 if value > 127 else 0))
        yield name, icon.crop(icon.getchannel('A').getbbox())


def finish_icon(icon, tones):
    """Snaps an icon to ICON_TONES, shown in `tones`, and centres it on its square on a thin dark edge that keeps it legible
    over the game and over an item."""
    paint = np.asarray(icon.convert('RGB')).astype(int)
    nearest = ((paint[:, :, None] - np.array(ICON_TONES)) ** 2).sum(-1).argmin(-1).astype('uint8')
    # Specks and the blends between two facets go to the tone around them.
    nearest = np.asarray(Image.fromarray(nearest).filter(ImageFilter.ModeFilter(9)))
    flat = Image.fromarray(np.array(tones, 'uint8')[nearest]).convert('RGBA')
    flat.putalpha(icon.getchannel('A'))
    side = max(icon.size)
    square = Image.new('RGBA', (side, side))
    square.paste(flat, ((side - icon.width) // 2, (side - icon.height) // 2))
    art = Image.new('RGBA', (ICON_SIZE, ICON_SIZE))
    # Premultiplied, so that the clear pixels' black does not darken the outline.
    small = square.convert('RGBa').resize((ICON_ART, ICON_ART), Image.LANCZOS).convert('RGBA')
    art.paste(small, ((ICON_SIZE - ICON_ART) // 2,) * 2)
    edge = art.getchannel('A').filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.GaussianBlur(1.6))
    result = Image.new('RGBA', art.size, (22, 12, 6, 0))
    result.putalpha(edge.point(lambda value: value * 7 // 10))
    return Image.alpha_composite(result, art)


def strike(icon, tones):
    """A finished icon with a bar across it in its own tones."""
    scale = 8
    size = ICON_SIZE * scale
    layers = []
    for width in (17, 9):
        bar = Image.new('L', (size, size))
        ImageDraw.Draw(bar).line([(x * scale, y * scale) for x, y in ((14, 82), (82, 14))], fill=255, width=width * scale)
        layers.append(bar.resize((ICON_SIZE, ICON_SIZE), Image.LANCZOS))
    result = icon.copy()
    # Cut a gap around the bar, so it stands clear of the drawing.
    result.putalpha(ImageChops.subtract(icon.getchannel('A'), layers[0]))
    result = Image.alpha_composite(Image.merge('RGBA', [Image.new('L', icon.size, c) for c in (22, 12, 6)] + [layers[0].point(lambda value: value * 7 // 10)]), result)
    result.paste(tones[0], (0, 0), layers[1])
    return result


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
    for sheet, names in ICON_SHEETS.items():
        for name, icon in split(load(sheet).convert('RGBA'), names, 4):
            kind, subject = name.split('_', 1)
            save(name, finish_icon(icon, MARK_TONES if kind == 'mark' else ICON_TONES))
            if subject in MARKED:
                save(f'mark_{subject}', finish_icon(icon, MARK_TONES))
            if name in STRUCK:
                lost = STRUCK[name].split('_', 1)[1]
                save(f'icon_{lost}', strike(finish_icon(icon, ICON_TONES), ICON_TONES))
                save(f'mark_{lost}', strike(finish_icon(icon, MARK_TONES), MARK_TONES))


def save_plain(quiet, save):
    """The quiet plaque in the plain buttons' colors, and the outline of a focused one."""
    for piece, tones in RECOLORED.items():
        save(piece, recolor(quiet, tones))
    save('plaque_plain_focus', highlight(quiet))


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
    save_plain(Image.open(args.out / 'plaque_quiet.png').convert('RGBA'), save)
    save_icons(load, save)
    save('menu_trim', trim(Image.open(OUT / 'header_band.png')))
    # The two opaque pictures: the wall behind the menu, and the plank its tabs are carved into.
    save('menu_backdrop', ImageEnhance.Brightness(load('back').convert('RGB')).enhance(1.45).resize((1920, 1080), Image.LANCZOS))
    plank = load('band').convert('RGB').resize((1920, 823), Image.LANCZOS).crop((0, 330, 1920, 450))
    save('menu_plank', ImageEnhance.Brightness(plank).enhance(.8))


if __name__ == '__main__':
    main()
