shader_type spatial;
// A body of smoke, marched through 3D noise so it billows as one mass instead of as separate puffs. It turns about its
// upright axis while it climbs, and thins out by tearing open. Draw it on two quads: one in front of the actor's axis
// and one behind it, so the actor stands inside the smoke without reading the depth buffer.
render_mode blend_mix, depth_draw_never, cull_disabled, shadows_disabled, specular_disabled, skip_vertex_transform;
#include "res://scenes/levels/fog_of_war.gdshaderinc"

uniform float envelope : hint_range(0.0, 1.0) = 1.0;
uniform float effect_time = 0.0;
uniform float phase = 0.0;
// The half this quad draws: in front of the axis, or behind it.
uniform bool front_half = true;
uniform sampler3D smoke_noise : filter_linear, repeat_enable;
uniform vec4 shade_color : source_color = vec4(0.14, 0.05, 0.06, 1.0);
uniform vec4 smoke_color : source_color = vec4(0.52, 0.24, 0.26, 1.0);
// Light from the heart of the smoke, for smoke that hides something burning.
uniform vec4 core_color : source_color = vec4(0.7, 0.03, 0.07, 1.0);
uniform float core_strength = 0.1;
// How much the smoke shows in the dark in its own color.
uniform float sheen = 0.1;
// Metres: the radius grows from x to y over `grow_time` seconds, the height likewise.
uniform vec2 radius = vec2(1.7, 3.1);
uniform vec2 height = vec2(3.0, 5.2);
uniform float grow_time = 1.6;
// How far the middle clears as the smoke grows, as a share of its radius.
uniform float hollow : hint_range(0.0, 1.0) = 0.0;
uniform float density = 4.5;
// Radians a second at the axis; the rim lags behind, which draws the smoke out into arms.
uniform float swirl = 2.4;
uniform float rise = 0.9;
const int STEPS = 9;

varying vec3 local_point;
varying vec3 local_eye;
varying vec3 local_axis_normal;
varying float grown;

void vertex() {
	float open = 1.0 - pow(1.0 - clamp(effect_time / grow_time, 0.0, 1.0), 2.5);
	grown = open;
	float r = mix(radius.x, radius.y, open), h = mix(height.x, height.y, open);
	float reach = length(vec2(r, h * 0.5)) * 1.05;
	float scale = length(MODEL_MATRIX[1].xyz);
	vec3 middle = (VIEW_MATRIX * (MODEL_MATRIX * vec4(0.0, h * 0.5, 0.0, 1.0))).xyz;
	if (front_half) middle += normalize(-middle) * reach * scale * 0.9;
	VERTEX = middle + vec3(VERTEX.xy * 2.0 * reach * scale, 0.0);
	mat4 to_local = inverse(MODEL_MATRIX) * INV_VIEW_MATRIX;
	local_point = (to_local * vec4(VERTEX, 1.0)).xyz;
	local_eye = (to_local * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	local_axis_normal = (to_local * vec4(0.0, 0.0, -1.0, 0.0)).xyz;
	// Light falls on it from above, whichever way the quad faces.
	NORMAL = normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz + vec3(0.0, 0.0, 0.6));
}

// Smoke at a point, 0 for clear air, and how much light its folds catch.
vec2 smoke_at(vec3 p, float r, float h, float gone) {
	vec3 inside = vec3(p.x / r, (p.y - h * 0.42) / (h * 0.58), p.z / r);
	float out_there = dot(inside, inside);
	if (out_there >= 1.0 || p.y < 0.0) return vec2(0.0);
	float around = length(p.xz);
	float turn = swirl * effect_time / (0.7 + around * 0.55) + p.y * 0.35;
	float c = cos(turn), s = sin(turn);
	// Smoke that spreads carries its billows along instead of sliding past them.
	vec3 q = vec3(c * p.x - s * p.z, p.y - rise * effect_time, s * p.x + c * p.z);
	q.xz *= mix(1.0, radius.x / r, 0.6);
	q += phase;
	float slow = texture(smoke_noise, q * 0.21).r;
	// The large billows push the small ones around, which curls their edges.
	vec3 curled = q + (slow - 0.5) * vec3(1.5, 1.1, -1.5);
	float fine = texture(smoke_noise, curled * 0.52).r;
	float wisp = texture(smoke_noise, curled * 1.35 + 0.37).r;
	float billow = slow * 0.42 + fine * 0.38 + wisp * 0.2;
	float body = 1.0 - out_there;
	if (hollow > 0.0) body *= smoothstep(hollow * grown * 0.9, hollow * grown * 0.9 + 0.3, around / r);
	float thick = smoothstep(0.0, 0.26, (billow - 0.5) * 1.7 + min(body * 1.1, 0.5) - 0.24 - gone * 0.7);
	return vec2(thick, smoothstep(0.28, 0.8, fine * 0.55 + wisp * 0.45));
}

void fragment() {
	if (envelope <= 0.004) discard;
	float r = mix(radius.x, radius.y, grown), h = mix(height.x, height.y, grown);
	vec3 dir = normalize(local_point - local_eye);
	vec3 squash = vec3(1.0 / r, 1.0 / (h * 0.58), 1.0 / r);
	vec3 o = (local_eye - vec3(0.0, h * 0.42, 0.0)) * squash, d = dir * squash;
	float a = dot(d, d), b = dot(o, d), root = b * b - a * (dot(o, o) - 1.0);
	if (root <= 0.0) discard;
	root = sqrt(root);
	float axis = dot(vec3(0.0, h * 0.5, 0.0) - local_eye, local_axis_normal) / dot(dir, local_axis_normal);
	float from = (-b - root) / a, to = (-b + root) / a;
	if (front_half) to = min(to, axis); else from = max(from, axis);
	// Below the floor there is nothing to march through.
	if (dir.y < 0.0) to = min(to, -local_eye.y / dir.y);
	if (to <= from) discard;
	float stride = (to - from) / float(STEPS);
	float at = from + stride * fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715))));
	float clear = 1.0;
	vec3 lit = vec3(0.0), glow = vec3(0.0);
	for (int i = 0; i < STEPS; i++) {
		vec3 p = local_eye + dir * at;
		vec2 folds = smoke_at(p, r, h, 1.0 - envelope);
		float smoke = folds.x;
		if (smoke > 0.0) {
			float taken = clear * (1.0 - exp(-smoke * density * stride * smoothstep(0.0, 0.3, envelope)));
			// The top and the outward folds catch the light; the thick inside stays dark.
			float light = folds.y * mix(0.45, 1.0, clamp(p.y / h * 1.5, 0.0, 1.0));
			lit += mix(shade_color.rgb, smoke_color.rgb, light) * taken;
			glow += core_color.rgb * exp(-dot(p.xz, p.xz) * 0.9) * (1.2 - folds.y) * taken;
			clear -= taken;
			if (clear < 0.03) break;
		}
		at += stride;
	}
	float alpha = 1.0 - clear;
	if (alpha <= 0.004) discard;
	ALBEDO = lit / alpha;
	EMISSION = (glow * core_strength * envelope + lit * sheen) / alpha;
	ROUGHNESS = 1.0;
	ALPHA = alpha * (1.0 - fog_alpha((MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xz));
}
