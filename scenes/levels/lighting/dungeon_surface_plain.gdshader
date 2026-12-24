shader_type spatial;
// A finished dungeon surface without surface detail: its material's color under one matte response, the cheapest a
// dungeon draws. `SurfaceFinishMaterials` swaps this in for `dungeon_surface.gdshader` on the same materials, which
// keep the values of both shaders' uniforms. SURFACE_LAMBERT is a comparison build (`SurfaceShaderComparison`).
#ifdef SURFACE_LAMBERT
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_lambert, specular_schlick_ggx;
#else
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;
#endif
// Walls also build with SURFACE_CUTAWAY, which cuts down what hides the hero (`wall_cutaway.gdshaderinc`) and paints the
// broken top. Shadows keep the whole wall, so the light does not change.
#ifdef SURFACE_CUTAWAY
#include "res://scenes/levels/wall_cutaway.gdshaderinc"
#endif
// A prop on such a wall shrinks into its mount instead, in the vertex stage, so props need no discard.
#ifdef SURFACE_MOUNTED
#include "res://scenes/levels/wall_cutaway.gdshaderinc"
#endif

uniform sampler2D albedo_texture : source_color, filter_linear_mipmap, repeat_enable;
uniform vec4 albedo : source_color = vec4(1.0);
uniform float plain_roughness : hint_range(0.0, 1.0) = 0.9;
/// The source material's own.
uniform float plain_metallic : hint_range(0.0, 1.0) = 0.0;
uniform float plain_specular : hint_range(0.0, 1.0) = 0.3;

#ifdef SURFACE_CUTAWAY
varying vec3 world_position;

void vertex() {
	world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
#elif defined(SURFACE_MOUNTED)
void vertex() {
#ifdef SURFACE_MOUNTED
#ifdef SURFACE_HUNG
	bool mounted = true;
#else
	bool mounted = MODEL_MATRIX[3].y > 1.0;
#endif
	if (mounted && !IN_SHADOW_PASS) VERTEX *= wall_cutaway_mount(MODEL_MATRIX[3].xz);
#endif
}
#endif

void fragment() {
#ifdef SURFACE_CUTAWAY
	float above_cut = IN_SHADOW_PASS ? -1.0 : wall_cutaway_above(world_position);
	if (above_cut > 0.0 && !wall_cutaway_core(world_position, above_cut, -INV_VIEW_MATRIX[2].xyz)) discard;
	if (above_cut > 0.0) {
		ALBEDO = WALL_CUTAWAY_CORE;
		ROUGHNESS = 0.95;
		SPECULAR = 0.2;
		NORMAL = normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz);
	} else {
#endif
	ALBEDO = texture(albedo_texture, UV).rgb * albedo.rgb;
	ROUGHNESS = plain_roughness;
	METALLIC = plain_metallic;
	SPECULAR = plain_specular;
#ifdef SURFACE_CUTAWAY
	}
	// The broken edge catches the light, so the stub's outline reads against the floor behind it.
	ALBEDO = mix(ALBEDO, WALL_CUTAWAY_CORE * 1.6, smoothstep(-0.09, -0.03, above_cut) * (1.0 - step(0.0, above_cut)));
#endif
}
