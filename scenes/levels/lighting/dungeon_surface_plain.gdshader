shader_type spatial;
// A finished dungeon surface without surface detail: its material's color under one matte response, the cheapest a
// dungeon draws. `SurfaceFinishMaterials` swaps this in for `dungeon_surface.gdshader` on the same materials, which
// keep the values of both shaders' uniforms. SURFACE_LAMBERT is a comparison build (`SurfaceShaderComparison`).
#ifdef SURFACE_LAMBERT
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_lambert, specular_schlick_ggx;
#else
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;
#endif
// Walls build with CUTAWAY_WALL, which cuts down what hides the hero and paints the broken top, and props hanging on
// them with CUTAWAY_MOUNTED, which fades them out in place
// (`wall_cutaway.gdshaderinc`, `SurfaceShaderBuilds`). Shadows keep both whole, so the light does not change.
#if defined(CUTAWAY_WALL) || defined(CUTAWAY_MOUNTED)
#include "res://scenes/levels/wall_cutaway.gdshaderinc"
#endif

uniform sampler2D albedo_texture : source_color, filter_linear_mipmap, repeat_enable;
uniform vec4 albedo : source_color = vec4(1.0);
uniform float plain_roughness : hint_range(0.0, 1.0) = 0.9;
/// The source material's own.
uniform float plain_metallic : hint_range(0.0, 1.0) = 0.0;
uniform float plain_specular : hint_range(0.0, 1.0) = 0.3;

/// The goo's colors (`thick_liquid.gdshaderinc`): slime faces show their middle, still, as one flat goo.
uniform vec3 deep_color : source_color = vec3(0.0);
uniform vec3 bright_color : source_color = vec3(0.0);
/// `MaterialKind.Slime`.
const int SLIME = 19;

varying flat float goo;
#ifdef CUTAWAY_WALL
varying vec3 world_position;
#endif

#ifdef CUTAWAY_MOUNTED
varying flat float mount_solid;
#endif

void vertex() {
	goo = int(round(UV2.x * 255.0)) == SLIME ? 1.0 : 0.0;
#ifdef CUTAWAY_WALL
	world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
#endif
#ifdef CUTAWAY_MOUNTED
	mount_solid = IN_SHADOW_PASS ? 1.0 : wall_cutaway_mount(MODEL_MATRIX[3].xz);
	// Nothing of it shows, so nothing of it is drawn.
	if (mount_solid <= 0.0) VERTEX = vec3(0.0);
#endif
}

void fragment() {
#ifdef CUTAWAY_MOUNTED
	if (wall_cutaway_faded(FRAGCOORD.xy, mount_solid)) discard;
#endif
#ifdef CUTAWAY_WALL
	float above_cut = IN_SHADOW_PASS ? -1.0 : wall_cutaway_above(world_position);
	if (above_cut > 0.0 && !wall_cutaway_core(world_position, above_cut, -INV_VIEW_MATRIX[2].xyz)) discard;
#endif
	ALBEDO = mix(texture(albedo_texture, UV).rgb * albedo.rgb, mix(deep_color, bright_color, 0.6), goo);
	ROUGHNESS = plain_roughness;
	METALLIC = plain_metallic;
	SPECULAR = plain_specular;
#ifdef CUTAWAY_WALL
	wall_cutaway_paint(above_cut, mat3(VIEW_MATRIX) * vec3(0.0, 1.0, 0.0), ALBEDO, ROUGHNESS, METALLIC, SPECULAR, NORMAL);
#endif
}
