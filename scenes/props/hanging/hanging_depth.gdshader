shader_type spatial;
// Writes the nearest surface's depth, drawing nothing, before hanging_fade colours it: a half-faded piece then shows
// what is behind it, never its own far side.
render_mode unshaded, blend_add, depth_draw_always, cull_back, shadows_disabled, fog_disabled;

void fragment() {
	ALBEDO = vec3(0.0);
	ALPHA = 1.0;
}
