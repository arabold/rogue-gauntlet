"""Reviews and cuts takes filmed by the shot recorder (scenes/debug/recording/shot_recorder.tscn).

    video.py sheet <workdir> <take> [--every 0.5] [--cols 5] [--width 384]
        Tiles a take into a timestamped contact sheet, <workdir>/out/<take>.png, in shot time.
    video.py shots <cut.json>
        Prints the takes a cut uses, to record them: record_shots.sh <workdir> $(video.py shots <cut.json>)
    video.py cut <workdir> <cut.json> [--gif]
        Renders the cut frame by frame to <workdir>/<cut name>.mp4 (and a small preview GIF).

A take is <workdir>/out/<name>.avi plus the log record_shots.sh writes beside it. Every time counts from the take's
SHOT_START, so a cut stays valid when its takes are recorded again (they are deterministic).

A cut is {"clips": [...], "card": {...}}. A clip plays one take, or a grid of takes (six 3 by 2, four 2 by 2):
    {"shot", "in", "out", "speed": 1, "drift": [1, 1.03], "center": [.5, .5],
     "enter": "cut"|"zoom"|"flash"|"black", "exit": "cut"|"zoom"|"black", "shake": 0,
     "pulse": [big, small, seconds], "caption": "Title"}
    {"tiles": [[take, in], ...], "seconds", "exit", "caption"}
`drift` zooms slowly through the clip; `pulse` snaps in to `big` at each step the take's log records (a map flip)
and settles to `small`; `shake` is pixels of jolt fading over 0.3 s. The card plays a take on, blurred and darkened
(`"blurred": true` from its first frame), punches in the menu's title logo and fades up its `lines`.
"""
import argparse
import io
import json
import mmap
import re
import struct
import subprocess
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

REPO = Path(__file__).resolve().parents[4]
W, H, FPS = 1920, 1080, 60
ZOOM_IN_FRAMES, ZOOM_OUT_FRAMES, FLASH_FRAMES, BLACK_FRAMES = 8, 6, 7, 10
# The project theme's looks (scenes/ui/theme.tres): headers in Alegreya 800 and the accent gold, buttons in
# Alegreya 700 cream, captions in Alegreya Sans Bold.
SERIF = REPO / 'assets/fonts/alegreya/Alegreya-Variable.ttf'
SANS = REPO / 'assets/fonts/alegreya-sans/AlegreyaSans-Bold.ttf'
ACCENT, CREAM, CAPTION = (233, 192, 106), (247, 236, 210), (205, 187, 154)


def font(path, size, weight=None):
	face = ImageFont.truetype(str(path), size)
	if weight:
		face.set_variation_by_axes([weight])
	return face


class Take:
	"""Random access to the MJPEG frames of one Movie Maker AVI, counted from the take's SHOT_START."""

	def __init__(self, workdir, name):
		log = (Path(workdir) / 'out' / f'{name}.log').read_text()
		self.start = int(re.search(r'SHOT_START frame=(\d+)', log).group(1))
		# When each timeline step ran, in shot seconds: a clip's `pulse` punches in on these.
		self.steps = [(int(f) - self.start) / FPS for f in re.findall(r'SHOT_STEP t=\S+ frame=(\d+)', log)]
		self.file = open(Path(workdir) / 'out' / f'{name}.avi', 'rb')
		self.data = mmap.mmap(self.file.fileno(), 0, access=mmap.ACCESS_READ)
		self.chunks, i = [], self.data.find(b'movi') + 4
		while i + 8 <= len(self.data):
			tag, size = self.data[i:i + 4], struct.unpack('<I', self.data[i + 4:i + 8])[0]
			if tag == b'idx1':
				break
			if tag[2:] in (b'db', b'dc') and self.data[i + 8:i + 10] == b'\xff\xd8':
				self.chunks.append((i + 8, size))
			i += 8 + size + (size & 1)

	@property
	def seconds(self):
		return (len(self.chunks) - self.start) / FPS

	def at(self, seconds):
		"""The frame at a shot time; past the end the last frame holds."""
		index = min(self.start + round(seconds * FPS), len(self.chunks) - 1)
		offset, size = self.chunks[index]
		return Image.open(io.BytesIO(self.data[offset:offset + size])).convert('RGB')


def zoomed(image, zoom, center=(.5, .5), shift=(0, 0)):
	"""The image magnified about a centre (fractions of the frame), kept inside the frame."""
	if abs(zoom - 1) < 1e-4 and shift == (0, 0):
		return image
	half_w, half_h = W / (2 * zoom), H / (2 * zoom)
	cx = min(max(center[0] * W, half_w), W - half_w) + shift[0]
	cy = min(max(center[1] * H, half_h), H - half_h) + shift[1]
	return image.transform((W, H), Image.AFFINE, (1 / zoom, 0, cx - half_w, 0, 1 / zoom, cy - half_h), Image.BICUBIC)


def zoom_blurred(image, zoom, strength, center):
	"""A radial zoom blur: the average of the image over a spread of zooms."""
	if strength < 0.004:
		return zoomed(image, zoom, center)
	samples = 6
	total = np.zeros((H, W, 3), np.float32)
	for k in range(samples):
		total += np.asarray(zoomed(image, zoom * (1 + strength * k / (samples - 1)), center), np.float32)
	return Image.fromarray((total / samples).astype(np.uint8))


def mix(image, color, amount):
	return image if amount <= 0 else Image.blend(image, Image.new('RGB', (W, H), color), min(amount, 1))


def caption_layer(title):
	"""A title in the lower left, in the theme's header font and accent gold over a soft dark shadow."""
	header = font(SERIF, 66, 800)
	layer, shade = Image.new('RGBA', (W, H)), Image.new('RGBA', (W, H))
	ImageDraw.Draw(shade).text((96, H - 170), title, font=header, fill=(8, 5, 2, 230), stroke_width=7)
	ImageDraw.Draw(layer).text((96, H - 170), title, font=header, fill=ACCENT + (255,))
	shade = shade.filter(ImageFilter.GaussianBlur(8))
	shade.alpha_composite(layer)
	return shade


def with_caption(image, layer, n):
	"""Slides the caption in from the left over its first frames."""
	if layer is None:
		return image
	ease = 1 - (1 - min(n / 10, 1)) ** 3
	moved = layer.transform((W, H), Image.AFFINE, (1, 0, 60 * (1 - ease), 0, 1, 0), Image.BICUBIC)
	moved.putalpha(moved.getchannel('A').point(lambda a: a * ease))
	framed = image.convert('RGBA')
	framed.alpha_composite(moved)
	return framed.convert('RGB')


class Cutter:
	def __init__(self, workdir):
		self.workdir, self.takes = workdir, {}

	def take(self, name):
		if name not in self.takes:
			self.takes[name] = Take(self.workdir, name)
		return self.takes[name]

	def clip(self, clip):
		source = self.take(clip['shot'])
		speed, drift, center = clip.get('speed', 1), clip.get('drift', [1, 1.03]), clip.get('center', [.5, .5])
		count = round((clip['out'] - clip['in']) / speed * FPS)
		rng = np.random.default_rng(len(clip['shot']) + int(clip['in'] * 100))
		caption = caption_layer(clip['caption']) if 'caption' in clip else None
		for n in range(count):
			now = clip['in'] + n * speed / FPS
			image = source.at(now)
			zoom = drift[0] + (drift[1] - drift[0]) * n / max(count - 1, 1)
			blur = 0.0
			if 'pulse' in clip:
				big, small, settle_seconds = clip['pulse']
				began = [t for t in source.steps if t <= now + 1e-6]
				if began:
					since = (now - began[-1]) / speed
					settle = 1 - (1 - min(since / settle_seconds, 1)) ** 3
					zoom *= small + (big - small) * (1 - settle)
					blur = 0.12 * (1 - min(since / (2 / FPS), 1))
					jitter = np.random.default_rng(len(began)).uniform(-0.07, 0.07, 2)
					center = (0.5 + jitter[0], 0.5 + jitter[1])
			if clip.get('enter') == 'zoom' and n < ZOOM_IN_FRAMES:
				settle = 1 - (1 - n / ZOOM_IN_FRAMES) ** 3
				zoom *= 1 + 0.4 * (1 - settle)
				blur = 0.16 * (1 - settle)
			left = count - 1 - n
			if clip.get('exit') == 'zoom' and left < ZOOM_OUT_FRAMES:
				rush = (1 - left / ZOOM_OUT_FRAMES) ** 2
				zoom *= 1 + 0.5 * rush
				blur = max(blur, 0.2 * rush)
			shake = clip.get('shake', 0) * max(0, 1 - n / 18)
			if shake:
				image = zoomed(image, max(zoom, 1.03), center, tuple(rng.uniform(-shake, shake, 2)))
			else:
				image = zoom_blurred(image, zoom, blur, center)
			if clip.get('enter') == 'flash' and n < FLASH_FRAMES:
				image = mix(image, (255, 250, 235), 0.9 * (1 - n / FLASH_FRAMES))
			if clip.get('enter') == 'black' and n < BLACK_FRAMES:
				image = mix(image, (0, 0, 0), 1 - n / BLACK_FRAMES)
			if clip.get('exit') == 'black' and left < BLACK_FRAMES:
				image = mix(image, (0, 0, 0), 1 - left / BLACK_FRAMES)
			yield with_caption(image, caption, n)

	def grid(self, clip):
		"""Takes as tiles, six 3 by 2 or four 2 by 2, each the middle of its frame, punching in one after another."""
		cols = 3 if len(clip['tiles']) > 4 else 2
		rows, gap = -(-len(clip['tiles']) // cols), 8
		tile_w, tile_h = (W - gap * (cols + 1)) // cols, (H - gap * (rows + 1)) // rows
		# The middle of the frame in the tile's shape.
		crop_w, crop_h = min(W, round(H * tile_w / tile_h)), min(H, round(W * tile_h / tile_w))
		count = round(clip['seconds'] * FPS)
		caption = caption_layer(clip['caption']) if 'caption' in clip else None
		for n in range(count):
			canvas = Image.new('RGB', (W, H), (10, 7, 5))
			for k, (name, start) in enumerate(clip['tiles']):
				appear = n - k * 4
				if appear < 0:
					continue
				frame = self.take(name).at(start + n / FPS)
				frame = frame.crop(((W - crop_w) // 2, (H - crop_h) // 2, (W + crop_w) // 2, (H + crop_h) // 2))
				frame = frame.resize((tile_w, tile_h), Image.BICUBIC)
				if appear < 8:
					settle = 1 - (1 - appear / 8) ** 3
					zoom = 1 + 0.3 * (1 - settle)
					frame = frame.transform((tile_w, tile_h), Image.AFFINE, (1 / zoom, 0, tile_w / 2 * (1 - 1 / zoom), 0,
											1 / zoom, tile_h / 2 * (1 - 1 / zoom)), Image.BICUBIC)
					frame = Image.blend(frame, Image.new('RGB', frame.size, (255, 248, 230)), 0.6 * (1 - settle))
				canvas.paste(frame, (gap + (k % cols) * (tile_w + gap), gap + (k // cols) * (tile_h + gap)))
			left = count - 1 - n
			if clip.get('exit') == 'zoom' and left < ZOOM_OUT_FRAMES:
				rush = (1 - left / ZOOM_OUT_FRAMES) ** 2
				canvas = zoom_blurred(canvas, 1 + 0.5 * rush, 0.2 * rush, (.5, .5))
			yield with_caption(canvas, caption, n)

	def card(self, card):
		"""A take plays on, blurred and darkened, as the menu's title logo punches in and the lines fade up."""
		source = self.take(card['shot'])
		logo, words = card_layers(card['lines'])
		count = round(card['seconds'] * FPS)
		for n in range(count):
			t = n / FPS
			image = source.at(card['in'] + t)
			soften = 1 if card.get('blurred') else min(t / 0.5, 1)
			small = image.resize((W // 4, H // 4), Image.BILINEAR).filter(ImageFilter.GaussianBlur(5 * soften))
			image = Image.blend(image, small.resize((W, H), Image.BILINEAR), soften)
			image = mix(image, (8, 5, 3), 0.55 * soften).convert('RGBA')
			hit = 0.3
			if t >= hit:
				scale = 1 + 0.35 * (1 - min((t - hit) / 0.22, 1)) ** 3
				layer = zoomed(logo, scale).copy()
				layer.putalpha(layer.getchannel('A').point(lambda a: a * min((t - hit) / 0.1, 1)))
				image.alpha_composite(layer)
				if t - hit < 0.12:
					image = mix(image.convert('RGB'), (255, 248, 230), 0.5 * (1 - (t - hit) / 0.12)).convert('RGBA')
			if t >= 0.8:
				layer = words.copy()
				layer.putalpha(words.getchannel('A').point(lambda a: a * min((t - 0.8) / 0.4, 1)))
				image.alpha_composite(layer)
			image = image.convert('RGB')
			left = count - 1 - n
			if left < 36:
				image = mix(image, (0, 0, 0), 1 - left / 36)
			yield image


def card_layers(lines):
	"""The main menu's title logo, and the card's lines centred under it: the first in the button font, the rest in
	the caption font, each over a blurred shadow."""
	logo = Image.open(REPO / 'assets/ui-kit/title_logo.png').convert('RGBA')
	logo = logo.resize((1180, round(logo.height * 1180 / logo.width)), Image.LANCZOS)
	logo_layer = Image.new('RGBA', (W, H))
	logo_layer.alpha_composite(logo, ((W - logo.width) // 2 - 20, 190))
	text, shadow = Image.new('RGBA', (W, H)), Image.new('RGBA', (W, H))
	for k, words in enumerate(lines):
		face, fill, y = (font(SERIF, 50, 700), CREAM, 735) if k == 0 else (font(SANS, 36), CAPTION, 812 + (k - 1) * 56)
		ImageDraw.Draw(shadow).text((W // 2, y), words, font=face, fill=(10, 6, 3, 235), anchor='mt', stroke_width=6)
		ImageDraw.Draw(text).text((W // 2, y), words, font=face, fill=fill + (255,), anchor='mt')
	shadow = shadow.filter(ImageFilter.GaussianBlur(7))
	shadow.alpha_composite(text)
	return logo_layer, shadow


def cut(workdir, cut_path, gif):
	plan = json.loads(Path(cut_path).read_text())
	out = Path(workdir) / f'{Path(cut_path).stem}.mp4'
	cutter = Cutter(workdir)
	# Movie Maker's MJPEG is full range: convert to TV range and tag BT.709, or players show it washed out.
	encoder = subprocess.Popen(
		['ffmpeg', '-y', '-v', 'error', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', f'{W}x{H}', '-r', str(FPS), '-i', '-',
		 '-vf', 'scale=out_color_matrix=bt709:out_range=tv,format=yuv420p', '-c:v', 'libx264', '-preset', 'slow',
		 '-crf', '17', '-profile:v', 'high', '-color_range', 'tv', '-colorspace', 'bt709', '-color_primaries', 'bt709',
		 '-color_trc', 'bt709', '-movflags', '+faststart', str(out)], stdin=subprocess.PIPE)
	written = 0
	for clip in plan['clips']:
		for frame in (cutter.grid(clip) if 'tiles' in clip else cutter.clip(clip)):
			if written < 6:
				frame = mix(frame, (0, 0, 0), 1 - written / 6)
			encoder.stdin.write(frame.tobytes())
			written += 1
		print(f"{written / FPS:6.2f}s  {clip.get('shot', 'grid')} {clip.get('in', '')}-{clip.get('out', '')}", flush=True)
	for frame in cutter.card(plan['card']):
		encoder.stdin.write(frame.tobytes())
		written += 1
	encoder.stdin.close()
	if encoder.wait():
		sys.exit('ffmpeg failed')
	if gif:
		subprocess.run(['ffmpeg', '-y', '-v', 'error', '-i', str(out), '-vf',
						'fps=15,scale=560:-1:flags=lanczos,split[a][b];[a]palettegen=max_colors=160[p];[b][p]paletteuse=dither=bayer',
						str(out.with_suffix('.gif'))], check=True)
	print(f'{written / FPS:.2f}s -> {out}')


def sheet(workdir, name, every, cols, width):
	take = Take(workdir, name)
	picked = []
	for k in range(int(take.seconds / every) + 1):
		image = take.at(k * every)
		image = image.resize((width, round(image.height * width / image.width)))
		ImageDraw.Draw(image).text((6, 4), f'{k * every:.2f}s', fill=(255, 255, 0))
		picked.append(image)
	w, h = picked[0].size
	board = Image.new('RGB', (w * cols, h * -(-len(picked) // cols)))
	for j, image in enumerate(picked):
		board.paste(image, ((j % cols) * w, (j // cols) * h))
	out = Path(workdir) / 'out' / f'{name}.png'
	board.save(out)
	print(out)


def shots(cut_path):
	plan = json.loads(Path(cut_path).read_text())
	names = [c['shot'] for c in plan['clips'] if 'shot' in c]
	names += [name for c in plan['clips'] for name, _ in c.get('tiles', [])] + [plan['card']['shot']]
	print(' '.join(dict.fromkeys(names)))


if __name__ == '__main__':
	parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
	commands = parser.add_subparsers(dest='command', required=True)
	p = commands.add_parser('sheet')
	p.add_argument('workdir'), p.add_argument('take')
	p.add_argument('--every', type=float, default=0.5), p.add_argument('--cols', type=int, default=5)
	p.add_argument('--width', type=int, default=384)
	p = commands.add_parser('shots')
	p.add_argument('cut')
	p = commands.add_parser('cut')
	p.add_argument('workdir'), p.add_argument('cut'), p.add_argument('--gif', action='store_true')
	args = parser.parse_args()
	if args.command == 'sheet':
		sheet(args.workdir, args.take, args.every, args.cols, args.width)
	elif args.command == 'shots':
		shots(args.cut)
	else:
		cut(args.workdir, args.cut, args.gif)
