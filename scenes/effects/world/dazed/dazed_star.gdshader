shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

uniform float effect_time = 0.0;
uniform float envelope = 1.0;
uniform float phase = 0.0;
uniform vec3 primary_color : source_color = vec3(1.0, 0.96, 0.72);
uniform vec3 secondary_color : source_color = vec3(1.0, 0.65, 0.12);
uniform float spin_speed = 2.8;
uniform float brightness = 1.8;

void vertex() {
	float spin = effect_time * spin_speed + phase;
	MODELVIEW_MATRIX = VIEW_MATRIX * toon_billboard(MODEL_MATRIX, INV_VIEW_MATRIX, spin);
}

void fragment() {
	if (envelope <= 0.005) discard;
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p);
	if (r >= 1.0) discard;

	// Crisp 4-point cartoon star SDF with bright core and warm outline.
	float cross_arm = max(0.0, 1.0 - (abs(p.x) * 3.8 + abs(p.y) * 0.95));
	float cross_arm_v = max(0.0, 1.0 - (abs(p.y) * 3.8 + abs(p.x) * 0.95));
	float star_core = exp(-r * r * 14.0);
	float shape = clamp(max(cross_arm, cross_arm_v) * 1.15 + star_core * 0.85, 0.0, 1.0);
	float alpha = smoothstep(0.12, 0.68, shape) * envelope * 0.95;
	if (alpha <= 0.02) discard;

	vec3 col = mix(secondary_color, primary_color, smoothstep(0.25, 0.85, shape));
	ALBEDO = col * brightness;
	ALPHA = clamp(alpha, 0.0, 0.95);
}
