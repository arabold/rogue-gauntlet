// What the bite and pincer marks share: a quad turned to the camera, near-white colors, and a fade like the melee swoosh's.

uniform vec3 primary_color : source_color = vec3(0.97, 0.99, 1.0);
uniform vec3 secondary_color : source_color = vec3(0.8, 0.93, 1.0);
uniform float emission = 1.5;
/// Metres the quad moves toward the camera, out of the struck body.
uniform float lift = 1.3;
/// The effect's progress over its whole time.
uniform float snap_factor : hint_range(0.0, 1.0, 0.01) = 0.0;

// Share of the effect's time at which the mark is shut; its trails catch up and fade until the end.
const float SHUT = 0.35;

// A contact mark's quad turned to the camera, since a mark seen from the game's height would otherwise foreshorten to
// a line. It keeps one of its own axes as up on screen, and moves toward the camera, out of the struck body.
vec4 facing_quad(mat4 modelview, vec3 vertex, vec3 up_axis) {
	vec3 up = (modelview * vec4(up_axis, 0.0)).xyz;
	vec2 axis = length(up.xy) > 0.001 ? normalize(up.xy) : vec2(0.0, 1.0);
	vec3 center = (modelview * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	center += normalize(-center) * lift;
	vec2 corner = vertex.x * vec2(axis.y, -axis.x) + vertex.y * axis;
	return vec4(center + vec3(corner * length(up), 0.0), 1.0);
}

// How far the mark has closed, from 0 to 1: it speeds up into the snap.
float closing() {
	float shut = clamp(snap_factor / SHUT, 0.0, 1.0);
	return shut * shut;
}

vec3 mark_color(float mark) {
	return mix(secondary_color, primary_color, smoothstep(0.35, 0.9, mark)) * emission;
}

float mark_alpha(float mark) {
	return mark * (1.0 - smoothstep(0.4, 0.95, snap_factor));
}
