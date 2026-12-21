shader_type spatial;
// A finished dungeon surface without surface detail: its material's color under one matte response, the cheapest a
// dungeon draws. `SurfaceFinishMaterials` swaps this in for `dungeon_surface.gdshader` on the same materials, which
// keep the values of both shaders' uniforms. SURFACE_LAMBERT is a comparison build (`SurfaceShaderComparison`).
#ifdef SURFACE_LAMBERT
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_lambert, specular_schlick_ggx;
#else
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;
#endif

uniform sampler2D albedo_texture : source_color, filter_linear_mipmap, repeat_enable;
uniform vec4 albedo : source_color = vec4(1.0);
uniform float plain_roughness : hint_range(0.0, 1.0) = 0.9;
/// The source material's own.
uniform float plain_metallic : hint_range(0.0, 1.0) = 0.0;
uniform float plain_specular : hint_range(0.0, 1.0) = 0.3;

void fragment() {
	ALBEDO = texture(albedo_texture, UV).rgb * albedo.rgb;
	ROUGHNESS = plain_roughness;
	METALLIC = plain_metallic;
	SPECULAR = plain_specular;
}
