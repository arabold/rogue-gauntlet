// Shared by the dungeon surface shaders, which differ only in how they learn what a pixel is made of: the palette
// swatch it samples (`dungeon_surface.gdshader`) or the material kind baked into its mesh
// (`dungeon_surface_kind.gdshader`). Given that material's response, this draws the atlas color with world-anchored
// grain, grit and damp patches, so neighbouring tiles share one continuous surface whatever their rotation. One
// texture read beside the atlas and no discard, so floors keep early depth rejection.

uniform sampler2D albedo_texture : source_color, filter_linear_mipmap, repeat_enable;
uniform vec4 albedo : source_color = vec4(1.0);
uniform float specular : hint_range(0.0, 1.0) = 0.3;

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
group_uniforms;

varying vec3 world_position;
varying vec3 world_normal;

/// A pixel's material: relief, roughness, metallic and damp as the shaders' tables hold them, its grit and grain size,
/// and the specular it shows dry.
struct SurfaceMaterial {
	float relief;
	float roughness;
	float metallic;
	float damp;
	float grit;
	float grain_size;
	float specular;
};

struct SurfaceLook {
	vec3 albedo;
	float roughness;
	float metallic;
	float specular;
	vec3 normal;
};

SurfaceLook shade_surface(SurfaceMaterial material, vec2 uv, vec3 position, vec3 normal, mat4 view_matrix) {
	vec3 n = normalize(normal);
	bool level = abs(n.y) > 0.6;
	// Walls stand on the grid's axes, so one diagonal projection serves both directions.
	vec2 plane = level ? position.xz : vec2(position.x + position.z, position.y);
	// Each material reads the relief at its own size. Explicit gradients keep the texture's level of detail steady
	// where two materials meet, which the jump in coordinates would otherwise blur into a seam.
	vec2 at = plane / relief_size;
	float size = max(material.grain_size, 0.05);
	vec4 relief = textureGrad(relief_texture, at / size, dFdx(at) / size, dFdy(at) / size);
	vec2 grain = (relief.rg * 2.0 - 1.0) * material.relief;
	float grit = (relief.a * 2.0 - 1.0) * material.grit;
	// No cover leaves no patch at all, so a dry world pays for none of the sheen.
	float cover = mix(damp_minimum, damp_cover, wetness);
	float damp = smoothstep(1.0 - cover, 1.0 - cover + damp_edge, relief.b) * material.damp * (level ? 1.0 : damp_upright);
	// Sparse patches are only damp and dark; where they spread, water stands and shines.
	float sheen = damp * mix(0.5, 1.0, cover);

	SurfaceLook look;
	vec3 color = texture(albedo_texture, uv).rgb * albedo.rgb;
	look.albedo = color * (1.0 + grain.x * grain_shade + grit * grit_shade) * (1.0 - damp * damp_shade);
	look.roughness = mix(material.roughness, damp_roughness, sheen);
	look.metallic = material.metallic;
	look.specular = mix(material.specular, damp_specular, sheen);

	// Water fills the pores, so a wet patch is smoother than dry stone.
	vec2 tilt = grain * grain_depth * (1.0 - 0.6 * sheen);
	vec3 along = level ? vec3(1.0, 0.0, 0.0) : normalize(vec3(n.z, 0.0, -n.x));
	vec3 across = level ? vec3(0.0, 0.0, 1.0) : vec3(0.0, 1.0, 0.0);
	look.normal = normalize((view_matrix * vec4(n + along * tilt.x + across * tilt.y, 0.0)).xyz);
	return look;
}
