shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, fog_disabled;

uniform vec4 tint : source_color = vec4(1.0, 0.9, 0.65, 0.8);
uniform float envelope = 1.0;
uniform float effect_time = 0.0;
uniform float phase = 0.0;
uniform float brightness = 1.5;

void fragment() {
	if (envelope <= 0.004) discard;
	// Godot CylinderMesh UV.y = 0 at top, 1 at bottom; invert so h = 0 at ground, 1 at top.
	float h = 1.0 - UV.y;
	float a = UV.x * TAU;

	// Ascending twisted light filaments + vertical arcane streaks.
	float f1 = pow(max(0.0, sin(a * 6.0 + h * 4.5 - effect_time * 5.0 + phase)), 14.0);
	float f2 = pow(max(0.0, sin(a * 10.0 - h * 3.0 - effect_time * 6.5 - phase)), 18.0);
	float shimmer = pow(max(0.0, sin(h * 14.0 - effect_time * 9.0 + a * 2.0)), 3.0) * 0.65 + 0.35;

	float height_fade = smoothstep(0.0, 0.16, h) * (1.0 - smoothstep(0.45, 1.0, h));
	float mask = (f1 * 0.95 + f2 * 0.75) * shimmer * height_fade;

	vec3 color = mix(tint.rgb, vec3(1.0, 0.98, 0.92), clamp(mask * 0.65, 0.0, 0.7));
	ALBEDO = color * brightness;
	ALPHA = clamp(mask * envelope * tint.a, 0.0, 1.0);
}
