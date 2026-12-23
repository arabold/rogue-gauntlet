shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://scenes/effects/world/shaders/energy_flow.gdshaderinc"

// Bloodlust breaking out: energy ruptures from the body in every direction at once, facing the camera. Streaks race out
// behind a bright front and tear apart from the inside.
uniform float envelope = 1.0;
uniform float effect_time = 0.0;
uniform float phase = 0.0;
uniform float brightness = 0.8;
// How far the card's middle stands above the floor, in metres of the unscaled actor.
uniform float lift = 1.2;
varying vec3 view_point;

void vertex() {
	vec4 center = MODELVIEW_MATRIX * vec4(0.0, 0.0, 0.0, 1.0);
	center.xy += VERTEX.xy * length(MODEL_MATRIX[0].xyz);
	view_point = center.xyz;
	POSITION = PROJECTION_MATRIX * center;
}

void fragment() {
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p);
	if (r >= 1.0 || envelope <= 0.004) discard;
	vec2 dir = p / max(r, 0.001);
	float out_run = 1.0 - pow(1.0 - clamp(effect_time / 0.38, 0.0, 1.0), 3.0);
	float lobe = 0.5 + 0.62 * toon_noise3(vec3(dir * 2.1, 4.0) + phase);
	float front = out_run * lobe;
	float shape = 1.0 - smoothstep(front * 0.55, front, r);
	float hollow = smoothstep(0.12, 0.6, effect_time) * 0.95;
	shape *= smoothstep(hollow - 0.3, hollow + 0.12, r + 0.02);
	float crest = exp(-pow((r - front * 0.86) / 0.07, 2.0)) * (1.0 - smoothstep(0.05, 0.4, effect_time));
	// No hard cut at the floor: the lower streaks thin out before they reach it.
	float size = length(MODEL_MATRIX[1].xyz);
	float height = (INV_VIEW_MATRIX * vec4(view_point, 1.0)).y - MODEL_MATRIX[3].y + lift * size;
	float floor_fade = smoothstep(0.05, 0.75, height / size);
	float alpha = clamp(shape + crest * 0.6, 0.0, 1.0) * floor_fade * envelope * (1.0 - smoothstep(0.8, 1.0, r));
	if (alpha <= 0.004) discard;
	// Streaks: noise that changes fast around the body and slowly along the way out.
	vec2 flow = energy_flow(vec3(dir * 4.2, r * 0.45 - effect_time * 1.1) + phase, 7.0);
	ALBEDO = energy_light(vec2(flow.x * (0.4 + flow.y) * 1.15 + crest * 0.35 * flow.y, flow.y * 0.5)) * brightness;
	ALPHA = alpha;
}
