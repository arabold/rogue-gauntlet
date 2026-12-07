shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, fog_disabled;
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"

uniform vec4 tint : source_color = vec4(1.0, 0.85, 0.45, 0.85);
uniform float envelope = 1.0;
uniform float effect_time = 0.0;
uniform float phase = 0.0;
uniform float brightness = 1.45;

void vertex() {
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	if (envelope <= 0.004) discard;
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p);
	if (r > 1.0) discard;

	float angle = atan(p.y, p.x);
	float expand = mix(0.38, 0.94, 1.0 - pow(1.0 - clamp(effect_time * 2.4, 0.0, 1.0), 2.5));

	// Outer double magic circle.
	float ring_outer = exp(-pow((r - expand) / 0.022, 2.0));
	float ring_inner = exp(-pow((r - expand * 0.78) / 0.016, 2.0));
	float arc_breaks = smoothstep(-0.35, 0.35, sin(angle * 6.0 + effect_time * 2.2 + phase));

	// Rotating sacred geometric polygon / 6-point hexagram inside the sigil.
	float rot = angle + effect_time * 1.1 + phase;
	float sector = abs(fract(rot / (TAU / 6.0)) - 0.5) * 2.0;
	float star_radius = expand * (0.58 + 0.18 * (1.0 - sector));
	float hex_line = exp(-pow((r - star_radius) / 0.018, 2.0)) * smoothstep(0.18, 0.45, r);

	// Radial arcane burst streaks.
	float spokes = pow(max(0.0, sin(angle * 12.0 - effect_time * 3.0 + phase)), 8.0)
		* smoothstep(0.18, 0.5, r) * (1.0 - smoothstep(expand * 0.75, expand, r));

	float mask = ring_outer * mix(0.65, 1.0, arc_breaks) + ring_inner * 0.85 + hex_line * 0.75 + spokes * 0.5;
	vec3 color = mix(tint.rgb, vec3(1.0, 0.97, 0.9), clamp((mask - 0.55) * 0.8, 0.0, 0.65));

	ALBEDO = color * brightness;
	ALPHA = clamp(mask * envelope * tint.a, 0.0, 1.0);
}
