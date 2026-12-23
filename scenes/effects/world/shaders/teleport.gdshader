shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://scenes/effects/world/shaders/energy_flow.gdshaderinc"
// The veil of a teleport: energy spiralling around the actor. A departure winds it in and up until only a shaft of light
// is left where the actor stood; an arrival opens the same shaft again.
uniform float effect_time = 0.0;
uniform float envelope = 0.0;
uniform float phase = 0.0;
uniform bool arriving = true;
uniform float travel_time = 0.35;
uniform float brightness = 1.0;
varying float level;
varying float open;

void vertex() {
	// A cylinder's side covers only the upper half of its UVs.
	level = 1.0 - UV.y * 2.0;
	float t = clamp(effect_time / travel_time, 0.0, 1.0);
	open = arriving ? 1.0 - pow(1.0 - t, 2.5) : 1.0 - pow(t, 2.5);
	float sway = sin(UV.x * TAU * 3.0 + phase + level * 5.0 - effect_time * 14.0);
	VERTEX.xz *= mix(0.09, 1.1, open) * (1.0 + 0.1 * sway * level);
	VERTEX.y += level * mix(1.1, 0.0, open);
}

void fragment() {
	if (envelope <= 0.004) discard;
	float a = UV.x * TAU + level * 2.6 + effect_time * (arriving ? -7.0 : 7.0);
	vec2 flow = energy_flow(vec3(cos(a) * 1.5, level * 1.3 - effect_time * 2.4, sin(a) * 1.5) + phase, 8.0);
	flow.x *= 0.3 + 1.4 * flow.y;
	// Both ends melt away, and the sides where they turn edge-on, so the veil never shows a border.
	float ends = smoothstep(0.0, 0.2, level) * (1.0 - smoothstep(0.35, 1.0, level));
	float turn = smoothstep(0.12, 0.85, abs(dot(normalize(NORMAL), normalize(VIEW))));
	float shaft = 1.0 - smoothstep(0.0, 0.45, open);
	vec3 light = energy_light(vec2(flow.x, flow.y * 0.55)) + mix(glow_color.rgb, core_color.rgb, 0.6) * shaft * 0.9;
	ALBEDO = light * brightness;
	ALPHA = clamp(ends * turn, 0.0, 1.0) * envelope;
}
