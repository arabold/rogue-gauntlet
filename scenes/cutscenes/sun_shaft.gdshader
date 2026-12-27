shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;

// Soft diagonal volumetric morning sun-shaft planes for the Closing Dawn cutscene stage.
uniform vec4 shaft_color : source_color = vec4(1.0, 0.88, 0.56, 1.0);
uniform float intensity : hint_range(0.0, 2.0) = 0.24;
uniform sampler2D dust_noise : repeat_enable, filter_linear;

void fragment() {
	float edge_x = sin(clamp(UV.x, 0.0, 1.0) * PI);
	edge_x = pow(edge_x, 1.7);
	float fade_y = smoothstep(0.0, 0.28, UV.y) * smoothstep(1.0, 0.22, UV.y);
	float n = texture(dust_noise, vec2(UV.x * 1.4 + TIME * 0.03, UV.y * 1.8 - TIME * 0.05)).r;
	float streaks = 0.72 + 0.28 * sin(UV.x * 18.0 + n * 2.5);
	float alpha = edge_x * fade_y * streaks * intensity * (0.75 + 0.35 * n);
	if (alpha < 0.004) discard;
	ALBEDO = shaft_color.rgb * (1.2 + 0.4 * n);
	ALPHA = clamp(alpha, 0.0, 0.65);
}
