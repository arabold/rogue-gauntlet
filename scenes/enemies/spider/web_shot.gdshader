shader_type spatial;
render_mode cull_disabled, shadows_disabled, skip_vertex_transform;
#include "res://scenes/effects/world/webbed/silk_thread.gdshaderinc"

// The spider's silk in flight: a cone of threads whose tip stays at her spinneret while its open end races ahead. Once it
// strikes, it lets go of her, billows over what it caught like a cast net and settles into the net on the floor, thread by
// thread. The baked cone runs from its tip at z 0 to its front at z 1, the projectile's pivot faces +Z and sits at the
// front, and CUSTOM0 holds each point's place in the net.
instance uniform float travel = 0.0;
// Where the net settles, in the world: its middle, the surface's normal, and its size (0 while it flies).
instance uniform vec3 landing = vec3(0.0);
instance uniform vec3 landing_normal = vec3(0.0, 1.0, 0.0);
instance uniform float landing_size = 0.0;
// 1 when it settles around a body, 0 when it lies flat on a surface.
instance uniform float on_body = 0.0;
uniform float radius = 1.3;
// Metres flown until the cone is fully open, and the longest line she can pay out.
uniform float open_distance = 4.5;
uniform float line_length = 7.5;
// Seconds after the strike at which the line lets go of her, and at which it starts to dissolve; a webbed hero's own net
// has taken its place by then.
uniform float release = 0.06;
uniform float dissolve = 0.52;
// The impact's share and length in seconds; 0 while it flies.
uniform float progress = 0.0;
uniform float duration = 1.0;
varying float silk_filler;

vec3 cone(vec3 p) {
	float open = mix(0.16, 1.0, smoothstep(0.0, open_distance, travel));
	float struck = smoothstep(0.0, 0.1, progress * duration);
	vec2 across = p.xy * radius * open * vec2(1.0, 0.7);
	// The front runs on over the body it struck.
	float along = (p.z - 1.0) * min(travel, line_length) + 0.9 * struck * p.z * p.z * on_body;
	float free = p.z * (1.0 - 0.8 * struck);
	across.x += sin(travel * 2.4 + p.z * 6.0 + p.y * 3.0) * 0.07 * free;
	across.y += cos(travel * 2.9 + p.z * 5.0 + p.x * 4.0) * 0.06 * free;
	return vec3(across, along);
}

// A point's place in the settled net; on a wall it lies flatter.
vec3 settled(vec3 rest) {
	vec3 right = abs(landing_normal.y) > 0.9 ? vec3(1.0, 0.0, 0.0) : normalize(cross(vec3(0.0, 1.0, 0.0), landing_normal));
	return landing + landing_size * (right * rest.x + landing_normal * rest.y * mix(0.3, 1.0, on_body) + cross(right, landing_normal) * rest.z);
}

vec3 web(vec3 p, vec3 rest, mat4 model) {
	// Roll the cone so that each thread flies on the side where it will land, whichever way she shoots.
	float roll = atan(model[2].x, model[2].z);
	p.xy = mat2(vec2(cos(roll), sin(roll)), vec2(-sin(roll), cos(roll))) * p.xy;
	vec3 flying = (model * vec4(cone(p), 1.0)).xyz;
	if (landing_size <= 0.0) return flying;
	// The front comes down first, and the end she let go of last.
	float down = clamp((progress * duration - release) / (SILK_LANDING - release) * 1.35 - 0.35 * (1.0 - p.z), 0.0, 1.0);
	down = down * down * (3.0 - 2.0 * down);
	vec3 there = settled(rest);
	// On its way it is thrown open over the body.
	vec3 over = there + landing_normal * landing_size * mix(3.0, 1.9, p.z);
	return mix(mix(flying, over, down), mix(over, there, down), down);
}

void vertex() {
	vec3 rest = CUSTOM0.xyz;
	silk_filler = CUSTOM1.w;
	// The flight's own threads have no place in the net; they gather above the body and are gone before it settles.
	if (silk_filler > 0.5) rest = vec3(VERTEX.x, 0.9 - 0.6 * VERTEX.z, VERTEX.y) * 0.8;
	silk_rest = silk_filler > 0.5 ? vec4(VERTEX.xy * radius, VERTEX.z * min(travel, line_length), 0.5) : silk_net_rest(rest);
	vec3 at = web(VERTEX, rest, MODEL_MATRIX);
	vec3 ahead = web(VERTEX + NORMAL * 0.01, rest + CUSTOM1.xyz * 0.015, MODEL_MATRIX);
	vec3 center = (VIEW_MATRIX * vec4(at, 1.0)).xyz;
	silk_across = silk_facing(center, (VIEW_MATRIX * vec4(ahead, 1.0)).xyz);
	silk_point = UV2.y > 0.5 ? vec3(NORMAL.xy, 1.0) : vec3(UV.x, 0.0, 0.0);
	VERTEX = center + silk_offset(silk_across, NORMAL, UV, UV2.y) * smoothstep(0.0, 1.2, travel);
	float on_floor = on_body * smoothstep(release, SILK_LANDING, progress * duration) * (1.0 - smoothstep(0.05, 0.3, at.y - landing.y));
	POSITION = silk_on_floor(PROJECTION_MATRIX, VERTEX, on_floor);
	NORMAL = vec3(0.0, 0.0, 1.0);
}

void fragment() {
	vec2 leaving = silk_filler > 0.5 ? vec2(release, SILK_LANDING * 0.85) : vec2(dissolve, duration);
	if (!silk_remains(silk_point, silk_rest, clamp((progress * duration - leaving.x) / (leaving.y - leaving.x), 0.0, 1.0))) discard;
	float height = silk_round(silk_point);
	NORMAL = silk_normal(silk_across, silk_point, height);
	ALBEDO = silk_color(silk_point, height);
	EMISSION = ALBEDO * sheen;
	ROUGHNESS = mix(0.45, 0.12, silk_point.z);
	SPECULAR = 0.5;
}
