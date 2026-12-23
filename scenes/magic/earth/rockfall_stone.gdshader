shader_type spatial;

// A warm top edge lets the tumbling facets read against dark tiles even above the hero's light.
void fragment() {
	vec3 n = mat3(INV_VIEW_MATRIX) * NORMAL;
	float sky = max(0.0, dot(n, normalize(vec3(-0.4, 0.8, -0.35))));
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	ALBEDO = vec3(0.135, 0.108, 0.088);
	EMISSION = vec3(0.016, 0.012, 0.009) + vec3(0.31, 0.22, 0.14) * (sky * sky + 0.38 * rim);
	ROUGHNESS = 0.94;
}
