shader_type spatial;
// Dungeon surfaces on the palette atlas whose meshes carry no material kind: each atlas swatch is one material (stone,
// wood, iron, cloth), so the swatch a pixel samples selects its relief, roughness, metal, grit and how much moisture
// it holds. Materials differ in kind as well as amount: each reads the grain at its own size (fine on stone, broad
// dents on iron), and a tile authored glossy keeps its polish. Meshes that carry kinds are drawn by
// `dungeon_surface_kind.gdshader` instead; both share `dungeon_surface.gdshaderinc`.
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

#include "dungeon_surface.gdshaderinc"

const int MAX_SWATCHES = 32;

/// Swatch columns and rows of the atlas.
uniform ivec2 atlas_grid = ivec2(8, 4);
/// Per swatch, row by row: relief, roughness, metallic, damp.
uniform vec4 swatches[MAX_SWATCHES];
/// Per swatch: how strongly fine grit mottles the color, as on sand and earth (x), and the size of its grain against
/// stone's (y).
uniform vec4 swatch_detail[MAX_SWATCHES];

group_uniforms polish;
/// How polished the tile was authored, from the imported matte (0) to gloss (1): crystals, a checkered floor.
uniform float polish : hint_range(0.0, 1.0) = 0.0;
/// Share of its grain a fully polished surface keeps.
uniform float polished_grain : hint_range(0.0, 1.0) = 0.15;
uniform float polished_roughness : hint_range(0.0, 1.0) = 0.3;
uniform float polished_specular : hint_range(0.0, 1.0) = 0.5;

void vertex() {
	world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = MODEL_NORMAL_MATRIX * NORMAL;
}

void fragment() {
	ivec2 cell = clamp(ivec2(fract(UV) * vec2(atlas_grid)), ivec2(0), atlas_grid - 1);
	int index = min(cell.y * atlas_grid.x + cell.x, MAX_SWATCHES - 1);
	vec4 swatch = swatches[index];
	vec4 detail = swatch_detail[index];
	SurfaceMaterial material = SurfaceMaterial(swatch.x * mix(1.0, polished_grain, polish),
		mix(swatch.y, polished_roughness, polish), swatch.z, swatch.w, detail.x, detail.y,
		mix(specular, polished_specular, polish));
	SurfaceLook look = shade_surface(material, UV, world_position, world_normal, VIEW_MATRIX);
	ALBEDO = look.albedo;
	ROUGHNESS = look.roughness;
	METALLIC = look.metallic;
	SPECULAR = look.specular;
	NORMAL = look.normal;
}
