shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

uniform float effect_time = 0;
uniform float phase = 0;
uniform float envelope = 0;
uniform float outset = 0.01;
uniform vec4 tint : source_color = vec4(0.7, 0.035, 0.25, 1);
uniform vec4 highlight : source_color = vec4(1.0, 0.28, 0.48, 1);
uniform vec3 bounds_min = vec3(0);
uniform vec3 bounds_size = vec3(1);
uniform vec3 long_axis = vec3(0, 1, 0);

varying vec3 point;

void vertex() {
	point = VERTEX;
	VERTEX += NORMAL * (outset * (0.75 + 0.25 * sin(VERTEX.y * 8.0 - effect_time * 2.4 + phase)));
}

void fragment() {
	if (envelope <= 0.004) discard;
	float height = clamp(dot((point - bounds_min) / max(bounds_size, vec3(0.001)), long_axis), 0.0, 1.0);
	float swirl = sin(dot(point, vec3(6.0, 4.0, 5.0)) + effect_time * 1.3 + phase) * 0.9;
	float wave_a = smoothstep(-0.2, 0.95, sin(height * 10.0 - effect_time * 3.0 + phase + swirl));
	float wave_b = smoothstep(-0.1, 0.95, sin(height * 6.0 - effect_time * 2.1 - swirl * 0.7 + phase * 1.7));
	float wave = mix(wave_b, wave_a, 0.65);

	float rim = pow(1.0 - abs(dot(normalize(NORMAL), normalize(VIEW))), 2.0);
	float flecks = pow(max(0.0, sin(dot(point, vec3(24.0, 18.0, 21.0)) - effect_time * 2.8 + phase)), 14.0) * 0.22;
	float tip_fade = smoothstep(0.0, 0.08, height) * (1.0 - smoothstep(0.92, 1.0, height));

	ALBEDO = mix(tint.rgb, highlight.rgb, clamp(wave * 0.55 + rim * 0.35 + flecks, 0.0, 1.0));
	EMISSION = ALBEDO * 1.35;
	ALPHA = clamp((rim * 0.45 + wave * 0.28 + flecks) * mix(0.4, 1.0, tip_fade) * envelope, 0.0, 0.88);
}
