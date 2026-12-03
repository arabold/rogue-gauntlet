shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Twinkling pinpoint HDR sparkle motes (white-hot centre + soft coloured halo + 4-point star glint).
uniform float brightness = 3.0;
uniform float effect_fade = 1.0;
uniform float twinkle_speed = 9.0;
varying float twinkle;
varying vec3 mote_color;

void vertex() {
	twinkle = 0.75 + 0.25 * sin(TIME * twinkle_speed + INSTANCE_CUSTOM.x * 17.0);
	mote_color = toon_srgb_to_linear(COLOR.rgb);
	MODELVIEW_MATRIX = VIEW_MATRIX * toon_billboard(MODEL_MATRIX, INV_VIEW_MATRIX, 0.0);
}

void fragment() {
	if (effect_fade <= 0.005 || COLOR.a <= 0.005) discard;
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p);
	if (r >= 1.0) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	float inv = 1.0 - r;
	float inv2 = inv * inv;
	float glow = pow(inv, 2.4);
	vec2 ap = abs(p);
	float star = exp(-(ap.x * 9.0 + ap.y * 2.2)) + exp(-(ap.y * 9.0 + ap.x * 2.2));
	float core = inv2 * inv2 + star * 0.45;
	ALBEDO = mix(mote_color, vec3(1.0), clamp(core * 0.85, 0.0, 1.0)) * brightness * (glow + star * 0.55) * twinkle;
	ALPHA = clamp((glow + star * 0.45) * COLOR.a * effect_fade, 0.0, 1.0);
}
