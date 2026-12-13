shader_type spatial;
// Stencil mask pass for hover outlines. Runs before hover_outline.gdshader (render_priority + 1)
// across every sub-mesh of a hovered target so interior mesh seams share stencil=2 and get culled.
render_mode blend_add, depth_draw_never, cull_disabled, unshaded, fog_disabled;
stencil_mode write, compare_always, 2;

uniform float occlusion_bias = 0.005;

void vertex() {
	vec4 view = MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
	view.z += occlusion_bias;
	POSITION = PROJECTION_MATRIX * view;
}

void fragment() {
	ALBEDO = vec3(0.0);
	ALPHA = 0.0;
}
