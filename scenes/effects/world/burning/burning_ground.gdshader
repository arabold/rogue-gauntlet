shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, fog_disabled;
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"

uniform float envelope = 1.0;
uniform float effect_time = 0.0;
uniform float phase = 0.0;
uniform vec4 tint : source_color = vec4(1.0, 0.35, 0.05, 0.75);
uniform vec4 hot_color : source_color = vec4(1.0, 0.8, 0.28, 1.0);
uniform float brightness = 1.6;

void vertex() {
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	if (envelope <= 0.004) discard;
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p);
	if (r > 1.0) discard;

	float angle = atan(p.y, p.x);
	float t = effect_time + phase;
	float wave = sin(angle * 7.0 - t * 5.2) * 0.035 + sin(angle * 13.0 + t * 7.4) * 0.022;
	float ring_pos = 0.68 + wave;
	float ember_ring = exp(-pow((r - ring_pos) / 0.11, 2.0));
	float inner_scorch = exp(-pow((r - 0.44) / 0.16, 2.0)) * 0.38;
	float flicker = 0.78 + 0.22 * sin(t * 11.0 + angle * 3.0);
	float radial_fade = smoothstep(0.18, 0.38, r) * (1.0 - smoothstep(0.84, 1.0, r));

	float mask = (ember_ring + inner_scorch) * flicker * radial_fade;
	vec3 color = mix(tint.rgb, hot_color.rgb, clamp(ember_ring * 0.75, 0.0, 1.0));

	ALBEDO = color * brightness;
	ALPHA = clamp(mask * envelope * tint.a, 0.0, 0.9);
}
