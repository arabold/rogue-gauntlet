shader_type spatial;
render_mode unshaded, cull_disabled, blend_mix, depth_draw_never, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"

// Inner swirling sub-zero barrier mist and ward shimmer bands inside Ice Wall.
uniform float progress = 0.0;
uniform float effect_fade = 1.0;
uniform vec3 primary_color : source_color = vec3(0.76, 0.93, 1.0);
uniform vec3 secondary_color : source_color = vec3(0.10, 0.56, 0.94);
uniform float emission = 1.1;
uniform sampler2D noise_texture : repeat_enable, filter_linear;

void fragment() {
	if (effect_fade <= 0.005) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;

	float rise = smoothstep(0.0, 0.095, progress);
	if (rise <= 0.005) discard;

	float h = 1.0 - UV.y;
	float h_scaled = h / max(rise, 0.02);
	if (h_scaled > 1.0) discard;

	float swirl_a = texture(noise_texture, vec2(UV.x * 4.0 + TIME * 0.16, h * 0.9 - TIME * 0.35)).r;
	float swirl_b = texture(noise_texture, vec2(UV.x * 7.0 - TIME * 0.11, h * 1.6 - TIME * 0.55)).r;
	float mist = smoothstep(0.32, 0.88, mix(swirl_a, swirl_b, 0.5));

	float band = pow(max(0.0, sin(h * 14.0 - TIME * 3.2 + swirl_a * 1.4)), 6.0) * 0.52;
	float vertical_fade = smoothstep(0.0, 0.16, h) * (1.0 - smoothstep(0.42, 1.0, h_scaled));

	float mask = (mist * 0.38 + band) * vertical_fade;
	if (mask <= 0.015) discard;

	vec3 color = mix(secondary_color, primary_color, clamp(band + mist * 0.28, 0.0, 1.0));

	ALBEDO = color * emission;
	ALPHA = clamp(mask * effect_fade, 0.0, 0.48);
}
