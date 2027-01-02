#!/usr/bin/env python3
"""Makes sound effect takes from text with Stable Audio 3 Medium, as raw material for scripts/mix_sounds.py.

The model runs locally on Apple silicon and lives outside the project, in ~/.local/opt/stable-audio-3 (or STABLE_AUDIO_HOME): `src/` is
github.com/Stability-AI/stable-audio-3 at the commit in assets/stable-audio/takes.json, with a venv in src/optimized/mlx, and `hf/` holds the weights.

  A=~/.local/opt/stable-audio-3; HF_HOME=$A/hf HF_HUB_OFFLINE=1 $A/src/optimized/mlx/.venv/bin/python scripts/generate_sounds.py <jobs.json> <outdir>

A job names its prompts: {"chain": {"prompts": ["..."], "seconds": 2.5, "takes": 6}}. Takes are written as <job>_p<prompt>_<take>.wav; keep them outside
the project. Cut the good ones into assets/stable-audio/audio/, record prompt, seed and cut in takes.json, and layer them in a recipe.
"""
import json
import math
import os
import sys
from pathlib import Path

HOME = Path(os.environ.get("STABLE_AUDIO_HOME", Path.home() / ".local/opt/stable-audio-3")) / "src/optimized/mlx"
sys.path[:0] = [str(HOME), str(HOME / "scripts")]

import mlx.core as mx
import numpy as np
import sa3_mlx as sa3

STEPS = 8
PRECISION = mx.float16


def seed_of(prompt, take):
	"""The seed recorded in takes.json, which makes a take again."""
	return 1000 * prompt + take + 1


def main():
	jobs, out = json.loads(Path(sys.argv[1]).read_text()), Path(sys.argv[2])
	out.mkdir(parents=True, exist_ok=True)
	encoder = sa3.T5Gemma.from_npz(str(sa3.ensure_local(sa3.T5GEMMA_NPZ_REL)))
	padding, duration = sa3.load_conditioner_from_npz(str(sa3.ensure_local(sa3.DIT_CHOICES["medium"]["ckpt"])), prefix="cond.")
	decoder = sa3.load_decoder("same-l", mx.float32)[0]
	model, loaded = None, 0
	for name, job in jobs.items():
		seconds = job.get("seconds", 2.5)
		length = math.ceil(seconds * sa3.SAMPLE_RATE / sa3.SAMPLES_PER_LATENT)
		length += length % 2
		if length != loaded:
			model, loaded = sa3.load_dit("medium", T_lat=length, dtype=PRECISION)[0], length
		for index, prompt in enumerate(job["prompts"]):
			embedded, mask = encoder.encode(["TrackType: SFX, " + prompt], max_len=256)
			lasting = duration(seconds).astype(PRECISION)
			context = mx.concatenate([sa3.apply_prompt_padding(embedded.astype(PRECISION), mask, padding.astype(PRECISION)), lasting], axis=1)
			for take in range(job.get("takes", 6)):
				seed = seed_of(index, take)
				noise = mx.random.normal((1, 256, length), dtype=PRECISION, key=mx.random.key(seed))
				latent = sa3.sample_flow_pingpong(lambda x, t: model(x, t, context, lasting[:, 0, :], local_add_cond=None), noise,
					sa3.build_pingpong_schedule(STEPS, sigma_max=1.0, use_logsnr_shift=True), seed=seed + 1)
				audio = np.array(sa3.patched_decode(decoder(latent.astype(mx.float32)), patch_size=256, channels=2).astype(mx.float32))[0]
				audio = audio[:, :int(seconds * sa3.SAMPLE_RATE)]
				path = out / f"{name}_p{index}_{take}.wav"
				sa3.save_wav(str(path), audio / max(1, np.abs(audio).max() / 0.95))
				print(path.name, "seed", seed, flush=True)


if __name__ == "__main__":
	main()
