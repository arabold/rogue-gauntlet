shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://scenes/effects/world/shaders/energy_flow.gdshaderinc"

// Rage taking hold: a sheet of crimson energy that streams up around the body from the feet and tears off past the
// shoulders. Two sheets of different width drift through each other, which gives the light depth.
uniform float envelope = 1.0;
uniform float effect_time = 0.0;
uniform float phase = 0.0;
uniform float offset = 0.0;
uniform float brightness = 0.85;
uniform float detail = 1.9;
uniform float rise = 3.4;
// How far the sheet opens at its top.
uniform float flare = 0.55;

varying float level;

void vertex() {
	// A cylinder's side covers only the upper half of its UVs.
	level = 1.0 - UV.y * 2.0;
	float h = level;
	float sway = sin(UV.x * TAU * 3.0 + phase + offset * 2.0 + h * 4.0 - effect_time * 9.0);
	VERTEX.xz *= 1.0 + flare * h * h + 0.07 * sway * h;
}

void fragment() {
	if (envelope <= 0.004) discard;
	float h = level;
	float a = UV.x * TAU;
	// Each side of the sheet reaches its own height, so its front is ragged and soft.
	float reach = 0.62 + 0.75 * toon_noise3(vec3(cos(a) * 1.7, effect_time * 1.3 + offset * 5.0, sin(a) * 1.7) + phase);
	float front = effect_time * rise * reach;
	float tail = smoothstep(0.18, 0.85, effect_time) * 1.15;
	float body = (1.0 - smoothstep(front - 0.4, front, h)) * smoothstep(tail - 0.45, tail + 0.12, h + 0.001);
	body *= 1.0 - smoothstep(0.55, 1.0, h);
	// Rises out of the floor instead of standing on it with an edge.
	body *= smoothstep(0.0, 0.24, h);
	// Fade where the sheet turns edge-on, so it never shows a border.
	float turn = smoothstep(0.0, 0.45, abs(dot(normalize(NORMAL), normalize(VIEW))));
	float alpha = clamp(body * turn, 0.0, 1.0) * envelope;
	// Most of the sheet is empty at any moment; only what shows pays for the flow's noise.
	if (alpha <= 0.0) discard;
	vec3 p = vec3(cos(a) * detail, h * 1.15 - effect_time * rise * 0.55, sin(a) * detail) + phase + offset * 7.0;
	vec2 flow = energy_flow(p, 9.0);
	flow.x *= 0.25 + 0.75 * flow.y * 1.8;
	ALBEDO = energy_light(vec2(flow.x, flow.y * 0.5)) * brightness;
	ALPHA = alpha;
}
