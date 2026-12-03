shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Faceted, broken shock ring: solid segments expand, cool through the smooth ramp and dissolve
// shorter until they vanish.
uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform sampler2D color_ramp : source_color, filter_linear, repeat_disable;
uniform float brightness = 1.9;
uniform float segments = 7.0;
uniform float phase = 0.7;
varying vec3 local_position;

void vertex() {
	local_position = VERTEX;
	VERTEX *= mix(0.2, 1.0, 1.0 - pow(1.0 - progress, 3.0));
}

void fragment() {
	if (progress >= 1.0) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	float angle = atan(local_position.z, local_position.x);
	float keep = sin(angle * segments + phase) + 0.75 - progress * 1.4;
	ALBEDO = toon_hdr(color_ramp, clamp(0.9 - progress * 0.8, 0.15, 1.0), brightness, 1.0);
	float soft = mix(0.14, 0.36, progress);
	ALPHA = smoothstep(0.0, soft, keep) * (1.0 - smoothstep(0.45, 1.0, progress));
}
