shader_type spatial;
// Dungeon surfaces on the palette atlas: each atlas swatch is one material (stone, wood, iron, cloth), so the swatch a
// pixel samples selects its relief, roughness, metal, grit and how much moisture it holds. Materials differ in kind as
// well as amount: each reads the grain at its own size (fine on stone, broad dents on iron), and a tile authored
// glossy keeps its polish. Grain, grit and damp patches are anchored to the world, so neighbouring tiles share one
// continuous surface whatever their rotation. One texture read beside the atlas and no discard, so floors keep early
// depth rejection.
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

const int MAX_SWATCHES = 32;

uniform sampler2D albedo_texture : source_color, filter_linear_mipmap, repeat_enable;
uniform vec4 albedo : source_color = vec4(1.0);
uniform float specular : hint_range(0.0, 1.0) = 0.3;
/// Swatch columns and rows of the atlas.
uniform ivec2 atlas_grid = ivec2(8, 4);
/// Per swatch, row by row: relief, roughness, metallic, damp.
uniform vec4 swatches[MAX_SWATCHES];
/// Per swatch: how strongly fine grit mottles the color, as on sand and earth (x), and the size of its grain against
/// stone's (y).
uniform vec4 swatch_detail[MAX_SWATCHES];

group_uniforms relief;
/// Tiling relief: the grain's normal in red and green, the damp mask in blue, the grit in alpha (`surface_relief.py`).
uniform sampler2D relief_texture : hint_default_black, filter_linear_mipmap, repeat_enable;
/// Metres one repeat covers.
uniform float relief_size = 10.0;
/// How far the grain tilts a surface of full relief.
uniform float grain_depth : hint_range(0.0, 3.0) = 1.0;
/// How much the grain lightens and darkens the color.
uniform float grain_shade : hint_range(0.0, 1.0) = 0.2;
/// How much grit lightens and darkens a surface of full grit.
uniform float grit_shade : hint_range(0.0, 1.0) = 0.35;

group_uniforms polish;
/// How polished the tile was authored, from the imported matte (0) to gloss (1): crystals, a checkered floor.
uniform float polish : hint_range(0.0, 1.0) = 0.0;
/// Share of its grain a fully polished surface keeps.
uniform float polished_grain : hint_range(0.0, 1.0) = 0.15;
uniform float polished_roughness : hint_range(0.0, 1.0) = 0.3;
uniform float polished_specular : hint_range(0.0, 1.0) = 0.5;

group_uniforms damp;
/// How wet the world is, set per realm: dry (0) leaves `damp_minimum`, soaked (1) reaches `damp_cover`.
uniform float wetness : hint_range(0.0, 1.0) = 0.35;
/// Share of a fully absorbent surface that is damp in a soaked world.
uniform float damp_cover : hint_range(0.0, 1.0) = 0.65;
/// Share that stays damp in a dry world, for tiles that hold water themselves.
uniform float damp_minimum : hint_range(0.0, 1.0) = 0.0;
/// Softness of a damp patch's edge.
uniform float damp_edge : hint_range(0.01, 0.5) = 0.12;
uniform float damp_roughness : hint_range(0.0, 1.0) = 0.26;
uniform float damp_specular : hint_range(0.0, 1.0) = 0.65;
/// How much moisture darkens the surface.
uniform float damp_shade : hint_range(0.0, 1.0) = 0.25;
/// Share of the floor's dampness that walls and other upright faces keep.
uniform float damp_upright : hint_range(0.0, 1.0) = 0.45;

varying vec3 world_position;
varying vec3 world_normal;

void vertex() {
	world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = MODEL_NORMAL_MATRIX * NORMAL;
}

void fragment() {
	ivec2 cell = clamp(ivec2(fract(UV) * vec2(atlas_grid)), ivec2(0), atlas_grid - 1);
	int index = min(cell.y * atlas_grid.x + cell.x, MAX_SWATCHES - 1);
	vec4 swatch = swatches[index];
	vec4 detail = swatch_detail[index];

	vec3 n = normalize(world_normal);
	bool level = abs(n.y) > 0.6;
	// Walls stand on the grid's axes, so one diagonal projection serves both directions.
	vec2 plane = level ? world_position.xz : vec2(world_position.x + world_position.z, world_position.y);
	// Each material reads the relief at its own size. Explicit gradients keep the texture's level of detail steady
	// where two materials meet, which the jump in coordinates would otherwise blur into a seam.
	vec2 at = plane / relief_size;
	float size = max(detail.y, 0.05);
	vec4 relief = textureGrad(relief_texture, at / size, dFdx(at) / size, dFdy(at) / size);
	vec2 grain = (relief.rg * 2.0 - 1.0) * swatch.x * mix(1.0, polished_grain, polish);
	float grit = (relief.a * 2.0 - 1.0) * detail.x;
	// No cover leaves no patch at all, so a dry world pays for none of the sheen.
	float cover = mix(damp_minimum, damp_cover, wetness);
	float damp = smoothstep(1.0 - cover, 1.0 - cover + damp_edge, relief.b) * swatch.w * (level ? 1.0 : damp_upright);
	// Sparse patches are only damp and dark; where they spread, water stands and shines.
	float sheen = damp * mix(0.5, 1.0, cover);

	vec3 color = texture(albedo_texture, UV).rgb * albedo.rgb;
	ALBEDO = color * (1.0 + grain.x * grain_shade + grit * grit_shade) * (1.0 - damp * damp_shade);
	ROUGHNESS = mix(mix(swatch.y, polished_roughness, polish), damp_roughness, sheen);
	METALLIC = swatch.z;
	SPECULAR = mix(mix(specular, polished_specular, polish), damp_specular, sheen);

	// Water fills the pores, so a wet patch is smoother than dry stone.
	vec2 tilt = grain * grain_depth * (1.0 - 0.6 * sheen);
	vec3 along = level ? vec3(1.0, 0.0, 0.0) : normalize(vec3(n.z, 0.0, -n.x));
	vec3 across = level ? vec3(0.0, 0.0, 1.0) : vec3(0.0, 1.0, 0.0);
	NORMAL = normalize((VIEW_MATRIX * vec4(n + along * tilt.x + across * tilt.y, 0.0)).xyz);
}
