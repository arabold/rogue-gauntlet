shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_back;

// Cut a wide shoulder into the middle ring of the tapered pentagonal mesh.
void vertex() {
	if (abs(VERTEX.y) < 0.01) {
		VERTEX.xz *= 2.5;
		VERTEX.y += 0.12 + VERTEX.x * 0.09;
	}
}

void fragment() {
	vec3 face = normalize(cross(dFdx(VERTEX),dFdy(VERTEX)));
	float rim = pow(1.0 - abs(dot(face,VIEW)), 2.0);
	float glint = pow(abs(dot(face,normalize(vec3(0.6,0.7,0.4)))), 10.0);
	float tip = 1.0 - UV.y;
	vec3 ice = mix(vec3(0.025,0.18,0.37),vec3(0.12,0.56,0.92),tip);
	NORMAL = face;
	ALBEDO = ice;
	ROUGHNESS = 0.13;
	SPECULAR = 0.9;
	EMISSION = ice * (0.22 + 0.44 * glint) + vec3(0.12,0.39,0.66) * rim;
	ALPHA = COLOR.a * min(1.0,0.43 + 0.29 * tip + rim * 0.5);
}
