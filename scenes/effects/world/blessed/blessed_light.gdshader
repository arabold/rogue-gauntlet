shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;

uniform vec4 tint : source_color = vec4(1.0);
uniform float brightness = 1.0;
uniform float phase;
uniform float effect_time;
uniform float envelope = 1.0;

void vertex() {
	float h = 1.0 - UV.y;
	vec3 p = (MODELVIEW_MATRIX * vec4(0.0, h * 15.0, 0.0, 1.0)).xyz;
	p.x += (UV.x - 0.5) * 4.5 - h * 0.85;
	POSITION = PROJECTION_MATRIX * vec4(p, 1.0);
}

void fragment() {
	float h = 1.0 - UV.y;
	float t = effect_time * 0.6 + phase;
	float x = (UV.x - 0.5) * 4.5 + 0.05 * sin(t);
	float rays = pow(abs(sin(x * 7.0 + t)), 6.0) + 0.45 * pow(abs(cos(x * 23.0 - t)), 10.0);
	float shaft = exp2(-x * x * 3.3) * (0.075 + 0.16 * rays);
	ALBEDO = mix(tint.rgb, vec3(1.0), 0.24) * brightness;
	ALPHA = tint.a * envelope * shaft * smoothstep(0.08, 0.25, h) * (1.0 - smoothstep(0.38, 1.0, h));
}
