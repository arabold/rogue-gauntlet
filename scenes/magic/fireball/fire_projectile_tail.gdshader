shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, fog_disabled;

group_uniforms Color;
uniform vec3 primary_color : source_color = vec3(1.0, 0.78, 0.28);
uniform vec3 secondary_color : source_color = vec3(1.0, 0.38, 0.08);
uniform float emission = 2.0;

group_uniforms Shape;
uniform sampler2D noise_texture;
uniform vec2 noise_scroll = vec2(0.0, 1.0);
uniform float tail_length : hint_range(0.0, 1.0, 0.01) = 0.7;
uniform float grow_amount : hint_range(0.0, 1.0, 0.05) = 1.0;

group_uniforms Transparency;
uniform float edge_hardness : hint_range(0.0, 1.0, 0.01) = 0.0;
uniform float edge_position : hint_range(0.0, 1.0, 0.01) = 0.2;

void fragment() {
	float noise = texture(noise_texture, UV + (TIME * noise_scroll)).r;
	float value = noise;
	value -= (1.0 - UV.y) * (1.0 + (1.0 - tail_length));
	value *= grow_amount;
	value = smoothstep(0.0, 0.5, max(value, 0.0));

	ALBEDO = mix(secondary_color, primary_color, value) * emission;
	ALPHA = smoothstep(edge_hardness * edge_position, 1.01 - edge_hardness * (1.0 - edge_position), value);
}
