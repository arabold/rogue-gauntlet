shader_type spatial;
render_mode cull_back;

// Opaque, Mobile-renderer-safe stylized crystal shader.
// Uses view-space flat facet normals, base-to-crown color gradients, Fresnel edge rims,
// specular glints, and optional animated shimmer/pulse (disabled for matte Earth).

uniform vec3 color_deep : source_color = vec3(0.18, 0.42, 0.70);
uniform vec3 color_mid : source_color = vec3(0.46, 0.73, 0.93);
uniform vec3 color_light : source_color = vec3(0.62, 0.85, 1.0);
uniform vec3 color_rim : source_color = vec3(0.88, 0.96, 1.0);

uniform float crystal_height = 0.72;
uniform float surface_roughness : hint_range(0.0, 1.0) = 0.14;
uniform float surface_metallic : hint_range(0.0, 1.0) = 0.08;
uniform float specular_strength : hint_range(0.0, 1.0) = 0.9;

uniform float rim_power : hint_range(0.5, 8.0) = 3.2;
uniform float rim_strength : hint_range(0.0, 2.0) = 0.70;
uniform float glint_strength : hint_range(0.0, 2.0) = 0.45;

uniform float emission_strength : hint_range(0.0, 3.0) = 0.55;
uniform float shimmer_strength : hint_range(0.0, 1.0) = 0.16;
uniform float shimmer_speed = 1.6;
uniform float shimmer_scale = 5.5;
uniform float pulse_speed = 2.0;
uniform float pulse_amount : hint_range(0.0, 0.5) = 0.10;

varying vec3 local_pos;

float hash3(vec3 p) {
	p = fract(p * 0.3183099 + 0.1);
	p *= 17.0;
	return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float noise3(vec3 p) {
	vec3 i = floor(p);
	vec3 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(
		mix(mix(hash3(i), hash3(i + vec3(1.0, 0.0, 0.0)), f.x),
			mix(hash3(i + vec3(0.0, 1.0, 0.0)), hash3(i + vec3(1.0, 1.0, 0.0)), f.x), f.y),
		mix(mix(hash3(i + vec3(0.0, 0.0, 1.0)), hash3(i + vec3(1.0, 0.0, 1.0)), f.x),
			mix(hash3(i + vec3(0.0, 1.0, 1.0)), hash3(i + vec3(1.0, 1.0, 1.0)), f.x), f.y),
		f.z
	);
}

void vertex() {
	local_pos = VERTEX;
}

void fragment() {
	vec3 facet = normalize(cross(dFdx(VERTEX), dFdy(VERTEX)));
	if (dot(facet, VIEW) < 0.0) {
		facet = -facet;
	}
	NORMAL = facet;

	vec3 view_key = normalize(mat3(VIEW_MATRIX) * normalize(vec3(0.58, 0.76, 0.42)));
	float facet_dot = clamp(dot(facet, view_key) * 0.5 + 0.5, 0.0, 1.0);
	float facet_shade = pow(facet_dot, 2.2);

	float h = clamp(local_pos.y / max(crystal_height, 0.001), 0.0, 1.0);
	float blend_t = clamp(h * 0.44 + facet_shade * 0.56, 0.0, 1.0);

	vec3 base_color = blend_t < 0.5
		? mix(color_deep, color_mid, blend_t * 2.0)
		: mix(color_mid, color_light, (blend_t - 0.5) * 2.0);

	float rim = pow(1.0 - abs(dot(facet, VIEW)), rim_power);
	float glint = pow(max(dot(reflect(-view_key, facet), VIEW), 0.0), 28.0);

	ALBEDO = mix(base_color, color_rim, clamp(rim * rim_strength * 0.35, 0.0, 0.6));
	ROUGHNESS = surface_roughness;
	METALLIC = surface_metallic;
	SPECULAR = specular_strength;

	if (emission_strength > 0.001) {
		float n = noise3(local_pos * shimmer_scale + vec3(0.0, -TIME * shimmer_speed, TIME * shimmer_speed * 0.4));
		float shimmer = 1.0 + (n - 0.5) * 2.0 * shimmer_strength;
		float pulse = 1.0 + sin(TIME * pulse_speed) * pulse_amount;
		vec3 glow_core = mix(base_color, color_rim, clamp(rim * rim_strength * 0.65 + h * 0.20, 0.0, 1.0));
		float shade_weight = 0.14 + facet_shade * 0.62 + rim * rim_strength * 0.72;
		EMISSION = (glow_core * shade_weight + color_light * glint * glint_strength) * emission_strength * pulse * shimmer;
	} else {
		EMISSION = vec3(0.0);
	}
}
