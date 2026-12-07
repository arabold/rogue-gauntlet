shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/levels/fog_of_war.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Mobile-native volumetric-look soft-cloud particle shader: pseudo-3D top-lit billowing
// spheres warped by dual-octave scrolling turbulence, smoothed at floor/wall intersections
// via reverse-Z depth soft-fading (perspective & orthographic safe).
uniform sampler2D noise_texture : repeat_enable, filter_linear;
uniform sampler2D depth_texture : hint_depth_texture, filter_linear_mipmap;
uniform vec3 highlight_color : source_color = vec3(0.92, 0.96, 1.0);
uniform vec3 shadow_color : source_color = vec3(0.24, 0.42, 0.68);
uniform vec3 inner_glow_color : source_color = vec3(1.0, 0.45, 0.10);
uniform float inner_glow_strength : hint_range(0.0, 3.0) = 0.0;
uniform float rim_strength : hint_range(0.0, 1.5) = 0.25;
uniform float opacity : hint_range(0.0, 1.0) = 0.55;
uniform float noise_scale : hint_range(0.3, 4.0) = 1.15;
uniform float scroll_speed : hint_range(-2.0, 2.0) = 0.22;
uniform float erosion : hint_range(0.0, 0.9) = 0.26;
uniform float soft_depth_distance : hint_range(0.05, 3.0) = 0.65;
uniform float brightness : hint_range(0.2, 3.0) = 1.0;
uniform float effect_fade = 1.0;

varying float v_spin;
varying float v_seed;
varying float v_age;
varying float fog_clear;

void vertex() {
	v_spin = INSTANCE_CUSTOM.x;
	v_seed = fract(v_spin * 0.3183099 + 0.5);
	v_age = INSTANCE_CUSTOM.y;
	MODELVIEW_MATRIX = VIEW_MATRIX * toon_billboard(MODEL_MATRIX, INV_VIEW_MATRIX, v_spin);
	fog_clear = 1.0 - fog_alpha(MODEL_MATRIX[3].xz);
}

void fragment() {
	if (effect_fade <= 0.005 || COLOR.a <= 0.005 || fog_clear <= 0.005) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;

	vec2 p = UV * 2.0 - 1.0;
	float r = length(p);
	if (r >= 1.0) discard;

	// Dual-octave scrolling billow noise sampled in particle-local rotated UV so each puff tumbles uniquely.
	vec2 uv1 = UV * noise_scale + vec2(v_seed * 0.53, v_seed * 0.29 - TIME * scroll_speed);
	vec2 uv2 = UV * (noise_scale * 1.95) + vec2(-v_seed * 0.37, TIME * scroll_speed * 0.65);
	float n1 = texture(noise_texture, uv1).r;
	float n2 = texture(noise_texture, uv2).g;
	float billow = n1 * 0.64 + n2 * 0.36;

	// Soft spherical density carved by turbulent billows and natural age-driven edge dissipation.
	float radial = pow(1.0 - r * r, 1.35);
	float edge_cut = erosion + smoothstep(0.48, 1.0, v_age) * 0.28;
	float raw_density = radial * (0.48 + billow * 0.95) - edge_cut * (1.0 - radial * 0.65);
	float density = smoothstep(0.0, 0.52, raw_density);
	if (density <= 0.015) discard;

	// Keep volumetric top-light oriented consistently up/left in view space despite random billboard spin.
	vec2 local_xy = vec2(p.x, -p.y);
	float c = cos(v_spin);
	float s = sin(v_spin);
	vec2 view_xy = vec2(local_xy.x * c + local_xy.y * s, -local_xy.x * s + local_xy.y * c);
	vec2 warp = vec2(n1 - n2, n2 - 0.5) * 0.55;
	float z = sqrt(max(0.02, 1.0 - dot(view_xy, view_xy)));
	vec3 normal_view = normalize(vec3(view_xy.x + warp.x, view_xy.y + warp.y, z));

	vec3 light_dir = normalize(vec3(-0.35, 0.80, 0.48));
	float wrap_ndotl = clamp(dot(normal_view, light_dir) * 0.55 + 0.52, 0.0, 1.0);
	float light_band = smoothstep(0.18, 0.90, wrap_ndotl + (billow - 0.5) * 0.22);

	vec3 lit = mix(shadow_color, highlight_color, light_band);
	float rim = pow(clamp(1.0 - z, 0.0, 1.0), 2.1) * density * rim_strength;
	lit += highlight_color * rim;

	if (inner_glow_strength > 0.001) {
		float belly = pow(radial, 1.6) * clamp(0.45 - view_xy.y * 0.55, 0.0, 1.0);
		float heat_fade = 1.0 - smoothstep(0.12, 0.72, v_age);
		lit += inner_glow_color * (belly * heat_fade * inner_glow_strength * (0.65 + n1 * 0.5));
	}

	float raw_depth = texture(depth_texture, SCREEN_UV).x;
	float soft_fade = 1.0;
	if (raw_depth > 0.0001) {
		vec4 scene_view = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, raw_depth, 1.0);
		scene_view.xyz /= scene_view.w;
		float depth_diff = (-scene_view.z) - (-VERTEX.z);
		soft_fade = smoothstep(0.0, soft_depth_distance, max(depth_diff, 0.0));
	}

	ALBEDO = lit * toon_srgb_to_linear(COLOR.rgb) * brightness;
	ALPHA = clamp(density * opacity * COLOR.a * effect_fade * fog_clear * soft_fade, 0.0, 0.92);
}
