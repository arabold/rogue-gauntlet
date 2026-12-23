shader_type spatial;
// Vapor coming off goo: a few flat layers stacked on its surface, each showing the same drifting wisps a moment later
// than the one below, so they read as fumes that rise, spread and thin out. The lowest layer lies on the goo itself.
// One additive MultiMesh per spill, whose instances are the layers, bottom first; no particles, no textures.
render_mode blend_add, depth_draw_never, unshaded, fog_disabled;

#include "res://scenes/levels/fog_of_war.gdshaderinc"

uniform vec3 tint : source_color = vec3(0.45, 0.95, 0.2);
/// Brightness of the vapor where it leaves the goo.
uniform float strength : hint_range(0.0, 2.0) = 0.2;
/// The MultiMesh's instance count.
uniform float layers = 10.0;
/// Wisps across the surface.
uniform float wisps : hint_range(0.5, 8.0) = 2.4;
/// Seconds a wisp takes from the goo to the top layer.
uniform float climb : hint_range(0.2, 10.0) = 1.8;
/// How far the wisps slide over the surface each second, which is what makes them curl on the way up.
uniform float drift : hint_range(0.0, 2.0) = 0.45;

varying vec3 world_position;
varying flat float height;
varying flat float phase;

void vertex() {
	height = float(INSTANCE_ID) / layers;
	world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	// Neighbouring barrels never steam in step.
	phase = fract(dot(NODE_POSITION_WORLD.xz, vec2(0.137, 0.291))) * 40.0;
}

float hash(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

float noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0)), u.x), u.y);
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	// What the surface gave off when this layer's vapor left it.
	float left = TIME - height * climb;
	vec2 q = p * wisps + phase;
	float density = noise(q + left * drift * vec2(1.0, 0.6)) * 0.6 + noise(q * 1.9 - left * drift * vec2(0.7, 1.5)) * 0.4;
	// Higher up only the thick of each wisp is left.
	density = smoothstep(0.32 + height * 0.18, 0.78, density);
	float disc = 1.0 - smoothstep(0.35, 1.0, length(p));
	float fade = pow(1.0 - height, 1.3);
	ALBEDO = tint * strength;
	ALPHA = density * disc * fade * (1.0 - fog_alpha(world_position.xz));
}
