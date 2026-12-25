// An authored StandardMaterial3D rebuilt on the source contract, so it renders the same but stops at walls
// (wall_clip.gdshaderinc) and takes the hit flash (hit_flash.gdshaderinc). WallClippedMaterial copies the parameters and
// lists the supported features. wall_clipped.gdshader is the opaque variant; wall_clipped_alpha.gdshader defines
// WALL_CLIPPED_ALPHA for blending. The actor_surface*.gdshader variants define ACTOR_KINDS, which finishes each face by
// the material kind baked into it (actor_kinds.gdshaderinc), and UNCLIPPED on actors that never cross walls: without a
// discard their pixels keep early depth rejection.
#define SOURCE_TEXTURE_HINTS source_color, hint_default_white, filter_linear_mipmap, repeat_enable
#include "res://scenes/effects/world/shaders/source_surface.gdshaderinc"
#include "res://scenes/effects/shaders/hit_flash.gdshaderinc"
#ifdef ACTOR_KINDS
#include "res://scenes/effects/shaders/actor_kinds.gdshaderinc"
#endif

uniform bool source_vertex_color = false;
// False samples only the base level, as a texture filter without mipmaps does.
uniform bool source_mipmaps = true;
// False clamps to the edge texels, as a texture without repeat does.
uniform bool source_repeat = true;
uniform float source_clearcoat = 0.0;
uniform float source_clearcoat_roughness = 0.0;
uniform vec4 source_emission : source_color = vec4(0.0, 0.0, 0.0, 1.0);
// Zero while the source has emission disabled.
uniform float source_emission_energy = 0.0;
uniform sampler2D source_emission_texture : source_color, hint_default_black, filter_linear_mipmap, repeat_enable;
uniform bool source_emission_multiply = false;

vec4 wall_clipped_sample(sampler2D tex, vec2 uv) {
	if (!source_repeat) {
		vec2 half_texel = 0.5 / vec2(textureSize(tex, 0));
		uv = clamp(uv, half_texel, 1.0 - half_texel);
	}
	return source_mipmaps ? texture(tex, uv) : textureLod(tex, uv, 0.0);
}

void vertex() {
	UV = source_uv(UV);
#ifdef ACTOR_KINDS
	face_kind = read_kind(UV2);
	body_place = CUSTOM0.xy;
#endif
}

void fragment() {
#ifndef UNCLIPPED
	if (source_is_hidden(FRONT_FACING, VERTEX, INV_VIEW_MATRIX)) discard;
#endif
	vec4 albedo = wall_clipped_sample(source_texture, UV) * base_color;
	if (source_vertex_color) albedo *= COLOR;
#ifndef UNCLIPPED
	if (source_is_cutout(albedo.a)) discard;
#endif
#ifdef ACTOR_KINDS
	finish_kind(albedo.rgb, NORMAL, ROUGHNESS, METALLIC, SPECULAR, VERTEX, VIEW);
#else
	ROUGHNESS = source_roughness;
	METALLIC = source_metallic;
	SPECULAR = source_specular;
#endif
	CLEARCOAT = source_clearcoat;
	CLEARCOAT_ROUGHNESS = source_clearcoat_roughness;
	vec3 emission = vec3(0.0);
	if (source_emission_energy > 0.0) {
		vec3 emission_texel = wall_clipped_sample(source_emission_texture, UV).rgb;
		emission = (source_emission_multiply ? source_emission.rgb * emission_texel : source_emission.rgb + emission_texel)
			* source_emission_energy;
	}
	vec3 color = albedo.rgb;
	hit_flash(color, emission, NORMAL, VIEW, INV_VIEW_MATRIX);
	ALBEDO = color;
	EMISSION = emission;
#ifdef WALL_CLIPPED_ALPHA
	ALPHA = albedo.a;
#endif
}
