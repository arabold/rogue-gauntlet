shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"

// Billowing royal-blue and snowy-white frost-mist cloud bursts blooming on Blizzard shard impact (Ref 2).
uniform sampler2D color_ramp : source_color, filter_linear, repeat_disable;
uniform sampler2D noise_texture : repeat_enable, filter_linear;
uniform float impact_at = 0.45;
uniform float effect_fade = 1.0;

varying float age;
varying float spin;

void vertex() {
	age = INSTANCE_CUSTOM.y;
	spin = fract(sin(dot(MODEL_MATRIX[3].xz, vec2(12.9898, 78.233))) * 43758.5453) * 6.2832;
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	if (effect_fade <= 0.005) discard;
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p);
	if (r > 1.0) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;

	float angle_01 = mod(atan(p.y, p.x) + spin, TAU) / TAU;
	float cloud_a = texture(noise_texture, vec2(p.x * 0.85 + spin * 0.13, p.y * 0.85 - TIME * 0.18)).r;
	float cloud_b = texture(noise_texture, vec2(angle_01 * 4.0, r * 1.4 - age * 0.9)).r;
	float puff = mix(cloud_a, cloud_b, 0.42);

	float intensity = 0.0;
	float heart = 0.0;

	if (age < impact_at) {
		float t = age / max(impact_at, 0.001);
		float pre_puff = (1.0 - smoothstep(0.08, 0.55, r)) * smoothstep(0.25, 0.85, puff);
		intensity = pre_puff * 0.18 * t;
		heart = 0.15;
	} else {
		float t = clamp((age - impact_at) / max(1.0 - impact_at, 0.001), 0.0, 1.0);
		float radius = mix(0.25, 0.98, 1.0 - pow(1.0 - t, 2.2));
		float fade = (1.0 - smoothstep(0.32, 1.0, t)) * effect_fade;
		float radial = 1.0 - smoothstep(radius * 0.25, radius, r + (puff - 0.5) * 0.26);
		float vapor = smoothstep(0.18, 0.82, puff + 0.15 * (1.0 - t));
		intensity = radial * vapor * fade * 1.08;
		heart = clamp(pow(radial * vapor, 2.2) * (1.0 - t * 0.5), 0.0, 1.0);
	}

	if (intensity <= 0.02) discard;
	vec3 cobalt_blue = vec3(0.08, 0.26, 0.84);
	vec3 frosty_cyan = vec3(0.28, 0.72, 0.98);
	vec3 snow_white = vec3(0.96, 0.99, 1.0);

	vec3 cloud_col = mix(cobalt_blue, frosty_cyan, clamp(intensity * 0.78, 0.0, 1.0));
	vec3 color = mix(cloud_col, snow_white, clamp(heart * 0.88, 0.0, 1.0));

	ALBEDO = color * mix(1.05, 1.32, heart);
	ALPHA = clamp(intensity * 0.86, 0.0, 0.86);
}
