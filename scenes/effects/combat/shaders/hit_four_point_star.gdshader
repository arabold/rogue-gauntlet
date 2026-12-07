shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, fog_disabled;

group_uniforms Color;
uniform vec3 primary_color : source_color = vec3(1.0);
uniform vec3 secondary_color : source_color = vec3(1.0, 0.8, 0.4);
uniform float emission = 2.0;

uniform float star_shape : hint_range(0.1, 2.0, 0.01) = 2.0;
uniform float star_smoothness : hint_range(0.0, 1.0, 0.1) = 0.1;

void fragment() {
	vec2 uv = abs(UV * 2.0 - 1.0);
	float decay = COLOR.a;
	float value = clamp(pow(uv.x, star_shape * decay) + pow(uv.y, star_shape * decay), 0.0, 2.0);
	value = smoothstep(0.95, 0.95 - star_smoothness, value);

	vec3 color = mix(secondary_color, primary_color, value);
	ALBEDO = color * COLOR.rgb * emission;
	ALPHA = value;
}
