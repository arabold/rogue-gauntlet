shader_type spatial;
// Smoke off a smoldering bed on one upright billboard: a thin ribbon that leaves the embers straight, then snakes
// from side to side ever wider as it climbs, parts, twists and thins out, over a faint haze at its foot. Every point of
// the ribbon is a parcel of smoke carried upward, and where it drifts depends on when it left the embers and on how far
// it has climbed: the bends travel up the ribbon and change shape on the way, instead of one pattern sliding past.
// No particles and no textures: one quad.
render_mode blend_mix, depth_draw_never, cull_disabled, shadows_disabled, specular_disabled;

#include "res://scenes/levels/fog_of_war.gdshaderinc"

uniform vec4 tint : source_color = vec4(0.75, 0.77, 0.8, 0.5);
/// How brightly the smoke shines in its own tint, so it reads in a dark room.
uniform float glow : hint_range(0.0, 4.0) = 0.2;
/// Column heights the smoke climbs each second.
uniform float rise : hint_range(0.0, 1.0) = 0.12;
/// Width of a ribbon at the foot, in quad widths; ribbons widen and thin out as they climb.
uniform float strand_width : hint_range(0.002, 0.2) = 0.02;
/// How far a ribbon swings to either side at the top, in quad widths.
uniform float sway : hint_range(0.0, 0.5) = 0.22;
/// Bends along the column: higher winds the ribbons tighter and swings them faster.
uniform float coil : hint_range(0.0, 8.0) = 2.6;
/// How much a parcel changes course while it climbs, in bends: higher makes the bends writhe as they rise.
uniform float turn : hint_range(0.0, 4.0) = 0.8;
/// Strength of the soft haze at the foot of the ribbons.
uniform float haze : hint_range(0.0, 1.0) = 0.25;
/// How much of this wisp shows, for one that fades in and out.
instance uniform float strength : hint_range(0.0, 1.0) = 1.0;

// Height between the two points a ribbon's slope is read from, in column heights.
const float STEP = 0.02;

varying vec3 world_position;
varying float phase;

void vertex() {
	// Upright billboard: it turns about the vertical to face the camera, so the column always stands.
	vec3 up = vec3(0.0, 1.0, 0.0);
	vec3 right = normalize(cross(up, INV_VIEW_MATRIX[2].xyz));
	vec3 facing = cross(right, up);
	mat4 upright = mat4(vec4(right * length(MODEL_MATRIX[0].xyz), 0.0), vec4(up * length(MODEL_MATRIX[1].xyz), 0.0),
		vec4(facing, 0.0), MODEL_MATRIX[3]);
	MODELVIEW_MATRIX = VIEW_MATRIX * upright;
	// Lit from above as much as from the camera's side: the dungeon's lights hang overhead.
	NORMAL = normalize(mat3(VIEW_MATRIX) * (up + facing));
	MODELVIEW_NORMAL_MATRIX = mat3(1.0);
	world_position = (upright * vec4(VERTEX, 1.0)).xyz;
	// Each wisp starts elsewhere in its waves, so neighbours never curl in step.
	phase = fract(dot(MODEL_MATRIX[3].xz, vec2(0.137, 0.291)));
}

// A parcel's sideways wander, from -1 to 1: three waves of unrelated lengths. Each rides up with the smoke that left
// the embers `left` ago and shifts as the parcel climbs, at its own pace, so the waves drift apart and the ribbon
// never bends the same way twice.
float wander(float left, float height, float lane) {
	vec3 waves = vec3(1.0, 1.73, 2.9) * coil * left + vec3(1.0, -0.8, 0.5) * turn * height + vec3(1.0, 2.3, 3.7) * lane;
	return dot(sin(waves * TAU), vec3(0.55, 0.3, 0.15));
}

// Where the ribbon (x) and the strand that forks off it (y) run at this height, in quad widths from the column's axis.
vec2 middles(float height, float lane) {
	float left = TIME * rise - height;
	float ribbon = wander(left, height, lane);
	float fork = wander(left, height, lane + 0.37);
	// Straight off the embers, then swinging wider the higher it gets, and parting partway up.
	float reach = sway * pow(height, 0.7) * smoothstep(0.03, 0.3, height);
	return reach * vec2(ribbon, mix(ribbon, fork, smoothstep(0.15, 0.6, height)));
}

// How much of a ribbon running through centre here, and through above a step higher, covers this point.
float cover(float across, float height, float centre, float above, float turning) {
	// A ribbon is as thick across its own run as it is wide, so a steep bend must not pinch it. The quad is about
	// half as wide as it is tall.
	float slope = (above - centre) / STEP * 0.5;
	// The ribbon is a sheet that turns as it rises: edge-on it is a thin bright line, face-on a wide faint band.
	float twist = 1.0 + 0.55 * sin(turning);
	float width = strand_width * mix(1.0, 3.5, height) * twist;
	float offset = (across - centre) / sqrt(1.0 + slope * slope);
	return exp(-offset * offset / (width * width)) / (sqrt(twist) * mix(1.0, 1.7, height));
}

void fragment() {
	// Clamped: at the quad's rim the interpolated height dips below zero, which the swing's power cannot take.
	float height = clamp(1.0 - UV.y, 0.0, 1.0);
	// A slow draft leans the whole column, bending it from the foot up.
	float lean = sin(TIME * 0.37 + phase * 6.283 - height * 1.6) * 0.3 * sway * height * height;
	float across = UV.x - 0.5 - lean;
	vec2 here = middles(height, phase);
	vec2 above = middles(height + STEP, phase);
	// Counted along the rising smoke, so each ribbon's turns ride up with it.
	float parcel = TIME * rise - height;
	float smoke = cover(across, height, here.x, above.x, parcel * 31.0 + phase * 23.0)
		+ 0.8 * cover(across, height, here.y, above.y, parcel * 27.0 + phase * 23.0 + 2.0);
	float fade = smoothstep(0.0, 0.06, height) * (1.0 - smoothstep(0.55, 1.0, height));
	float foot = 1.0 - height;
	float pool = exp(-across * across / 0.02) * haze * foot * foot * foot;
	// The ribbons never reach the quad's sides, so nothing ends in a straight cut.
	float sides = 1.0 - smoothstep(0.36, 0.5, abs(UV.x - 0.5));
	float coverage = strength * tint.a * fade * sides * (smoke + pool);
	if (coverage < 0.004) discard;
	ALBEDO = tint.rgb;
	EMISSION = tint.rgb * glow;
	ROUGHNESS = 1.0;
	ALPHA = min(coverage, 1.0) * (1.0 - fog_alpha(world_position.xz));
}
