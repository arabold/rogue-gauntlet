shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Swirling base vortex ring beneath a roaming whirlwind.
uniform sampler2D noise_texture : repeat_enable, filter_linear;
uniform sampler2D color_ramp : source_color, filter_linear, repeat_disable;
uniform float brightness = 1.4;
uniform float effect_fade = 1.0;

void vertex() {
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	if (effect_fade <= 0.005) discard;
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p);
	if (r > 0.98 || r < 0.16) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	float angle = atan(p.y, p.x);
	float n = texture(noise_texture, vec2(r * 1.4 - TIME * 0.4, angle * 0.45 + TIME * 0.5)).r;
	float swirl = toon_crest(sin(angle * 4.0 + r * 12.0 - TIME * 7.5 + n * 2.0), 0.22);
	float mask = smoothstep(0.16, 0.36, r) * (1.0 - smoothstep(0.68, 0.98, r));
	float intensity = swirl * mask * (0.55 + 0.45 * n);
	if (intensity <= 0.04) discard;
	ALBEDO = toon_hdr(color_ramp, clamp(0.3 + intensity * 0.65, 0.0, 1.0), brightness, 0.85);
	ALPHA = clamp(intensity * 0.9, 0.0, 0.85) * effect_fade;
}