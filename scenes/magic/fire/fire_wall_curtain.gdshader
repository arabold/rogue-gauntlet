shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Vertical rising flame curtain for Fire Wall: turbulent toon flame tongues lick upward and erode at the top.
uniform sampler2D noise_texture : repeat_enable, filter_linear;
uniform sampler2D color_ramp : source_color, filter_linear, repeat_disable;
uniform float brightness = 1.65;
uniform float heat_bias = 0.0;
uniform float opacity = 0.9;
uniform float effect_fade = 1.0;
uniform float scroll_speed = 1.6;
uniform float tile_x = 3.0;
uniform float width_scale = 1.0;

void vertex() {
	float h = clamp(1.0 - UV.y, 0.0, 1.0);
	float sway = sin(TIME * 6.5 + UV.x * 18.0 * width_scale + h * 3.0) * 0.08 * h;
	VERTEX.z += sway;
}

void fragment() {
	if (effect_fade <= 0.005) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	float h = clamp(1.0 - UV.y, 0.0, 1.0);
	float cap = min(0.08 / max(width_scale, 0.25), 0.25);
	float edge_x = smoothstep(0.0, cap, UV.x) * smoothstep(1.0, 1.0 - cap, UV.x);
	vec2 flow = vec2(UV.x * tile_x * width_scale, UV.y * 1.4 + TIME * scroll_speed);
	float n = texture(noise_texture, flow).r;
	float detail = texture(noise_texture, flow * 1.85 + vec2(0.37, TIME * scroll_speed * 0.7)).g;
	float combined = n * 0.65 + detail * 0.35;
	float tongues = combined + (1.0 - h) * 0.55 - h * 0.42;
	float mask = tongues * edge_x;
	if (mask <= 0.28) discard;
	float core = clamp((1.0 - h) * 0.55 + combined * 0.55 + heat_bias, 0.0, 1.0);
	float reveal = smoothstep(0.0, 0.25, effect_fade);
	ALBEDO = toon_hdr(color_ramp, core, brightness, 1.0);
	ALPHA = smoothstep(0.28, 0.62, mask) * opacity * reveal;
}