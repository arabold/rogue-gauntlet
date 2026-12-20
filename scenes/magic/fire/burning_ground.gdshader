shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Muted charred ember bed left by standing fire ground so enemy telegraphs stay legible on top.
uniform float progress = 0.0;
uniform float effect_fade = 1.0;
uniform float brightness = 1.0;

void vertex() {
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p);
	if (r > 1.0 || effect_fade <= 0.005) discard;
	float entry = smoothstep(0.0, 0.12, progress);
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;

	float body = 1.0 - smoothstep(0.45, 0.98, r);
	float coals = toon_fbm3(vec3(p * 3.8, TIME * 0.15));
	float mask = smoothstep(0.35, 0.85, coals) * body;
	if (mask <= 0.02) discard;

	float pulse = 0.82 + 0.18 * sin(TIME * 3.6 + r * 6.0);
	vec3 char_color = vec3(0.42, 0.10, 0.02);
	vec3 ember_color = vec3(0.95, 0.44, 0.08);
	vec3 color = mix(char_color, ember_color, clamp(mask * 1.15 * pulse, 0.0, 1.0));
	ALBEDO = color * brightness;
	ALPHA = clamp(mask * 0.42 * effect_fade * entry, 0.0, 0.42);
}
