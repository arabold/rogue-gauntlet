shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;

// One-time Depth 1 volumetric beam pouring down the arrival stairs as heavy double doors swing shut overhead.
uniform vec4 beam_color : source_color = vec4(0.84, 0.90, 1.0, 1.0);
uniform float open_amount : hint_range(0.0, 1.0) = 1.0;
uniform float intensity : hint_range(0.0, 2.5) = 0.42;
uniform sampler2D dust_noise : repeat_enable, filter_linear;

void fragment() {
	float half_span = max(0.002, open_amount);
	float dist = abs(UV.x - 0.5) * 2.0;
	float slit = 1.0 - smoothstep(half_span * 0.45, half_span, dist);
	float fade_y = smoothstep(0.0, 0.05, UV.y) * (1.0 - smoothstep(0.24, 1.0, UV.y));
	float n = texture(dust_noise, vec2(UV.x * 1.4 + TIME * 0.025, UV.y * 1.6 - TIME * 0.04)).r;
	float streaks = 0.78 + 0.22 * sin(UV.x * 16.0 + n * 2.2);
	float shut_fade = smoothstep(0.0, 0.05, open_amount);
	float alpha = slit * fade_y * streaks * intensity * (0.78 + 0.30 * n) * shut_fade;
	if (alpha < 0.004) discard;
	ALBEDO = beam_color.rgb * (0.95 + 0.25 * n);
	ALPHA = clamp(alpha, 0.0, 0.52);
}