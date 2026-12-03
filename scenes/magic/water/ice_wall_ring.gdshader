shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Frosted crystalline barricade ring pulsing gently beneath Ice Wall spires.
uniform sampler2D color_ramp : source_color, filter_linear, repeat_disable;
uniform float effect_fade = 1.0;
uniform float brightness = 1.05;

void vertex() {
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p);
	if (r < 0.72 || r > 1.0 || effect_fade <= 0.005) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	float angle = atan(p.y, p.x);
	float pulse = 0.88 + 0.12 * sin(TIME * 3.5);
	float ring = 1.0 - smoothstep(0.015, 0.09, abs(r - 0.89));
	float facets = pow(abs(cos(angle * 12.0)), 6.0) * smoothstep(0.74, 0.88, r) * (1.0 - smoothstep(0.91, 0.99, r));
	float intensity = clamp(ring * 0.85 + facets * 0.45, 0.0, 1.0) * pulse;
	if (intensity <= 0.01) discard;
	vec3 color = toon_ramp(color_ramp, clamp(0.45 + intensity * 0.5, 0.0, 1.0));
	float fade = smoothstep(0.0, 0.35, effect_fade);
	ALBEDO = color * (1.0 + brightness * intensity);
	ALPHA = clamp(intensity * 0.92, 0.0, 0.9) * fade;
}
