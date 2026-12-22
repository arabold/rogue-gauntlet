shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"

uniform float wave_front = 0.0;
uniform float progress = 0.0;
uniform float effect_fade = 1.0;

void vertex() {
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	// The larger plane leaves room for the crest to soften as it reaches the contact limit.
	vec2 p = (UV - 0.5) * 2.5;
	float r = length(p);
	if (r < 0.001 || r > wave_front + 0.08 || r < wave_front - 0.27) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	float a = atan(p.y, p.x);
	float t = progress;
	float flow = sin(3.0 * a + t * 3.0) + 0.42 * sin(7.0 * a - t * 6.0);
	float edge = wave_front * (0.91 + 0.125 * t) + 0.008 * flow;
	float d = edge - r;
	float crest = exp(-abs(d) * 96.0);
	float veil = exp(-abs(d - 0.025) * 24.0);
	float cut = smoothstep(-0.68, 0.72, flow);
	float shards = pow(max(0.0, cos(a * 23.0 + flow * 3.0 + 4.0 * t)), 18.0)
		* exp(-abs(d - 0.12 + 0.06 * flow) * 54.0);
	ALBEDO = vec3(1.0, 0.52, 0.85) * (crest * 1.05 * cut + shards * 0.46)
		+ vec3(0.92, 0.12, 0.56) * veil * (0.06 + 0.31 * cut);
	ALPHA = effect_fade;
}
