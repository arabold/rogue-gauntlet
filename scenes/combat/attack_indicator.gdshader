shader_type spatial;
// Uniform metric-scale directional flowing plasma ground telegraph (cut cleanly to each footprint shape).
// Stays above floor relief via ground_overlay_position while preserving walls and actors in front.
// Aimed cones and lanes are unit quads that vertex() sizes from the lane uniforms, so aiming never rebuilds a mesh.
render_mode unshaded, cull_disabled, depth_draw_never, blend_mix, shadows_disabled, fog_disabled;

#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"
#include "res://scenes/magic/area_visibility.gdshaderinc"

uniform vec4 color : source_color = vec4(1.0, 0.25, 0.2, 0.5);
uniform float fill_progress : hint_range(0.0, 1.0) = 0.0;
uniform int stage = 0; // 0=Aiming, 1=Committed, 2=Released
uniform int shape_mode = 0; // 0=Footprint, 1=Circle, 2=Cone, 3=Line, 4=RadialLandingInward
uniform float lane_width = 0.28; // A cone's or lane's width at the attacker.
uniform float lane_far_width = 0.28; // Its width at the far end: a cone's spread, a lane's own width.
uniform float lane_length = 1.0;
uniform float threat_level : hint_range(0.0, 2.0) = 0.0;
// Two octaves of value noise (attack_indicator_noise.tres) that tile every PLASMA_NOISE_PERIOD noise cells: the texture's
// size times its noise frequency. One trilinear fetch replaces evaluating the noise per pixel.
uniform sampler3D plasma_noise : filter_linear, repeat_enable;
const float PLASMA_NOISE_PERIOD = 8.0;

varying vec2 local_xz;
varying vec2 radial_offset_m;

float plasma_fbm(vec3 p) {
	return texture(plasma_noise, p / PLASMA_NOISE_PERIOD).r;
}

// Shared large-scale flowing plasma field in physical meters (same scale whether narrow lane or wide arc).
vec3 sample_plasma(vec2 p_m, float t) {
	vec3 coord = vec3(p_m * 0.72, t);
	float warp_a = plasma_fbm(coord * 1.15);
	float warp_b = plasma_fbm(coord * 1.15 + vec3(4.2, -3.1, 1.9));
	vec3 warped = coord + vec3(warp_a - 0.5, warp_b - 0.5, 0.0) * 1.05;
	float mist = smoothstep(0.24, 0.84, plasma_fbm(warped * 1.25));
	float filament_raw = plasma_fbm(warped * 1.95 + vec3(1.7, -2.4, 3.1));
	float ridge = pow(clamp(1.0 - abs(filament_raw * 2.0 - 1.0), 0.0, 1.0), 2.5);
	return vec3(mist, ridge, warp_a);
}

void vertex() {
	if (shape_mode == 2 || shape_mode == 3) {
		// UV runs across and along the unit lane, UV2.y is its turn from the aim (a spread's side lanes).
		float half_width = 0.5 * mix(lane_width, lane_far_width, UV.y);
		vec2 lane = vec2((UV.x * 2.0 - 1.0) * half_width, -UV.y * lane_length);
		float turn_cos = cos(UV2.y);
		float turn_sin = sin(UV2.y);
		VERTEX.xz = vec2(lane.x * turn_cos - lane.y * turn_sin, lane.x * turn_sin + lane.y * turn_cos);
	}
	local_xz = VERTEX.xz;
	radial_offset_m = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz - MODEL_MATRIX[3].xz;
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	if (color.a <= 0.002) discard;

	float edge_t = clamp(UV2.x, 0.0, 1.0);
	float len_m = max(lane_length, 1.0);
	float lat = clamp(UV.x, 0.0, 1.0);
	float fwd = clamp(UV.y, 0.0, 1.0);
	float prog = (stage == 0) ? clamp(fill_progress, 0.0, 1.0) : 1.0;

	float flow_speed = (stage >= 2) ? 3.0 : ((stage == 1) ? 2.2 : 1.45);
	vec3 plasma_s;
	float wave_phase;
	float directional_prog = fwd;
	float core_focus = 0.0;

	if (shape_mode == 1 || shape_mode == 4) {
		// Radial AoE / Lob landing: 2-phase radial flow at uniform metric plasma scale (zero seam/pinch).
		if (shape_mode == 4) {
			vec2 p_norm = UV * 2.0 - 1.0;
			edge_t = length(p_norm);
			if (edge_t > 1.0) discard;
			directional_prog = 1.0 - edge_t;
			core_focus = exp(-pow(edge_t / 0.28, 2.0)) * 0.45;
		} else {
			directional_prog = edge_t;
		}
		float r_m = length(radial_offset_m);
		vec2 r_dir = (r_m > 0.001) ? (radial_offset_m / r_m) * smoothstep(0.0, 0.45, r_m) : vec2(0.0);
		float phase_a = fract(TIME * 0.48);
		float phase_b = fract(TIME * 0.48 + 0.5);
		float flow_blend = abs(2.0 * phase_a - 1.0);
		float flow_sign = (shape_mode == 4) ? -1.0 : 1.0;
		vec3 s_a = sample_plasma(radial_offset_m - r_dir * (flow_sign * flow_speed * phase_a * 2.1), TIME * 0.25);
		vec3 s_b = sample_plasma(radial_offset_m - r_dir * (flow_sign * flow_speed * phase_b * 2.1), TIME * 0.25 + 3.7);
		plasma_s = mix(s_b, s_a, flow_blend);
		wave_phase = r_m * 2.2 - flow_sign * TIME * flow_speed * 2.5;
	} else {
		// Directional shapes (Melee arc/box, Projectile cone, Projectile lane): cut cleanly out of one
		// metric-scale forward-flowing plasma field so narrow beams keep large readable swirls.
		vec2 p_m = (shape_mode == 3)
			? vec2((lat - 0.5) * max(lane_width, 0.12), fwd * len_m)
			: vec2(local_xz.x, -local_xz.y);
		plasma_s = sample_plasma(p_m - vec2(0.0, TIME * flow_speed), TIME * 0.25);
		wave_phase = p_m.y * 1.9 - TIME * flow_speed * 2.4;
		if (shape_mode == 2) {
			float focus_width = mix(0.28, 0.12, prog);
			core_focus = exp(-pow((lat - 0.5) / focus_width, 2.0)) * (0.28 + 0.52 * prog);
		} else if (shape_mode == 3) {
			core_focus = exp(-pow((lat - 0.5) / 0.24, 2.0)) * 0.52;
		} else {
			core_focus = exp(-pow((lat - 0.5) / 0.34, 2.0)) * 0.16;
		}
	}

	float plasma_mist = plasma_s.x;
	float plasma_ridge = plasma_s.y;
	float warp_n = plasma_s.z;

	// Travelling plasma surge crest rolling in the direction of the effect.
	float surge_crest = pow(0.5 + 0.5 * sin(wave_phase + warp_n * 3.6), 3.0);

	// Aim charge mask: smoothly sweeps forward during Aiming, locks full on Committed+.
	float charge_front = clamp(directional_prog - (warp_n - 0.5) * 0.10, 0.0, 1.0);
	float charge_mask = (shape_mode == 4 && stage != 0) ? 1.0 : (1.0 - smoothstep(prog - 0.10, prog + 0.06, charge_front));
	float lead_plasma = (stage == 0)
		? exp(-pow((charge_front - prog) / 0.06, 2.0)) * step(0.02, prog) * (0.45 + 0.55 * plasma_mist)
		: 0.0;

	// Soft living perimeter cut; taper far tips on projectile cones/lanes into energy plumes.
	float edge_wisp = edge_t + (warp_n - 0.5) * 0.14 * smoothstep(0.42, 0.92, edge_t);
	float outer_fade = 1.0 - smoothstep(0.86, 1.02, edge_wisp);
	if (shape_mode == 2 || shape_mode == 3) {
		float tip_plume = 1.0 - smoothstep(0.74, 1.02, fwd + (warp_n - 0.5) * 0.22);
		outer_fade *= mix(0.35, 1.0, tip_plume);
	}
	float rim_suppress = (shape_mode == 2 || shape_mode == 3) ? (1.0 - smoothstep(0.78, 0.98, fwd)) * 0.65 : 1.0;
	float rim_band = smoothstep(0.66, 0.88, edge_wisp) * (1.0 - smoothstep(0.91, 1.02, edge_wisp)) * rim_suppress;
	float center_fade = (shape_mode == 1) ? smoothstep(0.02, 0.20, edge_t) : 1.0;

	float threat_boost = step(1.0, threat_level) * 0.22;
	float stage_pulse = (stage == 1) ? (0.90 + 0.10 * sin(TIME * 22.0)) : 1.0;
	float hdr_boost = (stage == 1) ? 1.15 : 1.02;

	float mist_energy = (0.14 + 0.62 * plasma_mist) * (0.28 + 0.72 * charge_mask) * center_fade;
	float vein_energy = (plasma_ridge * 0.88 + surge_crest * 0.45 * charge_mask + core_focus * (0.40 + 0.60 * plasma_ridge) + lead_plasma * 0.80)
		* (0.34 + 0.66 * charge_mask);
	float rim_energy = rim_band * (0.48 + 0.52 * plasma_ridge + 0.25 * plasma_mist + threat_boost);

	vec3 deep_col = color.rgb * (0.74 + 0.26 * plasma_mist);
	// Hot veins brighten the warning's color but keep its hue: only a little cream, so yellow and red still differ along
	// the moving ridges.
	vec3 hot_color = mix(color.rgb, vec3(1.0, 0.94, 0.78), 0.18);
	float hot_mix = clamp(pow(plasma_ridge, 1.35) * 0.52 + lead_plasma * 0.65 + rim_energy * 0.28 + surge_crest * 0.25, 0.0, 0.45);
	vec3 final_col = mix(deep_col, hot_color, hot_mix) * hdr_boost;

	float alpha_body = color.a * 0.56 * mist_energy;
	float alpha_hot = min(0.96, color.a * 1.45) * (vein_energy * 0.52 + rim_energy * 0.50);
	float final_alpha = clamp((alpha_body + alpha_hot) * stage_pulse * outer_fade, 0.0, 0.90);

	if (final_alpha <= 0.002) discard;
	ALBEDO = final_col;
	ALPHA = final_alpha;
}