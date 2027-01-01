shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"

// The burst's edge racing over the floor: a sharp front with a scoured trail behind it. Author the mesh as a flat quad
// two metres wide times `wave_edge`, so the ring has room past the radius.
uniform sampler2D noise_texture : repeat_enable, filter_linear;
uniform vec4 ring_color : source_color = vec4(0.86, 0.96, 0.96, 1.0);
uniform float brightness = 1.2;
uniform float wave_edge = 1.3;
uniform float trail = 0.38;
uniform float progress = 0.0;
uniform float wave_front = 0.0;
uniform float effect_fade = 1.0;

void vertex() {
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	if (effect_fade <= 0.005 || area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	vec2 p = (UV - 0.5) * 2.0 * wave_edge;
	float r = length(p);
	float behind = wave_front - r;
	if (behind < -0.03 || behind > trail) discard;
	float streaks = texture(noise_texture, vec2(atan(p.y, p.x) / TAU * 6.0, r * 0.25)).r;
	float front = 1.0 - smoothstep(0.0, 0.07, abs(behind));
	float scour = (1.0 - behind / trail) * smoothstep(0.35, 0.7, streaks) * 0.6;
	float mask = max(front, behind > 0.0 ? scour : 0.0);
	if (mask <= 0.01) discard;
	ALBEDO = ring_color.rgb * brightness;
	ALPHA = mask * effect_fade * (1.0 - progress * 0.5);
}
