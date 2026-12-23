shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;

// A ragged, rotating corona just outside the dark sphere.
void vertex() {
	VERTEX = (VIEW_MATRIX * MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz + VERTEX;
	POSITION = PROJECTION_MATRIX * vec4(VERTEX, 1.0);
}

void fragment() {
	vec2 p = (UV - 0.5) * 4.0;
	float a = atan(p.y, p.x) - TIME * 4.0;
	float d = length(p) - 1.0;
	float wave = d + 0.032 * sin(a * 5.0) + 0.02 * cos(a * 9.0);
	float flare = 0.6 + 0.4 * cos(a * 3.0);
	float arc = wave - 0.15 * sin(a * 3.0 + TIME * 5.0);
	ALBEDO = vec3(0.12, 0.016, 0.32) * exp2(-d * d * 9.0)
		+ vec3(0.79, 0.44, 1.25) * (exp2(-wave * wave * 415.0) + flare * exp2(-arc * arc * 660.0));
	// Wisps curl around the silhouette and break across the dark face.
	float swirl = 0.5 + 0.5 * cos(4.0 * a + d * 14.0);
	ALBEDO += vec3(0.39, 0.13, 0.75) * pow(swirl, 8.0) * exp2(-d * d * 10.0);
	ALPHA = 0.83;
}
