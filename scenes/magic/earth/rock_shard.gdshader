shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_always, cull_back, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Matte stone shard: crisp toon facets in umber and sandstone, dark strata cracks, pale grazing rims and a lighter
// tip, drawn like the ice crystals' facets but opaque and unlit by any glow of its own.
uniform sampler2D noise_texture : repeat_enable, filter_linear;
uniform float effect_fade = 1.0;
uniform float brightness = 1.0;
uniform float rim_power = 3.0;

varying vec3 local_pos;

void vertex() {
	local_pos = VERTEX;
}

void fragment() {
	if (effect_fade <= 0.005) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	vec3 facet = normalize(cross(dFdx(VERTEX), dFdy(VERTEX)));
	if (dot(facet, VIEW) < 0.0) facet = -facet;
	NORMAL = facet;

	vec3 view_key = normalize(mat3(VIEW_MATRIX) * normalize(vec3(0.55, 0.72, 0.42)));
	float shade = clamp(dot(facet, view_key) * 0.5 + 0.5, 0.0, 1.0);
	float band = shade < 0.42 ? 0.0 : (shade < 0.72 ? 0.5 : 1.0);
	float rim = pow(1.0 - abs(dot(facet, VIEW)), rim_power);
	float tip = smoothstep(0.55, 1.0, UV.y);

	float n = texture(noise_texture, vec2(UV.x * 2.4 + local_pos.x * 1.8, UV.y * 1.6 - local_pos.z * 1.2)).r;
	float strata = pow(1.0 - abs(n * 2.0 - 1.0), 7.0);

	vec3 umber = vec3(0.17, 0.11, 0.07);
	vec3 earth = vec3(0.32, 0.23, 0.14);
	vec3 sandstone = vec3(0.48, 0.36, 0.22);
	vec3 bone = vec3(0.7, 0.57, 0.37);

	vec3 body = band < 0.25 ? umber : (band < 0.75 ? earth : sandstone);
	body = mix(body, umber, strata * 0.7);
	body = mix(body, sandstone, tip * 0.35);
	ALBEDO = toon_srgb_to_linear(mix(body, bone, clamp(rim * 0.3 + tip * band * 0.15, 0.0, 1.0))) * brightness;
	ALPHA = effect_fade;
}
