shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://scenes/effects/shaders/trail_billboard.gdshaderinc"
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// A short bright filament inside two shearing curls of windblown frost.
uniform bool core = false;
uniform sampler2D noise_texture : repeat_enable, filter_linear;
uniform sampler2D color_ramp : source_color, filter_linear, repeat_disable;
uniform float effect_fade = 1.0;
uniform float brightness = 2.0;

void vertex() {
	trail_billboard(VERTEX, NORMAL, CUSTOM0, MODELVIEW_MATRIX);
}

void fragment() {
	if (effect_fade <= 0.005) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	float t = UV.x;
	float y = UV.y * 2.0 - 1.0;
	float n = texture(noise_texture, vec2(t * 3.0 - TIME * 0.75, UV.y * 1.7)).r;
	float fade = (1.0 - smoothstep(0.06, 1.0, t)) * effect_fade;
	float wake;
	if (core) {
		wake = (1.0 - smoothstep(0.08, 0.9, abs(y))) * fade;
	} else {
		float bend = sin(t * 9.0 - TIME * 3.0) * 0.33 + (n - 0.5) * 0.48;
		float a = abs(y - bend - 0.23);
		float b = abs(y + bend * 0.7 + 0.27);
		float wisps = 1.0 - smoothstep(0.015, 0.14, min(a, b));
		float mist = (1.0 - smoothstep(0.1, 0.95, abs(y))) * n;
		wake = (wisps * 0.55 + mist * 0.28) * smoothstep(0.12, 0.56, n + 0.25 - t * 0.3) * fade;
	}
	if (wake < 0.01) discard;
	ALBEDO = toon_hdr(color_ramp, 0.39 + 0.50 * wake, brightness, 0.9);
	ALPHA = wake;
}
