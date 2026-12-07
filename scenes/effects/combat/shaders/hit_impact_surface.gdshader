shader_type spatial;
// Directional kinetic shockwave hit flash preserving original textures, normals and wall clipping.
render_mode depth_draw_opaque, cull_disabled;

#define SOURCE_TEXTURE_HINTS source_color, hint_default_white, filter_linear_mipmap, repeat_enable
#include "res://scenes/effects/world/shaders/source_surface.gdshaderinc"

uniform bool source_vertex_color = false;
uniform bool source_mipmaps = true;
uniform bool source_repeat = true;
uniform vec4 source_emission : source_color = vec4(0.0, 0.0, 0.0, 1.0);
uniform float source_emission_energy = 0.0;
uniform sampler2D source_emission_texture : source_color, hint_default_black, filter_linear_mipmap, repeat_enable;
uniform bool source_emission_multiply = false;

uniform vec4 hit_flash_color : source_color = vec4(1.0, 0.72, 0.28, 1.0);
uniform float hit_flash_amount : hint_range(0.0, 1.0) = 0.0;
uniform float hit_progress : hint_range(0.0, 1.0) = 0.0;
uniform vec3 hit_direction = vec3(0.0, 0.0, 1.0);

varying vec3 v_world_pos;
varying vec3 v_world_normal;

vec4 hit_sample(sampler2D tex, vec2 uv) {
	if (!source_repeat) {
		vec2 half_texel = 0.5 / vec2(textureSize(tex, 0));
		uv = clamp(uv, half_texel, 1.0 - half_texel);
	}
	return source_mipmaps ? texture(tex, uv) : textureLod(tex, uv, 0.0);
}

void vertex() {
	UV = source_uv(UV);
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	if (source_is_hidden(FRONT_FACING, VERTEX, INV_VIEW_MATRIX)) discard;
	vec4 albedo = hit_sample(source_texture, UV) * base_color;
	if (source_vertex_color) albedo *= COLOR;
	if (source_is_cutout(albedo.a)) discard;

	float rim = pow(1.0 - abs(dot(normalize(NORMAL), normalize(VIEW))), 2.1);
	vec3 dir = length(hit_direction) > 0.01 ? normalize(hit_direction) : vec3(0.0, 0.0, 1.0);
	float strike_side = clamp(dot(normalize(v_world_normal), -dir) * 0.5 + 0.5, 0.0, 1.0);
	float wave_coord = clamp(dot(normalize(v_world_normal), dir) * 0.5 + 0.5, 0.0, 1.0);
	float ripple = exp(-pow((wave_coord - hit_progress) / 0.18, 2.0));
	float peak = pow(hit_flash_amount, 2.0);

	vec3 hot_tint = mix(hit_flash_color.rgb, vec3(1.0), 0.45);
	ALBEDO = mix(albedo.rgb, hot_tint, hit_flash_amount * (0.22 + strike_side * 0.28));
	ROUGHNESS = source_roughness;
	METALLIC = source_metallic;
	SPECULAR = source_specular;

	vec3 emission = vec3(0.0);
	if (source_emission_energy > 0.0) {
		vec3 emission_texel = hit_sample(source_emission_texture, UV).rgb;
		vec3 base_em = source_emission_multiply ? source_emission.rgb * emission_texel : source_emission.rgb + emission_texel;
		emission += base_em * source_emission_energy;
	}
	vec3 flash_glow = mix(hit_flash_color.rgb, vec3(1.0, 0.97, 0.90), peak * 0.65);
	emission += flash_glow * ((rim * 1.45 + ripple * 1.25 + strike_side * peak * 1.1) * hit_flash_amount * 1.55);
	EMISSION = emission;

	if (source_normal_enabled) { NORMAL_MAP = source_normal_map(UV); NORMAL_MAP_DEPTH = source_normal_scale; }
}
