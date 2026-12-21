shader_type spatial;
render_mode unshaded, shadows_disabled;

// A spherical Voronoi diagram stays attached to the tumbling rock, including across facet edges.
varying vec3 rock_position;
void vertex() {
	rock_position = VERTEX;
}

void fragment() {
	vec3 p = normalize(rock_position);
	vec2 nearest = vec2(-2.0);
	// Spiral points distribute the plates evenly without a pole seam.
	for (int i = 0; i < 18; i++) {
		float angle = float(i) * 2.399963;
		float y = (float(i) + 0.5) / 9.0 - 1.0;
		vec2 ring = vec2(cos(angle), sin(angle)) * sqrt(1.0 - y*y);
		float d = dot(p, vec3(ring.x, y, ring.y));
		nearest = vec2(max(nearest.x, d), max(nearest.y, min(nearest.x, d)));
	}
	float seam = nearest.x - nearest.y;
	float hot = 1.0 - smoothstep(0.005, 0.026, seam);
	float edge = 1.0 - smoothstep(0.0, 0.15, seam);
	float rim = pow(1.0 - abs(dot(NORMAL, VIEW)), 3.0);
	ALBEDO = vec3(0.036, 0.012, 0.016) * (1.0 + NORMAL.y * 0.6)
		+ vec3(0.64, 0.049, 0.003) * (edge * edge * edge + rim)
		+ vec3(1.75, 0.62, 0.13) * hot;
}
