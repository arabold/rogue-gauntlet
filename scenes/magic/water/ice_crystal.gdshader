shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_always, cull_back, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Translucent glacial quartz crystal matching Ref 3: deep midnight arctic-blue glass shadow facets,
// luminous turquoise heart concentrated at the cluster base, internal frost fracture veins, and
// razor-sharp icy-white grazing facet rims.
uniform sampler2D color_ramp : source_color, filter_linear, repeat_disable;
uniform sampler2D noise_texture : repeat_enable, filter_linear;
uniform float effect_fade = 1.0;
uniform float brightness = 1.05;
uniform float rim_power = 3.0;

varying float local_height;
varying vec3 local_pos;

void vertex() {
	local_height = VERTEX.y;
	local_pos = VERTEX;
}

void fragment() {
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	vec3 facet = normalize(cross(dFdx(VERTEX), dFdy(VERTEX)));
	if (dot(facet, VIEW) < 0.0) facet = -facet;
	NORMAL = facet;

	vec3 view_key = normalize(mat3(VIEW_MATRIX) * normalize(vec3(0.55, 0.72, 0.42)));
	float facet_shade = pow(clamp(dot(facet, view_key) * 0.5 + 0.5, 0.0, 1.0), 1.65);
	float rim = pow(1.0 - abs(dot(facet, VIEW)), rim_power);
	float tip = smoothstep(0.68, 1.0, local_height);
	float base_glow = exp(-pow(local_height / 0.26, 2.0));
	float glint = pow(max(dot(reflect(-view_key, facet), VIEW), 0.0), 32.0);

	float n1 = texture(noise_texture, vec2(UV.x * 2.2 + local_pos.x * 1.6, local_height * 1.4)).r;
	float n2 = texture(noise_texture, vec2(UV.x * 5.2 - local_pos.z * 2.0, local_height * 3.1)).r;
	float crack_a = pow(1.0 - abs(n1 * 2.0 - 1.0), 5.0);
	float crack_b = pow(1.0 - abs(n2 * 2.0 - 1.0), 6.0) * 0.65;
	float veins = pow(clamp(crack_a + crack_b, 0.0, 1.0), 1.3);

	vec3 arctic_core = vec3(0.02, 0.10, 0.30);
	vec3 glacial_steel = vec3(0.09, 0.38, 0.72);
	vec3 base_turquoise = vec3(0.18, 0.86, 1.0);
	vec3 frosted_white = vec3(0.92, 0.98, 1.0);

	vec3 body = mix(arctic_core, glacial_steel, clamp(facet_shade * 0.78 + veins * 0.22, 0.0, 1.0));
	body = mix(body, base_turquoise, base_glow * 0.78);
	vec3 surface_color = mix(body, frosted_white, clamp(rim * 0.85 + veins * 0.62 + tip * 0.42 + glint * 0.55, 0.0, 1.0));

	ALBEDO = surface_color * mix(1.0, 1.35, clamp(base_glow * 0.8 + rim * 0.5 + glint, 0.0, 1.0)) * brightness;
	ALPHA = clamp((0.76 + rim * 0.22 + veins * 0.18 + tip * 0.12) * effect_fade, 0.0, 0.97);
}
