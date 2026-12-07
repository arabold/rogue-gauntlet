shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, fog_disabled;

uniform vec4 tint : source_color = vec4(1.0, 0.98, 0.92, 1.0);
uniform float envelope = 1.0;
uniform float effect_time = 0.0;
uniform float phase = 0.0;
uniform float brightness = 1.85;
uniform float streaks1_count = 6.0;
uniform float streaks2_count = 14.0;

float overlay(float base, float blend) {
	float limit = step(0.5, base);
	return mix(2.0 * base * blend, 1.0 - 2.0 * (1.0 - base) * (1.0 - blend), limit);
}

void vertex() {
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(
		MAIN_CAM_INV_VIEW_MATRIX[0] * length(MODEL_MATRIX[0]),
		MAIN_CAM_INV_VIEW_MATRIX[1] * length(MODEL_MATRIX[1]),
		MAIN_CAM_INV_VIEW_MATRIX[2] * length(MODEL_MATRIX[2]),
		MODEL_MATRIX[3]);
	MODELVIEW_NORMAL_MATRIX = mat3(MODELVIEW_MATRIX);
}

void fragment() {
	if (envelope <= 0.004) discard;
	vec2 centered = UV - 0.5;
	float r = length(centered) * 2.0;
	if (r > 1.0) discard;

	float angle = atan(centered.x, centered.y);
	float s1 = sin(angle * streaks1_count + effect_time * 1.8 + phase);
	float s2 = sin(angle * streaks2_count - effect_time * 2.4 - phase);
	float rays = smoothstep(0.18, 0.95, overlay(s1, s2)) * smoothstep(0.12, 0.32, r) * pow(1.0 - r, 1.35);

	// Crisp white-gold crystalline 4-point diamond glint.
	vec2 auv = abs(centered * 2.0);
	float diamond = smoothstep(0.95, 0.42, clamp(pow(auv.x, 0.55) + pow(auv.y, 0.55), 0.0, 2.0));
	float pulse = 0.72 + 0.28 * sin(effect_time * 5.0 + phase);

	float mask = clamp((rays * 0.9 + diamond * 0.65) * pulse, 0.0, 1.25);
	vec3 color = mix(tint.rgb, vec3(1.0, 0.99, 0.96), clamp(diamond * 0.7, 0.0, 0.8));

	ALBEDO = color * brightness;
	ALPHA = clamp(mask * envelope * tint.a, 0.0, 1.0);
}
