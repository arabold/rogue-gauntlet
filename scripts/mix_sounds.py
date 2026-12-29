#!/usr/bin/env python3
"""Builds the sound effects that need more than one recording: assets/mixed-sounds/<name>_<take>.wav.

Each recipe layers recordings from the packs under assets/ with air and crackle made from noise (docs/audio-system.md). A layer picks take N from its list for
the mix's take N, so the mixes vary as their sources do. Run it after changing a recipe, then import the project:

  .venv/bin/python scripts/mix_sounds.py [name...]

Needs ffmpeg and numpy (the main checkout's .venv has it).
"""
import subprocess
import sys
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
RAT = "qubodup-squeaky-rat/audio/qubodupSqueakyRat"
RINGING = blades(4, 5, 6, 9, 36)
GLASS = pack("comigo-breaking-glass", "break_glass_", "1.wav", "2.wav", "3.wav")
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


def placed(clip, peak, tail, pitch, backwards, take):
	"""The recording behind `hit`."""
	pitch *= (1, 1.05, 0.95, 1.03, 0.97)[take]
	source = load(clip)[::-1] if backwards else load(clip)
	voice = np.interp(np.arange(0, len(source) - 1, pitch), np.arange(len(source)), source)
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


def drawn(clip, start, length, pitch, take):
	"""The recording behind `moan`."""
	source = load(clip)[int(start * RATE):]
	count = int(length * RATE)
	along = np.linspace(0, 1, count)
	voice = np.interp(np.cumsum(pitch * (1.06 - 0.2 * along)), np.arange(len(source)), source)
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
	voice = np.interp(np.cumsum(pitch * (1 - sink * along)), np.arange(len(source)), source)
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
	voice = np.interp(np.arange(count) * pitch, np.arange(len(source)), source)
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
	voice = np.interp(np.arange(count) * pitch, np.arange(len(source)), source)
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


def deeper(pitch, layers):
	"""The same sound from a larger body: every layer lower and slower by `pitch`."""
	return [(clips, own * pitch, gain, at / pitch, length and length / pitch) for clips, own, gain, at, length in layers]


def later(seconds, layers):
	"""Every layer starts `seconds` later: a large body takes that long from the killing blow to the floor."""
	return [(clips, pitch, gain, at + seconds, length) for clips, pitch, gain, at, length in layers]


BITE = [layer(fight("NPC/beetle", "bite-small", "", 2, 3), 0.9, length=0.16), layer(fight("NPC/slime", "slime", 3, 10, 6, 8, 9), 1, -2, 0.03, 0.2),
	layer(impact("impactPunch_medium"), 1.3, -8, 0.02, 0.1), hiss(spell("healing", 5), (0.5, 0.56, 0.48, 0.6, 0.52), 0.5, 0.16, 3, 0.02)]

SPIRIT = "brainclaim-ghost/audio/sad_lonely_ghost.wav"
HOWLS = fight("NPC/shade", "shade", 12, 13, 12, 13, 11)

RECIPES = {
	# The heavier the weapon, the longer and deeper the air it moves. Recorded swings only.
	"swing_light": [layer(medieval("swing_dagger", 5), 1.1)],
	"swing_medium": [layer(medieval("swing_sabre", 5))],
	"swing_heavy": [layer(medieval("swing_axe", 5), 0.85), layer(medieval("swing_katana", 5), 0.8, -2, 0.02)],
	"swing_giant": [layer(medieval("swing_axe", 5), 0.65), layer(medieval("swing_katana", 5), 0.65, -1, 0.04)],
	# Steel on steel, ringing on: the reward for a parry.
	"parry": [layer(medieval("blade_clash", 10)), layer(pack("starninjas-sword", "sword_clash_", *[f"{take}.ogg" for take in range(1, 11)]), 1, -5),
		layer(RINGING, 0.85, -7)],
	"shield_block": [layer(SHIELD), layer(medieval("haft_knock", 7), 0.9, -4), layer(medieval("blade_clash", 10), 0.9, -3)],
	"guard_break": [layer(medieval("mace_clash", 6), 0.75), layer(SHIELD, 0.8, -1), layer(BREAKS, 0.8, -5, 0.02),
		layer(RINGING, 0.7, -9, 0.02)],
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
	# Frozen crystals breaking apart: the crack, then splinters landing.
	# Nothing but breaking glass: the crystals burst, then their shards patter down, ever smaller.
	"ice_shatter": [layer(GLASS), layer(GLASS, 1.25, -3, 0.03)] + [layer(GLASS, 1.5 + 0.35 * (shard % 3), -6 - 1.2 * shard, at, 0.09)
		for shard, at in enumerate((0.09, 0.14, 0.17, 0.25, 0.29, 0.37, 0.48, 0.55, 0.7))],
	# A door swings on squeaking hinges; a chest is the same wood, smaller, with a latch and no squeak.
	"door_open": [layer(rpg("door_open_1", "door_open_2")), layer(rpg("creak_1", "creak_2", "creak_3"), 0.7, -3, 0.15)],
	"door_close": [layer(rpg("creak_2", "creak_1"), 0.85, -9), layer(rpg("door_close_1", "door_close_2", "door_close_3", "door_close_4"), 1, 0, 0.12)],
	"chest_open": [layer(rpg("metal_latch"), 0.85, -5), layer(rpg("door_open_1", "door_open_2"), 1.2, 0, 0.06)],
	"item_pickup": [layer(rpg("handle_small_leather", "handle_small_leather_2")), layer(impact("impactSoft_medium"), 1.2, -3, 0.03, 0.15)],
	# Something hidden shows itself: the same glimmer for both, over a trap's mechanism or a wall's stones.
	"reveal_trap": [hit(spell("healing", 6), 0.12, 0, 0.9, 0.5), layer(rpg("metal_latch"), 0.7, -4, 0.1), layer(impact("impactMining"), 0.8, -8, 0.12, 0.2)],
	"reveal_secret": [hit(spell("healing", 6), 0.2, 0, 0.75, 0.8)]
		+ [layer(impact("impactMining"), 0.55 + 0.05 * stone, -4 - 2 * stone, 0.08 + 0.13 * stone, 0.25) for stone in range(4)] + [layer(impact("impactPunch_heavy"), 0.5, -6, 0.5, 0.3)],
	# Two beasts at once and slowed down, so neither reads as a grunt.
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
	"ghoul_growl": [layer([(f"{GROWL}yucky_beast_{number}.wav", pitch) for number, pitch in ((4, 0.95), (6, 1.05), (5, 1), (4, 1.1), (6, 0.95))])],
	"mimic_growl": [layer([(f"{GROWL}yucky_beast{number}.wav", pitch) for number, pitch in (("_1", 0.7), ("_2", 0.7), ("_3", 0.78), ("", 0.6), ("_2", 0.78))])],
	"gargoyle_growl": [layer([(f"{MONSTER}{number}.wav", pitch) for number, pitch in ((12, 0.7), (9, 0.72), (16, 0.75), (12, 0.8), (9, 0.65))]), layer(impact("impactMining"), 0.5, -14, 0, 0.2)],
	"demon_growl": [layer([(f"{GROWL}demon_growl.wav", pitch) for pitch in (1, 1.08, 0.93, 1.04, 0.96)], length=1.5)],
	# The recording clicks almost above hearing; at a third of its speed it chatters. It announces the pounce, so it
	# is over when the spider leaves the ground, a quarter of a second in.
	"spider_chatter": [warning("spookymodem-spider/audio/chattering.wav", (2.7, 1.7, 1.85, 0.5, 0.7), 0.28, 0.36, press=5),
		warning("spookymodem-spider/audio/chattering.wav", (2.3, 2.85, 0.25, 1.55, 2.0), 0.28, 0.42, press=5)],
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
	"eat": [layer(BREAKS, 1.5, -5, 0.05, 0.08), layer(BREAKS, 1.35, -7, 0.27, 0.08), layer(inventory("cloth"), 1.2, -9, 0, 0.2)],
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

	# What takes hold of a body. Healing swells until its energy reaches the hero, 0.75 s in.
	"healing": [hit(spell("healing", 3), 0.55), hit(spell("healing", 12), 0.72, -6), layer(impact("impactSoft_heavy"), 0.5, -6, 0.76, 0.25)],
	"blessing": [hit(spell("healing", 4), 0.25)],
	"affliction": [hit(spell("plant", 3), 0.12, 0, 0.8, 0.4)],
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
	"lightning_strike": [hit(spell("lightning", 4), 0.02, tail=0.9)],
	"arcane_hit": [hit(sampler("arcane_impact_04"), 0.03, tail=0.45), layer(impact("impactSoft_medium"), 1.1, -4)],
	"earth_burst": [layer(impact("impactPunch_heavy"), 0.4, 2), layer(impact("impactMining"), 0.6, 0, 0.02, 0.3), layer(impact("impactMining"), 0.8, -5, 0.15, 0.25),
		layer(crackle(50, 0.6, 700), gain=-9, at=0.2)],
	"goo_splash": [layer(SLIMES, 0.85), layer(impact("impactSoft_heavy"), 0.8, -4), layer(inventory("bubble", "bubble2", "bubble3"), 0.7, -7, 0.1, 0.2)],

	# How monsters attack without a weapon.
	# Teeth sinking in, in place of the body blow: a quick snap and the wet of the wound under a hiss. A large mouth is deeper.
	"bite_hit": BITE,
	"bite_hit_large": deeper(0.75, BITE),
	# Two quick cuts through the air, one claw after the other, with no blade in them; the hit has its own sound.
	"claw_swipe": [layer(medieval("swing_dagger", 5), 0.72), layer(medieval("swing_seax", 5), 0.75, -4, 0.045)],
	# What strikes the hero may be a claw, a tooth or a mace: a body blow and torn cloth, never a blade.
	# The hero's voice, as recorded but a little deeper: one cry a take, never layered.
	"hero_ouch": [layer(pack("haeldb-yells", "", "3grunt3.wav", "3grunt5.wav", "1yell9.wav", "3grunt4.wav", "1yell16.wav"), 0.88)],
	"hero_strain": [layer(pack("qubodup-strain", "strain_", "01.wav", "03.wav", "06.wav", "09.wav", "14.wav"), 0.86)],
	"hero_death": [layer(pack("haeldb-yells", "", "yell2.wav", "yell3.wav", "2yell9.wav", "yell5.wav", "yell6.wav"), 0.95)],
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
	"hit_hero": [layer(BREAKS, 0.95, length=0.18), layer(impact("impactPunch_medium"), 1.05, 0, length=0.2),
		layer(rpg("cloth_4"), 1.2, -8, 0.01, 0.15)],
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
	"goo_gather": [layer(SLIMES, 0.6 + 0.05 * run, -1.5 * (run % 2), 0.24 * run, 0.35) for run in range(5)] + [layer(inventory("bubble", "bubble2", "bubble3"), 0.6, -6, 0.5)],
	"goo_slap": [layer(SLIMES, 0.6), layer(impact("impactSoft_heavy"), 0.55), layer(impact("impactPunch_heavy"), 0.5, -3, 0, 0.3)],
	"goo_rise": [layer(SLIMES, 0.95 + 0.07 * pull, -1.5 * pull, at, 0.3) for pull, at in enumerate((0, 0.4, 0.85, 1.3))] + [layer(inventory("bubble", "bubble2", "bubble3"), 0.9, -7, 0.2)],
	"goo_split": [layer(SLIMES, 1.1, -3, 0, 0.3), layer(SLIMES, 0.9, 0, 0.66, 0.3), layer(impact("impactSoft_medium"), 0.8, -4, 0.66)],
	# Leather wings beating, without the air they move.
	"bat_flutter": [layer(rpg("cloth_1", "cloth_2", "cloth_3", "cloth_4"), 1.45 + 0.1 * (beat % 2), -2 * (beat % 2) - 0.6 * beat, 0.1 * beat, 0.09) for beat in range(9)],
	# Heavy chains pulled taut, then one breaking and its loose end falling. Kept low and short, so it does not ring like a bell.
	"chain_strain": [layer(fight("inventory", "chainmail", 1, 2), 0.55, 0, 0, 0.5), layer(impact("impactPlate_heavy"), 0.55, -4, 0.04, 0.2), layer(impact("impactPunch_heavy"), 0.6, -2, 0.02, 0.2)],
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

	# Doors, gates and traps.
	"gate_open": [layer(rpg("metal_latch"), 0.6, -2), layer(medieval("mace_clash", 6), 0.5, -8, 0.05), layer(rpg("creak_1", "creak_2", "creak_3"), 0.55, 1, 0.12),
		layer(fight("inventory", "chainmail", 1, 2), 0.6, -6, 0.2)],
	"gate_close": [layer(impact("impactMetal_heavy"), 0.6), layer(impact("impactPunch_heavy"), 0.5, 1), layer(impact("impactPlate_heavy"), 0.6, -3, 0.01),
		layer(fight("inventory", "chainmail", 1, 2), 0.6, -8, 0.08)],
	"plate_click": [layer(rpg("metal_click"), 0.7), layer(impact("impactMining"), 1, -6, 0.02, 0.12)],
	"spikes": [layer(rpg("draw_knife_1", "draw_knife_2", "draw_knife_3"), 1.2), layer(impact("impactMetal_medium"), 1, -3, 0.06), layer(medieval("blade_clash", 10), 1.1, -6, 0.06)],
	"dart": [layer(rpg("metal_click"), 1.1, -4), layer(medieval("bolt_pass", 3), 1.4, 0, 0.02, 0.2)],
}
_loaded = {}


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
		voice = np.interp(np.arange(0, len(source) - 1, pitch), np.arange(len(source)), source)
		if length:
			voice = voice[:int(length * RATE)] * np.linspace(1, 0, int(length * RATE))[:len(voice)]
		parts.append((int(at * RATE), voice * 10 ** (gain / 20)))
	mix = np.zeros(max(start + len(voice) for start, voice in parts) + 400)
	for start, voice in parts:
		mix[start:start + len(voice)] += voice
	heard = np.nonzero(np.abs(mix) > np.abs(mix).max() * 0.002)[0]
	return mix[:heard[-1] + 400] * PEAK / np.abs(mix).max()


def main():
	OUT.mkdir(exist_ok=True)
	for name in sys.argv[1:] or RECIPES:
		for take in range(TAKES):
			with wave.open(str(OUT / f"{name}_{take}.wav"), "wb") as out:
				out.setnchannels(1)
				out.setsampwidth(2)
				out.setframerate(RATE)
				out.writeframes((render(RECIPES[name], take) * 32767).astype("<i2").tobytes())
		print(name, TAKES, "takes")


if __name__ == "__main__":
	main()
