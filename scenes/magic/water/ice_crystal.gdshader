shader_type spatial;
render_mode cull_back;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Lit stylized diorama ice: true flat-faceted normals with directional 3D key shading, vertical
// base-to-tip depth, crisp grazing rims, and restrained specular glints so crystals read cleanly.
uniform sampler2D color_ramp : source_color, filter_linear, repeat_disable;
uniform float effect_fade = 1.0;
uniform float brightness = 0.38;
uniform float rim_power = 3.6;

varying float local_height;

void vertex() {
	local_height = VERTEX.y;
}

void fragment() {
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	vec3 facet = normalize(cross(dFdx(VERTEX), dFdy(VERTEX)));
	if (dot(facet, VIEW) < 0.0) facet = -facet;
	NORMAL = facet;

	vec3 view_key = normalize(mat3(VIEW_MATRIX) * normalize(vec3(0.55, 0.72, 0.42)));
	float facet_shade = pow(clamp(dot(facet, view_key) * 0.5 + 0.5, 0.0, 1.0), 1.65);
	float tip = smoothstep(-0.15, 0.95, local_height);
	float rim = pow(1.0 - abs(dot(facet, VIEW)), rim_power);
	float glint = pow(max(dot(reflect(-view_key, facet), VIEW), 0.0), 24.0);

	float ramp_u = clamp(facet_shade * 0.44 + tip * 0.14 + rim * 0.12, 0.0, 0.68);
	vec3 base_color = toon_ramp(color_ramp, ramp_u) * mix(0.48, 1.0, tip);
	ALBEDO = base_color;
	ROUGHNESS = 0.12;
	METALLIC = 0.08;
	SPECULAR = 1.0;

	vec3 edge_tint = mix(vec3(0.28, 0.68, 0.98), vec3(0.88, 0.97, 1.0), rim * 0.75 + tip * 0.25);
	float glow_weight = 0.08 + facet_shade * 0.32 + rim * (0.45 + tip * 0.45);
	EMISSION = (mix(base_color, edge_tint, rim * 0.7) * brightness * glow_weight + vec3(0.75, 0.93, 1.0) * glint * 0.45) * effect_fade;
}