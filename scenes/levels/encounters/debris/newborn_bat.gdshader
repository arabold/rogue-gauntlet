shader_type spatial;
render_mode cull_disabled;

// The young bats of a roost breaking up (`BatCloud`): their wings beat, each in its own time.
uniform vec3 body : source_color = vec3(0.24, 0.17, 0.17);
uniform vec3 wings : source_color = vec3(0.4, 0.25, 0.27);

void vertex() {
	float beat = sin(TIME * 30.0 + INSTANCE_CUSTOM.x * TAU);
	VERTEX.y += COLOR.r * (0.17 * beat + 0.04);
	VERTEX.x *= 1.0 - 0.25 * COLOR.r * abs(beat);
}

void fragment() {
	ALBEDO = mix(body, wings, step(0.01, COLOR.r));
	ROUGHNESS = 0.8;
}
