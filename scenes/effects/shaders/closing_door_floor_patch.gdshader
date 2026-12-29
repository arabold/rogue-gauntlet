shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;

#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"

// Projected floor-light rectangle on the Depth 1 arrival flagstones that narrows to a thin slit as the doors shut.
uniform vec4 patch_color : source_color = vec4(0.84, 0.90, 1.0, 1.0);
uniform float open_amount : hint_range(0.0, 1.0) = 1.0;
uniform float intensity : hint_range(0.0, 2.0) = 0.45;
uniform sampler2D dust_noise : repeat_enable, filter_linear;

void vertex() {
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	float half_span = max(0.002, open_amount);
	float dist_x = abs(UV.x - 0.5) * 2.0;
	float slit_x = 1.0 - smoothstep(half_span * 0.62, half_span, dist_x);
	float fade_y = smoothstep(0.0, 0.22, UV.y) * (1.0 - smoothstep(0.24, 1.0, UV.y));
	float n = texture(dust_noise, UV * 2.2 + vec2(0.0, TIME * 0.02)).r;
	float shut_fade = smoothstep(0.0, 0.05, open_amount);
	float alpha = slit_x * fade_y * intensity * (0.85 + 0.25 * n) * shut_fade;
	if (alpha < 0.004) discard;
	ALBEDO = patch_color.rgb;
	ALPHA = clamp(alpha, 0.0, 0.60);
}