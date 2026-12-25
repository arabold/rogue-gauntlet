"""Judge gear by its outline at the game camera, from the strips `godot/render_silhouettes.gd` writes.

At a 1080p game view the hero is about a hundred pixels tall, so an item is told apart by its outline before its color or
detail. For every item this reports `own`, the outline pixels it changes on the bare hero, and `apart`, the pixels that
separate it from the most similar other item; both are averaged over the eight facings and counted at game size.

    python asset-studio/silhouettes.py <strips folder> <sheet.png> [--facings 0,1,3,5] [--mark name,name]
"""

import argparse
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

FACINGS = 8
SCALE = 2  # render_silhouettes.gd's SCALE
BARE = 'bare'
TWIN_PIXELS = 15  # outlines closer than this read as the same item


def cells(path):
    """A strip's facings, still at render scale."""
    strip = Image.open(path).convert('RGBA')
    side = strip.height
    return [strip.crop((i*side, 0, (i+1)*side, side)) for i in range(FACINGS)]


def outline(cell):
    """The opaque pixels of a facing at game size."""
    side = cell.height // SCALE
    return np.asarray(cell.getchannel('A').resize((side, side), Image.BOX)) > 127


def measure(strips):
    """{name: [own, apart, nearest name, twins]} in game pixels; an item with another's outline is listed as its twin."""
    masks = {name: np.stack([outline(cell) for cell in facings]) for name, facings in strips.items()}
    gap = lambda a, b: (masks[a] ^ masks[b]).sum() / FACINGS
    items = [name for name in masks if name != BARE]
    result, kept = {}, []
    for name in items:
        twin = next((other for other in kept if gap(name, other) < TWIN_PIXELS), None)
        if twin:
            result[twin][3].append(name)
            continue
        kept.append(name)
        result[name] = [0, 0, '', []]
    for name in kept:
        apart, nearest = min(((gap(name, other), other) for other in kept if other != name), default=(0, ''))
        result[name][:3] = gap(name, BARE) if BARE in masks else 0, apart, nearest
    return result


def sheet(strips, scores, facings, marked, columns):
    """Each item as a black outline row over its colored row, cropped to the hero."""
    side = next(iter(strips.values()))[0].height
    boxes = np.array([strips[name][facing].getbbox() for name in scores for facing in facings])
    margin = max(0, min(*boxes[:, :2].min(0), *(side - boxes[:, 2:].max(0))) - 8)
    width = (side - 2*margin) * len(facings)
    height = side - 2*margin
    row = 2*height + 34
    names = sorted(scores, key=lambda name: (name not in marked, -scores[name][1]))
    rows = -(-len(names) // columns)
    canvas = Image.new('RGB', (columns*(width + 24), rows*row), (72, 74, 80))
    draw = ImageDraw.Draw(canvas)
    for index, name in enumerate(names):
        x, y = index % columns * (width + 24), index // columns * row
        own, apart, nearest, twins = scores[name]
        draw.text((x + 6, y + 4), f'{name}   own {own:.0f}   apart {apart:.0f} from {nearest}' + (f'   +{len(twins)} same' if twins else ''), font_size=20,
                  fill=(255, 190, 90) if name in marked else (235, 235, 235))
        for column, facing in enumerate(facings):
            cell = strips[name][facing].crop((margin, margin, side - margin, side - margin))
            at = (x + column*cell.width, y + 30)
            canvas.paste(Image.new('RGB', cell.size, (205, 205, 205)), at)
            canvas.paste((12, 12, 14), at, cell.getchannel('A').point(lambda a: 255 if a > 127 else 0))
            canvas.paste(cell, (at[0], at[1] + height), cell)
    return canvas


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('strips', type=Path)
    parser.add_argument('sheet', type=Path)
    parser.add_argument('--facings', default='0,1,3,5', help='facings drawn on the sheet; all eight are measured')
    parser.add_argument('--mark', default='', help='items listed first and highlighted')
    parser.add_argument('--columns', type=int, default=3)
    args = parser.parse_args()
    strips = {path.stem: cells(path) for path in sorted(args.strips.glob('*.png'))}
    scores = measure(strips)
    marked = set(filter(None, args.mark.split(',')))
    sheet(strips, scores, [int(f) for f in args.facings.split(',')], marked, args.columns).save(args.sheet)
    for name, (own, apart, nearest, twins) in sorted(scores.items(), key=lambda entry: -entry[1][1]):
        print(f'{"*" if name in marked else " "} {name:32} own {own:6.0f}  apart {apart:6.0f}  {nearest:26} {"= " + ", ".join(twins) if twins else ""}')


if __name__ == '__main__':
    main()
