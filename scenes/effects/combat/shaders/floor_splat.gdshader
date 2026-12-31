shader_type spatial;
// A wet splat on the floor, lit like the floor so that it does not glow in the dark. ground_overlay.gdshaderinc keeps it above
// every tile's relief. One material per liquid; each splat picks its mask and fades through instance uniforms.
render_mode cull_disabled, depth_draw_never, blend_mix, shadows_disabled;

#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"

uniform vec4 tint : source_color = vec4(0.36, 0.01, 0.02, 0.9);
uniform float wet_roughness : hint_range(0.0, 1.0) = 0.22;
uniform sampler2D mask_blot : source_color, filter_linear_mipmap, repeat_disable;
uniform sampler2D mask_drops : source_color, filter_linear_mipmap, repeat_disable;
uniform sampler2D mask_fan : source_color, filter_linear_mipmap, repeat_disable;
instance uniform float shape = 0.0;
instance uniform float opacity = 1.0;

void vertex() {
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	float mask = shape < 0.5 ? texture(mask_blot, UV).a : shape < 1.5 ? texture(mask_drops, UV).a : texture(mask_fan, UV).a;
	ALBEDO = tint.rgb;
	ROUGHNESS = wet_roughness;
	SPECULAR = 0.4;
	ALPHA = tint.a * smoothstep(0.15, 0.6, mask) * opacity;
}
