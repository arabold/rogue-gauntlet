shader_type spatial;
render_mode cull_back, shadows_disabled;

// Thick liquids in channels, basins and the streams that feed them. Opaque, unlike the water, so it reads no depth and
// blends nothing.
#include "res://scenes/levels/dungeon/water/thick_liquid.gdshaderinc"

varying vec3 world;
varying vec3 world_normal;

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = MODEL_NORMAL_MATRIX * NORMAL;
}

void fragment() {
	Liquid liquid = thick_liquid(world, normalize(world_normal), 0.0, 0.0);
	ALBEDO = liquid.color;
	EMISSION = liquid.emission;
	NORMAL = normalize(mat3(VIEW_MATRIX) * liquid.normal);
	ROUGHNESS = surface_roughness;
	SPECULAR = 0.6;
}
