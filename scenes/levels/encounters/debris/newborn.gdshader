shader_type spatial;
render_mode cull_disabled;

// The newborn that pour out of a dying nest (`BroodSwarm`): their legs scramble, each in its own time.
uniform vec3 body : source_color = vec3(0.2, 0.125, 0.1);
uniform vec3 limbs : source_color = vec3(0.5, 0.31, 0.2);
// 0 for a dead one.
uniform float scramble : hint_range(0.0, 1.0) = 1.0;

void vertex() {
	float step_phase = TIME * 34.0 + COLOR.g * PI + INSTANCE_CUSTOM.x * TAU;
	VERTEX.z += scramble * COLOR.r * 0.075 * sin(step_phase);
	VERTEX.y += scramble * COLOR.r * 0.03 * max(0.0, cos(step_phase));
}

void fragment() {
	ALBEDO = mix(body, limbs, COLOR.r);
	ROUGHNESS = 0.55;
	SPECULAR = 0.4;
}
