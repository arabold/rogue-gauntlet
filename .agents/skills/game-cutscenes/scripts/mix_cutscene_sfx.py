#!/usr/bin/env python3
"""Mix 48 kHz stereo Ogg Vorbis SFX beds for Opening/Closing cutscenes and Depth-1 door closing.

Requires --audio-packs-dir pointing to a folder containing these 8 CC0-1.0 packs
(see assets/ATTRIBUTIONS.json for upstream URLs and pack origins):
  - kenney-impact-sounds
  - kenney-rpg-audio
  - kenney-scifi-explosions
  - artisticdude-rpg-sound-pack
  - lentikula-spell-impacts
  - opengameart-swishes
  - comigo-breaking-glass
  - pauliuw-beasts

Example:
  python .agents/skills/game-cutscenes/scripts/mix_cutscene_sfx.py \\
    --audio-packs-dir /path/to/audio-packs
"""

from __future__ import annotations

import argparse
import os
import subprocess
import tempfile
import wave
from pathlib import Path

import numpy as np
from scipy.signal import butter, sosfiltfilt

REPO_ROOT = Path(__file__).resolve().parents[4]
OUT_DIR = REPO_ROOT / "assets" / "custom-cutscenes" / "sfx"
RATE = 48000

_CACHE: dict[str, np.ndarray] = {}


def db_to_amp(db: float) -> float:
    return 10.0 ** (db / 20.0)


def load_mono(packs_dir: Path, rel_path: str) -> np.ndarray:
    if rel_path in _CACHE:
        return _CACHE[rel_path]
    src = packs_dir / rel_path
    if not src.is_file():
        raise FileNotFoundError(f"Missing CC0 audio asset: {src}")
    raw = subprocess.run(
        ["ffmpeg", "-loglevel", "error", "-i", str(src), "-ac", "1", "-ar", str(RATE), "-f", "f32le", "-"],
        check=True,
        capture_output=True,
    ).stdout
    samples = np.frombuffer(raw, np.float32).astype(np.float64)
    peak = np.abs(samples).max()
    if peak > 1e-6:
        samples = samples / peak
    _CACHE[rel_path] = samples
    return samples


def stretch_pitch(samples: np.ndarray, rate_scale: float) -> np.ndarray:
    if abs(rate_scale - 1.0) < 1e-4 or len(samples) < 4:
        return samples
    idx = np.arange(0.0, len(samples) - 1.0, rate_scale)
    return np.interp(idx, np.arange(len(samples)), samples)


def fade_clip(samples: np.ndarray, fade_in: float = 0.02, fade_out: float = 0.06) -> np.ndarray:
    out = samples.copy()
    n_in = min(len(out), int(fade_in * RATE))
    n_out = min(len(out), int(fade_out * RATE))
    if n_in > 1:
        out[:n_in] *= np.linspace(0.0, 1.0, n_in)
    if n_out > 1:
        out[-n_out:] *= np.linspace(1.0, 0.0, n_out) ** 1.4
    return out


def bandpass(samples: np.ndarray, low: float, high: float, order: int = 3) -> np.ndarray:
    nyq = RATE * 0.5
    lo = max(20.0, min(low, nyq * 0.9))
    hi = max(lo + 40.0, min(high, nyq * 0.95))
    sos = butter(order, [lo, hi], btype="bandpass", fs=RATE, output="sos")
    return sosfiltfilt(sos, samples)


def lowpass(samples: np.ndarray, cutoff: float, order: int = 3) -> np.ndarray:
    sos = butter(order, min(cutoff, RATE * 0.45), btype="lowpass", fs=RATE, output="sos")
    return sosfiltfilt(sos, samples)


def highpass(samples: np.ndarray, cutoff: float, order: int = 2) -> np.ndarray:
    sos = butter(order, max(20.0, cutoff), btype="highpass", fs=RATE, output="sos")
    return sosfiltfilt(sos, samples)


class StereoCanvas:
    def __init__(self, duration: float):
        self.duration = duration
        self.n = int(round(duration * RATE))
        self.buf = np.zeros((self.n, 2), dtype=np.float64)

    def add(self, mono: np.ndarray, at: float = 0.0, gain_db: float = 0.0, pan: float = 0.0) -> None:
        start = int(round(at * RATE))
        if start >= self.n or len(mono) == 0:
            return
        if start < 0:
            mono = mono[-start:]
            start = 0
        avail = min(len(mono), self.n - start)
        if avail <= 0:
            return
        amp = db_to_amp(gain_db)
        pan_c = max(-1.0, min(1.0, pan))
        angle = (pan_c + 1.0) * (np.pi * 0.25)
        l_g, r_g = np.cos(angle) * amp, np.sin(angle) * amp
        seg = mono[:avail]
        self.buf[start : start + avail, 0] += seg * l_g
        self.buf[start : start + avail, 1] += seg * r_g

    def add_swept(self, mono: np.ndarray, at: float, gain_db: float, pan_start: float, pan_end: float) -> None:
        start = int(round(at * RATE))
        if start >= self.n or len(mono) == 0:
            return
        avail = min(len(mono), self.n - start)
        if avail <= 0:
            return
        amp = db_to_amp(gain_db)
        pans = np.linspace(max(-1.0, min(1.0, pan_start)), max(-1.0, min(1.0, pan_end)), avail)
        angles = (pans + 1.0) * (np.pi * 0.25)
        seg = mono[:avail]
        self.buf[start : start + avail, 0] += seg * np.cos(angles) * amp
        self.buf[start : start + avail, 1] += seg * np.sin(angles) * amp

    def apply_bed_duck(self, start: float, peak_hold: float, ramp: float, target_gain_db: float) -> None:
        """Optionally shape overall energy; unused when direct layer gains suffice."""
        _ = (start, peak_hold, ramp, target_gain_db)

    def render_ogg(self, out_path: Path, target_peak_db: float, fade_in: float = 0.25, fade_out: float = 0.40) -> None:
        out = self.buf.copy()
        n_in = min(self.n, int(fade_in * RATE))
        n_out = min(self.n, int(fade_out * RATE))
        if n_in > 1:
            out[:n_in] *= np.linspace(0.0, 1.0, n_in)[:, None]
        if n_out > 1:
            out[-n_out:] *= (np.linspace(1.0, 0.0, n_out) ** 1.2)[:, None]

        peak = np.abs(out).max()
        if peak > 1e-6:
            out = out * (db_to_amp(target_peak_db) / peak)
        out = np.clip(out, -0.98, 0.98)

        out_path.parent.mkdir(parents=True, exist_ok=True)
        with tempfile.TemporaryDirectory() as tmp:
            wav_path = Path(tmp) / f"{out_path.stem}.wav"
            with wave.open(str(wav_path), "wb") as wf:
                wf.setnchannels(2)
                wf.setsampwidth(2)
                wf.setframerate(RATE)
                wf.writeframes((out * 32767.0).astype("<i2").tobytes())
            subprocess.run(
                [
                    "ffmpeg",
                    "-y",
                    "-loglevel",
                    "error",
                    "-i",
                    str(wav_path),
                    "-ar",
                    str(RATE),
                    "-ac",
                    "2",
                    "-strict",
                    "-2",
                    "-c:a",
                    "vorbis",
                    "-b:a",
                    "160k",
                    str(out_path),
                ],
                check=True,
            )


def synth_wind_bed(duration: float, low_hz: float, high_hz: float, seed: int, mod_hz: float = 0.22) -> np.ndarray:
    rng = np.random.default_rng(seed)
    n = int(round(duration * RATE))
    t = np.arange(n) / RATE
    noise = rng.standard_normal(n)
    band = bandpass(noise, low_hz, high_hz, order=3)
    swell = 0.55 + 0.45 * np.sin(2.0 * np.pi * mod_hz * t + rng.uniform(0.0, 6.28))
    swell *= 0.70 + 0.30 * np.sin(2.0 * np.pi * (mod_hz * 0.43) * t + 1.1)
    sig = band * swell
    peak = np.abs(sig).max()
    return sig / peak if peak > 1e-6 else sig


def synth_fire_bed(duration: float, rate_per_sec: float, warmth_hz: float, seed: int) -> tuple[np.ndarray, np.ndarray]:
    """Returns (left, right) stereo fire rumble + crackling embers."""
    rng = np.random.default_rng(seed)
    n = int(round(duration * RATE))
    rumble = bandpass(rng.standard_normal(n), 75.0, warmth_hz, order=2)
    rumble /= max(1e-6, np.abs(rumble).max())
    rumble_l = rumble * 0.32
    rumble_r = np.roll(rumble, 190) * 0.32

    crackle_l = np.zeros(n)
    crackle_r = np.zeros(n)
    count = int(rate_per_sec * duration)
    for _ in range(count):
        at = rng.integers(0, max(1, n - 400))
        plen = int(rng.uniform(0.0012, 0.0055) * RATE)
        snap = rng.standard_normal(plen) * np.exp(-np.arange(plen) * 4.5 / plen)
        amp = rng.uniform(0.18, 1.0) ** 1.3
        pan = rng.uniform(-0.85, 0.85)
        ang = (pan + 1.0) * (np.pi * 0.25)
        crackle_l[at : at + plen] += snap * amp * np.cos(ang)
        crackle_r[at : at + plen] += snap * amp * np.sin(ang)

    crackle_l = highpass(crackle_l, 1100.0)
    crackle_r = highpass(crackle_r, 1100.0)
    m = max(1e-6, abs(crackle_l).max(), abs(crackle_r).max())
    return rumble_l + (crackle_l / m) * 0.85, rumble_r + (crackle_r / m) * 0.85


def synth_owl_hoot(seed: int) -> np.ndarray:
    """Two-syllable distant woodwind/breathy owl call ('hoo ... hoo-hoo') with hillside echo."""
    rng = np.random.default_rng(seed)
    dur = 2.6
    n = int(dur * RATE)
    out = np.zeros(n)

    syllables = [
        (0.08, 0.44, 595.0, 560.0, 0.85),
        (0.76, 0.20, 625.0, 595.0, 0.72),
        (1.06, 0.56, 610.0, 530.0, 1.00),
    ]
    for start, length, f0, f1, amp in syllables:
        m = int(length * RATE)
        t = np.arange(m) / RATE
        freq = np.linspace(f0, f1, m) + 4.5 * np.sin(2.0 * np.pi * 5.2 * t)
        phase = 2.0 * np.pi * np.cumsum(freq) / RATE
        tone = 0.78 * np.sin(phase) + 0.14 * np.sin(2.0 * phase)
        breath = bandpass(rng.standard_normal(m), 420.0, 1250.0, order=2) * 0.18
        env = np.sin(np.pi * (t / length)) ** 0.75 * np.exp(-t * 0.65)
        idx = int(start * RATE)
        out[idx : idx + m] += (tone + breath) * env * amp

    # Soft hillside delay echo
    d1, d2 = int(0.32 * RATE), int(0.68 * RATE)
    echoed = out.copy()
    echoed[d1:] += out[:-d1] * 0.34
    echoed[d2:] += out[:-d2] * 0.16
    echoed = bandpass(echoed, 380.0, 1500.0, order=2)
    peak = np.abs(echoed).max()
    return echoed / peak if peak > 1e-6 else echoed


def synth_morning_bird(seed: int) -> np.ndarray:
    """Gentle distant morning songbird chirps for sunlit opening & closing hills."""
    rng = np.random.default_rng(seed)
    n = int(1.8 * RATE)
    out = np.zeros(n)
    at = 0.06
    for _ in range(4):
        length = rng.uniform(0.09, 0.14)
        m = int(length * RATE)
        t = np.arange(m) / RATE
        f0 = rng.uniform(2200.0, 2900.0)
        f1 = f0 * rng.uniform(1.12, 1.35)
        freq = np.linspace(f0, f1, m)
        sig = np.sin(2.0 * np.pi * np.cumsum(freq) / RATE) * (np.sin(np.pi * (t / length)) ** 1.1)
        idx = int(at * RATE)
        if idx + m < n:
            out[idx : idx + m] += sig * rng.uniform(0.6, 1.0)
        at += length + rng.uniform(0.06, 0.16)
    peak = np.abs(out).max()
    return out / peak if peak > 1e-6 else out


def add_clip(
    canvas: StereoCanvas,
    packs: Path,
    rel: str,
    at: float = 0.0,
    gain_db: float = 0.0,
    pitch: float = 1.0,
    pan: float = 0.0,
    max_len: float | None = None,
    lp_hz: float | None = None,
    hp_hz: float | None = None,
) -> None:
    sig = stretch_pitch(load_mono(packs, rel), pitch)
    if lp_hz:
        sig = lowpass(sig, lp_hz)
    if hp_hz:
        sig = highpass(sig, hp_hz)
    if max_len is not None:
        sig = sig[: int(max_len * RATE)]
    sig = fade_clip(sig, fade_in=0.015, fade_out=0.08)
    canvas.add(sig, at=at, gain_db=gain_db, pan=pan)


def add_swept_clip(
    canvas: StereoCanvas,
    packs: Path,
    rel: str,
    at: float,
    gain_db: float,
    pitch: float,
    pan_start: float,
    pan_end: float,
    max_len: float | None = None,
    hp_hz: float | None = None,
) -> None:
    sig = stretch_pitch(load_mono(packs, rel), pitch)
    if hp_hz:
        sig = highpass(sig, hp_hz)
    if max_len is not None:
        sig = sig[: int(max_len * RATE)]
    sig = fade_clip(sig, fade_in=0.03, fade_out=0.14)
    canvas.add_swept(sig, at=at, gain_db=gain_db, pan_start=pan_start, pan_end=pan_end)


def build_all(packs: Path, out_dir: Path) -> None:
    # -------------------------------------------------------------------------
    # OPENING
    # -------------------------------------------------------------------------

    # 1. Slide 0 (9.4s): peaceful sunlit village - soft breeze, warm hearth crackle, distant church bell & morning birds
    c = StereoCanvas(9.4)
    c.add(synth_wind_bed(9.4, 180, 900, 101, 0.18), 0.0, -14.0, pan=-0.15)
    c.add(synth_wind_bed(9.4, 240, 1100, 102, 0.14), 0.0, -15.0, pan=0.20)
    fl, fr = synth_fire_bed(9.4, 12.0, 280.0, 103)
    c.add(fl, 0.0, -16.0, pan=-0.45)
    c.add(fr, 0.0, -16.0, pan=0.45)
    add_clip(c, packs, "kenney-impact-sounds/audio/impactBell_heavy_000.ogg", at=1.15, gain_db=-9.0, pitch=0.72, pan=-0.35, lp_hz=2600)
    c.add(synth_morning_bird(104), 0.6, -15.0, pan=0.55)
    c.add(synth_morning_bird(105), 7.1, -17.0, pan=-0.45)
    c.render_ogg(out_dir / "opening_sfx_slide_0.ogg", target_peak_db=-16.0)

    # 2. Slide 0b (9.3s): cooling dusk wind + subtle distant owl hoot
    c = StereoCanvas(9.3)
    c.add(synth_wind_bed(9.3, 140, 720, 201, 0.24), 0.0, -10.0, pan=-0.25)
    c.add(synth_wind_bed(9.3, 210, 980, 202, 0.19), 0.0, -11.0, pan=0.25)
    add_clip(c, packs, "lentikula-spell-impacts/audio/wind_2.wav", at=2.2, gain_db=-13.0, pitch=0.68, pan=0.35, lp_hz=1100)
    c.add(synth_owl_hoot(203), 0.65, -7.0, pan=0.55)
    c.add(synth_owl_hoot(204), 6.20, -11.0, pan=-0.45)
    c.render_ogg(out_dir / "opening_sfx_slide_0b.ogg", target_peak_db=-15.5)

    # 3. Slide 0c (9.4s): endless dark wind + distant owl + ominous low abyssal stir leading to hard cut
    c = StereoCanvas(9.4)
    c.add(synth_wind_bed(9.4, 90, 540, 301, 0.28), 0.0, -10.0, pan=0.0)
    c.add(synth_owl_hoot(302), 0.40, -12.0, pan=-0.60)
    sub = synth_wind_bed(4.2, 42, 160, 303, 0.35) * np.linspace(0.0, 1.0, int(4.2 * RATE))
    c.add(sub, 5.2, -3.5, pan=0.0)
    add_clip(c, packs, "pauliuw-beasts/audio/demon_growl.wav", at=5.8, gain_db=-6.5, pitch=0.52, pan=0.08, lp_hz=420)
    c.render_ogg(out_dir / "opening_sfx_slide_0c.ogg", target_peak_db=-14.0, fade_out=0.08)

    # 4. Slide 1a (8.9s): LOUD earth-splitting crash right at 0.05s + roaring subterranean fire crackling & rockfall
    c = StereoCanvas(8.9)
    add_clip(c, packs, "kenney-scifi-explosions/audio/explosion_crunch_0.wav", at=0.02, gain_db=1.0, pitch=0.68, pan=0.0, lp_hz=5500)
    add_clip(c, packs, "lentikula-spell-impacts/audio/earth_3.wav", at=0.03, gain_db=0.5, pitch=0.78, pan=-0.12)
    add_clip(c, packs, "kenney-impact-sounds/audio/impactPunch_heavy_000.ogg", at=0.02, gain_db=1.5, pitch=0.45, pan=0.0)
    add_clip(c, packs, "lentikula-spell-impacts/audio/lightning_4.wav", at=0.04, gain_db=-3.0, pitch=0.75, pan=0.15, max_len=1.2)
    for k, at in enumerate((0.28, 0.52, 0.78, 1.15, 1.65, 2.35, 3.40)):
        add_clip(
            c, packs, f"kenney-impact-sounds/audio/impactMining_00{k % 5}.ogg",
            at=at, gain_db=-5.0 - k * 1.1, pitch=0.58 + (k % 3) * 0.12, pan=(-0.55 if k % 2 == 0 else 0.55),
        )
    fl, fr = synth_fire_bed(8.9, 55.0, 340.0, 401)
    fire_env = np.concatenate([np.linspace(0.2, 1.0, int(0.8 * RATE)), np.ones(len(fl) - int(0.8 * RATE))])
    c.add(fl * fire_env, 0.0, -7.5, pan=-0.45)
    c.add(fr * fire_env, 0.0, -7.5, pan=0.45)
    add_clip(c, packs, "lentikula-spell-impacts/audio/fire_5.wav", at=0.35, gain_db=-6.0, pitch=0.65, pan=0.0)
    c.render_ogg(out_dir / "opening_sfx_slide_1a.ogg", target_peak_db=-5.5, fade_in=0.02)

    # 5. Slide 1 (12.2s): persistent furnace fire crackling + giant iron chains + falling masonry
    c = StereoCanvas(12.2)
    fl, fr = synth_fire_bed(12.2, 46.0, 320.0, 501)
    c.add(fl, 0.0, -4.0, pan=-0.45)
    c.add(fr, 0.0, -4.0, pan=0.45)
    add_clip(c, packs, "artisticdude-rpg-sound-pack/inventory/chainmail1.wav", at=0.6, gain_db=-4.5, pitch=0.45, pan=-0.45, lp_hz=2600)
    add_clip(c, packs, "kenney-impact-sounds/audio/impactPlate_heavy_001.ogg", at=1.0, gain_db=-5.0, pitch=0.50, pan=-0.40)
    add_clip(c, packs, "artisticdude-rpg-sound-pack/inventory/chainmail2.wav", at=4.9, gain_db=-5.5, pitch=0.42, pan=0.48, lp_hz=2600)
    add_clip(c, packs, "kenney-impact-sounds/audio/impactMetal_heavy_002.ogg", at=5.2, gain_db=-6.0, pitch=0.48, pan=0.42)
    add_clip(c, packs, "lentikula-spell-impacts/audio/earth_1.wav", at=2.3, gain_db=-5.5, pitch=0.68, pan=0.22)
    for k, at in enumerate((1.5, 3.6, 6.9, 9.2, 10.7)):
        add_clip(c, packs, f"kenney-impact-sounds/audio/impactMining_00{k % 5}.ogg", at=at, gain_db=-7.5, pitch=0.62 + k * 0.05, pan=-0.5 if k % 2 else 0.5)
    c.render_ogg(out_dir / "opening_sfx_slide_1.ogg", target_peak_db=-12.5)

    # 6. Slide 1d (12.2s): cold silent shadow wasteland wind giving way to gentle dawn shimmer
    c = StereoCanvas(12.2)
    c.add(synth_wind_bed(12.2, 120, 650, 601, 0.16), 0.0, -5.0, pan=-0.2)
    c.add(synth_wind_bed(12.2, 180, 780, 602, 0.12), 0.0, -6.0, pan=0.2)
    add_clip(c, packs, "lentikula-spell-impacts/audio/wind_4.wav", at=0.5, gain_db=-6.5, pitch=0.62, pan=0.15, lp_hz=1200)
    add_clip(c, packs, "lentikula-spell-impacts/audio/healing_6.wav", at=8.1, gain_db=-9.5, pitch=0.78, pan=0.0)
    c.render_ogg(out_dir / "opening_sfx_slide_1d.ogg", target_peak_db=-18.0)

    # 7. Slide 2 (14.5s): rising cutaway - damp crypt water drips (0..6.5s) -> warm surface hearth & birdsong (7..14.5s)
    c = StereoCanvas(14.5)
    c.add(synth_wind_bed(7.5, 90, 420, 701, 0.15), 0.0, -8.0, pan=0.0)
    for k, at in enumerate((0.55, 1.45, 2.65, 3.80, 5.10, 6.20)):
        b_idx = ["", "2", "3"][k % 3]
        add_clip(
            c, packs, f"artisticdude-rpg-sound-pack/inventory/bubble{b_idx}.wav",
            at=at, gain_db=-5.0 - (k % 2) * 2.5, pitch=0.85 + (k % 3) * 0.18, pan=(-0.5 + 0.2 * k),
        )
    c.add(synth_wind_bed(7.8, 220, 950, 702, 0.18), 6.7, -9.0, pan=0.1)
    fl, fr = synth_fire_bed(7.8, 11.0, 260.0, 703)
    c.add(fl, 6.7, -10.0, pan=-0.4)
    c.add(fr, 6.7, -10.0, pan=0.4)
    c.add(synth_morning_bird(704), 8.2, -9.0, pan=0.55)
    c.add(synth_morning_bird(705), 11.8, -11.0, pan=-0.5)
    c.render_ogg(out_dir / "opening_sfx_slide_2.ogg", target_peak_db=-17.5)

    # 8. Slide 2b (9.3s): gathering storm wind + ominous low tremors + hairline stone cracks
    c = StereoCanvas(9.3)
    c.add(synth_wind_bed(9.3, 100, 780, 801, 0.28), 0.0, -5.0, pan=0.0)
    add_clip(c, packs, "lentikula-spell-impacts/audio/earth_2.wav", at=0.45, gain_db=-2.0, pitch=0.65, pan=-0.15)
    add_clip(c, packs, "kenney-impact-sounds/audio/impactPunch_heavy_002.ogg", at=0.42, gain_db=-1.0, pitch=0.45, pan=0.0)
    add_clip(c, packs, "kenney-impact-sounds/audio/impactMining_001.ogg", at=1.90, gain_db=-7.0, pitch=0.72, pan=0.45)
    add_clip(c, packs, "kenney-impact-sounds/audio/impactPunch_heavy_004.ogg", at=5.80, gain_db=-1.5, pitch=0.42, pan=0.1)
    add_clip(c, packs, "kenney-impact-sounds/audio/impactMining_003.ogg", at=6.20, gain_db=-6.5, pitch=0.68, pan=-0.45)
    add_clip(c, packs, "lentikula-spell-impacts/audio/wind_5.wav", at=4.20, gain_db=-7.0, pitch=0.75, pan=-0.25, lp_hz=1400)
    c.render_ogg(out_dir / "opening_sfx_slide_2b.ogg", target_peak_db=-11.5)

    # 9. Slide 3 (8.9s): storm wind + distant ember fissures + panicking crowd footsteps -> solitary armored boots
    c = StereoCanvas(8.9)
    c.add(synth_wind_bed(8.9, 130, 850, 901, 0.26), 0.0, -6.5, pan=0.0)
    fl, fr = synth_fire_bed(8.9, 20.0, 290.0, 902)
    c.add(fl, 0.0, -10.5, pan=-0.5)
    c.add(fr, 0.0, -10.5, pan=0.5)
    for k in range(11):
        at = 0.25 + k * 0.34 + (0.04 if k % 2 else 0.0)
        pan = -0.68 if k % 2 == 0 else 0.68
        add_clip(c, packs, f"kenney-rpg-audio/audio/footstep_0{k % 10}.ogg", at=at, gain_db=-4.5 - k * 0.35, pitch=1.08 + (k % 3) * 0.05, pan=pan)
    for step_idx, at in enumerate((4.65, 5.45, 6.25, 7.05, 7.85)):
        add_clip(c, packs, f"kenney-impact-sounds/audio/footstep_concrete_00{step_idx % 5}.ogg", at=at, gain_db=-2.0, pitch=0.82, pan=0.0)
        add_clip(c, packs, "artisticdude-rpg-sound-pack/inventory/armor-light.wav", at=at + 0.02, gain_db=-9.0, pitch=0.92, pan=0.04, max_len=0.22)
    c.render_ogg(out_dir / "opening_sfx_slide_3.ogg", target_peak_db=-13.0)

    # 10. Opening 3D Beat 1 (4.9s): Garrison threshold cavern draft, torch crackle, subtle blade readiness
    c = StereoCanvas(4.9)
    c.add(synth_wind_bed(4.9, 85, 420, 1001, 0.22), 0.0, -6.5, pan=0.0)
    fl, fr = synth_fire_bed(4.9, 18.0, 260.0, 1002)
    c.add(fl, 0.0, -8.5, pan=-0.35)
    c.add(fr, 0.0, -8.5, pan=0.35)
    add_clip(c, packs, "kenney-rpg-audio/audio/draw_knife_1.ogg", at=0.35, gain_db=-7.5, pitch=0.72, pan=0.18, lp_hz=3200)
    c.render_ogg(out_dir / "opening_sfx_3d_1.ogg", target_peak_db=-16.0)

    # 11. Opening 3D Beat 2 (4.9s): cavern draft, torch crackle, skeptical armor/cloth glance shift
    c = StereoCanvas(4.9)
    c.add(synth_wind_bed(4.9, 85, 420, 1101, 0.20), 0.0, -6.5, pan=0.0)
    fl, fr = synth_fire_bed(4.9, 18.0, 260.0, 1102)
    c.add(fl, 0.0, -8.5, pan=-0.35)
    c.add(fr, 0.0, -8.5, pan=0.35)
    add_clip(c, packs, "kenney-rpg-audio/audio/cloth_1.ogg", at=0.85, gain_db=-5.0, pitch=0.90, pan=-0.1)
    add_clip(c, packs, "artisticdude-rpg-sound-pack/inventory/armor-light.wav", at=0.92, gain_db=-8.0, pitch=0.88, pan=0.1, max_len=0.25)
    c.render_ogg(out_dir / "opening_sfx_3d_2.ogg", target_peak_db=-16.5)

    # 12. Opening 3D Beat 3 (4.8s): torch flare, crisp steel draw, rhythmic armored steps into the dark
    c = StereoCanvas(4.8)
    fl, fr = synth_fire_bed(4.8, 22.0, 280.0, 1201)
    c.add(fl, 0.0, -7.5, pan=-0.35)
    c.add(fr, 0.0, -7.5, pan=0.35)
    add_clip(c, packs, "lentikula-spell-impacts/audio/fire_5.wav", at=0.15, gain_db=-6.5, pitch=1.15, pan=-0.22, max_len=1.0)
    add_clip(c, packs, "kenney-rpg-audio/audio/draw_knife_2.ogg", at=1.15, gain_db=-4.0, pitch=0.78, pan=0.20)
    for k, at in enumerate((0.40, 1.00, 1.60, 2.20, 2.80, 3.40, 4.00)):
        atten = -2.0 - k * 1.1
        add_clip(c, packs, f"kenney-impact-sounds/audio/footstep_concrete_00{k % 5}.ogg", at=at, gain_db=atten, pitch=0.85, pan=0.0)
        add_clip(c, packs, "artisticdude-rpg-sound-pack/inventory/chainmail1.wav", at=at + 0.02, gain_db=atten - 9.0, pitch=0.95, pan=0.05, max_len=0.18)
    c.render_ogg(out_dir / "opening_sfx_3d_3.ogg", target_peak_db=-12.5)

    # -------------------------------------------------------------------------
    # CLOSING
    # -------------------------------------------------------------------------

    # 13. Closing 3D Beat 1 (6.3s): Anchor shatter + radiant burst + sweeping wisp swooshes + rocks settling
    c = StereoCanvas(6.3)
    add_clip(c, packs, "comigo-breaking-glass/audio/break_glass_1.wav", at=0.04, gain_db=-1.0, pitch=0.82, pan=-0.18)
    add_clip(c, packs, "comigo-breaking-glass/audio/break_glass_2.wav", at=0.08, gain_db=-2.0, pitch=1.05, pan=0.18)
    add_clip(c, packs, "lentikula-spell-impacts/audio/healing_14.wav", at=0.08, gain_db=-2.5, pitch=0.95, pan=0.0)
    add_swept_clip(c, packs, "opengameart-swishes/audio/swish-3.wav", at=0.85, gain_db=-4.0, pitch=0.72, pan_start=-0.85, pan_end=0.85)
    add_swept_clip(c, packs, "lentikula-spell-impacts/audio/wind_2.wav", at=1.10, gain_db=-5.0, pitch=1.05, pan_start=0.80, pan_end=-0.80, hp_hz=260)
    add_swept_clip(c, packs, "opengameart-swishes/audio/swish-7.wav", at=2.95, gain_db=-4.5, pitch=0.78, pan_start=0.85, pan_end=-0.85)
    add_swept_clip(c, packs, "lentikula-spell-impacts/audio/healing_12.wav", at=2.50, gain_db=-6.0, pitch=1.02, pan_start=-0.65, pan_end=0.65)
    for k, at in enumerate((1.50, 2.40, 3.80, 4.90)):
        add_clip(c, packs, f"kenney-impact-sounds/audio/impactMining_00{k % 5}.ogg", at=at, gain_db=-8.0 - k * 0.8, pitch=0.72 + k * 0.06, pan=(-0.5 if k % 2 else 0.5))
    c.render_ogg(out_dir / "closing_sfx_3d_1.ogg", target_peak_db=-7.5, fade_in=0.03)

    # 14. Closing 3D Beat 2 (6.4s): Cathedral nave wisp swooshes + settling stone
    c = StereoCanvas(6.4)
    add_swept_clip(c, packs, "opengameart-swishes/audio/swish-5.wav", at=0.25, gain_db=-3.5, pitch=0.70, pan_start=-0.85, pan_end=0.85)
    add_swept_clip(c, packs, "lentikula-spell-impacts/audio/wind_3.wav", at=0.65, gain_db=-4.5, pitch=0.95, pan_start=0.85, pan_end=-0.85, hp_hz=240)
    add_swept_clip(c, packs, "lentikula-spell-impacts/audio/healing_4.wav", at=1.75, gain_db=-6.0, pitch=0.95, pan_start=-0.60, pan_end=0.60)
    add_swept_clip(c, packs, "opengameart-swishes/audio/swish-10.wav", at=3.30, gain_db=-4.0, pitch=0.75, pan_start=0.80, pan_end=-0.80)
    for k, at in enumerate((1.10, 2.60, 4.30, 5.20)):
        add_clip(c, packs, f"kenney-impact-sounds/audio/impactMining_00{(k + 1) % 5}.ogg", at=at, gain_db=-8.0 - k * 0.7, pitch=0.70 + k * 0.08, pan=(-0.45 if k % 2 else 0.45))
    c.render_ogg(out_dir / "closing_sfx_3d_2.ogg", target_peak_db=-11.5)

    # 15. Closing 3D Beat 3 (6.3s): Mines - sinking stone shudder settling + sweeping wisps
    c = StereoCanvas(6.3)
    add_clip(c, packs, "lentikula-spell-impacts/audio/earth_1.wav", at=0.10, gain_db=-2.0, pitch=0.68, pan=0.0)
    add_clip(c, packs, "kenney-impact-sounds/audio/impactPunch_heavy_001.ogg", at=0.15, gain_db=-3.0, pitch=0.48, pan=-0.1)
    add_swept_clip(c, packs, "opengameart-swishes/audio/swish-2.wav", at=0.95, gain_db=-4.5, pitch=0.74, pan_start=-0.85, pan_end=0.85)
    add_swept_clip(c, packs, "lentikula-spell-impacts/audio/wind_5.wav", at=1.90, gain_db=-5.0, pitch=1.02, pan_start=0.80, pan_end=-0.80, hp_hz=260)
    add_swept_clip(c, packs, "opengameart-swishes/audio/swish-8.wav", at=3.60, gain_db=-4.5, pitch=0.82, pan_start=-0.75, pan_end=0.75)
    for k, at in enumerate((1.40, 2.75, 4.45)):
        add_clip(c, packs, f"kenney-impact-sounds/audio/impactMining_00{(k + 2) % 5}.ogg", at=at, gain_db=-7.5, pitch=0.78 + k * 0.08, pan=(0.5 if k % 2 else -0.5))
    add_clip(c, packs, "comigo-breaking-glass/audio/break_glass_3.wav", at=2.20, gain_db=-10.0, pitch=1.15, pan=0.40, max_len=0.6)
    c.render_ogg(out_dir / "closing_sfx_3d_3.ogg", target_peak_db=-11.0)

    # 16. Closing 3D Beat 4 (5.8s): Sewer cisterns - wisp swooshes + water ripples + settling pebbles
    c = StereoCanvas(5.8)
    add_swept_clip(c, packs, "opengameart-swishes/audio/swish-4.wav", at=0.25, gain_db=-4.0, pitch=0.72, pan_start=-0.80, pan_end=0.80)
    add_swept_clip(c, packs, "lentikula-spell-impacts/audio/wind_4.wav", at=0.90, gain_db=-5.0, pitch=1.00, pan_start=0.80, pan_end=-0.80, hp_hz=240)
    add_swept_clip(c, packs, "lentikula-spell-impacts/audio/healing_3.wav", at=2.10, gain_db=-6.5, pitch=0.95, pan_start=-0.60, pan_end=0.60)
    add_swept_clip(c, packs, "opengameart-swishes/audio/swish-11.wav", at=3.35, gain_db=-4.5, pitch=0.78, pan_start=0.75, pan_end=-0.75)
    for k, at in enumerate((0.55, 1.85, 3.40, 4.50)):
        b_idx = ["", "2", "3"][k % 3]
        add_clip(c, packs, f"artisticdude-rpg-sound-pack/inventory/bubble{b_idx}.wav", at=at, gain_db=-7.5, pitch=0.92, pan=(-0.4 if k % 2 else 0.4))
    c.render_ogg(out_dir / "closing_sfx_3d_4.ogg", target_peak_db=-12.5)

    # 17. Closing 3D Beat 5 (5.2s): Prison - chains loosening + rising wisps
    c = StereoCanvas(5.2)
    add_clip(c, packs, "kenney-rpg-audio/audio/metal_latch.ogg", at=0.20, gain_db=-6.0, pitch=0.75, pan=-0.35)
    add_clip(c, packs, "artisticdude-rpg-sound-pack/inventory/chainmail2.wav", at=0.35, gain_db=-5.5, pitch=0.60, pan=-0.30, max_len=0.7)
    add_swept_clip(c, packs, "opengameart-swishes/audio/swish-6.wav", at=0.75, gain_db=-4.0, pitch=0.76, pan_start=-0.85, pan_end=0.85)
    add_swept_clip(c, packs, "lentikula-spell-impacts/audio/wind_2.wav", at=1.75, gain_db=-4.5, pitch=1.08, pan_start=0.80, pan_end=-0.80, hp_hz=260)
    add_swept_clip(c, packs, "lentikula-spell-impacts/audio/healing_10.wav", at=2.30, gain_db=-6.0, pitch=1.00, pan_start=-0.50, pan_end=0.50)
    add_clip(c, packs, "kenney-impact-sounds/audio/impactMining_004.ogg", at=3.60, gain_db=-8.5, pitch=0.80, pan=0.4)
    c.render_ogg(out_dir / "closing_sfx_3d_5.ogg", target_peak_db=-12.0)

    # 18. Closing 3D Beat 6 (4.5s): Dawn stair climb - ascending stone steps + wisp swooshes into morning air
    c = StereoCanvas(4.5)
    c.add(synth_wind_bed(4.5, 220, 1050, 1801, 0.22), 0.0, -9.0, pan=0.0)
    add_swept_clip(c, packs, "opengameart-swishes/audio/swish-1.wav", at=0.30, gain_db=-5.0, pitch=0.85, pan_start=-0.75, pan_end=0.75)
    add_swept_clip(c, packs, "lentikula-spell-impacts/audio/wind_3.wav", at=1.25, gain_db=-5.5, pitch=1.12, pan_start=0.75, pan_end=-0.75, hp_hz=300)
    for k, at in enumerate((0.25, 0.90, 1.55, 2.20, 2.85)):
        add_clip(c, packs, f"kenney-impact-sounds/audio/footstep_concrete_00{k % 5}.ogg", at=at, gain_db=-3.5, pitch=0.92, pan=0.0)
        add_clip(c, packs, "artisticdude-rpg-sound-pack/inventory/armor-light.wav", at=at + 0.02, gain_db=-9.5, pitch=0.96, pan=0.06, max_len=0.20)
    c.render_ogg(out_dir / "closing_sfx_3d_6.ogg", target_peak_db=-12.5)

    # 19. Closing 3D Beat 7 (5.8s): Hero Cheer in morning light + warm breeze + distant victory bells
    c = StereoCanvas(5.8)
    c.add(synth_wind_bed(5.8, 220, 1050, 1901, 0.16), 0.0, -9.5, pan=0.0)
    add_clip(c, packs, "artisticdude-rpg-sound-pack/inventory/armor-light.wav", at=0.25, gain_db=-6.5, pitch=0.95, pan=0.0, max_len=0.35)
    add_clip(c, packs, "kenney-impact-sounds/audio/impactBell_heavy_000.ogg", at=0.85, gain_db=-5.5, pitch=0.75, pan=-0.38, lp_hz=2800)
    add_clip(c, packs, "kenney-impact-sounds/audio/impactBell_heavy_001.ogg", at=2.10, gain_db=-6.5, pitch=0.63, pan=0.38, lp_hz=2800)
    add_clip(c, packs, "kenney-impact-sounds/audio/impactBell_heavy_002.ogg", at=3.35, gain_db=-7.5, pitch=0.50, pan=-0.20, lp_hz=2600)
    c.render_ogg(out_dir / "closing_sfx_3d_7.ogg", target_peak_db=-14.5)

    # 20. Closing Outro Slide 4 (15.3s): peaceful dawn hillside breeze, hearth, dissipating wisps, birdsong
    c = StereoCanvas(15.3)
    c.add(synth_wind_bed(15.3, 210, 980, 2001, 0.14), 0.0, -7.5, pan=0.0)
    add_clip(c, packs, "lentikula-spell-impacts/audio/healing_6.wav", at=0.45, gain_db=-7.5, pitch=0.85, pan=0.2)
    fl, fr = synth_fire_bed(15.3, 10.0, 260.0, 2002)
    c.add(fl, 0.0, -11.0, pan=-0.45)
    c.add(fr, 0.0, -11.0, pan=0.45)
    c.add(synth_morning_bird(2003), 1.6, -8.5, pan=0.55)
    c.add(synth_morning_bird(2004), 6.2, -9.5, pan=-0.50)
    c.add(synth_morning_bird(2005), 11.4, -10.0, pan=0.45)
    add_clip(c, packs, "kenney-impact-sounds/audio/impactBell_heavy_000.ogg", at=10.2, gain_db=-12.0, pitch=0.75, pan=-0.45, lp_hz=2200)
    c.render_ogg(out_dir / "closing_sfx_outro_4.ogg", target_peak_db=-16.5)

    # -------------------------------------------------------------------------
    # DEPTH 1 DOORWAY CLOSING AUDIO
    # -------------------------------------------------------------------------

    # 21. Depth 1 Door Creak (1.6s): heavy oak/iron gate swinging shut overhead
    c = StereoCanvas(1.6)
    add_clip(c, packs, "kenney-rpg-audio/audio/creak_1.ogg", at=0.02, gain_db=-1.0, pitch=0.55, pan=-0.12)
    add_clip(c, packs, "kenney-rpg-audio/audio/creak_3.ogg", at=0.45, gain_db=-2.0, pitch=0.50, pan=0.12)
    add_clip(c, packs, "artisticdude-rpg-sound-pack/inventory/chainmail1.wav", at=0.15, gain_db=-5.0, pitch=0.55, pan=0.0, lp_hz=2200)
    c.render_ogg(out_dir / "depth1_door_creak.ogg", target_peak_db=-9.5, fade_in=0.04, fade_out=0.12)

    # 22. Depth 1 Door Slam (1.4s): heavy gate slam on exact shut frame with cavern tail
    c = StereoCanvas(1.4)
    add_clip(c, packs, "kenney-impact-sounds/audio/impactMetal_heavy_000.ogg", at=0.0, gain_db=0.0, pitch=0.58, pan=0.0)
    add_clip(c, packs, "kenney-impact-sounds/audio/impactPunch_heavy_000.ogg", at=0.0, gain_db=1.0, pitch=0.48, pan=0.0)
    add_clip(c, packs, "kenney-impact-sounds/audio/impactPlate_heavy_000.ogg", at=0.01, gain_db=-3.0, pitch=0.58, pan=-0.1)
    add_clip(c, packs, "kenney-rpg-audio/audio/door_close_1.ogg", at=0.02, gain_db=-1.5, pitch=0.68, pan=0.1)
    add_clip(c, packs, "artisticdude-rpg-sound-pack/inventory/chainmail2.wav", at=0.08, gain_db=-7.5, pitch=0.58, pan=0.0, max_len=0.55)
    c.render_ogg(out_dir / "depth1_door_slam.ogg", target_peak_db=-4.5, fade_in=0.005, fade_out=0.35)


def main() -> None:
    parser = argparse.ArgumentParser(description="Build 48 kHz stereo cutscene and Depth-1 door SFX clips.")
    parser.add_argument(
        "--audio-packs-dir",
        type=Path,
        required=True,
        help="Directory containing the 8 required CC0-1.0 source audio packs.",
    )
    parser.add_argument("--out-dir", type=Path, default=OUT_DIR)
    args = parser.parse_args()

    build_all(args.audio_packs_dir, args.out_dir)
    files = sorted(args.out_dir.glob("*.ogg"))
    print(f"Generated {len(files)} stereo SFX clips in {os.fspath(args.out_dir)}:")
    for f in files:
        print(f"  {f.name} ({f.stat().st_size / 1024:.1f} KiB)")


if __name__ == "__main__":
    main()
