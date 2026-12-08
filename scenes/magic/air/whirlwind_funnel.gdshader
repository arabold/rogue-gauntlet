shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Swirling tapered wind funnel: twists vertices spirally around Y and carves diagonal toon wind ribbons.
uniform sampler2D noise_texture : repeat_enable, filter_linear;
uniform sampler2D color_ramp : source_color, filter_linear, repeat_disable;
uniform float brightness = 1.5;
uniform float effect_fade = 1.0;
uniform float spin_speed = 5.5;
uniform float sway_amount = 0.14;
uniform float opacity = 0.9;

void vertex() {
	float h = clamp(1.0 - UV.y, 0.0, 1.0);
	float angle = TIME * spin_speed + h * 4.2;
	float c = cos(angle);
	float s = sin(angle);
	vec2 rotated = vec2(VERTEX.x * c - VERTEX.z * s, VERTEX.x * s + VERTEX.z * c);
	VERTEX.x = rotated.x + sin(TIME * 4.5 + h * 3.0) * sway_amount * h;
	VERTEX.z = rotated.y + cos(TIME * 3.8 + h * 2.7) * sway_amount * h;
}

void fragment() {
	if (effect_fade <= 0.005) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	float h = clamp(1.0 - UV.y, 0.0, 1.0);
	vec2 flow = vec2(UV.x * 2.5 - TIME * 1.4, UV.y * 1.8 + TIME * 0.9);
	float n = texture(noise_texture, flow).r;
	float bands = sin(UV.x * 18.84955 + UV.y * 14.0 - TIME * 9.0 + n * 2.5);
	float streak = toon_crest(bands, 0.24) * smoothstep(0.18, 0.72, n + 0.2);
	float rim = pow(1.0 - abs(dot(normalize(NORMAL), normalize(VIEW))), 1.4);
	float ends = smoothstep(0.0, 0.12, h) * smoothstep(1.0, 0.85, h);
	float body = max(streak, rim * 0.45) * ends;
	if (body <= 0.04) discard;
	ALBEDO = toon_hdr(color_ramp, clamp(0.25 + streak * 0.55 + rim * 0.2, 0.0, 1.0), brightness, 0.9);
	ALPHA = smoothstep(0.04, 0.42, body) * opacity * effect_fade;
}