shader_type spatial;
render_mode unshaded, cull_disabled, blend_mix, depth_draw_never, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"

// Tall nearly vertical frothy frost-mist plunging Blizzard columns matching Ref 2.
uniform float effect_fade = 1.0;
uniform sampler2D noise_texture : repeat_enable, filter_linear;
uniform vec3 core_color : source_color = vec3(0.95, 0.99, 1.0);
uniform vec3 mist_color : source_color = vec3(0.26, 0.68, 0.98);
uniform vec3 deep_color : source_color = vec3(0.06, 0.24, 0.80);
uniform float emission = 1.25;

void fragment() {
	if (effect_fade <= 0.005) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;

	// UV.y = 0 at leading pointed bottom tip (+Y along velocity), 1 at upper sky tail (-Y).
	float head = 1.0 - UV.y;
	float n1 = texture(noise_texture, vec2(UV.x * 3.0, UV.y * 2.2 - TIME * 1.9)).r;
	float n2 = texture(noise_texture, vec2(UV.x * 5.0 + 0.41, UV.y * 3.8 - TIME * 2.7)).r;
	float froth = smoothstep(0.18, 0.88, mix(n1, n2, 0.45) * 0.8 + 0.22);

	float edge_soft = pow(abs(dot(normalize(NORMAL), normalize(VIEW))), 0.85);
	float tip_needle = pow(clamp(head, 0.0, 1.0), 3.0);
	float trail_envelope = smoothstep(0.0, 0.22, head) * (1.0 - smoothstep(0.92, 1.0, head));

	float mask = clamp((trail_envelope * froth * 0.86 + tip_needle * 0.92) * mix(0.28, 1.0, edge_soft), 0.0, 1.0);
	if (mask <= 0.02) discard;

	vec3 shaft = mix(deep_color, mist_color, clamp(froth * 0.72 + head * 0.40, 0.0, 1.0));
	vec3 color = mix(shaft, core_color, clamp(tip_needle * 0.88 + pow(froth, 2.8) * 0.42 * edge_soft, 0.0, 1.0));

	ALBEDO = color * emission;
	ALPHA = clamp(mask * effect_fade, 0.0, 0.92);
}
