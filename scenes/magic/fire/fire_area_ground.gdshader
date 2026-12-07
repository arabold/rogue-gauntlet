shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"

uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float effect_fade = 1.0;
uniform vec3 primary_color : source_color = vec3(1.0, 0.82, 0.25);
uniform vec3 secondary_color : source_color = vec3(1.0, 0.36, 0.06);
uniform float emission = 2.6;
uniform float brightness = 1.0;
uniform sampler2D noise_texture : repeat_enable, filter_linear;

float overlay(float base, float blend) {
	float limit = step(0.5, base);
	return mix(2.0 * base * blend, 1.0 - 2.0 * (1.0 - base) * (1.0 - blend), limit);
}

vec2 to_polar(vec2 uv) {
	vec2 dir = uv - 0.5;
	float radius = length(dir) * 2.0;
	float angle = atan(dir.y, dir.x) / TAU;
	return vec2(radius, angle * 2.0);
}

void vertex() {
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	if (effect_fade <= 0.005 || progress >= 1.0) discard;
	float r = length(UV - 0.5) * 2.0;
	if (r < 0.45 || r > 1.0) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;

	// Hollow radial flame band matching FireBurstMotion's expanding ring while keeping the center readable.
	float ring = exp(-pow((r - 0.78) / 0.14, 2.0));
	vec2 noise_uv = to_polar(UV) - vec2(TIME * 0.25 + progress * 0.4, 0.0);
	float noise = texture(noise_texture, noise_uv * vec2(1.5, 2.0)).r;
	float value = clamp(mix(overlay(ring, noise), ring, 0.42), 0.0, 1.0);
	value = smoothstep(0.12, 0.92, value);

	float fade = (1.0 - smoothstep(0.5, 1.0, progress)) * effect_fade;
	ALBEDO = mix(secondary_color, primary_color, pow(value, 1.25)) * emission * brightness;
	ALPHA = clamp(value * fade, 0.0, 1.0);
}
