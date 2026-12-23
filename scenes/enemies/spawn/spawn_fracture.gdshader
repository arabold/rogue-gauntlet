shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"
#include "res://scenes/magic/shared/ground_fracture.gdshaderinc"

instance uniform float progress = 0.0;

void vertex() {
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p);
	float rubble = fracture_noise(p * 14.0);
	float edge = r + 0.21 * (rubble - 0.5);
	float cracks = fracture_lines(p, vec2(0.055, 0.2), 0.08).x;
	float hole = 1.0 - smoothstep(0.27, 0.49, edge);
	float front = smoothstep(r, r + 0.16, progress * 7.0);
	ALBEDO = vec3(0.045, 0.025, 0.014) * (0.25 + rubble);
	ALPHA = max(hole, cracks * 0.9) * front * (1.0 - smoothstep(0.54, 0.96, edge))
		* (1.0 - smoothstep(0.56, 1.0, progress));
}
