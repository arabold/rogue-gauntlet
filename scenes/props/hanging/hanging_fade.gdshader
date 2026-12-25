shader_type spatial;
// Something that hangs from the unseen ceiling: it fades out toward its pivot high above the walls, and the whole piece
// fades with `opacity` when it would cover the hero (HangingPropComponent). Fades on the mesh's own height (its local Y,
// pivot end up) and wears the pack texture, matte like the project's other props.
render_mode blend_mix, depth_draw_never, cull_back;

uniform sampler2D albedo_texture : source_color, filter_linear_mipmap;
uniform vec4 albedo : source_color = vec4(1.0);
uniform float metallic : hint_range(0.0, 1.0) = 0.0;
uniform float roughness : hint_range(0.0, 1.0) = 0.85;
// Local heights on the mesh: opaque below fade_start, gone above fade_end.
uniform float fade_start = -1.3;
uniform float fade_end = 0.3;
instance uniform float opacity : hint_range(0.0, 1.0) = 1.0;

varying float local_height;

void vertex() {
	local_height = VERTEX.y;
}

void fragment() {
	ALBEDO = albedo.rgb * texture(albedo_texture, UV).rgb;
	METALLIC = metallic;
	ROUGHNESS = roughness;
	ALPHA = albedo.a * opacity * (1.0 - smoothstep(fade_start, fade_end, local_height));
}
