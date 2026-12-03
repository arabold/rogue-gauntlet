shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Low-poly flame tongues licking back from the core. Local +Z points away from the flight
// direction: back-hemisphere vertices stretch into a flickering, tapering tail and the alpha
// erodes into crisp tongues, while the front stays open so the core shows through.
uniform sampler2D color_ramp : source_color, filter_linear, repeat_disable;
uniform float brightness = 1.8;
uniform float stretch = 1.5;
uniform float taper = 0.6;
uniform float flicker_speed = 7.0;
uniform float erosion = 0.85;
uniform float effect_fade = 1.0;
varying vec3 unit_position;
varying float tail;

void vertex() {
	// Every vertex of the sphere mesh sits at its radius, so no radius uniform has to mirror the mesh.
	float radius = length(VERTEX);
	unit_position = VERTEX / radius;
	tail = clamp(unit_position.z, 0.0, 1.0);
	float flicker = toon_noise3(vec3(unit_position.xy * 1.8, TIME * flicker_speed - tail * 2.0));
	VERTEX.z += tail * tail * radius * stretch * (0.5 + flicker);
	VERTEX.xy *= 1.0 - tail * tail * taper;
}

void fragment() {
	if (effect_fade <= 0.005) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	vec3 p = unit_position;
	float n = toon_fbm3(p * 2.2 + vec3(0.0, 0.0, -TIME * 3.5));
	float back = smoothstep(0.0, 0.35, p.z + (n - 0.5) * 0.5);
	float body = n * back + 0.3 - tail * erosion;
	if (body <= 0.15) discard;
	float soft = mix(0.48, 0.32, effect_fade);
	ALPHA = smoothstep(0.0, soft, body - 0.15) * effect_fade;
	ALBEDO = toon_hdr(color_ramp, 0.82 - tail * 0.68 + (n - 0.5) * 0.55, brightness, 1.0);
}
