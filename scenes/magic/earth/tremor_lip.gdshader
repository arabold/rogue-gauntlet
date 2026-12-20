shader_type spatial;
render_mode cull_disabled, depth_draw_opaque;
#include "res://scenes/magic/area_visibility.gdshaderinc"

// Tremor's wave front: a ring of heaved stone that rolls outward. The mesh is a flat annulus whose UV.x runs across the
// band (-1 inner edge, 1 outer edge) and UV.y around it; the vertex stage lays it out at the front and lifts it into a
// broken ridge of tilted slabs, each its own height, and drawing it faceted keeps every slab face flat.
uniform float front_radius = 1.0;
uniform float lip_width = 0.8;
uniform float lip_height = 0.32;
// 0 lies flat in the floor, 1 is the full heave; the wave lifts it as it starts and lets it settle once it stops.
uniform float heave : hint_range(0.0, 1.0) = 1.0;
uniform float slabs = 64.0;
uniform vec4 stone_color : source_color = vec4(0.46, 0.4, 0.33, 1.0);
uniform vec4 dark_stone_color : source_color = vec4(0.24, 0.2, 0.16, 1.0);

float lip_hash(float n) { return fract(sin(n * 91.37) * 43758.5453); }

varying float slab_shade;
varying float across;

void vertex() {
	float angle = UV.y * TAU;
	float slab = floor(fract(UV.y) * slabs);
	float rise = lip_hash(slab);
	// The front edge stands taller than the back, so each slab tips forward like a flagstone levered up from behind.
	float profile = clamp(1.0 - UV.x * UV.x, 0.0, 1.0);
	float tilt = 1.0 + (lip_hash(slab + 17.0) * 0.8 - 0.1) * UV.x;
	float height = lip_height * heave * profile * tilt * (0.24 + 1.05 * rise);
	// Keep the stone behind the chalk edge, narrowing the band at the start of the slam.
	float width = min(lip_width, front_radius * 0.55);
	float radius = front_radius + (UV.x - 0.87) * width * 0.5 + (lip_hash(slab + 5.0) - 0.5) * 0.29 * heave;
	VERTEX = vec3(cos(angle) * radius, height + 0.03, sin(angle) * radius);
	slab_shade = lip_hash(slab + 31.0);
	across = UV.x;
}

void fragment() {
	if (heave <= 0.01 || area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	vec3 facet = normalize(cross(dFdx(VERTEX), dFdy(VERTEX)));
	NORMAL = dot(facet, VERTEX) > 0.0 ? -facet : facet;
	// Broken tops catch the light; the torn underside facing back toward the cast stays dark.
	vec3 color = mix(dark_stone_color.rgb, stone_color.rgb, 0.35 + 0.65 * slab_shade);
	ALBEDO = color * mix(0.7, 1.0, smoothstep(-0.6, 0.6, across));
	// Far from any light the dungeon would swallow the ridge; a little of its own colour keeps its shape readable.
	EMISSION = ALBEDO * 0.52;
	ROUGHNESS = 0.9;
}
