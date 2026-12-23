shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;

uniform float envelope;
uniform float effect_time;
uniform float phase;

// Open around the body, then sweep back in above the hat.
void vertex() {
	float h = 1.0 - UV.y;
	float shoulder = smoothstep(0.0, 0.27, h) * (1.0 - smoothstep(0.35, 0.95, h));
	VERTEX.xz *= 0.12 + 0.98 * shoulder + 0.4 * (1.0 - smoothstep(0.0, 0.35, h));
}

void fragment() {
	float h = 1.0 - UV.y;
	float lift = effect_time * 3.7;
	float twist = UV.x * TAU + phase + 6.0*h - lift + 0.32*sin(8.0*h - lift);
	// A pair of wide silk ribbons with a bright selvage and a finer companion strand.
	float fold = sin(twist);
	float filament = sin(twist + 0.47 + 0.34*sin(11.0*h - lift*1.6));
	float sheen = 0.35 + 0.65 * pow(0.5 + 0.5*cos(31.0*fold + 4.0*h), 2.0);
	float silk = 0.67 * exp(-abs(fold)*18.0) + 0.52 * exp(-fold*fold*9.0)*sheen;
	silk += 0.58 * exp(-abs(filament)*40.0);
	float fade = smoothstep(0.0, 0.14, h) * (1.0 - smoothstep(0.74, 1.0, h));
	float front = FRONT_FACING ? 0.38 + 0.62*smoothstep(0.42, 0.62, h) : 1.0;
	ALBEDO = mix(vec3(1.95, 0.89, 0.24), vec3(2.4, 1.89, 0.94), min(silk, 1.0));
	ALPHA = silk * front * fade * envelope * smoothstep(h, h + 0.24, effect_time * 3.5);
}
