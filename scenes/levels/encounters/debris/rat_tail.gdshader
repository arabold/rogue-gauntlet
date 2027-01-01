shader_type spatial;

// The tail hanging out of the rat burrow: a slow wave runs down it, wider toward the tip. The nest's idle clip drives
// `phase`, so the tail lashes faster when the clip quickens.
uniform vec3 skin : source_color = vec3(0.86, 0.5, 0.5);
uniform vec3 rings : source_color = vec3(0.66, 0.33, 0.35);
uniform float phase = 0.0;
uniform float reach = 0.3;
uniform float tail_length = 1.75;

varying float along;

void vertex() {
	along = clamp(VERTEX.z / tail_length, 0.0, 1.0);
	float swing = reach * along * sqrt(along);
	VERTEX.x += swing * sin(phase - along * 5.0);
	VERTEX.y += 0.12 * along * along * max(sin(phase - along * 3.0 + 1.0), 0.0);
}

void fragment() {
	ALBEDO = mix(skin, rings, smoothstep(0.55, 0.8, abs(fract(along * 26.0) * 2.0 - 1.0)) * 0.7);
	ROUGHNESS = 0.8;
}
