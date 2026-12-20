shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, specular_schlick_ggx;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"

uniform sampler2D noise_texture : repeat_enable, filter_linear_mipmap;
uniform float progress;
uniform float frost_power : hint_range(0.0, 1.0) = 0.0;
uniform float effect_fade = 1.0;
uniform float wave_front;
uniform float wave_edge = 0.875;
varying vec2 stone;

void vertex() {
	stone = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

// Difference between the nearest two ice plates. World anchoring keeps overlapping casts aligned.
float seam(vec2 p) {
	vec2 cell = floor(p);
	vec2 nearest = vec2(8.0);
	for (int y = -1; y <= 1; y++) {
		for (int x = -1; x <= 1; x++) {
			vec2 delta = vec2(float(x), float(y));
			vec2 id = cell + delta;
			vec2 jitter = fract(sin(vec2(dot(id,vec2(23.7,51.2)),dot(id,vec2(73.1,17.5)))) * 1543.14);
			vec2 v = delta + 0.15 + jitter * 0.7 - fract(p);
			float d = dot(v,v);
			nearest = vec2(min(nearest.x,d), min(nearest.y,max(nearest.x,d)));
		}
	}
	return nearest.y - nearest.x;
}

// Feather toward nearby blocked rays from the lit side only. Never extend ice behind cover.
float cover_fade(vec2 offset, float noise) {
	if (!area_clip_enabled) return 1.0;
	float angle = atan(offset.y,offset.x) / TAU;
	float distance_to_center = length(offset);
	float fade = 1.0;
	for (int i = 1; i <= 3; i++) {
		float spread = float(i) * (0.008 + 0.008 * noise);
		float a = texture(area_visibility, vec2(fract(angle - spread), 0.5)).r;
		float b = texture(area_visibility, vec2(fract(angle + spread), 0.5)).r;
		if (min(a,b) * area_extent < distance_to_center) fade -= 0.29;
	}
	return fade;
}

void fragment() {
	vec2 p = (UV - 0.5) * 2.0 / wave_edge;
	float r = length(p);
	if (r > wave_front + 0.06 || area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	float cloud = texture(noise_texture, stone * 0.085).r;
	float grain = texture(noise_texture, stone * 0.56).r;
	float edge = min(1.0, wave_front) - r + (cloud - 0.5) * 0.13 + (grain - 0.5) * 0.045;
	float coverage = smoothstep(-0.02, 0.065, edge) * cover_fade(stone - area_origin, grain);
	if (coverage < 0.001) discard;

	// Offset the stress lines in world space so the seams break across the stone unevenly.
	vec2 fault = vec2(grain, texture(noise_texture, stone.yx * 0.62 + 0.41).r) - 0.5;
	float crack = seam(stone * 0.29 + 0.012 * vec2(cloud,grain) + 0.13 * frost_power * fault);
	float width = max(fwidth(crack), 0.004);
	float stress = smoothstep(0.055,0.17,progress) * smoothstep(0.32,0.79,cloud + grain * 0.25);
	float line = (1.0 - smoothstep(0.008,0.019 + width,crack)) * stress;
	float bevel = (1.0 - smoothstep(0.0,0.085,crack)) * stress;
	// Pressure opens the plate seams first at the crest, then leaves a pale lip over a dark split.
	float pressure = frost_power * smoothstep(0.26, 0.68, cloud * 0.52 + grain * 0.48);
	float fracture = pressure * (1.0 - smoothstep(0.012, 0.035 + width, crack));
	float lip = pressure * smoothstep(0.012, 0.04, crack) * (1.0 - smoothstep(0.04, 0.085 + width, crack));
	float frost = 0.06 * grain + 0.18 * cloud + 0.32 * (1.0 - smoothstep(0.0,0.16,edge));
	vec3 ice = mix(vec3(0.065,0.14,0.215),vec3(0.43,0.72,0.84),frost);
	ice += frost_power * vec3(0.055, 0.13, 0.18) * (0.25 + cloud);
	ice *= 1.0 - 0.68 * fracture;
	ALBEDO = ice;
	ROUGHNESS = 0.17 + frost * 0.3;
	SPECULAR = 0.8;

	// Brief pressure front with a broken, windblown crest. It clears to expose the paving underneath.
	float blast = 0.0;
	if (progress < 0.075) {
		float spray = texture(noise_texture, vec2(atan(p.y,p.x) * 3.82, r * 1.3 - progress * 12.0)).r;
		blast = (1.0 - smoothstep(0.009,0.075,progress)) *
			(1.0 - smoothstep(0.0,0.09 + spray * 0.42, edge)) * (0.16 + spray * 1.7);
	}
	blast *= 1.0 + frost_power * (0.34 + 0.75 * grain);
	float glint = lip * (0.085 + 0.32 * (1.0 - smoothstep(0.03, 0.18, progress)));
	EMISSION = ice * 0.35 + vec3(0.42,0.81,1.0) * (blast + glint + bevel * 0.08 + line * 0.08);
	ALPHA = effect_fade * coverage * min(1.0,0.41 + frost * 0.38 + line * 0.3 + frost_power * 0.12 + fracture * 0.19 + blast);
}
