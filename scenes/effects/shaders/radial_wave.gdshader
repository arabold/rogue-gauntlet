shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Expanding radial wave for monster bursts (Vigil Eye flare, Acid Spatter): a sweeping circle trailed by radial spokes.
uniform sampler2D color_ramp : source_color, filter_linear, repeat_disable;
uniform float wave_front = 0.0;
uniform float wave_edge = 0.9;
uniform float effect_fade = 1.0;
uniform float brightness = 1.1;

void vertex() {
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	if (effect_fade <= 0.005) discard;
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p);
	float front = wave_front * wave_edge;
	if (r > front + 0.04 || r < front - 0.45) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	float angle = atan(p.y, p.x);
	float ring = 1.0 - smoothstep(0.0, 0.055, abs(r - front));
	float spokes = pow(abs(sin(angle * 8.0 + r * 6.0 - TIME * 4.0)), 10.0) * smoothstep(front - 0.42, front, r) * (1.0 - step(front, r));
	float inner = (1.0 - smoothstep(0.0, 0.045, abs(r - front * 0.78))) * step(0.12, front);
	float intensity = clamp(ring * 0.95 + spokes * 0.5 + inner * 0.65, 0.0, 1.0);
	if (intensity <= 0.02) discard;
	vec3 color = toon_hdr(color_ramp, clamp(0.35 + intensity * 0.6, 0.0, 1.0), brightness, 0.85);
	ALBEDO = color;
	ALPHA = clamp(intensity * 0.88, 0.0, 0.88) * effect_fade;
}
