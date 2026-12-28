shader_type spatial;
// Smoothly fades the upper multi-story shaft of Model/CapstanHead during orthographic gameplay so it never slices
// open at the camera near plane; WorldAnchor clears this override when entering the perspective climax.
render_mode blend_mix, depth_draw_never, cull_back;

uniform sampler2D albedo_texture : source_color, filter_linear_mipmap;
uniform vec4 albedo : source_color = vec4(1.0);
uniform float metallic : hint_range(0.0, 1.0) = 0.0;
uniform float roughness : hint_range(0.0, 1.0) = 0.85;
uniform float fade_start = 6.8;
uniform float fade_end = 10.4;
uniform float near_fade_end = 0.5;
uniform float near_fade_start = 3.2;

varying float local_height;

void vertex() {
	local_height = VERTEX.y;
}

void fragment() {
	float fade = (1.0 - smoothstep(fade_start, fade_end, local_height))
		* smoothstep(near_fade_end, near_fade_start, -VERTEX.z);
	if (fade <= 0.005) {
		discard;
	}
	ALBEDO = albedo.rgb * texture(albedo_texture, UV).rgb;
	METALLIC = metallic;
	ROUGHNESS = roughness;
	ALPHA = albedo.a * fade;
}
