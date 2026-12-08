shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

uniform float effect_time = 0.0;
uniform float envelope = 1.0;
uniform float phase = 0.0;
uniform vec3 primary_color : source_color = vec3(1.0, 0.92, 0.42);
uniform vec3 secondary_color : source_color = vec3(1.0, 0.56, 0.08);
uniform float dash_count = 3.0;
uniform float spin_speed = 2.4;
uniform float brightness = 1.65;

void fragment() {
	if (envelope <= 0.005) discard;
	float angle = fract(UV.x * dash_count - effect_time * (spin_speed / TAU) + phase);
	float tail = pow(smoothstep(0.05, 0.96, angle), 1.45);
	float head = smoothstep(0.84, 0.98, angle) * (1.0 - smoothstep(0.98, 1.0, angle));
	float tube = sin(clamp(UV.y, 0.0, 1.0) * 3.14159265);
	float arc = clamp((tail * 0.78 + head * 0.65) * mix(0.65, 1.0, tube), 0.0, 1.0);
	float alpha = arc * envelope * 0.92;
	if (alpha <= 0.02) discard;

	vec3 col = mix(secondary_color, primary_color, clamp(tail * 0.8 + head * 0.45, 0.0, 1.0));
	ALBEDO = col * brightness;
	ALPHA = clamp(alpha, 0.0, 0.92);
}
