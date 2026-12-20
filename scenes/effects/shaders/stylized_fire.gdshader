// The game's standing fire: torches, braziers, hearths, candles and lava flames. The look lives in the include.
shader_type spatial;
render_mode blend_mix, unshaded, depth_draw_never, shadows_disabled;
#include "res://scenes/effects/shaders/stylized_fire.gdshaderinc"

void vertex() {
	// Particles size the billboard by their X scale; the particle's angle turns it.
	mat4 billboard = stylized_fire_billboard(INV_VIEW_MATRIX, MODEL_MATRIX[3].xyz, length(MODEL_MATRIX[0]),
			length(MODEL_MATRIX[2]), INSTANCE_CUSTOM.x);
	MODELVIEW_MATRIX = VIEW_MATRIX * billboard;
	fire_noise_frame = stylized_fire_noise_frame(billboard, VERTEX, NORMAL);
}

void fragment() {
	float mask = stylized_fire_mask(UV);
	if (mask + COLOR.a <= 1.0) discard;
	ALBEDO = stylized_fire_color(COLOR.rgb);
	ALPHA = stylized_fire_alpha(fire_noise_frame, mask, COLOR.a, TIME);
}
