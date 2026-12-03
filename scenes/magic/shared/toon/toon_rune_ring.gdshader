shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Clean geometric expanding cast/impact ring with segmented arcane ticks and cardinal diamond pips.
uniform sampler2D color_ramp : source_color, filter_linear, repeat_disable;
uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float effect_fade = 1.0;
uniform float brightness = 3.2;
uniform float ring_width = 0.045;
uniform float tick_count = 12.0;
uniform float spin_speed = 0.8;

void vertex() {
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	if (effect_fade <= 0.005 || progress >= 1.0) discard;
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p);
	float expand = 1.0 - pow(1.0 - progress, 3.0);
	float outer_r = mix(0.18, 0.92, expand);
	float inner_r = outer_r * 0.78;
	if (r > min(1.0, outer_r + ring_width * 1.5) || r < inner_r - ring_width * 0.75) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	float primary = 1.0 - smoothstep(ring_width * 0.35, ring_width, abs(r - outer_r));
	float angle = atan(p.y, p.x);
	float ticks = step(0.15, sin((angle + TIME * spin_speed) * tick_count));
	float inner_band = (1.0 - smoothstep(ring_width * 0.25, ring_width * 0.75, abs(r - inner_r))) * ticks * 0.55;
	float cardinal = pow(max(0.0, cos(angle * 2.0)), 16.0) * (1.0 - smoothstep(ring_width * 0.6, ring_width * 1.5, abs(r - outer_r)));
	float fade = 1.0 - smoothstep(0.35, 1.0, progress);
	float mask = max(primary, max(inner_band, cardinal * 1.15)) * fade;
	if (mask <= 0.01) discard;
	ALBEDO = toon_hdr(color_ramp, 0.45 + primary * 0.35 + cardinal * 0.25 - progress * 0.35, brightness, 1.3) * mask;
	ALPHA = clamp(mask * effect_fade, 0.0, 1.0);
}
