shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

uniform float effect_fade = 1.0;
uniform float strike_rate = 14.0;

void vertex() {
	MODELVIEW_MATRIX = VIEW_MATRIX * toon_billboard(MODEL_MATRIX, MAIN_CAM_INV_VIEW_MATRIX, 0.0);
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float r = length(p);
	if (r < 0.30 || r > 1.0 || area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;

	// Each quadrant carries a short discharge from the shell, with a split at its second bend.
	float tick = floor(TIME * strike_rate);
	float sector = atan(p.y, p.x) * (4.0 / TAU) + 2.0 + toon_hash1(tick);
	float seed = tick * 4.0 + mod(floor(sector), 4.0);
	float t = (r - 0.33) / (0.34 + 0.23 * toon_hash1(seed + 13.0));
	float y = fract(sector) - 0.32 - 0.36 * toon_hash1(seed);
	float bolt = y - 0.28 * (toon_zigzag(t * 5.0, seed * 7.0) - 0.5);
	float branch = abs(bolt + (t - 0.4) * 0.65) + max(0.0, 0.4 - t);
	float d = min(abs(bolt), branch * 1.6) * r;
	float fade = smoothstep(-0.06, 0.06, t) * (1.0 - smoothstep(0.6, 1.0, t));
	ALBEDO = vec3(0.6, 0.93, 1.0) * (1.0 - smoothstep(0.002, 0.018, d)) * 2.2
		+ vec3(0.06, 0.43, 1.0) * exp(-d * 29.0);
	ALPHA = fade * effect_fade;
}
