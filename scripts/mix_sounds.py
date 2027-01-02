#!/usr/bin/env python3
"""Builds the sound effects that need more than one recording: assets/mixed-sounds/<name>_<take>.wav.

Each recipe layers recordings from the packs under assets/ with air and crackle made from noise (docs/audio-system.md). A layer picks take N from its list for
the mix's take N, so the mixes vary as their sources do. Run it after changing a recipe, then import the project:

  .venv/bin/python scripts/mix_sounds.py [name...]

The soundtracks of the stories (STORY) are longer: one stereo take each, assets/mixed-sounds/story_<name>.ogg.

Needs ffmpeg and numpy (the main checkout's .venv has it), and Blender for the story scenes' Ogg files.
"""
import re
import subprocess
import sys
import tempfile
import wave
from functools import partial
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "assets/mixed-sounds"
RATE = 44100
TAKES = 5
PEAK = 0.7
"""Every take peaks here, so its cue profile alone sets how loud it plays."""
BLENDER = "/Applications/Blender.app/Contents/MacOS/Blender"
"""Its FFmpeg carries the real Vorbis encoder that Homebrew's lacks."""


def impact(name):
	return [f"kenney-impact-sounds/audio/{name}_00{take}.ogg" for take in range(5)]


def rpg(*names):
	return [f"kenney-rpg-audio/audio/{name}.ogg" for name in names]


def inventory(*names):
	return [f"artisticdude-rpg-sound-pack/inventory/{name}.wav" for name in names]


def fight(folder, name, *takes):
	return [f"artisticdude-rpg-sound-pack/{folder}/{name}{take}.wav" for take in takes]


def medieval(name, count):
	"""Single strikes and swings cut from Still North Media's recordings of real weapons."""
	return [f"stillnorth-medieval-weapons/audio/{name}_{take}.wav" for take in range(count)]


def generated(name):
	"""Takes made for the game with Stable Audio 3 (scripts/generate_sounds.py)."""
	return [f"stable-audio/audio/{name}_{take}.wav" for take in range(TAKES)]


def blades(*takes):
	"""Thin blades that ring on, for the tail of a clash."""
	return [f"vehicle-weapons-apparel/audio/blade_clash_{take:02d}.wav" for take in takes]


def pack(name, clip, *takes):
	return [f"{name}/audio/{clip}{take}" for take in takes]


def spell(kind, number):
	"""One of lentikula's recorded spells."""
	return f"lentikula-spell-impacts/audio/{kind}_{number}.wav"


def spark(name):
	"""One of CoMiGo's electric snaps."""
	return f"comigo-bleeps/audio/{name}_zap.wav"


def sampler(name):
	"""From AHTu20's sampler, which is not in the repository: see its provenance.txt."""
	return f"ahtu20-magic-sampler/audio/{name}.wav"


SHIELD = pack("starninjas-shield-blocks", "impact_", *[f"{take}.ogg" for take in range(1, 11)])
BREAKS = pack("zanelittle-bone-breaks", "break_", *[f"{take}.wav" for take in range(1, 11)])
BONES = pack("congusbongus-bones-rattle", "", *[f"{take}.ogg" for take in range(10)])
MONSTER = "ogrebane-monster-sounds/audio/monster_"
GROWL = "pauliuw-beasts/audio/"
BEAST = "artisticdude-rpg-sound-pack/NPC/gutteral beast/mnstr"
SLIMES = fight("NPC/slime", "slime", 1, 2, 3, 4, 5)
BUBBLES = inventory("bubble", "bubble2", "bubble3")
RAT = "qubodup-squeaky-rat/audio/qubodupSqueakyRat"
RINGING = blades(4, 5, 6, 9, 36)
GLASS = pack("comigo-breaking-glass", "break_glass_", "1.wav", "2.wav", "3.wav")
EATING = "freesound-eating/audio/"
BATS = "freesound-bats/audio/bats_chirping.mp3"
BELL = impact("impactBell_heavy")[:1]


def rush(low, high, seconds, peak, take):
	"""The noise behind `air`."""
	count = int(seconds * RATE)
	noise = np.random.default_rng([take, int(low), count]).standard_normal(count)
	time = np.arange(count) / count
	rise = np.where(time < peak, time / peak, (1 - time) / (1 - peak))
	frequencies = np.fft.rfftfreq(count, 1 / RATE)
	spectrum = np.fft.rfft(noise)
	centers = np.geomspace(low, high, 12)
	bands = [np.fft.irfft(spectrum * np.exp(-(np.log2(np.maximum(frequencies, 1) / center) / 0.8) ** 2), count)
		for center in centers]
	bands = [band / band.std() for band in bands]
	place = rise * (len(centers) - 1)
	swept = sum(band * np.maximum(0, 1 - np.abs(place - index)) for index, band in enumerate(bands))
	return swept * rise ** 1.5


def snaps(rate, seconds, low, take):
	"""The grit behind `crackle`."""
	random = np.random.default_rng([take, int(rate)])
	count = int(seconds * RATE)
	out = np.zeros(count + 2000)
	for start in np.sort(random.random(int(rate * seconds)) ** 1.5) * count:
		length = int(random.uniform(0.001, 0.006) * RATE)
		out[int(start):int(start) + length] += random.standard_normal(length) * np.exp(-np.arange(length) * 4 / length) * random.uniform(0.2, 1)
	spectrum = np.fft.rfft(out)
	frequencies = np.fft.rfftfreq(len(out), 1 / RATE)
	return np.fft.irfft(spectrum * frequencies ** 2 / (frequencies ** 2 + low ** 2), len(out))


def air(low, high, seconds, peak=0.5):
	"""Rushing air made from noise: it sweeps from the low to the high frequency (Hz) at its loudest point, `peak` of the
	way through, and falls again. Only for the first few hundredths of a second of a hard blow: any longer reads as a swoosh."""
	return [partial(rush, low, high, seconds, peak, take) for take in range(TAKES)]


def crackle(rate, seconds, low=1500):
	"""Sparks, embers and grit made from noise: `rate` short snaps a second, thinning out."""
	return [partial(snaps, rate, seconds, low, take) for take in range(TAKES)]


def resampled(source, positions):
	"""The recording read at `positions` in samples, which sets its pitch."""
	return np.interp(positions, np.arange(len(source)), source)


def placed(clip, peak, tail, pitch, backwards, take):
	"""The recording behind `hit`."""
	pitch *= (1, 1.05, 0.95, 1.03, 0.97)[take]
	source = load(clip)[::-1] if backwards else load(clip)
	voice = resampled(source, np.arange(0, len(source) - 1, pitch))
	loudest, wanted = envelope(voice, 0.02).argmax(), int(peak * RATE)
	if loudest > wanted:
		voice = voice[loudest - wanted:].copy()
		fade = int(min(0.02, peak * 0.6 + 0.002) * RATE)
		voice[:fade] *= np.linspace(0, 1, fade)
	else:
		voice = np.concatenate([np.zeros(wanted - loudest), voice])
	if tail:
		voice = voice[:wanted + int(tail * RATE)].copy()
		fade = min(len(voice), int(tail * RATE * 0.7))
		voice[-fade:] *= np.linspace(1, 0, fade) ** 1.5
	return voice


def opened(clip, rise, boom, fall):
	"""The recording behind `gentle`."""
	voice = load(clip)
	size = 1 << int(np.ceil(np.log2(len(voice))))
	deep = 1 / (1 + (np.fft.rfftfreq(size, 1 / RATE) / 250) ** 4)
	low = np.fft.irfft(np.fft.rfft(voice, size) * deep, size)[:len(voice)]
	time = np.arange(len(voice)) / RATE
	voice = (voice - low) * (0.25 + 0.75 * np.minimum(1, time / rise)) + boom * low * np.minimum(1, time / (2 * rise))
	return voice * np.exp(-np.maximum(0, time - 2 * rise) / fall)


def gentle(clips, rise, boom, fall):
	"""Recordings that open over `rise` seconds instead of at once, keep only a `boom` share of their depth and die away over
	`fall` seconds: a crack with a hard start and a deep boom reads as a gunshot."""
	return layer([partial(opened, clip, rise, boom, fall) for clip in clips])


def drawn(clip, start, length, pitch, take):
	"""The recording behind `moan`."""
	source = load(clip)[int(start * RATE):]
	count = int(length * RATE)
	along = np.linspace(0, 1, count)
	voice = resampled(source, np.cumsum(pitch * (1.06 - 0.2 * along)))
	return voice * np.minimum(1, along / 0.3) ** 1.2 * np.minimum(1, (1 - along) / 0.55) ** 1.3


def moan(clip, starts, length, pitch=1.0, gain=0.0):
	"""A breath cut from a long, steady voice: each take begins at its own second, swells, and sinks in pitch as it fades."""
	return [partial(drawn, clip, start, length * (1, 0.85, 1.1, 0.95, 1.05)[take], pitch * (1, 1.08, 0.94, 1.04, 0.9)[take], take)
		for take, start in enumerate(starts)], 1.0, gain, 0.0, None


def cried(clip, seconds, pitch, sink, fade, take):
	"""The recording behind `cry`."""
	pitch *= (1, 1.06, 0.95, 1.03, 0.98)[take]
	along = np.linspace(0, 1, int(seconds / pitch * RATE))
	source = load(clip)
	voice = resampled(source, np.cumsum(pitch * (1 - sink * along)))
	# The voice nearly drops out as it climbs; lift the quiet part so it survives a fight.
	voice /= np.maximum(envelope(voice, 0.05), 0.02) ** 0.5
	return voice * np.minimum(1, along / 0.03) * np.minimum(1, (1 - along) / fade)


def cry(clip, seconds, pitch=1.0, sink=0.0, fade=0.3):
	"""
	The first `seconds` of a crying voice; `sink` is the share of its pitch it loses by the end, `fade` the share of its
	length it spends dying away.
	"""
	return [partial(cried, clip, seconds, pitch, sink, fade, take) for take in range(TAKES)], 1.0, 0.0, 0.0, None


def turned(clip):
	"""A recording played backwards: a howl that rises becomes one that sinks away."""
	return load(clip)[::-1]


def cut(clip, start, length, pitch, press, take):
	"""The recording behind `warning`."""
	source = load(clip)[int(start * RATE):]
	count = int(length * RATE)
	voice = resampled(source, np.arange(count) * pitch)
	voice /= np.abs(voice).max()
	if press:
		voice = np.tanh(voice * press)
	along = np.linspace(0, 1, count)
	return voice * np.minimum(1, along * length / 0.03) * np.minimum(1, (1 - along) / 0.45) ** 1.3


def warning(clip, starts, length, pitch=1.0, gain=0.0, press=0):
	"""A chatter cut from a long recording, there at once so it is heard from the first moment.
	Each take begins at its own second. `press` evens out sparse clicks so that they carry."""
	return [partial(cut, clip, start, length * (1, 0.9, 1.1, 0.95, 1.05)[take], pitch * (1, 1.06, 0.95, 1.03, 0.92)[take], press, take)
		for take, start in enumerate(starts)], 1.0, gain, 0.0, None


def exhale(clip, start, length, fall, pitch):
	"""The recording behind `hiss`."""
	source, count = load(clip)[int(start * RATE):], int(length * RATE)
	count = min(count, int((len(source) - 2) / pitch))
	voice = resampled(source, np.arange(count) * pitch)
	time = np.arange(count) / RATE
	return voice / np.abs(voice).max() * np.minimum(1, time / 0.015) * np.exp(-np.maximum(0, time - 0.015) / fall) * np.minimum(1, (time[-1] - time) / 0.03)


def hiss(clip, starts, length, fall, gain=0.0, at=0.0):
	"""A breath of hiss from the airy stretch of a recording: there at once, then dying away over `fall` seconds, so that it
	never swells into a swoosh. Each take begins at its own second."""
	return [partial(exhale, clip, start, length, fall, (1, 1.07, 0.94, 1.03, 0.9)[take]) for take, start in enumerate(starts)], 1.0, gain, at, None


def hit(clip, peak, gain=0.0, pitch=1.0, tail=None, backwards=False):
	"""One recording placed so that its loudest moment falls `peak` seconds in, where the picture has its own, and faded out
	`tail` seconds later. What comes too early is cut. `backwards` turns a swell that
	gathers into one that spreads out."""
	return [partial(placed, clip, peak, tail, pitch, backwards, take) for take in range(TAKES)], 1.0, gain, 0.0, None


def layer(clips, pitch=1.0, gain=0.0, at=0.0, length=None):
	"""Recordings to choose from, played at a pitch, a gain in dB and a start in seconds, faded out after `length` seconds. A
	(recording, pitch) pair has a pitch of its own on top."""
	return clips, pitch, gain, at, length


def thud(pitch, at):
	"""A body dropping: a dull knock, its clothes and one small bounce. The cue starts with the killing blow, and `at` is when
	the falling animation reaches the floor."""
	return later(at, [layer(impact("impactPunch_medium"), pitch, length=0.14 * 1.3 / pitch), layer(impact("impactSoft_medium"), pitch * 0.92, -2),
		layer(rpg("cloth_1", "cloth_2", "cloth_3"), pitch * 1.08, -6, 0.02, 0.15 * 1.3 / pitch), layer(impact("impactSoft_medium"), pitch * 1.08, -8, 0.14 / pitch)])


def chewing(gain=0.0):
	"""A mouthful of bread: the first two crunches of a long recording."""
	return warning(f"{EATING}bread_chewing.mp3", [1.56] * TAKES, 1.2, gain=gain, press=2)


def squeaks(count, seconds, pitch, gain=0.0, at=0.0, swell=0.0):
	"""A litter of rats: `count` squeaks scattered unevenly over `seconds`, no two alike.
	`swell` is how many dB the last is louder than the first."""
	clips = ("Attack", "Pain", "Attack", "Death", "Pain")
	voices = []
	for voice in range(count):
		along = (voice + 0.35 * ((voice * 7) % 5) / 4) / count
		own = pitch * (1, 1.22, 0.88, 1.1, 1.34, 0.96)[voice * 5 % 6]
		voices.append(layer([(f"{RAT}{clips[(voice + take) % 5]}.ogg", own * (1, 1.08, 0.94, 1.13, 0.9)[take]) for take in range(TAKES)],
			1.0, gain - 2.5 * (voice * 3 % 4) + swell * (along - 1), at + seconds * along, 0.16))
	return voices


def colony(length, pitch=1.0, gain=0.0, at=0.0, shift=0.0):
	"""Bats chirping, cut from the recording of a colony. `shift` moves on in the recording, so voices laid over each other differ."""
	return later(at, [warning(BATS, [start + shift for start in (0.3, 1.5, 3.0, 4.3, 10.9)], length, pitch, gain, press=1.5)])


def rockfall(count, seconds, pitch, gain=0.0, at=0.0):
	"""Stones coming down, smaller and quieter toward the end."""
	return [layer(impact("impactMining"), pitch + 0.13 * (rock * 3 % 4) + 0.3 * rock / count, gain - 1.5 * (rock % 2) - 9 * rock / count,
		at + seconds * rock / count, 0.32) for rock in range(count)]


def chatter(starts, length, pitch, gain=0.0):
	"""Spiders chattering: the lower the pitch, the larger the mouth."""
	return warning("spookymodem-spider/audio/chattering.wav", starts, length, pitch, gain, press=5)


def deeper(pitch, layers):
	"""The same sound from a larger body: every layer lower and slower by `pitch`."""
	return [(clips, own * pitch, gain, at / pitch, length and length / pitch) for clips, own, gain, at, length in layers]


def later(seconds, layers):
	"""Every layer starts `seconds` later: a large body takes that long from the killing blow to the floor."""
	return [(clips, pitch, gain, at + seconds, length) for clips, pitch, gain, at, length in layers]


GREAT_SLAM = [layer(impact("impactMetal_heavy"), 0.5, -1), layer(impact("impactPunch_heavy"), 0.38, 2), layer(impact("impactPlate_heavy"), 0.5, -4, 0.01),
	layer(rpg("door_close_1", "door_close_2", "door_close_3", "door_close_4"), 0.55, 0, 0.01), layer(impact("impactWood_heavy"), 0.42, 0, 0.02),
	layer([spell("earth", 1)], 0.5, -5, 0.02, 1.2), layer(fight("inventory", "chainmail", 1, 2), 0.55, -8, 0.08), layer(rpg("metal_latch"), 0.5, -9, 0.42)]
BITE = [layer(fight("NPC/beetle", "bite-small", "", 2, 3), 0.9, length=0.16), layer(fight("NPC/slime", "slime", 3, 10, 6, 8, 9), 1, -2, 0.03, 0.2),
	layer(impact("impactPunch_medium"), 1.3, -8, 0.02, 0.1), hiss(spell("healing", 5), (0.5, 0.56, 0.48, 0.6, 0.52), 0.5, 0.16, 3, 0.02)]

SPIRIT = "brainclaim-ghost/audio/sad_lonely_ghost.wav"
HOWLS = fight("NPC/shade", "shade", 12, 13, 12, 13, 11)

RECIPES = {
	# The heavier the weapon, the longer and deeper the air it moves.
	"swing_light": [layer(generated("light_swing"), 1.1)],
	"swing_medium": [layer(medieval("swing_sabre", 5), 0.9), layer(generated("heavy_swing"), 1.2, -4)],
	"swing_heavy": [layer(generated("heavy_swing"), 0.9)],
	"swing_giant": [layer(generated("giant_swing"), 0.6)],
	# A monster's one-handed weapon: short, rough and lighter than the hero's blade.
	"swing_monster": [layer(generated("axe_swish"), 0.95)],
	# A machine drives the blade: a clunk as it turns, a ratchet and the groaning pivot as it falls, then the blade crossing the path.
	"pendulum_swing": [layer(generated("mech_clunk"), 0.9, -2, length=0.4), layer(generated("mech_ratchet"), 0.5, -10, 0.1, 0.7),
		layer(generated("pendulum_creak"), 0.7, -9, 0, 0.45), layer(generated("giant_swing"), 0.55, 0, 0.3)],
	# Steel on steel, ringing on: the reward for a parry.
	"parry": [layer(medieval("blade_clash", 10)), layer(pack("starninjas-sword", "sword_clash_", *[f"{take}.ogg" for take in range(1, 11)]), 1, -5),
		layer(RINGING, 0.85, -7)],
	"shield_block": [layer(generated("shield_edge")), layer(generated("shield_body"), 1, -3)],
	"guard_break": [layer(SHIELD, 0.8), layer(BREAKS, 0.8, -3, 0.02), layer(generated("guard_debris"), 0.9, -3, 0.03, 0.75)],
	# A heavy blow on plate: the strike, the body behind it and shaken mail. No ringing tone: it reads as a bell.
	"hit_armor": [layer(medieval("mace_clash", 6), 0.72, 1), layer(medieval("axe_clash", 5), 0.75, -2, 0.006),
		layer(impact("impactPlate_heavy"), 1, -3, length=0.3), layer(impact("impactPunch_heavy"), 0.8, -2, length=0.2),
		layer(fight("inventory", "chainmail", 1, 2), 0.9, -7, 0.05, 0.3)],
	# The cut, the crunch and the body behind it.
	"hit_flesh": [layer(BREAKS, 1.05, length=0.18), layer(rpg("knife_slice", "knife_slice_2"), 1.1, -8, length=0.12),
		layer(impact("impactPunch_medium"), 1.25, -2, length=0.16)],
	# Bone cracking under the blow, then a short rattle. No wooden knock: it reads as a clonk.
	"hit_bone": [layer(BREAKS, 0.95, 0, 0, 0.2), layer(impact("impactPunch_medium"), 1.1, -1, length=0.16),
		layer(BREAKS, 1.35, -6, 0.045, 0.12), layer(BONES, 0.8, -13, 0.07, 0.18)],
	"hit_stone": [layer(air(2500, 9000, 0.03, 0.1), gain=-3), layer(impact("impactMining"), 1.3, -3, length=0.25),
		layer(impact("impactMetal_light"), 1.1, -6)],
	# Armor shifting as its wearer winds up: the warning a heavy attacker gives without a voice.
	"armor_windup": [layer(fight("inventory", "chainmail", 1, 2), 1.05, length=0.35),
		layer(inventory("armor-light"), 1, -4, 0.05, 0.3)],
	"warden_armor_windup": [layer(impact("impactPlate_heavy"), 0.6, 0, 0, 0.22), layer(fight("inventory", "chainmail", 1, 2), 0.85, 0, 0.03, 0.35),
		layer(inventory("armor-light"), 0.8, -4, 0.1, 0.3)],
	"plate_fall": later(1.0, [layer(impact("impactPlate_heavy"), 1, -1), layer(["vehicle-weapons-apparel/audio/metal_hit.wav"], 0.65, -6, 0.02),
		layer(fight("inventory", "chainmail", 1, 2), 0.8, -3, 0.05), layer(medieval("mace_clash", 6), 0.65, -4, 0.2),
		layer(medieval("mace_clash", 6), 0.75, -8, 0.36), layer(RINGING, 0.6, -14, 0.36)]),
	# One squeak each for the bite and the death, at a pitch of its own per rat.
	"rat_squeak": [layer([(f"{RAT}Attack.ogg", pitch) for pitch in (0.75, 0.82, 0.9, 0.78, 0.86)]),
		layer(fight("NPC/beetle", "bite-small", "", 2, 3), 1.2, -7, 0.08, 0.15)],
	"rat_death": [layer([(f"{RAT}Death.ogg", pitch) for pitch in (0.78, 0.86, 0.74, 0.9, 0.82)]), layer(BREAKS, 1.3, -7, length=0.12)],
	"crossbow_shot": [layer(medieval("crossbow_shoot", 6)), layer(impact("impactWood_light"), 0.8, -5),
		layer(medieval("bolt_pass", 3), 1.2, -10, 0.03, 0.25)],
	# Small quick claws.
	"rat_rush": [layer(inventory("wood-small"), 1.6 + 0.15 * (step % 3), -3 * (step % 2), step * 0.06, 0.05) for step in range(6)],
	# Nothing but breaking glass: the crystals burst, then their shards patter down, ever smaller.
	"ice_shatter": [layer(GLASS), layer(GLASS, 1.25, -3, 0.03)] + [layer(GLASS, 1.5 + 0.35 * (shard % 3), -6 - 1.2 * shard, at, 0.09)
		for shard, at in enumerate((0.09, 0.14, 0.17, 0.25, 0.29, 0.37, 0.48, 0.55, 0.7))],
	# A door swings on hinges that squeak low and briefly, so the latch stays audible; a chest is the same wood, smaller, with a latch and no squeak.
	"door_open": [layer(rpg("door_open_1", "door_open_2")), layer(rpg("creak_1", "creak_2", "creak_3"), 0.55, -10, 0.15, 0.4)],
	"door_close": [layer(rpg("creak_2", "creak_1"), 0.85, -9), layer(rpg("door_close_1", "door_close_2", "door_close_3", "door_close_4"), 1, 0, 0.12)],
	# The great double doors at the keep's threshold and between the realms, heard with the halls behind them (HALLS): hinges and chains groaning for as
	# long as the leaves swing, then iron and oak falling shut.
	"great_door_swing": [layer(rpg("creak_1", "creak_2", "creak_3"), 0.5, 0, 0, 1.5), layer(rpg("creak_3", "creak_1", "creak_2"), 0.42, -2, 0.45, 1.2),
		layer(fight("inventory", "chainmail", 1, 2), 0.55, -6, 0.15), layer(impact("footstep_wood"), 0.4, -10, 0.1, 0.4)],
	"great_door_slam": GREAT_SLAM,
	"great_door_open": [layer(rpg("metal_latch"), 0.5), layer(impact("impactMetal_heavy"), 0.45, -4, 0.06), layer(rpg("creak_1", "creak_2", "creak_3"), 0.5, 0, 0.3, 1.4),
		layer(rpg("creak_3", "creak_1", "creak_2"), 0.42, -2, 0.7, 1.1), layer(fight("inventory", "chainmail", 1, 2), 0.55, -6, 0.35),
		layer(impact("impactPunch_heavy"), 0.4, -1, 1.35), layer(impact("impactWood_heavy"), 0.45, -3, 1.36)],
	"chest_open": [layer(rpg("metal_latch"), 0.85, -5), layer(rpg("door_open_1", "door_open_2"), 1.2, 0, 0.06)],
	"item_pickup": [layer(generated("pouch_drop"))],
	# Something hidden shows itself: the same glimmer for both, over a trap's mechanism or a wall's stones.
	"reveal_trap": [hit(spell("healing", 6), 0.12, 0, 0.9, 0.5), layer(rpg("metal_latch"), 0.7, -4, 0.1), layer(impact("impactMining"), 0.8, -8, 0.12, 0.2)],
	"reveal_secret": [hit(spell("healing", 6), 0.2, 0, 0.75, 0.8)]
		+ [layer(impact("impactMining"), 0.55 + 0.05 * stone, -4 - 2 * stone, 0.08 + 0.13 * stone, 0.25) for stone in range(4)] + [layer(impact("impactPunch_heavy"), 0.5, -6, 0.5, 0.3)],
	# A find worth running for comes into view: small bells struck almost together, as a wind chime is. A Unique rings fuller, over one deep bell.
	"loot_rare": [layer(BELL, 2.6, -2), layer(BELL, 3.5, -5, 0.07), hit(spell("healing", 6), 0.15, -16, 1.2, 0.5)],
	"loot_unique": [layer(BELL, 1.0, -4), layer(BELL, 2.0, -3, 0.04), layer(BELL, 2.6, -3, 0.13), layer(BELL, 3.5, -5, 0.21), layer(BELL, 4.3, -8, 0.32),
		hit(spell("healing", 6), 0.3, -12, 1.1, 1.0)],
	# A bull's bellow, nearly as recorded, over a deeper throat.
	"minotaur_roar": [layer([(f"{GROWL}beast_growl_3.wav", pitch) for pitch in (0.95, 0.9, 1, 0.92, 0.98)], length=2.4),
		layer([(f"{GROWL}beast_growl_4.wav", pitch) for pitch in (1, 0.95, 1.05, 0.97, 1.03)], gain=-7, length=2.2)],
	# A large beast's short growl as it draws back for a blow.
	"beast_growl": [layer([(f"{MONSTER}{number}.wav", pitch) for number, pitch in ((1, 1), (13, 0.8), (4, 0.8), (11, 0.8), (16, 0.8))]),
		layer([(f"{MONSTER}{number}.wav", pitch) for number, pitch in ((16, 0.64), (4, 0.64), (11, 0.64), (16, 0.64), (13, 0.64))], gain=-6, at=0.06)],
	# The same bellow at full length as he tears himself free, with a rough throat and the hall behind it.
	"minotaur_break_free": [layer([(f"{GROWL}beast_growl_3.wav", 0.9)]), layer([(f"{GROWL}beast_growl_5.wav", 0.95)], gain=-2),
		layer([(f"{GROWL}beast_growl_4.wav", 1)], gain=-5), layer([(f"{GROWL}beast_growl_3.wav", 0.9)], gain=-12, at=0.22)],
	# Every beast has a throat of its own: the werewolf a dog's, ghoul and mimic a wet one, the gargoyle a hoarse one.
	"werewolf_growl": [layer([(f"{GROWL}{name}.wav", pitch) for name, pitch in (("beast_growl", 0.9), ("beast_growl_1", 1.1), ("beast_growl", 1), ("beast_growl_1", 1), ("beast_growl", 0.82))], length=0.95)],
	# A hoarse undead cry at half speed: the roar behind a werewolf's smash and, deeper still, a Minotaur's charge.
	"beast_roar": [layer([(f"artisticdude-rpg-sound-pack/NPC/shade/shade{number}.wav", pitch)
		for number, pitch in ((8, 0.5), (9, 0.48), (12, 0.5), (13, 0.42), (8, 0.43))], length=2)],
	"minotaur_charge": [layer(impact("impactPunch_heavy"), 0.5, 0, 0, 0.25), layer(impact("impactMining"), 0.6, -6, 0, 0.15),
		layer([(f"artisticdude-rpg-sound-pack/NPC/shade/shade{number}.wav", pitch)
		for number, pitch in ((8, 0.41), (9, 0.39), (12, 0.41), (13, 0.34), (8, 0.35))], 1, 3, 0.02, 1.6)],
	"ghoul_growl": [layer([(f"{GROWL}yucky_beast_{number}.wav", pitch) for number, pitch in ((4, 0.95), (6, 1.05), (5, 1), (4, 1.1), (6, 0.95))])],
	"mimic_growl": [layer([(f"{GROWL}yucky_beast{number}.wav", pitch) for number, pitch in (("_1", 0.7), ("_2", 0.7), ("_3", 0.78), ("", 0.6), ("_2", 0.78))])],
	"gargoyle_growl": [layer([(f"{MONSTER}{number}.wav", pitch) for number, pitch in ((12, 0.7), (9, 0.72), (16, 0.75), (12, 0.8), (9, 0.65))]), layer(impact("impactMining"), 0.5, -14, 0, 0.2)],
	"demon_growl": [layer([(f"{GROWL}demon_growl.wav", pitch) for pitch in (1, 1.08, 0.93, 1.04, 0.96)], length=1.5)],
	# The recording clicks almost above hearing; at a third of its speed it chatters. It announces the pounce, so it
	# is over when the spider leaves the ground, a quarter of a second in.
	"spider_chatter": [chatter((2.7, 1.7, 1.85, 0.5, 0.7), 0.28, 0.36),
		chatter((2.3, 2.85, 0.25, 1.55, 2.0), 0.28, 0.42)],
	# Stone limbs grinding as they swing.
	"stone_swing": [layer(impact("impactMining"), 0.55, -2, 0, 0.18), layer(impact("footstep_snow"), 0.5), layer(impact("footstep_snow"), 0.6, -2, 0.14)],
	"orc_roar": [layer([(f"{BEAST}{take}.wav", pitch) for take, pitch in ((5, 0.72), (14, 0.62), (9, 0.65), (5, 0.66), (11, 0.64))]),
		layer([(f"{BEAST}{take}.wav", pitch) for take, pitch in ((9, 0.6), (5, 0.6), (14, 0.55), (11, 0.6), (9, 0.58))], gain=-4, at=0.04)],

	# The hero. A new level: a deep blow, a gust sweeping outward with the ring of light, and church bells over it.
	"level_up": [layer(impact("impactPunch_heavy"), 0.4, 0, 0.25, 0.4), hit(spell("wind", 3), 0.3, -1, tail=1.2),
		hit(spell("healing", 5), 0.35, -5, 0.8),
		layer(BELL, 0.75, -8, 0.27), layer(BELL, 0.63, -9, 0.55), layer(BELL, 0.5, -8, 0.83)],
	# Two heartbeats, then fire roars up.
	"rage": [layer(impact("impactPunch_heavy"), 0.45, 1, 0, 0.4), layer(impact("impactPunch_heavy"), 0.4, 0, 0.2, 0.4),
		hit(spell("fire", 5), 0.28, -1, 0.65, 1.0), layer(crackle(60, 0.8), gain=-12, at=0.2)],
	"smoke_bomb": [layer(["kenney-scifi-explosions/audio/explosion_crunch_0.wav"], 1.1, -2), hit(spell("wind", 4), 0.25, -2, tail=0.9)],
	"drink": [layer(inventory("bottle"), 1.0)],
	# Food by how it is eaten: one quick bite, a mouthful that takes chewing, or a bite off a crust and then the chewing.
	"eat_crisp": [layer([f"{EATING}toast_bite.mp3"])],
	"eat_chewy": [chewing()],
	"eat_crusty": [layer([f"{EATING}toast_bite.mp3"]), *later(0.4, [chewing(-3)])],
	# A curse leaves the item as a ghost would: its cry, long and dying away.
	"curse_lifted": [cry(SPIRIT, 2.4, 0.95, 0.15, 0.85)],
	# Glory for an item: light gathers and a bell answers, brighter and shorter than a new level's.
	"enchant": [hit(spell("healing", 5), 0.35, 0, tail=1.0), hit(spell("healing", 4), 0.4, -5, tail=0.8), layer(BELL, 1.0, -7, 0.33), layer(BELL, 1.5, -12, 0.36)],
	"equip_weapon": [layer(rpg("draw_knife_1", "draw_knife_2", "draw_knife_3"), 0.9), layer(rpg("belt_handle_1", "belt_handle_2"), 1, -8, 0.12)],
	"equip_wood": [layer(rpg("belt_handle_1", "belt_handle_2"), 0.9, -2), layer(impact("impactWood_medium"), 0.85, 0, 0.07, 0.2)],
	"equip_armor": [layer(inventory("armor-light"), 0.9, -2), layer(inventory("chainmail1", "chainmail2"), 1, 0, 0.06), layer(rpg("belt_handle_1", "belt_handle_2"), 1, -4, 0.2)],
	"equip": [layer(rpg("cloth_1", "cloth_2", "cloth_3", "cloth_4")), layer(rpg("belt_handle_1", "belt_handle_2"), 1.1, -5, 0.08)],

	# A magic missile lands as what it is made of.
	"missile_fire": [hit(sampler("fire_blast_02"), 0.02, 0, 1.15, 0.3)],
	"missile_ice": [layer(GLASS, 1.15, 0, 0, 0.3), layer(impact("impactPunch_medium"), 1.2, -6)],
	"missile_earth": [layer(impact("impactMining"), 0.75, 0, 0, 0.3), layer(impact("footstep_snow"), 0.7, -4, 0.03), layer(impact("impactMining"), 1.2, -9, 0.09, 0.15)],
	"missile_air": [hit(spark("electro"), 0.01, 0, 0.8, 0.15), layer(impact("impactPunch_medium"), 1.2, -3)],
	# The ground bursts, a wave of earth runs outward, and the thrown rocks come down.
	"tremor": [layer(impact("impactPunch_heavy"), 0.45, 1), hit(spell("earth", 3), 0.1, 0, 0.85, 1.1), hit(spell("earth", 1), 0.18, -4, 0.8, 0.7)]
		+ [layer(impact("impactMining"), 0.7 + 0.12 * (rock % 3), -7 - 1.5 * rock, 0.42 + 0.11 * rock, 0.2) for rock in range(5)],
	# The bubble closes from the floor up, 0.3 s in.
	"ward": [hit(spell("healing", 13), 0.3, 0, 0.8, 0.6), layer(impact("impactSoft_heavy"), 0.6, -7, 0.28)],
	# Metal creeps over the body and locks.
	"iron_skin": [layer(fight("inventory", "chainmail", 1, 2), 0.75, -5, 0, 0.4), layer(impact("impactPlate_light"), 0.75, -6, 0.16, 0.25),
		layer(impact("impactPlate_medium"), 0.65, -1, 0.42, 0.35)],
	"paralyze": [hit(spell("ice", 4), 0.12, 0, 0.8, 0.35), layer(impact("impactPunch_heavy"), 0.8, -6, 0.1, 0.25)],
	# Mana is the healing run backwards, as its ribbons spread out from the hero; a permanent gain bursts outward in a ring.
	"mana": [hit(spell("healing", 3), 0.12, backwards=True), hit(spell("healing", 12), 0.2, -6, backwards=True), layer(impact("impactSoft_heavy"), 0.5, -6, 0.05, 0.25)],
	"attribute_gain": [hit(spell("healing", 14), 0.3, tail=0.7), layer(impact("impactSoft_heavy"), 0.6, -6, 0.05)],
	"teleport_out": [hit(sampler("arcane_teleport_04"), 0.3, tail=0.25)],
	"teleport_in": [hit(sampler("arcane_teleport_04"), 0.05, tail=0.45), layer(impact("impactSoft_medium"), 0.9, -6, 0.04)],
	"unlock": [layer(rpg("metal_click"), 1.1, -4), layer(rpg("metal_click"), 0.8, -2, 0.11), layer(rpg("metal_latch"), 0.9, 0, 0.24)],
	"nest_break": [layer(BREAKS, 0.8), layer(impact("impactWood_medium"), 0.7, -2), layer(BREAKS, 1.1, -5, 0.08), layer(BREAKS, 1.4, -9, 0.19)],

	# The nests. Each stirs as it swells, bursts open for its brood, and dies in two parts: throes, then the break.
	"rat_nest_stir": [layer(inventory("wood-small"), 1.5 + 0.2 * (step % 3), -9 + step, 0.13 * step, 0.05) for step in range(9)]
		+ squeaks(5, 1.15, 1.15, -3, 0.1, 8),
	"rat_nest_release": [layer(impact("impactPunch_heavy"), 0.6, 0, 0, 0.3), layer(BREAKS, 0.9, -5, 0.02), layer(impact("impactMining"), 0.9, -6, 0.03, 0.2)]
		+ squeaks(9, 0.75, 1.05, 1, 0.05) + [layer(inventory("wood-small"), 1.6 + 0.15 * (step % 3), -9, 0.35 + step * 0.06, 0.05) for step in range(8)],
	"rat_nest_dying": squeaks(12, 1.0, 1.0, 0, 0, 5) + [layer(BREAKS, 1.0 + 0.1 * crack, -7 + 2 * crack, 0.2 + 0.3 * crack) for crack in range(3)],
	"rat_nest_break": [layer(impact("impactPunch_heavy"), 0.42, 1, 0, 0.5), layer(BREAKS, 0.7, 0, 0.02), layer(BREAKS, 0.95, -4, 0.12), layer(BREAKS, 1.3, -7, 0.27)]
		+ rockfall(8, 0.8, 0.55, -3, 0.05) + squeaks(14, 1.3, 1.45, -5, 0.2, -6),
	"bat_nest_stir": colony(0.8, 0.95, -7) + colony(1.0, 1.05, 0, 0.35, 1.1),
	"bat_nest_release": [layer(impact("impactMining"), 0.7, -4, 0, 0.3), layer(impact("impactPunch_heavy"), 0.7, -7, 0, 0.25)]
		+ colony(1.3, 1.0, 1, 0.04) + colony(1.0, 1.2, -2, 0.12, 0.9) + colony(0.8, 0.85, -4, 0.2, 1.8),
	"bat_nest_dying": [layer(impact("impactMining"), 0.42 + 0.05 * crack, -6 + 2 * crack, at, 0.35) for crack, at in enumerate((0, 0.38, 0.68, 0.9))]
		+ [layer(crackle(40, 1.1, 700), gain=-12)] + colony(1.0, 1.1, -3) + colony(0.9, 1.3, -2, 0.35, 1.2),
	"bat_nest_break": [layer(impact("impactPunch_heavy"), 0.38, 2, 0, 0.55)] + rockfall(14, 1.3, 0.42, 0)
		+ colony(1.8, 1.0, -2, 0.12) + colony(1.4, 1.22, -5, 0.3, 1.3),
	"slime_nest_stir": [layer(BUBBLES, 0.55 + 0.12 * blop, -7 + 1.5 * blop, 0.24 * blop, 0.4) for blop in range(5)]
		+ [layer(SLIMES, 0.5, -5, 0.15), layer(SLIMES, 0.6, -3, 0.75)],
	"slime_nest_release": [layer(impact("impactSoft_heavy"), 0.55, 0), layer(fight("NPC/slime", "slime", 8, 9, 6, 8, 9), 0.75, 1), layer(SLIMES, 1.15, -4, 0.14),
		layer(SLIMES, 0.9, -5, 0.33), layer(BUBBLES, 0.9, -7, 0.4)],
	"slime_nest_dying": [layer(SLIMES, 0.45 + 0.08 * swell, -4 + 1.3 * swell, 0.3 * swell) for swell in range(4)]
		+ [layer(BUBBLES, 0.6 + 0.13 * blop, -6 + blop, 0.17 * blop, 0.3) for blop in range(7)],
	"slime_nest_break": [layer(impact("impactPunch_heavy"), 0.42, 1, 0, 0.45), layer(fight("NPC/slime", "slime", 8, 9, 10, 8, 9), 0.55, 2), layer(SLIMES, 0.75, 0, 0.1)]
		+ [layer(SLIMES, 1 + 0.12 * (drop * 3 % 4), -6 - drop, 0.35 + 0.17 * drop, 0.25) for drop in range(7)]
		+ [layer(impact("impactSoft_medium"), 0.8 + 0.1 * (drop % 3), -8 - drop, 0.5 + 0.21 * drop, 0.2) for drop in range(5)],
	"spider_nest_stir": [chatter((2.7, 1.7, 1.85, 0.5, 0.7), 1.2, 0.5, -3), layer(rpg("cloth_1", "cloth_2", "cloth_3"), 0.6, -4, 0.1), layer(rpg("cloth_2", "cloth_3", "cloth_4"), 0.75, -2, 0.7)],
	"spider_nest_release": [layer(rpg("cloth_1", "cloth_2", "cloth_3"), 1.0, 2, 0, 0.3), layer(SLIMES, 0.9, 0, 0.02), layer(impact("impactSoft_heavy"), 0.7, -3), chatter((0.5, 2.3, 1.55, 2.0, 0.25), 0.9, 0.55, -4)],
	"spider_nest_dying": [chatter((2.3, 0.25, 1.55, 2.0, 0.7), 1.15, 0.44, -1)]
		+ [layer(rpg("cloth_1", "cloth_2", "cloth_3", "cloth_4"), 0.65 + 0.12 * pull, -5 + 1.5 * pull, 0.28 * pull, 0.3) for pull in range(4)],
	"spider_nest_break": [layer(rpg("cloth_1", "cloth_2", "cloth_3"), 0.75, 3), layer(rpg("cloth_2", "cloth_3", "cloth_4"), 1.2, 0, 0.13), layer(impact("impactSoft_heavy"), 0.5, 1),
		layer(SLIMES, 0.6, 0, 0.04), chatter((0.5, 1.7, 2.3, 0.25, 1.55), 1.3, 0.62, -6)] + [layer(BREAKS, 1.7 + 0.1 * (shell % 3), -10 - shell, 0.25 + 0.14 * shell) for shell in range(5)],

	# What takes hold of a body. Healing swells until its energy reaches the hero, 0.75 s in.
	"healing": [hit(spell("healing", 3), 0.55), hit(spell("healing", 12), 0.72, -6), layer(impact("impactSoft_heavy"), 0.5, -6, 0.76, 0.25)],
	"blessing": [hit(spell("healing", 4), 0.25)],
	"affliction": [layer(generated("affliction_growl"), 1.2, length=0.6), layer(generated("affliction_squelch"), 0.8, -7)],
	"stone_skin": [layer(impact("impactMining"), 0.7, 0, 0, 0.25), layer(impact("impactMining"), 0.85, -4, 0.12, 0.2)],
	"vanish": [hit(spell("wind", 5), 0.2, 0, 1.2, 0.5), hit(spell("healing", 10), 0.22, -7)],
	"web_bind": [layer(rpg("cloth_1", "cloth_2", "cloth_3"), 1.3), layer(SLIMES, 1.3, -6, 0.04, 0.25)],

	# Magic leaving the hand or the wand: a short burst of its element. No breath or gust, which reads as a second sound.
	"cast_fire": [hit(sampler("fire_flame_burst_02"), 0.02, 0, 1.35, 0.25), layer(impact("impactPunch_medium"), 1.4, -9)],
	"cast_ice": [layer(GLASS, 1.5, -3, 0, 0.14), hit(spell("ice", 3), 0.02, -5, 1.2, 0.2), layer(impact("impactPunch_medium"), 1.4, -9)],
	"cast_earth": [layer(impact("impactMining"), 1, 0, 0, 0.2), layer(impact("footstep_snow"), 0.8, -4, 0.01), layer(impact("impactPunch_medium"), 1.4, -9)],
	"cast_lightning": [hit(spark("heavy"), 0.01, 0, 0.95, 0.22), layer(impact("impactPunch_medium"), 1.4, -9)],
	"cast_arcane": [hit(sampler("arcane_impact_04"), 0.02, 0, 1.3, 0.3), layer(impact("impactPunch_medium"), 1.4, -9)],
	"cast_dark": [hit(sampler("arcane_impact_04"), 0.03, 0, 0.55, 0.7), layer(impact("impactPunch_heavy"), 0.6, -8)],
	"cast_boon": [hit(spell("earth", 2), 0.1, -2), hit(spell("healing", 15), 0.22)],

	# Magic arriving.
	"fire_blast": [hit(sampler("fire_blast_02"), 0.02), hit(sampler("fire_flame_burst_02"), 0.08, -2, 0.9)],
	"frost_nova": [hit(spell("ice", 1), 0.06, tail=0.9), hit(spell("wind", 5), 0.08, -6, 1.2, 0.5)],
	"ice_burst": [hit(spell("ice", 4), 0.3)],
	# An electric zap that crackles out, without the bang of thunder.
	"lightning_strike": [gentle(generated("zap"), 0.05, 0.35, 0.3), layer(crackle(50, 0.4), gain=-12)],
	"lightning_snap": [hit(spark("electro"), 0.01, tail=0.09)],
	"arcane_hit": [hit(sampler("arcane_impact_04"), 0.03, tail=0.45), layer(impact("impactSoft_medium"), 1.1, -4)],
	"earth_burst": [layer(impact("impactPunch_heavy"), 0.4, 2), layer(impact("impactMining"), 0.6, 0, 0.02, 0.3), layer(impact("impactMining"), 0.8, -5, 0.15, 0.25),
		layer(crackle(50, 0.6, 700), gain=-9, at=0.2)],
	"goo_splash": [layer(SLIMES, 0.85), layer(impact("impactSoft_heavy"), 0.8, -4), layer(BUBBLES, 0.7, -7, 0.1, 0.2)],

	# How monsters attack without a weapon.
	# Teeth sinking in, in place of the body blow. A small mouth snaps shut and tugs at cloth; a large one is deeper, with the wet of the wound under a hiss.
	"bite_hit": [layer(generated("jaw_snap"), 0.85, -1), layer(generated("cloth_tug"), 1.1, -5, 0.05, 0.18),
		layer(impact("impactPunch_medium"), 1.1, -5, 0.01, 0.12)],
	"bite_hit_large": deeper(0.75, BITE),
	# Two quick cuts through the air, one claw after the other, with no blade in them; the hit has its own sound.
	"claw_swipe": [layer(generated("light_swing"), 0.72), layer(generated("giant_swing"), 0.85, -4, 0.045)],
	# The hero's voice, as recorded but a little deeper: one cry a take, never layered. Death is a short groan, never a long yell.
	"hero_ouch": [layer(pack("haeldb-yells", "", "3grunt3.wav", "3grunt5.wav", "1yell9.wav", "3grunt4.wav", "1yell16.wav"), 0.88)],
	"hero_strain": [layer(pack("qubodup-strain", "strain_", "01.wav", "03.wav", "06.wav", "09.wav", "14.wav"), 0.86)],
	"hero_death": [layer([(f"haeldb-yells/audio/{clip}.wav", pitch) for clip, pitch in (("yell3", 0.9), ("yell6", 0.95), ("2yell9", 0.85), ("yell6", 0.86), ("yell3", 0.82))])],
	# The wraith howls as it reaches for the hero, deep, and the howl sinks away as it dies. The ghost cries.
	"ghost_howl": [cry(SPIRIT, 1.2)],
	"ghost_death": [cry(SPIRIT, 1.2, 0.95, 0.4)],
	"wraith_howl": [layer(HOWLS, 0.66)],
	"wraith_death": [layer([partial(turned, clip) for clip in HOWLS], 0.58)],
	# Near death: one lub-dub, its two knocks on the screen's pulse (`near_death.gdshader`), whose peaks come 0.07 s and
	# 0.27 s in: a sound starts about 0.07 s after its cue.
	"heartbeat": [layer(impact("impactPunch_medium"), 0.8, 0, 0, 0.2), layer(impact("impactSoft_heavy"), 0.9, -3, 0, 0.2),
		layer(impact("impactPunch_medium"), 0.9, -4, 0.2, 0.18), layer(impact("impactSoft_heavy"), 1, -7, 0.2, 0.18)],
	# A cursed item takes hold: it crackles, and a ghost's howl rises out of it.
	"curse": [layer(crackle(55, 0.7, 900), gain=-3), layer([spark("electro")], 0.8, -10, 0, 0.2),
		layer(HOWLS, 0.62, 0, 0.1)],
	# What strikes the hero may be a claw, a tooth or a mace: a low body blow and torn cloth, never a blade. The sharp crack belongs to bone.
	"hit_hero": [layer(generated("body_blow")), layer(impact("impactPunch_medium"), 0.8, -4, length=0.18),
		layer(rpg("cloth_4"), 1.1, -10, 0.01, 0.15)],
	"zombie_moan": [moan(f"{GROWL}demon_call_one_voice.wav", (3, 5.5, 8, 10, 12), 1.5, 1.15)],
	"fist_heavy": [layer(rpg("cloth_1", "cloth_2", "cloth_3"), 0.7)],
	"goo_spit": [layer(fight("NPC/slime", "slime", 6, 7, 8, 9, 10), 1.2, 0, 0, 0.3)],
	"shield_bash": [layer(inventory("armor-light"), 0.9, 0, 0, 0.25), layer(rpg("belt_handle_1", "belt_handle_2"), 0.8, -5)],
	"throw": [layer(rpg("cloth_1", "cloth_2", "cloth_3"), 1.1), layer(rpg("belt_handle_1", "belt_handle_2"), 1.1, -8, 0.04)],
	"heavy_charge": [layer(impact("footstep_concrete"), 0.45, -(beat % 2), 0.11 * beat, 0.12) for beat in range(6)],

	# How monsters fall: a body dropping, large or small. Only a body that is not flesh and bone sounds of what it is made of.
	"body_fall": thud(1.3, 0.4),
	"giant_fall": thud(0.6, 1.05),
	# The Warden's fall, lighter: the same thud under a shaken mail shirt, a plate and the weapon dropping after it.
	"armor_fall": thud(1.15, 0.4) + later(0.4, [layer(impact("impactPlate_medium"), 1.15, -5), layer(fight("inventory", "chainmail", 1, 2), 1.05, -4, 0.03),
		layer(medieval("mace_clash", 6), 0.95, -9, 0.17), layer(medieval("mace_clash", 6), 1.1, -15, 0.29)]),
	"stone_crumble": [layer(impact("impactMining"), 0.6 + 0.13 * (rock % 4), -1.5 * rock, 0.09 * rock, 0.3) for rock in range(6)],
	"spirit_fade": [hit(spell("wind", 2), 0.3, 0, 0.9, 0.9), hit(spell("healing", 6), 0.45, -7, 0.7, 0.8)],
	"earth_rise": [layer(impact("impactPunch_heavy"), 0.5, 0, 0, 0.35), layer(impact("impactMining"), 0.5, 0, 0.02, 0.35), layer(impact("impactMining"), 0.65, -3, 0.35, 0.3),
		layer(impact("impactMining"), 0.6, -2, 0.7, 0.3)] + [layer(impact("footstep_snow"), 0.6, -2, at, 0.2) for at in (0.15, 0.5, 0.85, 1.1)]
		+ [layer(impact("impactMining"), 1 + 0.1 * stone, -10 - stone, 0.45 + 0.13 * stone, 0.15) for stone in range(5)],

	# Footfalls that belong to the walker, not to the floor.
	"step_plate": [layer(impact("impactPunch_heavy"), 0.8, 0, 0, 0.14), layer(impact("impactPlate_medium"), 0.9, -6), layer(inventory("chainmail1", "chainmail2"), 1.1, -8, 0.05, 0.16)],
	"step_giant": [layer(impact("impactPunch_heavy"), 0.5, 1, 0, 0.3), layer(impact("impactMining"), 0.6, -9, 0.01, 0.2)],
	"step_boot": [layer(impact("footstep_concrete"), 0.85), layer(rpg("belt_handle_1", "belt_handle_2"), 1.2, -12, 0.03, 0.12)],
	"step_bone": [layer(impact("footstep_wood"), 1.35, -3, 0, 0.1), layer(BONES, 1.2, -4, 0.02)],
	"step_claws": [layer(inventory("wood-small"), 1.9, 0, 0, 0.04), layer(inventory("wood-small"), 2.1, -3, 0.05, 0.04)],
	"step_goo": [layer(SLIMES, 0.75, 0, 0, 0.3)],

	# How monsters arrive; each sound follows its entrance animation. Slimes run together, rise and tear apart wetly.
	"goo_gather": [layer(SLIMES, 0.6 + 0.05 * run, -1.5 * (run % 2), 0.24 * run, 0.35) for run in range(5)] + [layer(BUBBLES, 0.6, -6, 0.5)],
	"goo_slap": [layer(SLIMES, 0.6), layer(impact("impactSoft_heavy"), 0.55), layer(impact("impactPunch_heavy"), 0.5, -3, 0, 0.3)],
	"goo_rise": [layer(SLIMES, 0.95 + 0.07 * pull, -1.5 * pull, at, 0.3) for pull, at in enumerate((0, 0.4, 0.85, 1.3))] + [layer(BUBBLES, 0.9, -7, 0.2)],
	"goo_split": [layer(SLIMES, 1.1, -3, 0, 0.3), layer(SLIMES, 0.9, 0, 0.66, 0.3), layer(impact("impactSoft_medium"), 0.8, -4, 0.66)],
	# A bat calling as it dives or leaves the nest.
	"bat_chirp": colony(0.45, 1.1),
	# Heavy chains pulled taut, then one breaking and its loose end falling. Kept low and short, so it does not ring like a bell.
	"chain_strain": [layer(fight("inventory", "chainmail", 1, 2), 0.55, 0, 0, 0.5), layer(impact("impactPlate_heavy"), 0.55, -4, 0.04, 0.2), layer(impact("impactPunch_heavy"), 0.6, -2, 0.02, 0.2)],
	# The Warden's chain: the links run out and snap taut.
	"chain_throw": [layer(generated("chain"), 0.78), layer(fight("inventory", "chainmail", 1, 2), 0.7, -4), layer(medieval("haft_knock", 7), 0.7, -6, 0, 0.15)],
	"chain_snap": [layer(impact("impactMetal_heavy"), 0.8, 0, 0, 0.16), layer(BREAKS, 0.8, -2, 0, 0.12), layer(fight("inventory", "chainmail", 1, 2), 0.7, -2, 0.06, 0.5),
		layer(fight("inventory", "chainmail", 1, 2), 0.6, -4, 0.45, 0.5)],
	"giant_slam": [layer(impact("impactPunch_heavy"), 0.42, 1, 0, 0.5), layer(impact("impactMining"), 0.45, -1, 0.01, 0.45)]
		+ [layer(impact("impactMining"), 0.75 + 0.12 * (rock % 3), -9 - 1.5 * rock, 0.25 + 0.11 * rock, 0.2) for rock in range(4)],
	# One heavy body running into another: the blow, the crunch and the ground's groan under it, then the weight behind it arriving.
	"body_crash": [layer(impact("impactPunch_heavy"), 0.55, 1), layer(impact("impactSoft_heavy"), 0.8, -1), layer(BREAKS, 0.6, -2, 0, 0.35),
		layer([spell("earth", 2)], 1.1, -1, 0, 0.5), layer(impact("impactPunch_medium"), 0.7, -3, 0.02), layer(impact("impactPunch_heavy"), 0.42, -3, 0.1, 0.5)],
	"rock_burst": [layer(impact("impactPunch_heavy"), 0.42, 0, 0, 0.5)] + [layer(impact("impactMining"), 0.45 + 0.12 * (rock % 4), -1.2 * rock, 0.09 * rock, 0.35) for rock in range(8)],
	"rock_knock": [layer(impact("impactPunch_heavy"), 0.5, 0, 0, 0.3), layer(impact("impactMining"), 0.5, -2, 0, 0.3), layer(impact("footstep_snow"), 0.6, -7, 0.12)],
	# An old suit of armor stirring under its dust, then shaking it off.
	"dust_stir": [layer(fight("inventory", "chainmail", 1, 2), 0.7, 0, 0, 0.45), layer(impact("impactPlate_light"), 0.6, -8, 0.1, 0.2), layer(impact("footstep_snow"), 0.6, -4, 0.15)],
	"dust_shake": [layer(fight("inventory", "chainmail", 1, 2), 0.75 + 0.08 * (turn % 2), -1.5 * turn, 0.2 * turn, 0.3) for turn in range(4)]
		+ [layer(impact("impactPlate_medium"), 0.65, -6, 0.2 * turn, 0.2) for turn in range(3)] + [layer(impact("footstep_snow"), 0.55, -3, 0.1 + 0.25 * turn) for turn in range(3)],
	# Embers catching faster and faster for the 1.3 s until the flames erupt.
	"fire_kindle": [layer(crackle(25 + 25 * spread, 0.6), 1, -9 + 3 * spread, 0.3 * spread) for spread in range(4)] + [hit(sampler("fire_blast_02"), 1.28, -4, 0.6, 0.05, backwards=True)],
	# The vampire's mist draws together for 0.7 s: the dark magic burst, backwards.
	"mist_gather": [hit(sampler("arcane_impact_04"), 0.68, 0, 0.5, 0.12, backwards=True)],

	# How what lies in wait gives itself away. A statue cracks and bursts: the sharp break carries on small speakers, the blast has the weight.
	"statue_burst": [layer(generated("rock_blast"), 1.1, -4), layer(generated("rock_crack"), 1, 2), layer(impact("impactMining"), 0.75, -2, 0, 0.25)]
		+ rockfall(6, 0.8, 0.75, -7, 0.3),
	"water_burst": [layer(generated("water_burst"), 0.92), layer(impact("impactSoft_heavy"), 0.55, -5, 0, 0.3)],
	"snake_rattle": [layer(generated("snake_rattle"))],
	"snake_hiss": [layer(generated("snake_hiss"))],
	"mimic_snap": [layer(generated("chest_snap"), 0.95), layer([(f"{GROWL}yucky_beast{number}.wav", pitch) for number, pitch in (("_1", 0.7), ("_2", 0.7), ("_3", 0.78), ("", 0.6), ("_2", 0.78))], 1, -3, 0.08)],

	# Doors, gates and traps.
	"gate_open": [layer(rpg("metal_latch"), 0.6, -2), layer(medieval("mace_clash", 6), 0.5, -8, 0.05), layer(rpg("creak_1", "creak_2", "creak_3"), 0.55, 1, 0.12),
		layer(fight("inventory", "chainmail", 1, 2), 0.6, -6, 0.2)],
	"gate_close": [layer(impact("impactMetal_heavy"), 0.6), layer(impact("impactPunch_heavy"), 0.5, 1), layer(impact("impactPlate_heavy"), 0.6, -3, 0.01),
		layer(fight("inventory", "chainmail", 1, 2), 0.6, -8, 0.08)],
	"plate_click": [layer(rpg("metal_click"), 0.7), layer(impact("impactMining"), 1, -6, 0.02, 0.12)],
	"spikes": [layer(rpg("draw_knife_1", "draw_knife_2", "draw_knife_3"), 1.2), layer(impact("impactMetal_medium"), 1, -3, 0.06), layer(medieval("blade_clash", 10), 1.1, -6, 0.06)],
	"dart": [layer(rpg("metal_click"), 1.1, -4), layer(medieval("bolt_pass", 3), 1.4, 0, 0.02, 0.2)],
}

def bed(name, start, at, until, level, rise=1.0, fall=1.0, pan=0.0):
	"""A stretch of a stereo place recording from `at` to `until`, `level` dB loud on average."""
	return "bed", f"freesound-ambience/audio/{name}.mp3", start, at, until - at, level, rise, fall, pan


def one(clip, at, level, pitch=1.0, pan=0.0, length=None, rise=0.0):
	"""One recording, its loudest moment at `level` dB, starting at `at`; `pan` runs from -1 (left) to 1 (right)."""
	return "one", clip, at, level, pitch, pan, length, rise


def steps(at, times, level, fade=0.0):
	"""Boots on stone, each `fade` dB quieter than the last, with the armor above them."""
	walk = [one(impact("footstep_concrete")[step % 5], at + time, level - fade * step, 0.85) for step, time in enumerate(times)]
	return walk + [one(inventory("armor-light")[0], at + time + 0.02, level - 9 - fade * step, 0.95, length=0.22) for step, time in enumerate(times)]


def rubble(at, times, level, pitch=0.7):
	"""Stones coming down left and right, each a little quieter."""
	return [one(impact("impactMining")[stone % 5], at + time, level - stone, pitch + 0.07 * (stone % 3), -0.5 if stone % 2 else 0.5, 0.5)
		for stone, time in enumerate(times)]


def tremble(at, until, start, middle, end):
	"""The ground rolling on: slowed earth recordings that swell into each other, from `start` over `middle` to `end` dB."""
	times = np.arange(at, until, 1.7)
	levels = np.interp(times, (at, (at + until) / 2, until), (start, middle, end))
	return [one(spell("earth", 1 + roll % 3), time, level, 0.4 + 0.03 * (roll % 4), 0.35 if roll % 2 else -0.35, 4.5, 1.6)
		for roll, (time, level) in enumerate(zip(times, levels))]


def ringing(clip, seconds):
	"""A recording followed by its long echo through a great hall, louder than itself."""
	return lambda: echoing(load(clip), seconds, 8)


def owl(at, level, pan):
	return bed("tawny_owl", 1.4, at, at + 1.6, level, 0.1, 0.1, pan)


def starts(sequence):
	"""When each beat of a story begins, by its name, and when the last one ends, as authored in the sequence."""
	text = (ROOT / f"scenes/cutscenes/sequences/{sequence}.tres").read_text()
	times, clock = {}, 0.0
	for beat in re.findall(r'"Beat_(\w+)"', text[text.index("\nBeats = "):]):
		times[beat] = clock
		clock += float(re.search(rf'id="Beat_{beat}"\][^\[]*?\nDuration = ([\d.]+)', text)[1])
	return times, clock


def opening(at):
	"""
	Cut like a film: a sound may begin before its picture (the quake, the birds, the running crowd, the torches) and one place
	runs on under several pictures.
	"""
	dusk, dark, split, fall, ages, anew, again, flee = (at[f"Slide{name}"] for name in ("0b", "0c", "1a", "1", "1d", "2", "2b", "3"))
	gate, stare, down = at["1"], at["2"], at["3"]
	return [
		# Peace. The birds fall silent one after another as the dusk begins, and the wind is there before it.
		bed("wheat_field_breeze", 6, 0, dusk + 6, -36, 1, 5), bed("morning_birds", 24, 0, dusk + 3.5, -33, 1, 5),
		bed("winter_wind", 4, dusk - 2.5, split + 0.5, -32, 6, 1.2), owl(dusk + 0.6, -33, 0.5), owl(dusk + 6.3, -36, -0.5), owl(dark - 0.9, -34, -0.6),
		# The thing in the dark wakes, the ground starts to roll, and the first crash falls while the picture is still black.
		one("pauliuw-beasts/audio/demon_growl.wav", dark + 5.4, -22, 0.55), *tremble(dark + 5.6, split, -34, -29, -23), *rubble(dark, (7.3, 7.9), -26),
		one("kenney-scifi-explosions/audio/explosion_crunch_0.wav", split - 1.1, -18, 0.55), one(impact("impactPunch_heavy")[1], split - 1.1, -17, 0.42),
		*rubble(split, (-0.8, -0.55, -0.3), -21, 0.55),
		# The earth opens with the picture. The rolling and the fire run on under both pictures and die in the wasteland.
		one("kenney-scifi-explosions/audio/explosion_crunch_0.wav", split, -15, 0.65), one(spell("earth", 3), split + 0.01, -15, 0.75),
		one(impact("impactPunch_heavy")[0], split, -14, 0.42), *rubble(split, (0.4, 0.7, 1.1, 1.6, 2.3, 3.3, 4.6), -20, 0.55),
		*tremble(split, ages + 1, -24, -25, -36), bed("outdoor_fire", 4, split - 0.2, ages + 4, -29, 0.6, 5),
		# The city goes: the first tower breaks before it is seen.
		one(spell("earth", 1), fall - 0.5, -16, 0.65), one(impact("impactPunch_heavy")[3], fall - 0.5, -17, 0.45), one(fight("inventory", "chainmail", 1)[0], fall + 0.4, -20, 0.5, -0.45),
		one(spell("earth", 2), fall + 4.6, -18, 0.6), one(fight("inventory", "chainmail", 2)[0], fall + 5.0, -21, 0.48, 0.45), one(spell("earth", 1), fall + 9.2, -21, 0.55),
		*rubble(fall, (-0.2, 0.8, 2.6, 5.4, 7.4, 9.8, 11.6), -18, 0.55),
		# Wind over what is left. The birds come back with the light, before the green land does.
		bed("winter_wind", 28, fall + 9, ages + 11.5, -32, 4, 4), bed("wheat_field_breeze", 12, ages + 8.5, again - 0.6, -35, 3, 1),
		bed("morning_birds", 40, ages + 9.4, again - 1.5, -35, 3.5, 0.5), bed("cave_drips", 10, anew + 0.3, anew + 8, -33, 1.5, 3),
		# They break off, and only then the ground stirs again. From here it does not stop until the gate.
		bed("winter_wind", 44, again - 1.4, gate + 5, -32, 1, 4), one(spell("earth", 2), again - 0.7, -20, 0.5), *tremble(again - 0.7, gate + 2, -32, -27, -34),
		*rubble(again, (0.6, 6.7), -26),
		# The second blow drives the crowd out before it is seen running. One pair of boots goes the other way.
		one(spell("earth", 1), flee - 1.35, -15, 0.55), one(impact("impactPunch_heavy")[4], flee - 1.35, -16, 0.4), *rubble(flee, (-0.9, -0.3, 0.6), -22),
		*(one(rpg(f"footstep_0{step % 10}")[0], flee - 0.8 + 0.3 * step + 0.05 * (step % 3), -21 - 0.7 * step, 1.05 + 0.06 * (step % 3), -0.7 if step % 2 else 0.6) for step in range(16)),
		*steps(flee, (4.7, 5.5, 6.3, 7.1, 7.9, 8.7), -20),
		# The gate's torches burn before the cut and all the way down. Something answers from below.
		bed("outdoor_fire", 7, flee + 8, at["end"], -32, 1.2, 0.4), one(rpg("cloth_1")[0], stare + 0.85, -25, 0.9), one(inventory("armor-light")[0], stare + 0.92, -27, 0.9),
		one("pauliuw-beasts/audio/demon_growl.wav", stare + 3.9, -28, 0.45), one(rpg("draw_knife_2")[0], down + 1.15, -19, 0.8, 0.2),
		*steps(down, (-0.3, 0.4, 1.0, 1.6, 2.2, 2.8, 3.4, 4.0), -19, 1.2),
	]


# Seconds from the blow that shatters the Anchor to the first picture of the ending: Main.VictoryScreenDelay less the hero's swing.
ANCHOR_LEAD = 5.0


def closing(at):
	"""The light races up through the keep, always a moment ahead of the picture, and the birds call it out into the morning. It
	begins before the story, with the hero's blow on the Anchor in the game itself (ANCHOR_LEAD), whose ringing, stones and light run on into the first picture."""
	anchor, nave, mines, cistern, prison, keep, hero, hills = (at[name] for name in ("1", "2", "3", "4", "5", "6", "7", "OutroSlide"))
	blow = anchor - ANCHOR_LEAD
	return [
		# The Anchor bursts like the game's crystals and falls in pieces for seconds; its light is the recorded magic of a healing, never a rush of air.
		one(impact("impactMetal_heavy")[0], blow, -19, 0.6), one(impact("impactPunch_heavy")[1], blow, -16, 0.4), one("kenney-scifi-explosions/audio/explosion_crunch_0.wav", blow + 0.02, -17, 0.5),
		one(GLASS[0], blow + 0.02, -15, 0.75, -0.3), one(GLASS[1], blow + 0.06, -16, 0.9, 0.3), one(GLASS[2], blow + 0.16, -19, 0.65), one(spell("earth", 1), blow + 0.1, -18, 0.5),
		one(ringing(GLASS[1], 8), blow + 0.05, -14, 0.7), one(ringing("kenney-scifi-explosions/audio/explosion_crunch_0.wav", 8), blow + 0.05, -15, 0.6),
		*(one(impact(("impactGlass_heavy", "impactGlass_medium", "impactGlass_light")[shard % 3])[shard % 5], blow + time, -20 - 0.35 * shard, 0.75 + 0.06 * (shard % 4), -0.6 if shard % 2 else 0.5)
			for shard, time in enumerate((0.45, 0.62, 0.8, 0.93, 1.15, 1.3, 1.6, 1.95, 2.4, 3.0, 3.6, 4.1, 4.45, 4.7))),
		*rubble(blow, (0.7, 1.2, 1.7, 2.5, 3.3), -19, 0.5), one(fight("inventory", "chainmail", 2)[0], blow + 0.5, -20, 0.45), one(fight("inventory", "chainmail", 1)[0], blow + 1.6, -23, 0.45),
		one(spell("healing", 14), blow + 0.5, -17, 0.8, 0, None, 0.4), one(spell("healing", 3), blow + 2.0, -18, 0.7, 0, None, 0.6), one(spell("healing", 4), blow + 3.3, -17, 0.6, 0, None, 0.7),
		# The stones that still fall in the first picture belong to the same blow.
		one(spell("earth", 2), anchor - 0.75, -17, 0.5), one(impact("impactPunch_heavy")[3], anchor - 0.7, -19, 0.45), *rubble(anchor, (-0.5, -0.25), -20, 0.5),
		one(spell("healing", 14), anchor + 1.2, -19, 0.75, 0, None, 0.8), *rubble(anchor, (0.9, 1.3, 1.9, 2.6, 3.8, 4.9), -19, 0.55), one(impact("impactGlass_medium")[2], anchor + 1.0, -25, 0.7, 0.4), one(impact("impactGlass_light")[1], anchor + 1.7, -27, 0.8, -0.4),
		*tremble(blow + 0.3, anchor + 1, -20, -20, -24), *tremble(anchor + 1, prison + 3, -25, -29, -38),
		one(spell("healing", 4), nave - 0.6, -19, 0.8), one(spell("healing", 14), nave + 2.8, -23, 0.75), *rubble(nave, (1.1, 2.6, 4.3), -24),
		one(spell("earth", 1), mines - 0.5, -15, 0.65), one(impact("impactPunch_heavy")[1], mines - 0.45, -16, 0.45), one(spell("healing", 3), mines + 2.6, -23, 0.8), *rubble(mines, (0.2, 1.0, 1.6, 2.7, 4.4), -21),
		bed("cave_drips", 11, cistern - 1.2, prison + 1, -30, 1, 1.5), one(spell("healing", 12), cistern - 0.4, -20, 0.8), one(spell("healing", 4), cistern + 3.0, -24, 0.75),
		one(rpg("metal_latch")[0], prison - 0.35, -20, 0.75, -0.35), one(fight("inventory", "chainmail", 2)[0], prison - 0.2, -19, 0.6, -0.3), one(impact("impactPlate_medium")[1], prison + 0.5, -23, 0.6, -0.3, 0.3),
		one(spell("healing", 14), prison + 1.2, -22, 0.8), *rubble(prison, (3.2,), -26),
		# Morning, heard from inside the prison first, then one place until the end.
		bed("morning_birds", 32, keep - 1.8, at["end"], -34, 2.5, 1), bed("wheat_field_breeze", 14, keep - 1, at["end"], -35, 2, 1), *steps(keep, (0.25, 0.9, 1.55, 2.2, 2.85), -20),
		one(inventory("armor-light")[0], hero + 0.25, -22, 0.95),
	]


# A story's soundtrack: its sequence and its layers, placed by the starts of the beats. It is as long as the beats together, so render it
# again after changing a beat's duration. Levels are absolute, so a quiet village stays quiet beside the earth splitting open. They leave room
# for the narrator, who speaks at about -22 dB. Places are recordings; nothing here is generated, sweeps past or rings like a bell.
# "anchor" is what the closing sounds like before its first picture, with enough of what follows for the two to fade into each other.
STORY = {"opening": ("opening_cutscene", opening, 0, None), "closing": ("closing_dawn_cutscene", closing, 0, None), "anchor": ("closing_dawn_cutscene", closing, ANCHOR_LEAD, 3.0)}
_loaded = {}




# The halls a sound rings through: seconds until the echo is gone, and its level in dB beside the sound itself.
HALLS = {"great_door_swing": (2.2, -9), "great_door_slam": (3.6, -3), "great_door_open": (2.8, -6), "loot_rare": (1.2, -8), "loot_unique": (2.4, -5)}


def envelope(samples, seconds):
	window = int(seconds * RATE)
	return np.sqrt(np.convolve(samples ** 2, np.ones(window) / window, "same"))


def load(clip):
	"""The recording without its leading and trailing silence, leveled by its loudest 20 ms."""
	if callable(clip):
		samples = clip()
		return samples / envelope(samples, 0.02).max()
	if clip not in _loaded:
		raw = subprocess.run(["ffmpeg", "-loglevel", "error", "-i", str(ROOT / "assets" / clip), "-ac", "1", "-ar", str(RATE),
			"-f", "f32le", "-"], capture_output=True, check=True).stdout
		samples = np.frombuffer(raw, np.float32).astype(float)
		level = envelope(samples, 0.005)
		heard = np.nonzero(level > level.max() * 0.03)[0]
		samples = samples[max(0, heard[0] - 100):heard[-1] + 400]
		_loaded[clip] = samples / envelope(samples, 0.02).max()
	return _loaded[clip]


def render(recipe, take):
	parts = []
	for index, (clips, pitch, gain, at, length) in enumerate(recipe):
		clip = clips[(take + index) % len(clips)]
		if isinstance(clip, tuple):
			clip, own_pitch = clip
			pitch *= own_pitch
		source = load(clip)
		voice = resampled(source, np.arange(0, len(source) - 1, pitch))
		if length:
			voice = voice[:int(length * RATE)] * np.linspace(1, 0, int(length * RATE))[:len(voice)]
		parts.append((int(at * RATE), voice * 10 ** (gain / 20)))
	mix = np.zeros(max(start + len(voice) for start, voice in parts) + 400)
	for start, voice in parts:
		mix[start:start + len(voice)] += voice
	heard = np.nonzero(np.abs(mix) > np.abs(mix).max() * 0.002)[0]
	return mix[:heard[-1] + 400] * PEAK / np.abs(mix).max()


def echoing(samples, seconds, level):
	"""The sound in a great stone hall: a few answers from far walls, then an echo that darkens as it dies, as stone and air take the high notes first."""
	along = np.arange(int(seconds * RATE)) / RATE
	random = np.random.default_rng(7)
	answers = np.zeros(len(along))
	for low, high, life in ((60, 400, 1.0), (400, 1200, 0.7), (1200, 3000, 0.4)):
		spectrum = np.fft.rfft(random.standard_normal(len(along)))
		tones = np.fft.rfftfreq(len(along), 1 / RATE)
		band = np.fft.irfft(spectrum * ((tones >= low) & (tones < high)), len(along))
		answers += band / np.sqrt(np.sum(band ** 2)) * 10 ** (-6.9 * along / (seconds * life) / 2.3) * life
	answers *= np.minimum(1, along / 0.03)
	answers /= np.sqrt(np.sum(answers ** 2))
	for wall, strength in ((0.13, 0.5), (0.29, 0.35), (0.47, 0.22)):
		answers[int(wall * RATE)] += strength
	size = len(samples) + len(answers)
	echo = np.fft.irfft(np.fft.rfft(samples, size) * np.fft.rfft(answers, size), size)
	mix = echo * 10 ** (level / 20) + np.pad(samples, (0, len(answers)))
	mix[-RATE // 4:] *= np.linspace(1, 0, RATE // 4)
	heard = np.nonzero(np.abs(mix) > np.abs(mix).max() * 0.002)[0]
	return mix[:heard[-1] + 1] * PEAK / np.abs(mix).max()


def place(clip, start, seconds):
	"""A stretch of a recording in stereo, at 1 on average. A lone snap or drop far above the rest is rounded off, so none startles."""
	raw = subprocess.run(["ffmpeg", "-loglevel", "error", "-ss", str(start), "-t", str(seconds), "-i", str(ROOT / "assets" / clip), "-ac", "2", "-ar", str(RATE),
		"-f", "f32le", "-"], capture_output=True, check=True).stdout
	samples = np.frombuffer(raw, np.float32).astype(float).reshape(-1, 2)
	samples = np.tanh(samples / np.sqrt(np.mean(samples ** 2)) / 5)
	return samples / np.sqrt(np.mean(samples ** 2))


def scene(name):
	"""A story's soundtrack in stereo, at the levels its recipe names."""
	sequence, recipe, lead, until = STORY[name]
	at, seconds = starts(sequence)
	# Everything is mixed from the earliest lead on, then cut, so two cuts of one story match where they meet.
	early = ANCHOR_LEAD
	mix = np.zeros((int((early + seconds) * RATE), 2))
	for kind, clip, *values in recipe({**at, "end": seconds}):
		if kind == "bed":
			start, begin, length, level, rise, fall, pan = values
			voice = place(clip, start, length)
			if len(voice) < (length - 0.1) * RATE:
				sys.exit(f"{name}: {clip} is too short for {length:.1f} s from {start} s.")
			along = np.arange(len(voice)) / RATE
			voice = voice * (np.minimum(1, along / rise) * np.minimum(1, along[::-1] / fall))[:, None]
		else:
			begin, level, pitch, pan, length, rise = values
			source = load(clip)
			voice = resampled(source, np.arange(0, len(source) - 1, pitch))
			voice = voice[:int(length * RATE)] if length else voice
			tail = min(len(voice), int((1.5 if rise else 0.08) * RATE))
			voice[-tail:] *= np.linspace(1, 0, tail)
			if rise:
				voice *= np.minimum(1, np.arange(len(voice)) / (rise * RATE))
			voice = np.stack([voice, voice], 1)
		voice = voice * 10 ** (level / 20) * (min(1, 1 - pan), min(1, 1 + pan))
		first = max(0, int((begin + early) * RATE))
		voice = voice[:len(mix) - first]
		mix[first:first + len(voice)] += voice
	mix = mix[int((early - lead) * RATE):int((early + (until or seconds)) * RATE)]
	rise = int(0.02 * RATE) if lead or not mix[0].any() else int(0.5 * RATE)
	mix[:rise] *= np.linspace(0, 1, rise)[:, None]
	tail = int((2.0 if until else 0.3) * RATE)
	mix[-tail:] *= np.linspace(1, 0, tail)[:, None]
	# Rounds off the peaks of a crash and leaves everything quieter as it is.
	return np.tanh(mix / 0.9) * 0.9


def write(path, samples):
	with wave.open(str(path), "wb") as out:
		out.setnchannels(1 if samples.ndim == 1 else 2)
		out.setsampwidth(2)
		out.setframerate(RATE)
		out.writeframes((samples * 32767).astype("<i2").tobytes())


def encode(names):
	"""Writes the story soundtracks as Ogg Vorbis, in one start of Blender."""
	with tempfile.TemporaryDirectory() as folder:
		for name in names:
			write(Path(folder) / f"{name}.wav", scene(name))
		pairs = [(f"{folder}/{name}.wav", str(OUT / f"story_{name}.ogg")) for name in names]
		code = (f"import aud\nfor source, target in {pairs!r}: aud.Sound(source).write(target, {RATE}, aud.CHANNELS_STEREO, aud.FORMAT_FLOAT32, "
			"aud.CONTAINER_OGG, aud.CODEC_VORBIS, 128000)")
		subprocess.run([BLENDER, "--background", "--factory-startup", "--python-exit-code", "1", "--python-expr", code], check=True, capture_output=True)


def main():
	OUT.mkdir(exist_ok=True)
	names = sys.argv[1:] or [*RECIPES, *STORY]
	for name in names:
		if name in STORY:
			continue
		for take in range(TAKES):
			samples = render(RECIPES[name], take)
			write(OUT / f"{name}_{take}.wav", echoing(samples, *HALLS[name]) if name in HALLS else samples)
		print(f"{name} {TAKES} takes")
	scenes = [name for name in names if name in STORY]
	if scenes:
		encode(scenes)
		print("story:", *scenes)


if __name__ == "__main__":
	main()
