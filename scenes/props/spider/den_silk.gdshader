shader_type spatial;
render_mode cull_disabled, shadows_disabled, skip_vertex_transform;
#include "res://scenes/effects/world/webbed/silk_thread.gdshaderinc"
#include "res://scenes/levels/wall_cutaway.gdshaderinc"

// The spider den's standing silk: the giant spider's threads at rest, stirred by the dungeon's draft. Silk is a glossy
// fibre: a light draws a bright streak across every thread that runs square to it, so a web glistens along an arc that
// wanders as the threads move and the camera passes, and stays dim elsewhere. Threads wound around a body take light and
// shade from the way the body faces.
// Lines that run up to the unseen ceiling thin out to nothing above the walls, and a hanging piece's silk dissolves with
// `opacity` when it would cover the hero (HangingPropComponent), so it never needs blending.
uniform float fade_start = 5.6;
uniform float fade_end = 8.4;
// How far the web gives in a full gust, in metres.
uniform float sway = 0.16;
// How bright the streak and its broken glints are, and how narrow.
uniform float glisten = 6.5;
// How much light the thread itself scatters.
uniform float scatter = 0.72;
uniform float streak = 42.0;
instance uniform float opacity : hint_range(0.0, 1.0) = 1.0;
// Hangs on a wall, so it fades out with a wall that is cut down.
instance uniform bool wall_mounted = false;
// Airflow's wind along world X and Z, then its clock.
global uniform vec3 draft;

// Metres that a full COLOR.g stands for (`build_den_silk.gd`).
const float LOOSE = 0.15;

varying vec3 silk_along;
varying vec3 silk_out;
varying float silk_tone;
varying flat float mount_solid;
// The same for every light, so worked out once in `fragment()`.
varying vec3 silk_line;
varying float silk_ridge;
varying float silk_uneven;

// Where the draft carries a point of the resting web, in model space.
vec3 stirred(vec3 at, vec3 world, vec3 along, vec4 carry, mat3 to_model) {
	float wind = length(draft.xy);
	float wave = draft.z * 1.9 - dot(world, vec3(1.1, 0.7, 0.9));
	vec3 give = to_model * vec3(draft.x, 0.0, draft.y) * (0.65 + 0.35 * sin(wave));
	give += vec3(sin(wave * 1.7), 0.6 * sin(wave * 1.3 + 2.0), cos(wave * 1.5)) * 0.22 * wind;
	give *= carry.r * sway;
	// Slack threads shiver each in their own time.
	float own = carry.b * TAU;
	vec3 aside = cross(along, normalize(vec3(sin(own), 0.6, cos(own))));
	give += aside * carry.g * LOOSE * wind * (sin(draft.z * (3.1 + 2.0 * carry.b) + own) + 0.4 * sin(draft.z * 7.3 + own * 3.0));
	vec3 moved = at + give;
	// Never through the wall behind it.
	if (wall_mounted) moved.z = max(moved.z, min(at.z, 0.04));
	return moved;
}

void vertex() {
	silk_rest = vec4(VERTEX, 0.5);
	bool bead = UV2.y > 0.5;
	// A droplet's corner is stored as a unit vector; its square reaches further, so the round drop keeps its size.
	vec3 corner = NORMAL * 1.41421356;
	vec3 along = bead ? vec3(0.0, 1.0, 0.0) : NORMAL;
	vec3 world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec3 at = stirred(VERTEX, world, along, COLOR, transpose(mat3(MODEL_MATRIX)));
	mount_solid = wall_mounted ? wall_cutaway_mount(MODEL_MATRIX[3].xz) : 1.0;
	vec3 center = (MODELVIEW_MATRIX * vec4(at, 1.0)).xyz;
	vec3 ahead = (MODELVIEW_MATRIX * vec4(at + along * 0.02, 1.0)).xyz;
	silk_across = silk_facing(center, ahead);
	silk_along = normalize(ahead - center);
	silk_out = mat3(MODELVIEW_MATRIX) * CUSTOM0.xyz;
	silk_tone = COLOR.a;
	silk_point = bead ? vec3(corner.xy, 1.0) : vec3(UV.x, 0.0, 0.0);
	// Never thinner than a pixel, where threads would break into dots; a thread widened for it is dimmer instead.
	float pixel = 0.6 * -center.z / (PROJECTION_MATRIX[1][1] * 0.5 * VIEWPORT_SIZE.y);
	vec2 size = vec2(UV.x, max(UV.y, pixel));
	silk_tone *= sqrt(UV.y / size.y);
	VERTEX = center + silk_offset(silk_across, corner, size, UV2.y) * (1.0 - smoothstep(fade_start, fade_end, world.y));
	POSITION = silk_on_floor(PROJECTION_MATRIX, VERTEX, 1.0 - smoothstep(0.05, 0.3, world.y));
	NORMAL = vec3(0.0, 0.0, 1.0);
	// Nothing of it shows, so nothing of it is drawn.
	if (mount_solid <= 0.0) POSITION = vec4(0.0);
}

void fragment() {
	if (wall_cutaway_faded(FRAGCOORD.xy, mount_solid) || !silk_remains(silk_point, silk_rest, 1.0 - opacity)) discard;
	float height = silk_round(silk_point);
	NORMAL = silk_normal(silk_across, silk_point, height);
	ALBEDO = silk_color(silk_point, height) * mix(0.7, 1.0, silk_tone);
	EMISSION = ALBEDO * sheen;
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
	silk_line = normalize(silk_along);
	silk_ridge = height * silk_tone;
	// The thread's surface is uneven, which breaks the streak into glints. Two waves out of step cost far less than noise.
	silk_uneven = sin(dot(silk_rest.xyz, vec3(53.0, 47.0, 31.0))) * sin(dot(silk_rest.xyz, vec3(-29.0, 37.0, 59.0))) * 0.13;
}

void light() {
	float lit = ATTENUATION;
	// How squarely the body under a wound thread faces the light; a free thread is lit from all around.
	float laid = min(length(silk_out), 1.0);
	float facing = mix(1.0, smoothstep(-0.25, 0.9, dot(silk_out, LIGHT)), laid);
	float along = dot(silk_line, LIGHT);
	float square = sqrt(max(0.0, 1.0 - along * along));
	// Light passes through silk, so a thread never turns black, not even one that points at the light.
	float body = mix(0.6, 1.0, square) * mix(0.55, 1.0, clamp(dot(NORMAL, LIGHT), 0.0, 1.0));
	body = mix(body, 1.0, laid);
	DIFFUSE_LIGHT += LIGHT_COLOR * lit * facing * body * scatter / PI;
	vec3 halfway = normalize(LIGHT + VIEW);
	float tilt = dot(silk_line, halfway) + silk_uneven;
	float glint = silk_point.z > 0.5 ? pow(max(0.0, dot(NORMAL, halfway)), 60.0) * 3.0 : pow(max(0.0, 1.0 - tilt * tilt), streak) * silk_ridge;
	SPECULAR_LIGHT += LIGHT_COLOR * lit * facing * glint * glisten / PI;
}
