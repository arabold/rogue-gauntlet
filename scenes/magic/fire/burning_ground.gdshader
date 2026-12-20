shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Scorched stone with patches of exposed coals beneath the individual flames.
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
	ALBEDO = mix(vec3(0.019, 0.006, 0.004), vec3(1.45, 0.15, 0.008), heat * heat) * brightness;
	ALPHA = body * 0.87 * effect_fade * entry;
}
