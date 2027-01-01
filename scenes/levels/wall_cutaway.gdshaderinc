// Walls between the camera and the hero sink to a jagged stub, so the hero and the ground behind the wall show.
// WallCutaway publishes how far each half-metre sample of the floor around the hero is cut as a small window texture.
#ifndef WALL_CUTAWAY_GDSHADERINC
#define WALL_CUTAWAY_GDSHADERINC
// Red: 0 standing, 1 cut to the stub; filtered, so a wall slopes between its cut and its standing part. Green: 1 inside a
// wall or a partition, doors left out.
global uniform sampler2D wall_cutaway : filter_linear, repeat_disable;
// World XZ origin of the window and one over its size in metres; a zero size while nothing is cut.
global uniform vec4 wall_cutaway_window;

const float WALL_CUTAWAY_STUB = 0.75;
// Just above the walls, where a cut starts. What rises above them, such as a gatekeeper's door, goes first.
const float WALL_CUTAWAY_TOP = 4.6;
const float WALL_CUTAWAY_TALL = 10.0;
// The first share of a cut, which takes the tall pieces down to the walls.
const float WALL_CUTAWAY_TALL_SHARE = 0.2;
// The stone inside a wall, shown where it is broken off.
const vec3 WALL_CUTAWAY_CORE = vec3(0.2, 0.19, 0.18);

float wall_cutaway_hash(vec2 p) {
	vec3 q = fract(vec3(p.xyx) * 0.1031);
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}

float wall_cutaway_noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(wall_cutaway_hash(i), wall_cutaway_hash(i + vec2(1.0, 0.0)), f.x),
		mix(wall_cutaway_hash(i + vec2(0.0, 1.0)), wall_cutaway_hash(i + vec2(1.0)), f.x), f.y);
}

// How far the walls are cut around a point of the floor plan.
float wall_cutaway_amount(vec2 world_xz) {
	if (wall_cutaway_window.z <= 0.0) return 0.0;
	vec2 uv = (world_xz - wall_cutaway_window.xy) * wall_cutaway_window.zw;
	if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) return 0.0;
	return textureLod(wall_cutaway, uv, 0.0).r;
}

// How solid a prop mounted on the wall is: it fades out in place, as one piece, while the wall behind it sinks.
float wall_cutaway_mount(vec2 world_xz) {
	return 1.0 - smoothstep(0.05, 0.6, wall_cutaway_amount(world_xz));
}

// Whether a mounted prop that is `solid` from 1 down to 0 leaves this pixel out. An even scatter of pixels stands in
// for blending, so the prop stays opaque: it needs no sorting, hides its own far side and keeps its shadow.
bool wall_cutaway_faded(vec2 pixel, float solid) {
	return solid <= fract(52.9829189 * fract(dot(floor(pixel), vec2(0.06711056, 0.00583715))));
}

// Metres a world position lies above the cut, negative below it and where nothing is cut.
float wall_cutaway_above(vec3 world) {
	float amount = wall_cutaway_amount(world.xz);
	if (amount <= 0.004) return -1.0;
	float jag = (wall_cutaway_noise(world.xz * 1.7) - 0.5) * 0.9 + (wall_cutaway_noise(world.xz * 6.0) - 0.5) * 0.3;
	float top = mix(WALL_CUTAWAY_TOP, WALL_CUTAWAY_STUB, amount) + (WALL_CUTAWAY_TALL - WALL_CUTAWAY_TOP) * max(1.0 - amount / WALL_CUTAWAY_TALL_SHARE, 0.0);
	return world.y - top - jag * smoothstep(0.0, 0.3, amount);
}

// Whether a view ray that meets the wall at `world`, `above` metres over the cut, comes down on the broken top: then the
// stone inside shows there. Otherwise it passes over the stub. The meshes are hollow, so this stands in for their core.
// It keeps the depth of the wall it replaces: writing the right one costs twice as much as the rest of the cutaway, and
// only unexplored fog shows the difference.
bool wall_cutaway_core(vec3 world, float above, vec3 view) {
	// Only a piece taller than the walls is cut this far down, and a ray that high clears the wall it stands in.
	if (above > WALL_CUTAWAY_TOP - WALL_CUTAWAY_STUB) return false;
	vec2 travel = view.xz / max(-view.y, 0.2);
	vec2 landing = world.xz + travel * above;
	vec2 uv = (landing - wall_cutaway_window.xy) * wall_cutaway_window.zw;
	if (any(lessThan(uv, vec2(0.0))) || any(greaterThanEqual(uv, vec2(1.0)))) return false;
	return texelFetch(wall_cutaway, ivec2(uv * vec2(textureSize(wall_cutaway, 0))), 0).g > 0.5;
}

// Finishes a wall fragment that was not discarded: the stone core on the broken top, and below it an edge that catches
// the light, so the stub's outline reads against the floor behind it. `up` is the view-space up direction.
void wall_cutaway_paint(float above, vec3 up, inout vec3 albedo, inout float roughness, inout float metallic,
		inout float specular, inout vec3 normal) {
	if (above > 0.0) {
		albedo = WALL_CUTAWAY_CORE;
		roughness = 0.95;
		metallic = 0.0;
		specular = 0.2;
		normal = up;
	} else {
		albedo = mix(albedo, WALL_CUTAWAY_CORE * 1.6, smoothstep(-0.09, -0.03, above));
	}
}
#endif
