shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Scorched stone with patches of glowing coals beneath the flames.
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

	float coal = toon_fbm3(vec3(p * 5.3, TIME * 0.38));
	float ash = toon_noise3(vec3(p * 15.0, 0.0));
	float body = 1.0 - smoothstep(0.65, 1.0, r + 0.28 * (ash - 0.5));
	float heat = smoothstep(0.44, 0.76, coal + (ash - 0.5) * 0.32);
	// Coals glow in the red and orange of the flames' tips; the flames above keep the pale yellow.
	vec3 ember = mix(vec3(0.7, 0.14, 0.01), vec3(1.2, 0.42, 0.06), smoothstep(0.3, 0.85, heat));
	ALBEDO = mix(vec3(0.03, 0.017, 0.012), ember, heat * heat) * brightness;
	ALPHA = body * mix(0.72, 0.95, heat) * effect_fade * entry;
}
