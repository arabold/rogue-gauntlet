shader_type spatial;
render_mode unshaded, cull_disabled, blend_add, depth_draw_never, fog_disabled;

uniform float envelope = 1.0;
uniform float effect_time = 0.0;
uniform float phase = 0.0;
uniform vec3 primary_color : source_color = vec3(1.0, 0.72, 0.16);
uniform vec3 secondary_color : source_color = vec3(1.0, 0.26, 0.02);
uniform vec3 tertiary_color : source_color = vec3(0.65, 0.06, 0.01);
uniform float emission = 1.05;
uniform sampler2D noise_texture : repeat_enable, filter_linear;
uniform vec2 noise_scale = vec2(2.5, 1.0);
uniform vec2 noise_scroll = vec2(0.10, 0.90);

float overlay(float base, float blend) {
	float limit = step(0.5, base);
	return mix(2.0 * base * blend, 1.0 - 2.0 * (1.0 - base) * (1.0 - blend), limit);
}

void vertex() {
	float h = 1.0 - UV.y;
	VERTEX.xz *= 1.0 + pow(h, 2.0) * (0.12 + 0.05 * sin(UV.x * TAU * 4.0 + effect_time * 9.0 + phase));
}

void fragment() {
	if (envelope <= 0.004) discard;

	float h = 1.0 - UV.y;
	float t = effect_time + phase * 0.5;
	float wave_x = sin((UV.x + t * 0.14) * TAU * 5.0) * 0.5 + 0.5;
	vec2 noise_uv = vec2(UV.x * noise_scale.x, h * noise_scale.y) - t * noise_scroll;
	float n1 = texture(noise_texture, noise_uv).r;
	float n2 = texture(noise_texture, noise_uv * 1.7 + vec2(0.31, -t * 0.4)).r;
	float noise = mix(n1, n2, 0.45);

	float gradient = (1.0 - h) * 1.05 - 0.12 - wave_x * 0.14;
	float v1 = smoothstep(0.24, 0.88, overlay(gradient, noise));
	float v2 = smoothstep(0.24, 0.88, overlay(gradient + 0.16, noise));

	float fresnel_edge = smoothstep(0.05, 0.55, 1.0 - abs(dot(normalize(NORMAL), normalize(VIEW))));
	float base_edge = smoothstep(0.0, 0.12, h) * (1.0 - smoothstep(0.60, 1.0, h));
	float alpha = clamp(max(v1, v2 * 0.65) * base_edge * mix(0.42, 1.0, fresnel_edge) * envelope, 0.0, 0.72);

	vec3 c2 = mix(tertiary_color, secondary_color, v2);
	vec3 color = mix(c2, primary_color, v1);

	ALBEDO = color * emission;
	ALPHA = alpha;
}
