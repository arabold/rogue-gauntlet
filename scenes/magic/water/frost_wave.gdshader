shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"

// Wide billowing D2R-style frost-mist shockwave ring: silky radially combed cold vapor
// with soft feathered edges, frothy icy-white crest, and deeper glacial blue mist body.
uniform sampler2D color_ramp : source_color, filter_linear, repeat_disable;
uniform sampler2D noise_texture : repeat_enable, filter_linear;
uniform float wave_front = 0.0;
uniform float wave_edge = 0.875;
uniform float effect_fade = 1.0;
uniform float brightness = 1.15;

void vertex() {
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p);
	float front = min(wave_front * wave_edge, wave_edge);
	float max_r = front;
	float min_r = front * 0.40;
	if (r > max_r || r < min_r || effect_fade <= 0.005 || front <= 0.005) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;

	float angle_01 = atan(p.y, p.x) / TAU + 0.5;
	// Organic outer perimeter lobes: pull the outer boundary inward with multi-scale noise so
	// Flash Freeze breaks into soft billowing mist tendrils instead of stopping on a crisp circle.
	float n_lobe = texture(noise_texture, vec2(angle_01 * 7.0 + 0.13, front * 0.35 - TIME * 0.14)).r;
	float n_wisp = texture(noise_texture, vec2(angle_01 * 16.0 + 0.61, front * 0.60 - TIME * 0.24)).r;
	float edge_r = max_r * (1.0 - (1.0 - mix(n_lobe, n_wisp, 0.45)) * 0.24);
	if (r > edge_r) discard;

	float band_span = max(max_r - min_r, 0.001);
	float u = clamp((r - min_r) / band_span, 0.0, 1.0);
	float u_out = clamp((r - min_r) / max(edge_r - min_r, 0.001), 0.0, 1.0);

	// Strongly stretched polar coordinates comb HoleNoise into silky radial vapor wisps (no spots).
	float n1 = texture(noise_texture, vec2(angle_01 * 26.0, (r - front) * 0.45 - TIME * 0.22)).r;
	float n2 = texture(noise_texture, vec2(angle_01 * 48.0 + 0.37, (r - front) * 0.90 - TIME * 0.35)).r;
	float vapor = mix(n1, n2, 0.45);

	float inner_feather = smoothstep(0.0, 0.44 + (1.0 - n1) * 0.14, u);
	float outer_feather = pow(1.0 - smoothstep(0.36, 0.96, u_out), 1.25);
	float rim_guard = 1.0 - smoothstep(wave_edge * 0.84, wave_edge * 0.985, r);
	float streaks = smoothstep(0.24, 0.86, vapor * 0.85 + 0.24);

	float mist_body = inner_feather * outer_feather * mix(0.45, 1.0, streaks);
	float crest_band = exp(-pow((u - 0.66) / 0.16, 2.0)) * outer_feather * smoothstep(0.18, 0.85, vapor);

	float density = clamp(mist_body * 0.88 + crest_band * 0.46, 0.0, 1.0);
	if (density <= 0.02) discard;

	vec3 edge_blue = vec3(0.10, 0.38, 0.82);
	vec3 mist_cyan = vec3(0.28, 0.66, 0.95);
	vec3 frost_white = vec3(0.94, 0.99, 1.0);

	vec3 body_col = mix(edge_blue, mist_cyan, clamp(u * 0.72 + vapor * 0.35, 0.0, 1.0));
	vec3 color = mix(body_col, frost_white, clamp(crest_band * 0.85 + pow(streaks, 2.4) * 0.32, 0.0, 1.0));

	float fade = smoothstep(0.0, 0.45, effect_fade);
	ALBEDO = color * brightness;
	ALPHA = clamp(density * 0.86 * fade * rim_guard, 0.0, 0.86);
}
