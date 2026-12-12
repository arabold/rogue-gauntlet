#!/usr/bin/env python3
"""Report the game's colors against its palette (docs/specs/color-scheme-plan.md).

Code reads its colors from the theme's GamePalette type, but shaders and VFX resources cannot, so their colors are
authored in place. This lists, from the project root:

- the palette: every GamePalette entry in scenes/ui/theme.tres;
- band breaks: saturated colors in an element's or status's files that fall outside that family's hue band;
- code colors: saturated color literals in gameplay C# outside GamePalette, which should read the palette instead.

It is a report to run at the end of each recoloring slice, not a test: it only mirrors data.
"""

import argparse
import colorsys
from pathlib import Path
import re

THEME = Path("scenes/ui/theme.tres")
NEUTRAL_SATURATION = 0.2
# Shadows this dark read as black whatever their hue.
SHADOW_VALUE = 0.2

# Hue bands in degrees (start, end; a start above the end wraps through red), with optional saturation limits.
FAMILIES = {
	"fire": {"hue": (350, 50)},
	"water": {"hue": (195, 218)},
	"air": {"hue": (165, 185)},
	# Earth is matte stone: never saturated, which is what keeps it apart from fire. Its molten heat (glowing bases,
	# cracks, the dust cloud's glow) may take fire's orange: earth spells lean toward lava.
	"earth": {"hue": (25, 42), "saturation": (0, 0.6), "also": [{"hue": (10, 40)}]},
	"arcane": {"hue": (250, 275)},
	"venom": {"hue": (75, 105)},
	"curse": {"hue": (280, 300)},
}

# Which files show which family, by path pattern from the project root.
FAMILY_FILES = {
	"fire": [r"^scenes/magic/(fire|fireball)/", r"^scenes/effects/world/burning/", r"^scenes/effects/lava/", r"staff_muzzle_burst_fire",
		r"item_aura/fire_aura", r"magic_missile(_impact)?_fire", r"crystals/crystal_fire", r"fletching_fire",
		r"clouds/fire_smoke"],
	"water": [r"^scenes/magic/water/", r"^scenes/effects/world/(chilled|frozen)/", r"staff_muzzle_burst_frost",
		r"item_aura/water_aura", r"magic_missile(_impact)?_water", r"crystals/crystal_ice", r"fletching_frost",
		r"clouds/frozen_mist"],
	"air": [r"^scenes/magic/air/", r"staff_muzzle_burst_air", r"item_aura/air_aura",
		r"magic_missile(_impact)?_air", r"crystals/crystal_air", r"fletching_shock", r"clouds/storm_mist"],
	"earth": [r"^scenes/magic/earth/", r"staff_muzzle_burst_earth",
		r"item_aura/earth_aura", r"magic_missile(_impact)?_earth", r"crystals/crystal_earth", r"clouds/earth_dust"],
	"arcane": [r"^scenes/magic/arcane/", r"^scenes/effects/world/(arcane|paralyzed|possessed|teleport)",
		r"^scenes/magic/missile/magic_missile(_impact)?\.tscn", r"toon_arcane_ramp", r"staff_muzzle_burst_arcane",
		r"item_aura/arcane_aura", r"crystals/crystal_arcane", r"fletching_seeker"],
	"venom": [r"^scenes/effects/world/goo_bound/", r"^scenes/enemies/gelatinous_cube/", r"surface_marks/slime",
		r"screen/shaders/poison"],
	"curse": [r"^scenes/effects/world/cursed_item/", r"screen/shaders/curse"],
}

RESOURCE_SUFFIXES = (".tscn", ".tres", ".gdshader", ".gdshaderinc")
NUMBER = r"\s*(-?[\d.]+(?:e-?\d+)?)f?\s*"
FLOAT_COLOR = re.compile(rf"(?:Color|new)\({NUMBER},{NUMBER},{NUMBER}(?:,{NUMBER})?\)")
HEX_COLOR = re.compile(r'(?:Color|new)\(\s*"#?([0-9a-fA-F]{6})([0-9a-fA-F]{2})?"\s*\)')
SHADER_VECTOR = re.compile(rf"vec[34]\({NUMBER},{NUMBER},{NUMBER}(?:,{NUMBER})?\)")
PACKED = re.compile(r"PackedColorArray\(([^)]*)\)")
PALETTE_ENTRY = re.compile(rf"^GamePalette/colors/(\w+) = Color\({NUMBER},{NUMBER},{NUMBER},{NUMBER}\)")


def describe(rgb):
	# An HDR color (a channel above 1) keeps its hue: scale it down rather than clip it.
	peak = max(1.0, *rgb)
	r, g, b = (min(1.0, max(0.0, c / peak)) for c in rgb)
	h, s, v = colorsys.rgb_to_hsv(r, g, b)
	return "#%02x%02x%02x" % (round(r * 255), round(g * 255), round(b * 255)), h * 360, s, v


def colors_in(line, path):
	"""Yields each RGB color written on one line of a resource, shader or C# file."""
	for match in PACKED.finditer(line):
		values = [float(x) for x in match.group(1).split(",") if x.strip()]
		for i in range(0, len(values) - 3, 4):
			yield values[i:i + 3]
	if "PackedColorArray" in line:
		return
	is_code = path.suffix == ".cs"
	if not is_code or "Color" in line:
		for match in FLOAT_COLOR.finditer(line):
			yield [float(match.group(i)) for i in (1, 2, 3)]
	for match in HEX_COLOR.finditer(line):
		yield [int(match.group(1)[i:i + 2], 16) / 255 for i in (0, 2, 4)]
	# A shader vector is a color when the line names one or writes ALBEDO or EMISSION; others are directions and sizes.
	if path.suffix in (".gdshader", ".gdshaderinc") and any(word in line.lower() for word in ("color", "albedo", "emission")):
		for match in SHADER_VECTOR.finditer(line):
			yield [float(match.group(i)) for i in (1, 2, 3)]


def in_band(family, hue, saturation):
	return any(fits(band, hue, saturation) for band in [FAMILIES[family], *FAMILIES[family].get("also", [])])


def fits(band, hue, saturation):
	start, end = band["hue"]
	hue_ok = start <= hue <= end if start <= end else hue >= start or hue <= end
	low, high = band.get("saturation", (0, 1))
	return hue_ok and low <= saturation <= high


def family_of(relative):
	for family, patterns in FAMILY_FILES.items():
		if any(re.search(pattern, relative) for pattern in patterns):
			return family
	return None


def palette(root):
	entries = []
	for line in (root / THEME).read_text().splitlines():
		match = PALETTE_ENTRY.match(line)
		if match:
			entries.append((match.group(1), [float(match.group(i)) for i in (2, 3, 4)], float(match.group(5))))
	return entries


def scan(root):
	breaks, code = [], []
	for path in sorted(root.joinpath("scenes").rglob("*")) + sorted(root.joinpath("scripts").rglob("*.cs")) \
			+ sorted(root.joinpath("common").rglob("*.cs")):
		relative = path.relative_to(root).as_posix()
		family = None
		if path.suffix == ".cs":
			# Debug tools draw their own gizmos; they are not gameplay feedback.
			if path.name == "GamePalette.cs" or relative.startswith("scenes/debug/"):
				continue
		elif path.suffix not in RESOURCE_SUFFIXES or not (family := family_of(relative)):
			continue
		for number, line in enumerate(path.read_text(errors="ignore").splitlines(), 1):
			for rgb in colors_in(line, path):
				hexed, hue, saturation, value = describe(rgb)
				if saturation < NEUTRAL_SATURATION or value < SHADOW_VALUE:
					continue
				where = f"{relative}:{number}"
				if path.suffix == ".cs":
					code.append((where, hexed, hue, saturation))
				elif not in_band(family, hue, saturation):
					breaks.append((family, where, hexed, hue, saturation, value))
	return breaks, code


def main():
	parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
	parser.add_argument("root", nargs="?", default=".", type=Path, help="project root (default: the current folder)")
	root = parser.parse_args().root

	entries = palette(root)
	print(f"Palette: {len(entries)} GamePalette entries in {THEME}")
	for name, rgb, alpha in entries:
		hexed, hue, saturation, value = describe(rgb)
		print(f"  {name:22s} {hexed}{'' if alpha >= 1 else f' a{alpha:.2f}'}  h{hue:3.0f} s{saturation:.2f} v{value:.2f}")

	breaks, code = scan(root)
	print(f"\nBand breaks: {len(breaks)} saturated colors outside their family's band")
	for family, where, hexed, hue, saturation, value in breaks:
		start, end = FAMILIES[family]["hue"]
		print(f"  {family:6s} {where}  {hexed} h{hue:3.0f} s{saturation:.2f} v{value:.2f}  (band {start}-{end})")

	print(f"\nCode colors: {len(code)} saturated literals in C# outside GamePalette")
	for where, hexed, hue, saturation in code:
		print(f"  {where}  {hexed} h{hue:3.0f} s{saturation:.2f}")


if __name__ == "__main__":
	main()