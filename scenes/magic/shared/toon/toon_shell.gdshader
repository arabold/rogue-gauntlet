shader_type spatial;
render_mode unshaded, blend_mix, cull_back, depth_draw_never, shadows_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Smooth energy shell for guards and orbs: a bright rim plus flowing bands, with the centre
// left clear so whatever is inside stays readable. Defaults use calm frost motion; band uniforms
// let other elements move differently, and fading softens edges cleanly into nothing.
uniform sampler2D noise_texture : repeat_enable, filter_linear;
uniform sampler2D color_ramp : source_color, filter_linear, repeat_disable;
uniform float effect_fade = 1.0;
uniform float brightness = 1.8;
uniform float rim_width = 0.16;
uniform float band_width = 0.1;
uniform vec2 flow_scale = vec2(2.8, 2.0);
uniform vec2 flow_speed = vec2(0.15, -0.22);
uniform float band_frequency = 13.0;
uniform float band_speed = 1.4;
uniform float band_warp = 1.5;
uniform float swirl_frequency = 12.566;
uniform float swirl_speed = 0.9;
uniform float swirl_amount = 1.1;

void fragment() {
	if (effect_fade <= 0.005) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	float n = texture(noise_texture, UV * flow_scale + TIME * flow_speed).r;
	float bands = sin(UV.y * band_frequency + n * band_warp + TIME * band_speed + sin(UV.x * swirl_frequency + TIME * swirl_speed) * swirl_amount);
	float arc = toon_crest(bands, band_width) * smoothstep(0.3, 0.6, n);
	float edge = toon_crest(1.0 - abs(dot(NORMAL, VIEW)), rim_width);
	float body = max(arc, edge);
	if (body <= 0.0) discard;
	float soft = mix(0.24, 0.10, effect_fade);
	ALBEDO = toon_hdr(color_ramp, 0.3 + body * 0.7, brightness, 0.9);
	ALPHA = smoothstep(0.0, soft, body) * effect_fade;
}
