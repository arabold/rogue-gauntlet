shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Soft organic frost rime crust anchoring the crystal clusters of Ice Wall.
uniform sampler2D color_ramp : source_color, filter_linear, repeat_disable;
uniform float effect_fade = 1.0;
uniform float brightness = 1.05;

void vertex() {
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p);
	if (r < 0.62 || r > 1.0 || effect_fade <= 0.005) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;

	float angle = atan(p.y, p.x);
	float n = toon_fbm3(vec3(p * 5.2, 0.0));
	float belt = exp(-pow((r - 0.85) / 0.11, 2.0));
	float rime = smoothstep(0.32, 0.82, n + sin(angle * 7.0) * 0.08);
	float crystal_seam = exp(-pow((r - 0.86) / 0.035, 2.0)) * 0.65;

	float intensity = clamp(belt * rime * 0.78 + crystal_seam * rime, 0.0, 1.0);
	if (intensity <= 0.02) discard;

	vec3 deep_ice = vec3(0.06, 0.34, 0.80);
	vec3 ice_cyan = vec3(0.24, 0.78, 1.0);
	vec3 ice_white = vec3(0.90, 0.97, 1.0);
	vec3 color = mix(mix(deep_ice, ice_cyan, rime), ice_white, clamp(crystal_seam * 0.65, 0.0, 1.0));
	float fade = smoothstep(0.0, 0.35, effect_fade);

	ALBEDO = color * brightness;
	ALPHA = clamp(intensity * 0.58, 0.0, 0.65) * fade;
}
