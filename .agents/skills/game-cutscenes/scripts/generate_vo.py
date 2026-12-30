#!/usr/bin/env python3
"""Synthesize and word-align Rogue Gauntlet cutscene narration via Gemini TTS + 2.5 Flash.

Reads beats, captions, and CutsceneVoiceTrack targets directly from:
  - scenes/cutscenes/sequences/opening_cutscene.tres
  - scenes/cutscenes/sequences/closing_dawn_cutscene.tres

Examples:
  python generate_vo.py --list
  python generate_vo.py --audition opening_slide_1 --out-mp3 /tmp/audition.mp3
  python generate_vo.py --clip opening_slide_1 --force --sync-tres
  python generate_vo.py --all --align-only --sync-tres
"""

from __future__ import annotations

import argparse
import base64
import json
import os
import re
import subprocess
from dataclasses import dataclass, field
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[4]
SEQUENCES = (
    REPO_ROOT / "scenes" / "cutscenes" / "sequences" / "opening_cutscene.tres",
    REPO_ROOT / "scenes" / "cutscenes" / "sequences" / "closing_dawn_cutscene.tres",
)
VO_DIR = REPO_ROOT / "assets" / "custom-cutscenes" / "voices"
DEFAULT_WORK_DIR = Path("/tmp/rg-cutscenes-vo")

DEFAULT_VOICE = "en-gb-storyteller-4"
TTS_MODEL = "gemini-3.8-flash-tts"
ALIGN_MODEL = "gemini-2.5-flash"
DEFAULT_SLIDE_TEXT_DELAY = 0.35

PEACE_STYLE = (
    "Natural, grounded British storybook narrator telling an ancient legend. "
    "Speak strictly in your natural, relaxed pitch with clear diction, quiet mythic warmth, "
    "and a steady unhurried storytelling pace — never force your pitch lower or put on a "
    "theatrical trailer voice."
)

DARK_STYLE = (
    "Natural, grounded British storybook narrator telling a solemn dark-fantasy chronicle. "
    "Speak strictly in your natural, relaxed pitch with clear diction, quiet gravity, "
    "and a steady decisive storytelling pace — never push your voice artificially lower "
    "or put on a movie-trailer voice."
)

THRESHOLD_STYLE = (
    "Natural, grounded British storybook narrator at the start of a perilous descent. "
    "Speak strictly in your natural, relaxed pitch with crisp diction, dry adventure poise, "
    "and a brisk decisive pace — never force your pitch lower or put on a movie-trailer voice."
)

DAWN_STYLE = (
    "Natural, grounded British storybook narrator closing an ancient legend at sunrise. "
    "Speak strictly in your natural, relaxed pitch with quiet warmth, relief, "
    "and clear steady phrasing — never force your pitch lower or drag out vowels."
)

DAWN_CLIP_PREFIXES = ("closing_3d_6", "closing_3d_7", "closing_outro_slide_4")
PEACE_CLIPS = {"opening_slide_0", "opening_slide_2"}
THRESHOLD_CLIPS = {"opening_3d_1", "opening_3d_2", "opening_3d_3"}

SECTION_HEADER_RE = re.compile(r"^\[([^\]]+)\]\s*$", re.MULTILINE)
ATTR_RE = re.compile(r'(\w+)="([^"]*)"')
KV_EXT_RE = re.compile(r'([A-Za-z_]\w*)\s*=\s*ExtResource\("([^"]+)"\)')
KV_SUB_RE = re.compile(r'([A-Za-z_]\w*)\s*=\s*SubResource\("([^"]+)"\)')
KV_FLOAT_RE = re.compile(r'([A-Za-z_]\w*)\s*=\s*([-+]?\d+(?:\.\d+)?)')


@dataclass
class Section:
    header: str
    kind: str
    attrs: dict[str, str]
    header_start: int
    body_start: int
    body_end: int
    body: str


@dataclass
class ClipSpec:
    clip_id: str
    sequence_path: Path
    beat_sub_id: str
    voice_track_sub_id: str
    ext_id: str
    ogg_res_path: str
    text: str
    is_slide: bool
    style_key: str
    beat_duration: float
    existing_vo_end: float | None = None
    is_class_variant: bool = False


@dataclass
class SequenceDoc:
    path: Path
    raw: str
    has_trailing_newline: bool
    ext_resources: dict[str, dict[str, str]] = field(default_factory=dict)
    sub_resources: dict[str, Section] = field(default_factory=dict)
    sections: list[Section] = field(default_factory=list)


def scan_quoted_string(text: str, open_quote_idx: int) -> tuple[str, int]:
    """Read a Godot .tres double-quoted string (including real newlines and escapes)."""
    assert text[open_quote_idx] == '"'
    out: list[str] = []
    i = open_quote_idx + 1
    while i < len(text):
        ch = text[i]
        if ch == "\\" and i + 1 < len(text):
            nxt = text[i + 1]
            if nxt == "n":
                out.append("\n")
            elif nxt == "t":
                out.append("\t")
            elif nxt in ('"', "\\"):
                out.append(nxt)
            else:
                out.append(nxt)
            i += 2
            continue
        if ch == '"':
            return "".join(out), i + 1
        out.append(ch)
        i += 1
    raise ValueError(f"Unterminated quoted string at offset {open_quote_idx}")


def extract_string_prop(body: str, key: str) -> str | None:
    m = re.search(rf'(?m)^{re.escape(key)}\s*=\s*"', body)
    if not m:
        return None
    val, _ = scan_quoted_string(body, m.end() - 1)
    return val


def extract_dict_prop(body: str, key: str) -> dict[str, str]:
    m = re.search(rf'(?m)^{re.escape(key)}\s*=\s*\{{', body)
    if not m:
        return {}
    depth = 1
    i = m.end()
    in_str = False
    while i < len(body) and depth > 0:
        ch = body[i]
        if ch == "\\" and in_str:
            i += 2
            continue
        if ch == '"':
            in_str = not in_str
        elif not in_str:
            if ch == "{":
                depth += 1
            elif ch == "}":
                depth -= 1
                if depth == 0:
                    block = body[m.end() : i]
                    return parse_dict_entries(block)
        i += 1
    return {}


def parse_dict_entries(block: str) -> dict[str, str]:
    entries: dict[str, str] = {}
    i = 0
    while i < len(block):
        q = block.find('"', i)
        if q == -1:
            break
        k, pos = scan_quoted_string(block, q)
        colon = block.find(":", pos)
        if colon == -1:
            break
        val_start = colon + 1
        while val_start < len(block) and block[val_start] in " \t":
            val_start += 1
        if val_start < len(block) and block[val_start] == '"':
            v, end_pos = scan_quoted_string(block, val_start)
            entries[k] = v
            i = end_pos
        else:
            m_sub = re.match(r'SubResource\("([^"]+)"\)', block[val_start:])
            if m_sub:
                entries[k] = m_sub.group(1)
                i = val_start + m_sub.end()
            else:
                nl = block.find("\n", val_start)
                i = nl + 1 if nl != -1 else len(block)
    return entries


def parse_float_array(body: str, key: str) -> list[float]:
    m = re.search(rf'(?m)^{re.escape(key)}\s*=\s*PackedFloat32Array\(([^)]*)\)', body)
    if not m or not m.group(1).strip():
        return []
    return [float(x.strip()) for x in m.group(1).split(",") if x.strip()]


def parse_sequence(path: Path) -> tuple[SequenceDoc, list[ClipSpec]]:
    raw = path.read_text(encoding="utf-8")
    doc = SequenceDoc(path=path, raw=raw, has_trailing_newline=raw.endswith("\n"))
    matches = list(SECTION_HEADER_RE.finditer(raw))
    for idx, m in enumerate(matches):
        header_line = m.group(1)
        kind = header_line.split()[0]
        attrs = dict(ATTR_RE.findall(header_line))
        body_start = m.end() + 1 if m.end() < len(raw) and raw[m.end()] == "\n" else m.end()
        body_end = matches[idx + 1].start() if idx + 1 < len(matches) else len(raw)
        body = raw[body_start:body_end]
        sec = Section(
            header=header_line,
            kind=kind,
            attrs=attrs,
            header_start=m.start(),
            body_start=body_start,
            body_end=body_end,
            body=body,
        )
        doc.sections.append(sec)
        if kind == "ext_resource" and "id" in attrs:
            doc.ext_resources[attrs["id"]] = attrs
        elif kind == "sub_resource" and "id" in attrs:
            doc.sub_resources[attrs["id"]] = sec

    clips: list[ClipSpec] = []
    for sec in doc.sections:
        if sec.kind != "sub_resource":
            continue
        sub_id = sec.attrs.get("id", "")
        if not sub_id.startswith("Beat_"):
            continue
        caption = extract_string_prop(sec.body, "Caption") or ""
        class_captions = extract_dict_prop(sec.body, "ClassCaptions")
        subs = dict(KV_SUB_RE.findall(sec.body))
        floats = {k: float(v) for k, v in KV_FLOAT_RE.findall(sec.body)}
        is_slide = "Slide" in subs
        beat_dur = floats.get("Duration", 0.0)

        vt_id = subs.get("VoiceTrack")
        if vt_id and caption:
            spec = build_clip_spec(doc, path, sub_id, vt_id, caption, is_slide, beat_dur, False)
            if spec:
                clips.append(spec)

        class_vts = extract_dict_prop(sec.body, "ClassVoiceTracks")
        for cls_name, cls_vt_id in class_vts.items():
            cls_caption = class_captions.get(cls_name) or caption
            if cls_caption:
                spec = build_clip_spec(doc, path, sub_id, cls_vt_id, cls_caption, is_slide, beat_dur, True)
                if spec:
                    clips.append(spec)

    return doc, clips


def build_clip_spec(
    doc: SequenceDoc,
    seq_path: Path,
    beat_sub_id: str,
    vt_id: str,
    caption: str,
    is_slide: bool,
    beat_dur: float,
    is_class_variant: bool,
) -> ClipSpec | None:
    vt_sec = doc.sub_resources.get(vt_id)
    if not vt_sec:
        return None
    exts = dict(KV_EXT_RE.findall(vt_sec.body))
    clip_ext = exts.get("Clip")
    if not clip_ext or clip_ext not in doc.ext_resources:
        return None
    ogg_res = doc.ext_resources[clip_ext].get("path", "")
    clip_id = Path(ogg_res).stem
    sent_ends = parse_float_array(vt_sec.body, "SentenceEndTimes")
    existing_vo_end = sent_ends[-1] if sent_ends else None
    if clip_id.startswith(DAWN_CLIP_PREFIXES):
        style_key = "dawn"
    elif clip_id in PEACE_CLIPS:
        style_key = "peace"
    elif clip_id in THRESHOLD_CLIPS:
        style_key = "threshold"
    else:
        style_key = "dark"
    return ClipSpec(
        clip_id=clip_id,
        sequence_path=seq_path,
        beat_sub_id=beat_sub_id,
        voice_track_sub_id=vt_id,
        ext_id=clip_ext,
        ogg_res_path=ogg_res,
        text=caption,
        is_slide=is_slide,
        style_key=style_key,
        beat_duration=beat_dur,
        existing_vo_end=existing_vo_end,
        is_class_variant=is_class_variant,
    )


def resolve_ogg_path(spec: ClipSpec) -> Path:
    rel = spec.ogg_res_path.removeprefix("res://")
    return REPO_ROOT / rel


def load_gemini_key() -> str:
    env_key = os.environ.get("GEMINI_API_KEY", "").strip()
    if env_key:
        return env_key

    candidates: list[Path] = [REPO_ROOT / ".env"]
    try:
        common_git = subprocess.check_output(
            ["git", "rev-parse", "--path-format=absolute", "--git-common-dir"],
            cwd=str(REPO_ROOT),
            text=True,
        ).strip()
        candidates.append(Path(common_git).parent / ".env")
    except Exception:
        pass

    for env_file in candidates:
        if not env_file.is_file():
            continue
        for line in env_file.read_text(encoding="utf-8").splitlines():
            if "=" in line and not line.strip().startswith("#"):
                k, v = line.split("=", 1)
                if k.strip() == "GEMINI_API_KEY":
                    val = v.strip().strip("'\"")
                    if val:
                        return val
    raise RuntimeError("GEMINI_API_KEY not found in environment, repo .env, or main checkout .env")


def extract_audio_from_json(obj) -> tuple[bytes, str] | None:
    if isinstance(obj, dict):
        if "data" in obj and isinstance(obj["data"], str) and len(obj["data"]) > 100:
            mime = obj.get("mimeType") or obj.get("mime_type") or ""
            return base64.b64decode(obj["data"]), mime
        for key in ("inlineData", "inline_data"):
            if key in obj:
                res = extract_audio_from_json(obj[key])
                if res:
                    return res
        for v in obj.values():
            res = extract_audio_from_json(v)
            if res:
                return res
    elif isinstance(obj, list):
        for item in obj:
            res = extract_audio_from_json(item)
            if res:
                return res
    return None


def call_gemini_tts(gemini_key: str, text: str, style: str, voice_id: str) -> tuple[bytes, str]:
    import requests

    url = "https://generativelanguage.googleapis.com/v1beta/interactions"
    headers = {"x-goog-api-key": gemini_key, "Content-Type": "application/json"}
    tts_text = " ".join(ln.strip() for ln in text.splitlines() if ln.strip())
    payload = {
        "model": TTS_MODEL,
        "input": [
            {
                "type": "user_input",
                "content": [
                    {
                        "type": "text",
                        "text": tts_text,
                        "annotations": [{"type": "speech_metadata", "style": style}],
                    }
                ],
            }
        ],
        "response_format": {"type": "audio"},
        "generation_config": {"speech_config": [{"voice": voice_id}]},
    }
    resp = requests.post(url, headers=headers, json=payload, timeout=90)
    if not resp.ok:
        raise RuntimeError(f"Gemini TTS HTTP {resp.status_code}: {resp.text[:350]}")
    ctype = resp.headers.get("Content-Type", "")
    if "json" not in ctype.lower():
        return resp.content, ctype
    extracted = extract_audio_from_json(resp.json())
    if not extracted:
        raise RuntimeError(f"Unexpected Gemini JSON keys: {list(resp.json().keys())}")
    return extracted


def probe_duration(path: Path) -> float:
    out = subprocess.check_output(
        ["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", str(path)],
        text=True,
    ).strip()
    return round(float(out), 3)


def prepare_audio(
    audio_bytes: bytes,
    mime: str,
    cid: str,
    is_slide: bool,
    work_dir: Path,
    ogg_out: Path | None,
) -> tuple[Path, float]:
    work_dir.mkdir(parents=True, exist_ok=True)
    raw_wav = work_dir / f"{cid}_raw.wav"
    if audio_bytes[:4] == b"RIFF" or "wav" in mime.lower():
        raw_wav.write_bytes(audio_bytes)
    else:
        pcm_path = work_dir / f"{cid}.raw"
        pcm_path.write_bytes(audio_bytes)
        subprocess.run(
            ["ffmpeg", "-y", "-f", "s16le", "-ar", "24000", "-ac", "1", "-i", str(pcm_path), str(raw_wav)],
            check=True,
            stdout=subprocess.DEVNULL,
            stderr=subprocess.DEVNULL,
        )

    raw_dur = probe_duration(raw_wav)
    final_wav = work_dir / f"{cid}.wav"
    tempo = 1.0
    if is_slide and raw_dur > 17.5:
        tempo = min(1.22, raw_dur / 16.0)
    elif not is_slide and raw_dur > 6.2:
        tempo = min(1.20, raw_dur / 5.2)

    if tempo > 1.01:
        subprocess.run(
            ["ffmpeg", "-y", "-i", str(raw_wav), "-filter:a", f"atempo={tempo:.4f}", str(final_wav)],
            check=True,
            stdout=subprocess.DEVNULL,
            stderr=subprocess.DEVNULL,
        )
    else:
        final_wav.write_bytes(raw_wav.read_bytes())

    dur = probe_duration(final_wav)
    if ogg_out is not None:
        ogg_out.parent.mkdir(parents=True, exist_ok=True)
        subprocess.run(
            [
                "ffmpeg",
                "-y",
                "-i",
                str(final_wav),
                "-ar",
                "48000",
                "-ac",
                "2",
                "-strict",
                "-2",
                "-c:a",
                "vorbis",
                "-b:a",
                "160k",
                str(ogg_out),
            ],
            check=True,
            stdout=subprocess.DEVNULL,
            stderr=subprocess.DEVNULL,
        )
        dur = probe_duration(ogg_out)
    return final_wav, dur


def ogg_to_wav(ogg_path: Path, wav_out: Path) -> tuple[Path, float]:
    wav_out.parent.mkdir(parents=True, exist_ok=True)
    subprocess.run(
        ["ffmpeg", "-y", "-i", str(ogg_path), "-ar", "48000", "-ac", "1", str(wav_out)],
        check=True,
        stdout=subprocess.DEVNULL,
        stderr=subprocess.DEVNULL,
    )
    return wav_out, probe_duration(ogg_path)


def norm(tok: str) -> str:
    return re.sub(r"[^a-z0-9]", "", tok.lower())


def call_gemini_word_align(client, wav_path: Path, audio_dur: float, spoken_words: list[str]) -> list[dict]:
    from google.genai import types

    wav_bytes = wav_path.read_bytes()
    transcript = " ".join(spoken_words)
    prompt = (
        f"Listen carefully to this {audio_dur:.2f}-second narration clip.\n"
        f"Return ONLY a JSON array of exactly {len(spoken_words)} objects, one per spoken word in order: "
        f'[{{"w": word, "s": start_seconds, "e": end_seconds}}].\n'
        f"Every timestamp must be measured carefully to 0.05s precision within [0.0, {audio_dur:.2f}].\n"
        f"Exact word list ({len(spoken_words)} words): {json.dumps(spoken_words)}\n"
        f"Full spoken transcript: {transcript}"
    )
    resp = client.models.generate_content(
        model=ALIGN_MODEL,
        contents=[types.Part.from_bytes(data=wav_bytes, mime_type="audio/wav"), prompt],
        config=types.GenerateContentConfig(response_mime_type="application/json", temperature=0.1),
    )
    arr = json.loads(resp.text)
    if not isinstance(arr, list):
        raise AssertionError(f"Expected JSON array, got {type(arr)}")
    return arr


def align_words(client, wav_path: Path, caption_text: str, audio_dur: float) -> dict:
    lines = [ln.strip() for ln in caption_text.splitlines() if ln.strip()]
    expected = [w for ln in lines for w in ln.split()]
    spoken_indices = [i for i, w in enumerate(expected) if norm(w)]
    spoken_words = [expected[i] for i in spoken_indices]

    matched: dict[int, tuple[float, float]] = {}
    for attempt in range(3):
        try:
            raw_arr = call_gemini_word_align(client, wav_path, audio_dur, spoken_words)
            cleaned = []
            for item in raw_arr:
                if not isinstance(item, dict):
                    continue
                w_norm = norm(str(item.get("w") or item.get("word") or ""))
                if not w_norm:
                    continue
                s_val = float(item.get("s") if item.get("s") is not None else item.get("start", 0.0))
                e_raw = item.get("e") if item.get("e") is not None else item.get("end")
                e_val = float(e_raw) if e_raw is not None else s_val + 0.22
                cleaned.append({"norm": w_norm, "s": s_val, "e": e_val})
            matched.clear()
            wi = 0
            si = 0
            while si < len(spoken_indices):
                idx = spoken_indices[si]
                exp_norm = norm(expected[idx])
                if wi >= len(cleaned):
                    raise AssertionError(f"Ran out of aligned words at '{expected[idx]}' ({si}/{len(spoken_indices)})")
                if cleaned[wi]["norm"] == exp_norm:
                    matched[idx] = (cleaned[wi]["s"], cleaned[wi]["e"])
                    wi += 1
                    si += 1
                elif wi + 1 < len(cleaned) and (cleaned[wi]["norm"] + cleaned[wi + 1]["norm"]) == exp_norm:
                    matched[idx] = (cleaned[wi]["s"], cleaned[wi + 1]["e"])
                    wi += 2
                    si += 1
                elif si + 1 < len(spoken_indices) and (exp_norm + norm(expected[spoken_indices[si + 1]])) == cleaned[wi]["norm"]:
                    s0, e1 = cleaned[wi]["s"], cleaned[wi]["e"]
                    mid = 0.5 * (s0 + e1)
                    matched[idx] = (s0, mid)
                    matched[spoken_indices[si + 1]] = (mid, e1)
                    wi += 1
                    si += 2
                elif len(cleaned) == len(spoken_indices):
                    matched[idx] = (cleaned[wi]["s"], cleaned[wi]["e"])
                    wi += 1
                    si += 1
                else:
                    raise AssertionError(
                        f"Mismatch at exp='{expected[idx]}' vs got='{cleaned[wi]['norm']}' "
                        f"({len(cleaned)} vs {len(spoken_indices)})"
                    )
            break
        except (AssertionError, json.JSONDecodeError, ValueError) as exc:
            if attempt == 2:
                raise
            print(f"Retrying alignment after error: {exc}")

    word_starts = [0.0] * len(expected)
    word_ends = [0.0] * len(expected)
    for idx, (s, e) in matched.items():
        word_starts[idx] = s
        word_ends[idx] = max(s + 0.06, e)

    for i, w in enumerate(expected):
        if not norm(w):
            prev_e = word_ends[i - 1] if i > 0 else 0.0
            next_s = word_starts[i + 1] if i + 1 < len(expected) else audio_dur
            s = min(next_s, prev_e + 0.02)
            e = min(next_s, max(s + 0.05, prev_e + 0.12))
            word_starts[i] = s
            word_ends[i] = e

    for i in range(len(expected)):
        word_starts[i] = round(max(0.0, min(audio_dur - 0.05, word_starts[i])), 3)
        word_ends[i] = round(min(audio_dur, max(word_starts[i] + 0.05, word_ends[i])), 3)
        if i > 0 and word_starts[i] < word_starts[i - 1]:
            word_starts[i] = word_starts[i - 1]
            if word_ends[i] < word_starts[i] + 0.05:
                word_ends[i] = round(min(audio_dur, word_starts[i] + 0.05), 3)

    sentence_ends: list[float] = []
    cursor = 0
    for ln in lines:
        cnt = len(ln.split())
        sentence_ends.append(word_ends[cursor + cnt - 1])
        cursor += cnt

    assert len(word_starts) == len(expected)
    return {
        "word_count": len(expected),
        "word_starts": word_starts,
        "word_ends": word_ends,
        "sentence_ends": sentence_ends,
    }


def fmt_float(val: float, digits: int = 3) -> str:
    s = f"{round(val, digits):.{digits}f}".rstrip("0").rstrip(".")
    return s if s else "0"


def fmt_float_array(vals: list[float]) -> str:
    return ", ".join(fmt_float(v, 3) for v in vals)


def replace_section_prop(body: str, key: str, new_rhs: str) -> str:
    pattern = re.compile(rf'(?m)^({re.escape(key)}\s*=\s*)([^\n]+)$')
    if pattern.search(body):
        return pattern.sub(rf"\g<1>{new_rhs}", body, count=1)
    lines = body.splitlines()
    lines.append(f"{key} = {new_rhs}")
    return "\n".join(lines) + ("\n" if body.endswith("\n") else "")


def sync_tres_files(
    docs: dict[Path, SequenceDoc],
    specs_by_id: dict[str, ClipSpec],
    results: dict[str, dict],
) -> None:
    affected_beats: set[tuple[Path, str]] = {
        (specs_by_id[cid].sequence_path, specs_by_id[cid].beat_sub_id)
        for cid in results
    }
    specs_by_beat: dict[tuple[Path, str], list[ClipSpec]] = {}
    for spec in specs_by_id.values():
        specs_by_beat.setdefault((spec.sequence_path, spec.beat_sub_id), []).append(spec)

    for seq_path, doc in docs.items():
        updated_bodies: dict[str, str] = {}
        for cid, res in results.items():
            spec = specs_by_id[cid]
            if spec.sequence_path != seq_path:
                continue
            vt_sec = doc.sub_resources[spec.voice_track_sub_id]
            body = updated_bodies.get(vt_sec.attrs["id"], vt_sec.body)
            body = replace_section_prop(body, "WordStartTimes", f"PackedFloat32Array({fmt_float_array(res['word_starts'])})")
            body = replace_section_prop(body, "WordEndTimes", f"PackedFloat32Array({fmt_float_array(res['word_ends'])})")
            body = replace_section_prop(body, "SentenceEndTimes", f"PackedFloat32Array({fmt_float_array(res['sentence_ends'])})")
            updated_bodies[vt_sec.attrs["id"]] = body

        for p, beat_id in affected_beats:
            if p != seq_path:
                continue
            beat_specs = specs_by_beat.get((seq_path, beat_id), [])
            old_vo_ends = [s.existing_vo_end for s in beat_specs if s.existing_vo_end is not None]
            old_vo = max(old_vo_ends) if old_vo_ends else None
            new_vo_ends = [
                results[s.clip_id]["sentence_ends"][-1]
                if s.clip_id in results
                else s.existing_vo_end
                for s in beat_specs
            ]
            resolved_vo_ends = [v for v in new_vo_ends if v is not None]
            if not resolved_vo_ends:
                continue
            new_vo_end = max(resolved_vo_ends)

            beat_sec = doc.sub_resources[beat_id]
            body = updated_bodies.get(beat_id, beat_sec.body)
            floats = {k: float(v) for k, v in KV_FLOAT_RE.findall(body)}
            subs = dict(KV_SUB_RE.findall(body))
            old_dur = floats.get("Duration", 0.0)
            is_slide = "Slide" in subs
            text_delay = DEFAULT_SLIDE_TEXT_DELAY if is_slide else 0.0
            if is_slide:
                slide_sec = doc.sub_resources.get(subs["Slide"])
                if slide_sec is not None:
                    slide_floats = {k: float(v) for k, v in KV_FLOAT_RE.findall(slide_sec.body)}
                    text_delay = max(0.0, slide_floats.get("TextDelaySeconds", DEFAULT_SLIDE_TEXT_DELAY))
            min_pad = 1.45 if is_slide else 0.75
            if old_vo is not None and old_dur > text_delay + old_vo:
                pad = max(min_pad, old_dur - text_delay - old_vo)
                new_dur = round(text_delay + new_vo_end + pad, 2)
            else:
                new_dur = round(max(old_dur, text_delay + new_vo_end + min_pad), 2)
            body = replace_section_prop(body, "Duration", fmt_float(new_dur, 2))
            if "CameraTweenSeconds" in floats:
                old_cam = floats["CameraTweenSeconds"]
                delta = old_dur - old_cam
                if 0.0 <= delta <= 0.3:
                    body = replace_section_prop(body, "CameraTweenSeconds", fmt_float(max(0.1, new_dur - delta), 2))
            updated_bodies[beat_id] = body

        if not updated_bodies:
            continue

        out_parts: list[str] = []
        cursor = 0
        for sec in doc.sections:
            sub_id = sec.attrs.get("id", "")
            if sec.kind == "sub_resource" and sub_id in updated_bodies:
                out_parts.append(doc.raw[cursor : sec.body_start])
                out_parts.append(updated_bodies[sub_id])
                cursor = sec.body_end
        out_parts.append(doc.raw[cursor:])
        new_raw = "".join(out_parts)
        if not doc.has_trailing_newline:
            new_raw = new_raw.rstrip("\n")
        seq_path.write_text(new_raw, encoding="utf-8")
        print(f"Synced {seq_path.relative_to(REPO_ROOT)}")


def resolve_style_key(key: str | None) -> str:
    if not key or key == "dark":
        return DARK_STYLE
    if key == "peace":
        return PEACE_STYLE
    if key == "threshold":
        return THRESHOLD_STYLE
    if key == "dawn":
        return DAWN_STYLE
    return key


def resolve_style(spec: ClipSpec, style_override: str | None) -> str:
    return resolve_style_key(style_override or spec.style_key)


def load_all_specs() -> tuple[dict[Path, SequenceDoc], list[ClipSpec], dict[str, ClipSpec]]:
    docs: dict[Path, SequenceDoc] = {}
    all_clips: list[ClipSpec] = []
    by_id: dict[str, ClipSpec] = {}
    for seq_path in SEQUENCES:
        doc, clips = parse_sequence(seq_path)
        docs[seq_path] = doc
        for clip in clips:
            all_clips.append(clip)
            by_id[clip.clip_id] = clip
    return docs, all_clips, by_id


def cmd_list(clips: list[ClipSpec]) -> None:
    print(f"{'CLIP_ID':<26} {'SEQ':<14} {'TYPE':<6} {'STYLE':<5} {'WORDS':>5} {'OGG_S':>7} {'BEAT_S':>7}")
    print("-" * 76)
    for c in clips:
        seq_label = c.sequence_path.stem.replace("_cutscene", "")
        kind = "slide" if c.is_slide else "3d"
        word_count = len([w for ln in c.text.splitlines() for w in ln.split()])
        ogg = resolve_ogg_path(c)
        ogg_str = f"{probe_duration(ogg):.2f}" if ogg.exists() else "missing"
        print(
            f"{c.clip_id:<26} {seq_label:<14} {kind:<6} {c.style_key:<5} "
            f"{word_count:>5} {ogg_str:>7} {c.beat_duration:>7.2f}"
        )


def main() -> None:
    parser = argparse.ArgumentParser(description="Synthesize and align Rogue Gauntlet cutscene VO.")
    parser.add_argument("--list", action="store_true", help="List all cutscene clips discovered in .tres sequences.")
    parser.add_argument("--audition", metavar="CLIP_ID", help="Synthesize one clip to MP3 without editing repo assets.")
    parser.add_argument("--audition-text", metavar="TEXT", help="Synthesize an arbitrary line to MP3 without modifying repo assets.")
    parser.add_argument("--out-mp3", type=Path, help="Output MP3 path for --audition or --audition-text.")
    parser.add_argument("--clip", nargs="+", metavar="CLIP_ID", help="Target specific clip IDs.")
    parser.add_argument("--all", action="store_true", help="Process all cutscene clips.")
    parser.add_argument("--force", action="store_true", help="Re-synthesize TTS even when .ogg already exists.")
    parser.add_argument("--align-only", action="store_true", help="Skip TTS and re-align existing .ogg files.")
    parser.add_argument("--sync-tres", action="store_true", help="Write word timings & durations back into .tres sequences.")
    parser.add_argument("--voice", default=DEFAULT_VOICE, help=f"Gemini voice ID (default: {DEFAULT_VOICE}).")
    parser.add_argument("--style", help="Override style key ('dark', 'dawn') or pass custom speech_metadata prompt.")
    parser.add_argument("--work-dir", type=Path, default=DEFAULT_WORK_DIR, help=f"Scratch directory (default: {DEFAULT_WORK_DIR}).")
    args = parser.parse_args()

    docs, all_clips, by_id = load_all_specs()
    if args.list:
        cmd_list(all_clips)
        return

    if not args.audition and not args.audition_text and not args.clip and not args.all:
        parser.error("Pass one of --list, --audition <id>, --audition-text <text>, --clip <id...>, or --all")

    from google import genai

    gemini_key = load_gemini_key()
    client = genai.Client(api_key=gemini_key)

    if args.audition_text:
        style = resolve_style_key(args.style or "dark")
        audio_bytes, mime = call_gemini_tts(gemini_key, args.audition_text, style, args.voice)
        wav_path, dur = prepare_audio(audio_bytes, mime, "audition_text", is_slide=True, work_dir=args.work_dir, ogg_out=None)
        mp3_out = args.out_mp3 or (args.work_dir / "audition_text.mp3")
        mp3_out.parent.mkdir(parents=True, exist_ok=True)
        subprocess.run(
            ["ffmpeg", "-y", "-i", str(wav_path), "-c:a", "libmp3lame", "-q:a", "2", str(mp3_out)],
            check=True,
            stdout=subprocess.DEVNULL,
            stderr=subprocess.DEVNULL,
        )
        aligned = align_words(client, wav_path, args.audition_text, dur)
        print(f"AUDITION text -> {mp3_out} (dur={dur}s, words={aligned['word_count']}, sentence_ends={aligned['sentence_ends']})")
        return

    if args.audition:
        spec = by_id.get(args.audition)
        if not spec:
            raise SystemExit(f"Unknown clip ID '{args.audition}'. Run --list to see valid IDs.")
        style = resolve_style(spec, args.style)
        audio_bytes, mime = call_gemini_tts(gemini_key, spec.text, style, args.voice)
        wav_path, dur = prepare_audio(audio_bytes, mime, f"audition_{spec.clip_id}", spec.is_slide, args.work_dir, ogg_out=None)
        mp3_out = args.out_mp3 or (args.work_dir / f"{spec.clip_id}_audition.mp3")
        mp3_out.parent.mkdir(parents=True, exist_ok=True)
        subprocess.run(
            ["ffmpeg", "-y", "-i", str(wav_path), "-c:a", "libmp3lame", "-q:a", "2", str(mp3_out)],
            check=True,
            stdout=subprocess.DEVNULL,
            stderr=subprocess.DEVNULL,
        )
        aligned = align_words(client, wav_path, spec.text, dur)
        print(f"AUDITION {spec.clip_id} -> {mp3_out} (dur={dur}s, words={aligned['word_count']}, sentence_ends={aligned['sentence_ends']})")
        return

    selected_ids = [c.clip_id for c in all_clips] if args.all else list(args.clip)
    for cid in selected_ids:
        if cid not in by_id:
            raise SystemExit(f"Unknown clip ID '{cid}'. Run --list to see valid IDs.")

    results: dict[str, dict] = {}
    for cid in selected_ids:
        spec = by_id[cid]
        ogg_path = resolve_ogg_path(spec)
        if args.align_only:
            if not ogg_path.exists():
                raise FileNotFoundError(f"Missing {ogg_path} for --align-only")
            wav_path, dur = ogg_to_wav(ogg_path, args.work_dir / f"{cid}_align.wav")
        elif ogg_path.exists() and not args.force:
            wav_path = args.work_dir / f"{cid}.wav"
            if wav_path.exists():
                dur = probe_duration(ogg_path)
            else:
                wav_path, dur = ogg_to_wav(ogg_path, wav_path)
        else:
            style = resolve_style(spec, args.style)
            audio_bytes, mime = call_gemini_tts(gemini_key, spec.text, style, args.voice)
            wav_path, dur = prepare_audio(audio_bytes, mime, cid, spec.is_slide, args.work_dir, ogg_out=ogg_path)

        aligned = align_words(client, wav_path, spec.text, dur)
        results[cid] = {
            "ogg": spec.ogg_res_path,
            "duration": dur,
            **aligned,
        }
        print(f"OK {cid}: dur={dur}s, words={aligned['word_count']}, sentence_ends={aligned['sentence_ends']}")

    timings_out = args.work_dir / "vo_timings.json"
    timings_out.parent.mkdir(parents=True, exist_ok=True)
    timings_out.write_text(json.dumps({"model": TTS_MODEL, "voice": args.voice, "clips": results}, indent=2), encoding="utf-8")
    print(f"Wrote timings summary: {timings_out}")

    if args.sync_tres:
        sync_tres_files(docs, by_id, results)


if __name__ == "__main__":
    main()
