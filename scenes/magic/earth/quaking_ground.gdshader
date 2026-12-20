shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"
#include "res://scenes/magic/shared/ground_fracture.gdshaderinc"

// Muted cracked-earth tremor zone so monster telegraphs read cleanly on top.
uniform float progress = 0.0;
uniform float effect_fade = 1.0;
uniform float brightness = 1.0;

void vertex() {
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p);
	if (r > 0.98 || effect_fade <= 0.005) discard;
	float entry = smoothstep(0.0, 0.10, progress);
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;

	vec2 lines = fracture_lines(p, vec2(0.05, 0.16), 0.08);
	float rim = 1.0 - smoothstep(0.55, 0.98, r);
	float mask = max(lines.x, lines.y * 0.75) * rim;
	if (mask <= 0.04) discard;

	float dust = 0.78 + 0.22 * sin(TIME * 4.2 + r * 5.0);
	vec3 seam_color = vec3(0.14, 0.09, 0.05);
	vec3 dust_color = vec3(0.68, 0.44, 0.16);
	vec3 color = mix(seam_color, dust_color, clamp(mask * 0.85 * dust, 0.0, 1.0));
	ALBEDO = color * brightness;
	ALPHA = clamp(mask * 0.45 * effect_fade * entry, 0.0, 0.45);
}
