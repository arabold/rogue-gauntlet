shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Subtle patchy sub-zero floor chill under Blizzard: no hard circular boundary line.
uniform sampler2D color_ramp : source_color, filter_linear, repeat_disable;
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
	float entry = smoothstep(0.0, 0.25, progress);
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;

	float n = toon_fbm3(vec3(p * 3.6, 0.0));
	float chill = smoothstep(0.42, 0.85, n) * (1.0 - smoothstep(0.45, 0.98, r));
	if (chill <= 0.02) discard;

	vec3 color = mix(vec3(0.14, 0.42, 0.88), vec3(0.55, 0.86, 1.0), chill);
	ALBEDO = color * brightness;
	ALPHA = clamp(chill * 0.22 * effect_fade * entry, 0.0, 0.22);
}
