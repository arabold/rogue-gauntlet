shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Draining vitality tether: siphon pulses flow from target (UV.x = 1) back to the caster (UV.x = 0).
uniform sampler2D noise_texture : repeat_enable, filter_linear;
uniform sampler2D color_ramp : source_color, filter_linear, repeat_disable;
uniform float brightness = 1.65;
uniform float effect_fade = 1.0;

void fragment() {
	if (effect_fade <= 0.005) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	float along = UV.x;
	float across = abs(UV.y * 2.0 - 1.0);
	float edge = pow(clamp(1.0 - across, 0.0, 1.0), 1.4);
	// Flow from target (1) toward caster (0).
	vec2 flow = vec2(along * 2.6 + TIME * 2.2, UV.y * 1.4);
	float n = texture(noise_texture, flow).r;
	float pulses = pow(0.5 + 0.5 * sin(along * 18.0 + TIME * 10.0 + n * 2.4), 3.0);
	float body = edge * (0.45 + 0.55 * n) + edge * pulses * 0.45;
	if (body <= 0.08) discard;
	float end_fade = smoothstep(0.0, 0.06, along) * smoothstep(1.0, 0.94, along);
	ALBEDO = toon_hdr(color_ramp, clamp(0.2 + edge * 0.45 + pulses * 0.35, 0.0, 1.0), brightness, 0.95);
	ALPHA = smoothstep(0.08, 0.45, body) * end_fade * effect_fade;
}
