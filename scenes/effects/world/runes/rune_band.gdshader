shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
uniform vec4 tint : source_color = vec4(1.0);
uniform float effect_time;
uniform float envelope;
uniform float dissolution;

void fragment() {
	float d = abs(UV.y - 0.5);
	float edge = 1.0 - smoothstep(0.004, 0.023, abs(d - 0.46));
	float sweep = smoothstep(0.1, 1.0, cos(UV.x * TAU * 3.0 - effect_time * 5.0));
	vec3 lining = vec3(0.016, 0.01, 0.033) + tint.rgb * (0.03 + 0.15 * sweep) * smoothstep(0.22, 0.47, d);
	ALBEDO = mix(lining, tint.rgb * (1.05 + 0.9 * sweep), edge);
	ALPHA = (0.64 + 0.32 * edge) * envelope * (1.0 - dissolution) * (1.0 - smoothstep(0.475, 0.5, d));
}
