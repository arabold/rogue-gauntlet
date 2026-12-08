shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Glowing scorched ember bed beneath the Fire Wall.
uniform sampler2D noise_texture : repeat_enable, filter_linear;
uniform sampler2D color_ramp : source_color, filter_linear, repeat_disable;
uniform float brightness = 1.45;
uniform float effect_fade = 1.0;
uniform float width_scale = 1.0;

void vertex() {
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	if (effect_fade <= 0.005) discard;
	vec2 p = abs(UV - 0.5) * 2.0;
	float end_fade = clamp(0.35 / max(width_scale, 0.25), 0.04, 0.45);
	float edge = (1.0 - smoothstep(1.0 - end_fade, 1.0, p.x)) * (1.0 - smoothstep(0.45, 1.0, p.y));
	if (edge <= 0.02) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	float n = texture(noise_texture, vec2(UV.x * 3.5 * width_scale, UV.y * 1.4 + TIME * 0.6)).r;
	float pulse = 0.85 + 0.15 * sin(TIME * 4.5 + UV.x * 8.0 * width_scale);
	float intensity = edge * (0.45 + 0.55 * n) * pulse;
	if (intensity <= 0.05) discard;
	ALBEDO = toon_hdr(color_ramp, clamp(0.2 + intensity * 0.75, 0.0, 1.0), brightness, 0.9);
	ALPHA = clamp(intensity * 0.92, 0.0, 0.9) * smoothstep(0.0, 0.25, effect_fade);
}