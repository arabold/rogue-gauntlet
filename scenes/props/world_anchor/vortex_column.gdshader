shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;

// Soft volumetric helical light column surging upward out of the shattered World-Anchor pit.
uniform sampler2D noise_texture : repeat_enable, filter_linear;
uniform sampler2D color_ramp : source_color, filter_linear, repeat_disable;
uniform float brightness = 1.9;
uniform float effect_fade = 0.0;
uniform float twist_speed = 0.55;
uniform float rise_speed = 0.75;

void fragment() {
	if (effect_fade <= 0.005) discard;
	float t = TIME;
	vec2 uv1 = vec2(UV.x * 2.0 + UV.y * 1.6 - t * twist_speed, UV.y * 2.5 - t * rise_speed);
	vec2 uv2 = vec2(UV.x * 3.0 - UV.y * 1.1 + t * twist_speed * 0.6, UV.y * 3.2 - t * rise_speed * 1.4);
	float n1 = texture(noise_texture, uv1).r;
	float n2 = texture(noise_texture, uv2).g;
	float swirl = smoothstep(0.20, 0.88, n1 * 0.58 + n2 * 0.42);

	float fresnel = pow(abs(dot(normalize(NORMAL), normalize(VIEW))), 1.6);
	float v_env = smoothstep(0.0, 0.14, UV.y) * smoothstep(1.0, 0.62, UV.y);
	float mask = swirl * fresnel * v_env * effect_fade;
	if (mask <= 0.01) discard;

	float ramp_u = clamp(0.18 + swirl * 0.55 + (1.0 - UV.y) * 0.25, 0.02, 0.98);
	vec3 col = texture(color_ramp, vec2(ramp_u, 0.5)).rgb;
	ALBEDO = col * brightness;
	ALPHA = clamp(mask, 0.0, 1.0);
}
