shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;

uniform float envelope;
uniform float phase;
uniform float effect_time;

// Face the camera around world up, keeping the beam vertical and behind the hero.
void vertex() {
	vec3 right = normalize(cross(vec3(0.0, 1.0, 0.0), INV_VIEW_MATRIX[2].xyz));
	vec3 world = MODEL_MATRIX[3].xyz + right * VERTEX.x + vec3(0.0, VERTEX.y, 0.0);
	POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(world, 1.0);
}

void fragment() {
	float h = 1.0 - UV.y;
	float x = UV.x * 2.0 - 1.0;
	float pulse = effect_time * 6.0 - h * 18.0 + phase;
	float width = 0.58 + 0.42 * envelope + 0.065 * sin(pulse);
	float d = abs(x) / width;
	// Thin strands climb past the core and periodically draw back into it.
	float filament = abs(abs(x + 0.06*sin(pulse)) - 0.26 - 0.12*sin(1.6*pulse));
	float strand = exp(-filament * 78.0) * (0.32 + 0.22*cos(2.0*pulse));
	float core = exp(-d*d*135.0);
	float rays = pow(0.5 + 0.5 * sin(x * 91.0 + sin(pulse)), 6.0);
	float glow = exp(-d*5.2) * (0.72 + 0.33 * rays);
	float rise = smoothstep(h, h + 0.18, max(0.0, effect_time - 0.09) * 3.0);
	ALBEDO = mix(vec3(2.6, 1.28, 0.29), vec3(3.0, 2.45, 1.25), core);
	ALPHA = (0.75 * core + 0.52 * glow + strand) * envelope * rise * smoothstep(0.0, 0.125, h) * (1.0 - smoothstep(0.7, 1.0, d));
}
