shader_type spatial;
// Outer-border silhouette pass paired with hover_outline_mask.gdshader (stencil == 2).
render_mode blend_mix, depth_draw_never, cull_front, unshaded, fog_disabled;
stencil_mode read, compare_not_equal, 2;

uniform vec4 outline_color : source_color = vec4(1.0);
uniform float outline_width = 3.0;
uniform float occlusion_bias = 0.025;

void vertex() {
	vec4 view = MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
	view.z += occlusion_bias;
	vec4 clip_position = PROJECTION_MATRIX * view;
	vec3 view_normal = MODELVIEW_NORMAL_MATRIX * NORMAL;
	vec2 clip_dir = vec2(view_normal.x * sign(PROJECTION_MATRIX[0][0]), view_normal.y * sign(PROJECTION_MATRIX[1][1]));
	float len = length(clip_dir);
	vec2 dir = len > 0.0001 ? clip_dir / len : vec2(0.0);
	clip_position.xy += dir / VIEWPORT_SIZE * clip_position.w * outline_width * 2.0;
	POSITION = clip_position;
}

void fragment() {
	ALBEDO = outline_color.rgb;
	ALPHA = outline_color.a;
}
