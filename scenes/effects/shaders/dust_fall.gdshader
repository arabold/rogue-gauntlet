shader_type spatial;
// Dust shaken loose along a wall's top, on one sheet standing before its face (one unit is one metre, the floor at
// y = 0): a few thin streams of grit that let go one after another, thicken, sputter and run dry, with a fine veil
// drifting down after them. Every point shows the dust that broke loose `left` seconds after the start, read back from
// how long it takes to fall this far, so clumps speed up and stretch as they drop, and a stream's head and tail fall
// with it. No particles.
render_mode blend_mix, depth_draw_never, cull_disabled, shadows_disabled, specular_disabled;

#include "res://scenes/levels/fog_of_war.gdshaderinc"

uniform sampler2D noise_texture : repeat_enable, filter_linear;
uniform vec4 tint : source_color = vec4(0.72, 0.63, 0.52, 0.8);
/// How much the dust shows in its own tint, so it reads in a dark gallery.
uniform float glow : hint_range(0.0, 2.0) = 0.16;
/// Where the dust breaks loose, above the floor.
uniform float top = 4.05;
/// How fast a clump of grit ends up falling, in m/s, and how long it takes to get there.
uniform float fall_speed = 4.2;
uniform float gather = 0.4;
/// Seconds since the wall was shaken.
instance uniform float age = 0.0;
instance uniform float seed = 0.0;
/// From a trickle (0) to a whole stretch of wall coming down (1).
instance uniform float strength : hint_range(0.0, 1.0) = 0.5;

const int STREAMS = 7;

varying vec3 local;
varying float fog_clear;

// Single grains, long with their speed: 1 inside one, 0 between them. `share` of the cells hold a grain.
float grains(vec2 cell, float share) {
	vec2 id = floor(cell);
	vec2 p = fract(cell) - 0.5;
	float draw = fract(sin(dot(id, vec2(127.1, 311.7)) + seed * 43.0) * 43758.5453);
	float shift = (fract(draw * 91.7) - 0.5) * 0.5;
	return step(draw, share) * smoothstep(0.5, 0.1, length(vec2((p.x - shift) * 1.7, p.y)));
}

float hash(float n) { return fract(sin(n * 12.9898 + seed * 78.233) * 43758.5453); }

void vertex() {
	local = VERTEX;
	NORMAL = normalize(NORMAL + vec3(0.0, 0.8, 0.0));
	fog_clear = 1.0 - fog_alpha((MODEL_MATRIX * vec4(VERTEX.x, 0.0, 0.3, 1.0)).xz);
}

void fragment() {
	float drop = top - local.y;
	if (drop < 0.0) discard;
	// Falling dust gathers speed over its first metre, then drifts at a steady pace.
	float left = age - (drop / fall_speed + gather * (1.0 - exp(-drop * 1.6)));
	float veil_left = age - drop / (fall_speed * 0.42) - 0.12;
	if (max(left, veil_left) <= 0.0) discard;
	float spread = mix(0.35, 1.05, strength);
	float amount = mix(2.6, float(STREAMS), strength);
	float grit = 0.0;
	float veil = 0.0;
	for (int i = 0; i < STREAMS; i++) {
		float n = float(i) + 1.0;
		float share = clamp(amount - float(i), 0.0, 1.0);
		if (share <= 0.0) break;
		float start = i == 0 ? 0.0 : hash(n) * mix(0.9, 0.55, strength);
		float lasts = mix(0.35, 1.15, hash(n * 3.1)) * mix(0.8, 1.25, strength);
		float t = left - start;
		float v = veil_left - start;
		// Not yet broken loose, or already past: nothing of this stream shows here.
		if ((t <= 0.0 || t >= lasts + 0.35) && (v <= 0.0 || v >= lasts + 1.0)) continue;
		float centre = (hash(n * 5.7) * 2.0 - 1.0) * spread;
		// It bounces off the rock on its way, so a stream never hangs dead straight.
		centre += (texture(noise_texture, vec2(n * 0.31 + seed, drop * 0.09 - age * 0.02)).r - 0.5) * 0.34 * smoothstep(0.0, 1.5, drop);
		float across = local.x - centre;
		float width = mix(0.05, 0.13, hash(n * 7.3)) * (0.5 + 0.6 * drop);
		float body = exp(-across * across / (width * width));
		if (body > 0.004 && t > 0.0) {
			// It lets go with a few loose grains, runs full and dries up slowly, sputtering at the end.
			float flow = smoothstep(0.0, 0.3, t) * (1.0 - smoothstep(lasts * 0.3, lasts, t));
			float clumps = texture(noise_texture, vec2(across * 1.3 + n * 0.17, t * 0.5 + n * 0.41)).r * 0.6
				+ texture(noise_texture, vec2(across * 3.7 - n * 0.23, t * 1.5 + seed)).g * 0.4;
			// A falling stream spreads into the air it drags along: dense at the crest, loose at the foot.
			float powder = flow * body * smoothstep(0.18, 0.85, clumps) * mix(0.85, 0.42, drop / top);
			float loose = grains(vec2(across * 26.0, t * 9.0) + n * 17.0, 0.5 * sqrt(flow)) * sqrt(body)
				* (1.0 - smoothstep(lasts, lasts + 0.35, t));
			grit += share * (powder + loose * 0.5);
		}
		float soft = 0.2 + 0.16 * drop;
		if (v > 0.0) veil += share * exp(-across * across / (soft * soft)) * smoothstep(0.0, 0.35, v) * (1.0 - smoothstep(lasts * 0.5, lasts + 1.0, v));
	}
	float curl = texture(noise_texture, vec2(local.x * 0.33 + seed, local.y * 0.24 + age * 0.21)).r * 0.6
		+ texture(noise_texture, vec2(local.x * 0.8 - age * 0.05, local.y * 0.55 + age * 0.34 + seed)).g * 0.4;
	// The veil thins and tears as it comes down.
	veil = min(veil, 1.5) * smoothstep(0.22 + 0.04 * drop, 0.8, curl) * 0.4;
	// The streams start ragged along the crest and melt into the dust they raise at the foot.
	float ends = smoothstep(0.0, 0.16, drop) * smoothstep(0.0, 0.45, local.y) * (1.0 - smoothstep(1.35, 1.7, abs(local.x)));
	float cover = (min(grit, 1.0) + veil) * ends * fog_clear * tint.a;
	if (cover < 0.004) discard;
	// The heart of a stream is dense and catches the light, its fringe is thin and darker.
	ALBEDO = tint.rgb * mix(0.74, 1.1, clamp(grit, 0.0, 1.0));
	EMISSION = ALBEDO * glow;
	ROUGHNESS = 1.0;
	ALPHA = min(cover, 0.92);
}
