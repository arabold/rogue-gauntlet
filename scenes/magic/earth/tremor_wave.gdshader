shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"

// The floor under Tremor's rolling stone lip: a dark scuffed band where the stone heaves, and fissures it tears behind
// it that close again as the wave passes. No glow: the wave is stone and dust.
uniform float progress : hint_range(0.0, 1.0) = 0.0;
// Fraction of the gameplay radius the wave has reached, fed by its timeline's WaveFront so hits follow the drawn front.
uniform float wave_front = 0.0;
// Plane distance (0 centre, 1 border) at which the gameplay radius lies.
uniform float wave_edge = 1.0;
uniform float effect_fade = 1.0;
uniform vec4 scuff_color : source_color = vec4(0.07, 0.055, 0.045, 1.0);

float wave_hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float wave_noise(vec2 p) {
	vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
	return mix(mix(wave_hash(i), wave_hash(i + vec2(1.0, 0.0)), f.x), mix(wave_hash(i + vec2(0.0, 1.0)), wave_hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

void vertex() {
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p);
	float front = wave_front * wave_edge;
	if (r > front + 0.06 || r > 1.0 || effect_fade <= 0.005) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	float grain = wave_noise(p * 26.0);
	// The scuff hugs the lip: sharp ahead of it, trailing a little behind.
	float behind = front - r;
	float scuff = behind < 0.0 ? 1.0 - smoothstep(0.0, 0.05, -behind) : 1.0 - smoothstep(0.02, 0.16, behind);
	// Fissures fan out behind the front and close within a short stretch of it.
	float angle = atan(p.y, p.x);
	float arms = pow(abs(sin(angle * 7.0 + wave_noise(p * 5.0) * 5.0)), 48.0);
	float fissures = arms * smoothstep(0.08, 0.3, r) * (1.0 - smoothstep(0.05, 0.38, behind));
	float mask = max(scuff * (0.55 + 0.45 * grain), fissures * 0.9);
	ALBEDO = scuff_color.rgb;
	ALPHA = clamp(mask * 0.7 * effect_fade, 0.0, 0.75);
}
