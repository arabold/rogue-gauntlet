shader_type spatial;
// The gas of a rot cloud: a standing cloud of soft lobes that sway and breathe where they are, marched through 3D noise
// inside a box that covers them. It stops at whatever solid stands in it, so the hero wades through the gas. Unlit,
// because graveyards are dark and the gas is a hazard; its folds are shaded from above by their own thickness. It ends
// by tearing open and thinning out in place.
render_mode unshaded, blend_mix, depth_draw_never, cull_back, shadows_disabled, fog_disabled;
#include "res://scenes/levels/fog_of_war.gdshaderinc"

uniform sampler3D smoke_noise : filter_linear, repeat_enable;
uniform sampler2D depth_texture : hint_depth_texture, filter_nearest;
uniform vec3 shade_color : source_color = vec3(0.14, 0.16, 0.09);
uniform vec3 gas_color : source_color = vec3(0.49, 0.53, 0.34);
// Half the box, in metres before the node's scale. The lobes below reach the poison's radius of 2.2 m.
uniform vec3 half_box = vec3(2.4, 0.95, 2.4);
uniform float density = 1.35;
// How fast the lobes sway, in radians a second.
uniform float wobble = 0.9;
// 0 is the whole cloud, 1 is gone.
instance uniform float dissipated : hint_range(0.0, 1.0) = 0.0;
const int STEPS = 10;
const int LOBES = 7;

varying vec3 local_point;
varying float grown;
varying float phase;
varying float seen;

void vertex() {
	local_point = VERTEX;
	grown = length(MODEL_MATRIX[0].xyz);
	phase = fract(dot(NODE_POSITION_WORLD.xz, vec2(0.137, 0.291))) * 7.0;
	seen = 1.0 - fog_alpha(NODE_POSITION_WORLD.xz);
}

// How deep a point lies in the lobes, 0 outside them.
float body_at(vec3 p, vec4 lobes[LOBES]) {
	float body = 0.0;
	for (int i = 0; i < LOBES; i++) {
		vec3 off = p - lobes[i].xyz;
		float inside = max(1.0 - dot(off, off) / (lobes[i].w * lobes[i].w), 0.0);
		body += inside * inside;
	}
	return body;
}

void fragment() {
	if (seen <= 0.004 || dissipated >= 1.0) discard;
	mat4 to_local = inverse(MODEL_MATRIX) * INV_VIEW_MATRIX;
	bool flat_view = PROJECTION_MATRIX[3][3] > 0.5;
	vec3 dir = normalize((to_local * vec4(flat_view ? vec3(0.0, 0.0, -1.0) : VERTEX, 0.0)).xyz);
	// How far the view runs inside the box, up to the first solid thing.
	vec3 far_side = (sign(dir) * half_box - local_point) / (dir + vec3(equal(dir, vec3(0.0))) * 1e-5);
	float reach = min(far_side.x, min(far_side.y, far_side.z));
	vec4 solid = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, texture(depth_texture, SCREEN_UV).x, 1.0);
	reach = min(reach, dot((to_local * vec4(solid.xyz / solid.w, 1.0)).xyz - local_point, dir));
	if (reach <= 0.0) discard;

	// One lobe in the middle and a ring of lower ones around it, each swaying and breathing in its own time.
	float time = TIME * wobble;
	vec4 lobes[LOBES];
	lobes[0] = vec4(sin(time * 0.7 + phase) * 0.14, 0.62 + sin(time * 0.9 + phase) * 0.08, cos(time * 0.6 + phase) * 0.14, 1.3);
	for (int i = 1; i < LOBES; i++) {
		float own = float(i) * 2.4 + phase;
		float angle = float(i) * 1.0472 + sin(own) * 0.22 + sin(time * 0.5 + own) * 0.1;
		float out_there = 1.32 + sin(time * 0.8 + own * 1.7) * 0.1;
		lobes[i] = vec4(cos(angle) * out_there, 0.42 + 0.16 * sin(own * 3.1) + 0.09 * sin(time * 1.1 + own),
			sin(angle) * out_there, 0.94 + 0.1 * sin(time * 0.9 + own * 2.3));
	}

	float stride = reach / float(STEPS);
	float along = stride * fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715))));
	float clear = 1.0;
	vec3 lit = vec3(0.0);
	for (int i = 0; i < STEPS; i++, along += stride) {
		vec3 p = local_point + dir * along;
		p.y += half_box.y;
		float body = body_at(p, lobes);
		if (body <= 0.02) continue;
		vec3 q = p + phase - vec3(0.0, TIME * 0.09, 0.0);
		float slow = texture(smoke_noise, q * 0.19).r;
		// The large billows push the small ones around, which curls and tears their edges.
		vec3 curled = q + (slow - 0.5) * vec3(1.3, 1.0, -1.3);
		float fine = texture(smoke_noise, curled * 0.5).r;
		float wisp = texture(smoke_noise, curled * 1.25 + 0.37).r;
		float billow = (slow * 0.35 + fine * 0.42 + wisp * 0.23 - 0.5) * 2.0;
		float thick = min(body * 1.7, 0.8) + billow - dissipated * 1.3;
		// Billows wrapped in a thin haze, which softens their edges and fills the cloud out to where it harms.
		float gas = smoothstep(0.1, 0.65, thick) + smoothstep(-0.35, 0.3, thick) * smoothstep(0.0, 0.3, body) * 0.16;
		if (gas <= 0.0) continue;
		// Gas lying over a point keeps the light from it, so the tops of the billows shine and the folds go dark.
		float over = texture(smoke_noise, (curled + vec3(0.1, 0.34, 0.1)) * 0.5).r;
		float light = clamp(0.5 + (fine - over) * 3.6 + (p.y - 0.75) * 0.42 - body * 0.12, 0.0, 1.0);
		float taken = clear * (1.0 - exp(-gas * density * stride));
		lit += mix(shade_color, gas_color, light) * taken;
		clear -= taken;
		if (clear < 0.04) break;
	}
	float alpha = 1.0 - clear;
	if (alpha <= 0.004) discard;
	ALBEDO = lit / alpha;
	ALPHA = alpha * 0.92 * seen * smoothstep(0.05, 0.6, grown) * (1.0 - dissipated * dissipated);
}
