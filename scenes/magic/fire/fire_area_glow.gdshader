shader_type spatial;
render_mode unshaded, cull_disabled, blend_add, depth_draw_never, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"

uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float effect_fade = 1.0;
uniform vec3 primary_color : source_color = vec3(1.0, 0.82, 0.28);
uniform vec3 secondary_color : source_color = vec3(1.0, 0.36, 0.06);
uniform vec3 tertiary_color : source_color = vec3(0.6, 0.1, 0.04);
uniform float emission = 2.4;
uniform float brightness = 1.0;
uniform sampler2D noise_texture : repeat_enable, filter_linear;
uniform vec2 noise_scale = vec2(4.0, 1.0);
uniform vec2 noise_scroll = vec2(0.08, 0.45);

float overlay(float base, float blend) {
	float limit = step(0.5, base);
	return mix(2.0 * base * blend, 1.0 - 2.0 * (1.0 - base) * (1.0 - blend), limit);
}

void vertex() {
	float flare = pow(1.0 - UV.y, 3.0);
	VERTEX.xz *= 1.0 + flare * 0.12;
}

void fragment() {
	if (effect_fade <= 0.005 || progress >= 1.0) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;

	// Godot CylinderMesh UV.y = 0 at top, 1 at bottom; invert so height = 0 at ground and 1 at top.
	float h = 1.0 - UV.y;
	float wave_x = sin((UV.x + TIME * 0.1) * TAU * 6.0) * 0.5 + 0.5;
	vec2 noise_uv = vec2(UV.x * noise_scale.x, h * noise_scale.y) - TIME * noise_scroll;
	float noise = overlay(texture(noise_texture, noise_uv).r, texture(noise_texture, noise_uv * 2.0).r);

	float grow = 1.0 - smoothstep(0.55, 1.0, progress);
	float gradient = (1.0 - h) * (0.75 + 0.45 * grow) - 0.12;
	float mask1 = gradient - wave_x * 0.12;
	float v1 = smoothstep(0.18, 0.92, overlay(mask1, noise));
	float v2 = smoothstep(0.18, 0.92, overlay(mask1 + 0.18, noise));

	float base_edge = smoothstep(0.0, 0.12, h) * (1.0 - smoothstep(0.68, 1.0, h));
	float alpha = clamp(max(v1, v2 * 0.7) * base_edge * effect_fade * grow, 0.0, 0.9);

	vec3 c2 = mix(tertiary_color, secondary_color, v2);
	vec3 color = mix(c2, primary_color, v1);

	ALBEDO = color * emission * brightness;
	ALPHA = alpha;
}
