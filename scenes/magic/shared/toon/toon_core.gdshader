shader_type spatial;
render_mode unshaded, blend_mix, cull_back, depth_draw_never, shadows_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Luminous faceted energy core: flat facet normals and object-space noise shape the radiance
// through the colour ramp, then evaporate smoothly into light rather than pixel-popping away.
uniform sampler2D color_ramp : source_color, filter_linear, repeat_disable;
uniform float brightness = 2.6;
uniform float noise_scale = 2.6;
uniform float flow_speed = 2.2;
uniform float pulse = 0.035;
// Shifts the whole core up or down the ramp.
uniform float heat_bias = 0.0;
uniform float effect_fade = 1.0;
varying vec3 object_position;

void vertex() {
	object_position = VERTEX;
	VERTEX += NORMAL * sin(TIME * 9.0 + VERTEX.y * 7.0) * pulse;
}

void fragment() {
	if (effect_fade <= 0.005) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	vec3 facet = normalize(cross(dFdx(VERTEX), dFdy(VERTEX)));
	float facing = abs(dot(facet, VIEW));
	float n = toon_fbm3(object_position * noise_scale + vec3(0.0, -TIME * flow_speed, TIME * 0.7));
	ALBEDO = toon_hdr(color_ramp, 0.2 + heat_bias + facing * 0.55 + (n - 0.5) * 0.65, brightness * mix(0.65, 1.0, effect_fade), 1.0);
	ALPHA = smoothstep(0.0, 0.35, effect_fade);
}
