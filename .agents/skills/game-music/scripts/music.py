#!/usr/bin/env python3
"""Turn Rogue Gauntlet's own theme into looping game music with Lyria.

A track file in ../tracks names the tempo, the plan of 8-bar blocks and the arranging prompt. The stages run in order and
keep their work in /tmp/rg-music/<track>/ (`--work` changes it), outside the repository:

  sketch    plays the theme and chords with a plain synth, as the timeline Lyria must keep
  generate  sends sketch and prompt to Lyria (PAID, about $0.10 per take; needs --spend)
  loop      cuts a seamless loop that starts on the theme, softens the drum and sets the loudness
  check     measures whether the theme can be found in the take, and the loop's level and join
  export    encodes the loop to the track's Ogg Vorbis file in assets/
  page      builds one self-contained listening page from several tracks' loops
"""

from __future__ import annotations

import argparse
import base64
import datetime
import html
import json
import re
import subprocess
import sys
import tempfile
import warnings
from pathlib import Path

import numpy as np
from scipy.io import wavfile
from scipy.ndimage import uniform_filter1d
from scipy.signal import butter, sosfiltfilt, stft

SKILL = Path(__file__).resolve().parents[1]
REPO = SKILL.parents[2]
TRACKS = SKILL / "tracks"
RATE = 48000
BLOCK_BARS, BEATS = 8, 4
BLEND = 2.5  # seconds of crossfade at the join
LOUDNESS = -16.0  # LUFS; MusicProfile.GainDb places the track in the mix
STEPS = dict(C=0, D=2, E=4, F=5, G=7, A=9, B=11)
BLENDER = "/Applications/Blender.app/Contents/MacOS/Blender"


def midi(name: str) -> int:
    step, accidental, octave = re.fullmatch(r"([A-G])([#b]?)(\d)", name).groups()
    return STEPS[step] + {"": 0, "#": 1, "b": -1}[accidental] + 12 * (int(octave) + 1)


def hertz(note: float) -> float:
    return 440 * 2 ** ((note - 69) / 12)


def db(signal) -> float:
    return 20 * np.log10(np.sqrt(np.mean(np.square(signal))) + 1e-9)


class Track:
    """One track file, its theme and its working files."""

    def __init__(self, name: str, work: Path):
        self.name, self.file = name, TRACKS / f"{name}.json"
        self.data = json.loads(self.file.read_text())
        self.theme = json.loads((TRACKS / "theme.json").read_text())
        self.beat = 60 / self.data["bpm"]
        self.bar = self.beat * BEATS
        self.dir = work / name
        self.dir.mkdir(parents=True, exist_ok=True)
        self.sketch, self.take, self.loop = (self.dir / f"{part}.wav" for part in ("sketch", "take", "loop"))

    def phrases(self):
        """(start beat, notes) of every block that plays the melody; a head is its first half."""
        for i, (kind, shift) in enumerate(self.data["plan"]):
            if kind == "rest":
                continue
            limit = BLOCK_BARS * BEATS / (2 if kind == "head" else 1)
            beat, notes = 0, []
            for name, length in self.theme["melody"]:
                if beat >= limit:
                    break
                notes.append((midi(name) + shift, length))
                beat += length
            yield i * BLOCK_BARS * BEATS, notes


def read(path: Path):
    with warnings.catch_warnings():
        warnings.simplefilter("ignore", wavfile.WavFileWarning)  # Lyria's provenance chunk
        rate, data = wavfile.read(path)
    if rate != RATE:
        sys.exit(f"{path}: expected {RATE} Hz, got {rate}")
    return data.astype(np.float64) / 32768


def write(path: Path, data) -> None:
    wavfile.write(path, RATE, (np.clip(data, -1, 1) * 32767).astype(np.int16))


def tone(note: float, seconds: float, harmonics: int, attack: float, decay: float = 0):
    """A plain additive tone: enough for Lyria to read the pitch, with no character for it to copy."""
    t = np.arange(int(seconds * RATE)) / RATE
    wave = sum(np.sin(2 * np.pi * hertz(note) * k * t) / k ** 1.5 for k in range(1, harmonics + 1))
    shape = np.minimum(1, t / attack) * np.minimum(1, (seconds - t) / 0.06)
    return wave * shape * (np.exp(-t / decay) if decay else 1)


def sketch(track: Track, _args) -> None:
    beats = len(track.data["plan"]) * BLOCK_BARS * BEATS
    out = np.zeros(int((beats * track.beat + 2) * RATE))

    def place(beat, length, note, gain, **shape):
        start, wave = int(beat * track.beat * RATE), tone(note, length * track.beat, **shape)
        out[start:start + len(wave)] += wave * gain

    for start, notes in track.phrases():
        for note, length in notes:
            place(start, length - .06, note, .30, harmonics=6, attack=.04)
            start += length
    for block, (kind, _) in enumerate(track.data["plan"]):
        for bar, chord in enumerate(track.theme["rest_chords" if kind == "rest" else "melody_chords"]):
            at = (block * BLOCK_BARS + bar) * BEATS
            for i, name in enumerate(chord.split()):
                if track.data["pulse"]:
                    for eighth in range(2 * BEATS):
                        place(at + eighth / 2, .45, midi(name), .13 if eighth % 4 else .18, harmonics=8, attack=.006, decay=.12)
                else:
                    place(at, BEATS - .05, midi(name), .10, harmonics=8, attack=.15)
    out *= .6 / np.abs(out).max()
    write(track.sketch, np.stack([out, out], 1))
    print(f"{track.sketch}: {len(out) / RATE:.0f} s")


def generate(track: Track, args) -> None:
    if not args.spend:
        sys.exit("Each take costs about $0.10. Get the user's OK, then add --spend.")
    if track.take.exists() and not args.force:
        sys.exit(f"{track.take} exists; move it away or add --force.")
    import requests
    sys.path.insert(0, str(SKILL.parent / "game-cutscenes/scripts"))
    from generate_vo import load_gemini_key
    reply = requests.post(
        "https://generativelanguage.googleapis.com/v1beta/interactions", timeout=420,
        headers={"x-goog-api-key": load_gemini_key(), "Api-Revision": "2026-05-20"},
        json={"model": "lyria-4",
              "input": [{"type": "text", "text": track.data["prompt"]},
                        {"type": "audio", "mime_type": "audio/wav", "data": base64.b64encode(track.sketch.read_bytes()).decode()}],
              "response_format": {"type": "audio", "mime_type": "audio/wav"}})
    if not reply.ok:
        sys.exit(f"HTTP {reply.status_code}: {reply.text[:400]}")
    result = reply.json()
    parts = [part for step in result.get("steps", []) if step.get("type") == "model_output" for part in step.get("content", [])]
    audio = next((part["data"] for part in parts if part.get("type") == "audio"), None)
    if not audio:
        sys.exit(f"No audio returned: {json.dumps(result)[:400]}")
    track.take.write_bytes(base64.b64decode(audio))
    (track.dir / "take.txt").write_text("".join(part.get("text", "") for part in parts))
    track.data["source"] = {"model": "lyria-4", "date": datetime.date.today().isoformat(), "interaction_id": result.get("id")}
    track.file.write_text(json.dumps(track.data, indent="\t", ensure_ascii=False))
    print(f"{track.take}: {len(read(track.take)) / RATE:.0f} s")


def find_join(mono, seconds: float, latest: float):
    """The start whose surroundings best match the music `seconds` later, as (similarity, start, end) in samples."""
    hop = 1024
    freq, _, spectrum = stft(mono, RATE, nperseg=4096, noverlap=4096 - hop)
    power, edges = np.abs(spectrum), np.geomspace(60, 10000, 49)
    bands = [power[(freq >= a) & (freq < b)] for a, b in zip(edges, edges[1:])]
    level = np.log(np.stack([band.mean(0) for band in bands if len(band)]) + 1e-4)
    level -= level.mean(1, keepdims=True)
    fps = RATE / hop
    span, best = int(4 * fps), (-1, 0, 0)
    for start in np.arange(3, latest, .1):
        i = int(start * fps)
        for nudge in range(-3, 4):
            j = int(round((start + seconds) * fps)) + nudge
            a, b = level[:, i - span // 2:i + span], level[:, j - span // 2:j + span]
            if a.shape == b.shape:
                best = max(best, (float((a * b).sum() / np.sqrt((a * a).sum() * (b * b).sum())), i * hop, j * hop))
    match, start, end = best
    reference = mono[start:start + RATE]
    end += max(range(-1200, 1201, 4), key=lambda d: float(reference @ mono[end + d:end + d + RATE]))
    return match, start, end


def soften_drum(data, limit: float):
    """Turns down hits below 110 Hz by up to `limit` dB, leaving the sustained bass and everything above alone."""
    pad = RATE  # the loop is cyclic, so filter it with its own neighbours
    ring = np.concatenate([data[-pad:], data, data[:pad]])
    low = sosfiltfilt(butter(4, 110, "low", fs=RATE, output="sos"), ring, axis=0)
    level = 10 * np.log10(uniform_filter1d((low ** 2).mean(1), int(.05 * RATE)) + 1e-9)
    over = level - (np.median(level) + 1)
    gain = uniform_filter1d(-np.clip(over, 0, limit), int(.03 * RATE))
    return (ring + low * (10 ** (gain / 20) - 1)[:, None])[pad:-pad]


def loudness(path: Path):
    """Integrated LUFS and true peak in dB."""
    log = subprocess.run(["ffmpeg", "-hide_banner", "-nostats", "-i", str(path), "-af", "ebur128=peak=true", "-f", "null", "-"],
                         capture_output=True, text=True, check=True).stderr
    summary = log[log.rindex("Summary:"):]
    return float(re.search(r"I:\s+(-?[\d.]+)", summary)[1]), float(re.search(r"Peak:\s+(-?[\d.]+)", summary)[1])


def loop(track: Track, _args) -> None:
    data = read(track.take)
    mono, seconds = data.mean(1), track.data["loop_bars"] * track.bar
    match, start, end = find_join(mono, seconds, min(BLOCK_BARS * track.bar, len(mono) / RATE - seconds - BLEND - 3))
    size = int(BLEND * RATE)
    head, tail = data[start:start + size], data[end:end + size]
    angle = np.linspace(0, np.pi / 2, size)[:, None]
    related = max(0, np.corrcoef(head.mean(1), tail.mean(1))[0, 1])  # keeps the level flat across related material
    out = data[start:end].copy()
    out[:size] = (head * np.sin(angle) + tail * np.cos(angle)) / np.sqrt(1 + related * np.sin(2 * angle))
    # The block after the loop repeats the first one, so begin there: the theme opens the track and the join hides inside it.
    out = np.roll(out, start + int(.1 * RATE) - int(seconds * RATE), axis=0)
    if track.data["soften_drum_db"]:
        out = soften_drum(out, track.data["soften_drum_db"])
    write(track.loop, out / max(1, np.abs(out).max()))
    level, peak = loudness(track.loop)
    gain = min(LOUDNESS - level, -1 - peak)
    write(track.loop, out / max(1, np.abs(out).max()) * 10 ** (gain / 20))
    (track.dir / "loop.json").write_text(json.dumps({"join": (start + int(.1 * RATE)) / RATE, "match": match}))
    print(f"{track.loop}: {len(out) / RATE:.1f} s, join at {start / RATE:.1f} s, similarity {match:.2f}")


def check(track: Track, _args) -> None:
    mono = read(track.take).mean(1)
    freq, time, spectrum = stft(mono, RATE, nperseg=8192, noverlap=8192 - 2048)
    power, chroma = np.abs(spectrum), np.zeros((12, spectrum.shape[1]))
    for note in range(50, 88):
        near = (freq > hertz(note) * .97) & (freq < hertz(note) * 1.03)
        chroma[note % 12] += power[near].max(0)
    chroma = np.log(chroma + 1e-6)
    chroma -= chroma.mean(0)

    def score(notes, start, offset):
        total = beat = 0
        for note, length in notes:
            a, b = ((start + at) * track.beat + offset for at in (beat, beat + length))
            total += chroma[note % 12, (time >= a + .1) & (time < b)].mean() * length
            beat += length
        return total / beat

    random = np.random.default_rng(1)
    for start, notes in track.phrases():
        offset = max(np.arange(-.4, .41, .05), key=lambda o: score(notes, start, o))
        real, pitches = score(notes, start, offset), [note for note, _ in notes]
        shuffled = [score(list(zip(random.permutation(pitches), (length for _, length in notes))), start, offset) for _ in range(200)]
        print(f"theme at bar {start // BEATS + 1}: beats {np.mean(real > np.array(shuffled)) * 100:.0f}% of shuffled melodies")
    if track.loop.exists():
        data = read(track.loop)
        level, peak = loudness(track.loop)
        block = int(BLOCK_BARS * track.bar * RATE)
        levels = [db(data[i:i + block]) for i in range(0, len(data) - block // 2, block)]
        step = np.abs(np.diff(data.mean(1)))
        wrap = abs(data[0].mean() - data[-1].mean())
        print(f"loop: {level:.1f} LUFS, peak {peak:.1f} dB, 8-bar levels {min(levels):.1f}..{max(levels):.1f} dB, "
              f"wrap step {wrap:.3f} (usual loud step {np.quantile(step, .999):.3f})")


def export(track: Track, _args) -> None:
    """Blender's FFmpeg carries the real Vorbis encoder that Homebrew's lacks."""
    target = REPO / track.data["output"]
    target.parent.mkdir(parents=True, exist_ok=True)
    code = (f"import aud; aud.Sound({str(track.loop)!r}).write({str(target)!r}, {RATE}, aud.CHANNELS_STEREO, aud.FORMAT_FLOAT32, "
            "aud.CONTAINER_OGG, aud.CODEC_VORBIS, 192000)")
    subprocess.run([BLENDER, "--background", "--factory-startup", "--python-exit-code", "1", "--python-expr", code], check=True, capture_output=True)
    with tempfile.TemporaryDirectory() as folder:
        decoded = Path(folder) / "decoded.wav"
        subprocess.run(["ffmpeg", "-loglevel", "error", "-i", str(target), "-c:a", "pcm_s16le", str(decoded)], check=True)
        extra = len(read(decoded)) - len(read(track.loop))
    print(f"{target.relative_to(REPO)}: {target.stat().st_size / 1e6:.1f} MB, {extra:+d} samples against the loop")
    if extra:
        sys.exit("The encoded length differs, which would leave a gap at the loop.")


def page(tracks: list[Track], args) -> None:
    items = []
    for track in tracks:
        audio = subprocess.run(["ffmpeg", "-loglevel", "error", "-i", str(track.loop), "-c:a", "libopus", "-b:a", "128k", "-f", "ogg", "-"],
                               check=True, capture_output=True).stdout
        join = json.loads((track.dir / "loop.json").read_text())["join"]
        items.append({"title": html.escape(track.data["title"]), "join": join, "audio": base64.b64encode(audio).decode()})
    target = Path(args.out).resolve()
    if target.is_relative_to(REPO):
        sys.exit("Keep listening pages out of the repository.")
    target.write_text((SKILL / "scripts/listen.html").read_text().replace("/*TRACKS*/[]", json.dumps(items)))
    print(target)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    stages = dict(sketch=sketch, generate=generate, loop=loop, check=check, export=export)
    parser.add_argument("stage", choices=[*stages, "page"])
    parser.add_argument("tracks", nargs="+", help="track file names in ../tracks, without .json")
    parser.add_argument("--work", type=Path, default=Path("/tmp/rg-music"))
    parser.add_argument("--spend", action="store_true", help="generate: the user approved the cost")
    parser.add_argument("--force", action="store_true", help="generate: replace the current take")
    parser.add_argument("--out", default="/tmp/rg-music/listen.html", help="page: where to write it")
    args = parser.parse_args()
    tracks = [Track(name, args.work) for name in args.tracks]
    if args.stage == "page":
        page(tracks, args)
    else:
        for track in tracks:
            stages[args.stage](track, args)


if __name__ == "__main__":
    main()
