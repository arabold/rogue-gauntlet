shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/levels/fog_of_war.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

uniform sampler2D depth_texture : hint_depth_texture, filter_linear_mipmap;
uniform vec4 dust_color : source_color = vec4(0.65, 0.52, 0.38, 0.4);
uniform float soft_depth_distance : hint_range(0.05, 3.0) = 0.65;

// How far the puff's center is out of the fog. A puff is smaller than the fog's feather, so one sample per puff
// (not per pixel of its blended, overlapping card) keeps dust shaken loose in unexplored rock under the fog with it.
varying float fog_clear;
varying float v_spin;
varying float v_seed;
varying float v_age;

void vertex() {
	v_spin = INSTANCE_CUSTOM.x;
	v_seed = fract(v_spin * 0.3183099 + 0.5);
	v_age = INSTANCE_CUSTOM.y;
	MODELVIEW_MATRIX = VIEW_MATRIX * toon_billboard(MODEL_MATRIX, INV_VIEW_MATRIX, v_spin);
	fog_clear = 1.0 - fog_alpha(MODEL_MATRIX[3].xz);
}

void fragment() {
	if (COLOR.a <= 0.005 || fog_clear <= 0.005) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;

	vec2 p = UV * 2.0 - 1.0;
	float r = length(p);
	if (r >= 1.0) discard;

	float billow = toon_fbm3(vec3(UV * 3.1 + vec2(v_seed * 4.7, -TIME * 0.18), v_seed * 5.3 + TIME * 0.08));
	float radial = pow(1.0 - r * r, 1.35);
	float edge_cut = 0.24 + smoothstep(0.45, 1.0, v_age) * 0.28;
	float density = smoothstep(0.0, 0.50, radial * (0.50 + billow * 0.92) - edge_cut * (1.0 - radial * 0.65));
	if (density <= 0.015) discard;

	vec2 local_xy = vec2(p.x, -p.y);
	float c = cos(v_spin);
	float s = sin(v_spin);
	vec2 view_xy = vec2(local_xy.x * c + local_xy.y * s, -local_xy.x * s + local_xy.y * c);
	vec2 warp = vec2(billow - 0.5, 0.5 - billow) * 0.45;
	float z = sqrt(max(0.02, 1.0 - dot(view_xy, view_xy)));
	vec3 normal_view = normalize(vec3(view_xy.x + warp.x, view_xy.y + warp.y, z));

	float wrap_ndotl = clamp(dot(normal_view, normalize(vec3(-0.35, 0.80, 0.48))) * 0.55 + 0.52, 0.0, 1.0);
	float light_band = smoothstep(0.18, 0.90, wrap_ndotl + (billow - 0.5) * 0.20);
	vec3 highlight = dust_color.rgb * 1.18;
	vec3 shadow = dust_color.rgb * 0.42;
	vec3 col = mix(shadow, highlight, light_band);
	col += highlight * (pow(clamp(1.0 - z, 0.0, 1.0), 2.2) * density * 0.20);

	float raw_depth = texture(depth_texture, SCREEN_UV).x;
	float soft_fade = 1.0;
	if (raw_depth > 0.0001) {
		vec4 scene_view = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, raw_depth, 1.0);
		scene_view.xyz /= scene_view.w;
		float depth_diff = (-scene_view.z) - (-VERTEX.z);
		soft_fade = smoothstep(0.0, soft_depth_distance, max(depth_diff, 0.0));
	}

	ALBEDO = col * toon_srgb_to_linear(COLOR.rgb);
	ALPHA = clamp(density * dust_color.a * 1.55 * COLOR.a * fog_clear * soft_fade, 0.0, 0.78);
}
