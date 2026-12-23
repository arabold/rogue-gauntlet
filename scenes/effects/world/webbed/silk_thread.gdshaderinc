// Threads of spider silk as real strands: `asset-studio/godot/build_spider_web.gd` bakes each one as a strip of point
// pairs along its centre line, which these turn to the camera and shade round. A web's own shader bends the centre line
// first, so a stretching web keeps its threads' thickness.
#ifndef SILK_THREAD_GDSHADERINC
#define SILK_THREAD_GDSHADERINC
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Seconds after the strike at which the flying web has settled into the net and the net on the floor takes its place.
const float SILK_LANDING = 0.46;

uniform vec3 silk : source_color = vec3(0.9, 0.89, 0.79);
uniform vec3 droplet : source_color = vec3(0.8, 0.88, 0.95);
// Silk catches what little light a dungeon has, so it never sinks into the dark.
uniform float sheen = 0.2;
// What vertex() hands to fragment(): where across the strand, or on a droplet, a point is, and whether it is a droplet.
varying vec3 silk_point;
varying vec3 silk_across;
// Where the point sits in the resting web, in metres, and how long it holds out as the web dissolves, from 0 to 1.
varying vec4 silk_rest;

// silk_rest for a point of the net: the body end gives first, the feet on the floor last.
vec4 silk_net_rest(vec3 at) { return vec4(at, clamp(length(at.xz) / 1.45, 0.0, 1.0)); }

// The direction across a thread that faces the camera, from its centre and a point a little further along in view space.
vec3 silk_facing(vec3 at, vec3 ahead) {
	vec3 across = cross(ahead - at, vec3(0.0, 0.0, 1.0));
	return length(across) > 0.000001 ? normalize(across) : vec3(1.0, 0.0, 0.0);
}

// How far a vertex lies from the centre of its strand or droplet, in view space.
vec3 silk_offset(vec3 across, vec3 corner, vec2 uv, float droplet_share) {
	return (droplet_share > 0.5 ? vec3(corner.xy, 0.0) : across * uv.x) * uv.y;
}

// The height of the rounded surface above the middle, 0 at its edge, and its normal in view space.
float silk_round(vec3 point) { return sqrt(max(0.0, 1.0 - dot(point.xy, point.xy))); }
vec3 silk_normal(vec3 across, vec3 point, float height) {
	return normalize((point.z > 0.5 ? vec3(point.xy, 0.0) : across * point.x) + vec3(0.0, 0.0, height + 0.15));
}

// Silk is dense in the middle of a strand and darkens toward its edges, which rounds it even in flat light.
vec3 silk_color(vec3 point, float height) {
	return mix(silk, droplet, point.z) * mix(0.45, 1.0, height);
}

// Clip position that keeps silk lying on the floor in front of stones that rise above the floor's plane.
vec4 silk_on_floor(mat4 projection, vec3 view, float share) {
	vec4 clip = projection * vec4(view, 1.0);
	vec4 nearer = projection * vec4(view + vec3(0.0, 0.0, GROUND_OVERLAY_RELIEF * share), 1.0);
	clip.z = nearer.z / nearer.w * clip.w;
	return clip;
}

// Whether a point is still silk once `gone` of the web has dissolved: threads thin and part in many places at once, and
// the pieces between shorten to nothing, while the web keeps its shape.
bool silk_remains(vec3 point, vec4 rest, float gone) {
	float reach = dot(point.xy, point.xy);
	if (gone <= 0.0) return reach <= 1.0;
	// The noise gathers around its middle; spread, the web goes piece by piece instead of all at once.
	float grain = smoothstep(0.18, 0.82, toon_noise3(rest.xyz * 7.0) * 0.7 + toon_noise3(rest.xyz * 23.0) * 0.3);
	float holds = mix(grain, rest.w, 0.45);
	float left = smoothstep(0.0, 0.18, holds - mix(-0.18, 0.95, gone));
	return left > 0.0 && reach <= left * left;
}
#endif
