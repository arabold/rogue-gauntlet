// The material kind baked into each face of a monster (UV2.x, `MaterialKind`), finished by the same tables as the
// dungeon's surfaces (`MaterialKindProfile`). An actor moves, so its grain hangs on the body: CUSTOM0 holds each face's
// place on the unposed body in metres (`asset-studio/core/actor_kinds.py`). The realm's damp stays off actors.
#ifndef ACTOR_KINDS_GDSHADERINC
#define ACTOR_KINDS_GDSHADERINC
const int MAX_KINDS = 32;

/// Off, every face keeps its material's own roughness and metal.
uniform bool kinds_shown = true;
/// Per kind: relief, roughness, metallic, damp. Kind 0 holds the source material's own roughness and metallic.
uniform vec4 kinds[MAX_KINDS];
/// Per kind: grit, the size of its grain against stone's, its specular and its sheen.
uniform vec4 kind_detail[MAX_KINDS];
uniform sampler2D relief_texture : hint_default_black, filter_linear_mipmap, repeat_enable;
uniform float relief_size = 10.0;
uniform float grain_depth = 1.0;
uniform float grain_shade = 0.2;
uniform float grit_shade = 0.35;
/// How strongly grain and grit show on an actor against the dungeon.
uniform float actor_grain = 0.5;

varying flat int face_kind;
varying vec2 body_place;

// The kind baked into a vertex. Call it from vertex().
int read_kind(vec2 baked) {
	int value = int(round(baked.x * 255.0));
	return kinds_shown && value >= 0 && value < MAX_KINDS ? value : 0;
}

// Thin-film color of glossy feathers and dragon scales: teal where a face looks at the viewer, then blue, then violet as it turns away.
// Lit like the surface's own color, so it goes dark with the room.
vec3 sheen_color(float facing) {
	vec3 color = mix(vec3(0.16, 0.03, 0.42), vec3(0.02, 0.10, 0.50), smoothstep(0.15, 0.5, facing));
	return mix(color, vec3(0.0, 0.34, 0.30), smoothstep(0.55, 0.9, facing));
}

void finish_kind(inout vec3 color, inout vec3 normal, out float roughness, out float metallic, out float specular, vec3 at, vec3 view) {
	vec4 response = kinds[face_kind];
	vec4 detail = kind_detail[face_kind];
	roughness = response.y;
	metallic = response.z;
	specular = detail.z;
	if (detail.w > 0.0) {
		// Shifted along the body, so one feather runs through several hues.
		float facing = abs(dot(normalize(normal), view)) + 0.18 * sin(dot(body_place, vec2(9.0, 7.0)));
		color += sheen_color(facing) * detail.w;
	}
	vec2 across_x = dFdx(body_place), across_y = dFdy(body_place);
	vec3 along_x = dFdx(at), along_y = dFdy(at);
	// Most of a monster is smooth skin, cloth or leather, which reads no texture.
	if (response.x <= 0.0 && detail.x <= 0.0) return;
	float repeat = relief_size * max(detail.y, 0.05);
	vec4 relief = textureGrad(relief_texture, body_place / repeat, across_x / repeat, across_y / repeat);
	vec2 grain = (relief.rg * 2.0 - 1.0) * response.x * actor_grain;
	float grit = (relief.a * 2.0 - 1.0) * detail.x * actor_grain;
	color *= 1.0 + grain.x * grain_shade + grit * grit_shade;
	// The directions the grain's two axes run on the posed body, from how both change across the screen.
	vec3 n = normalize(normal);
	vec3 side_y = cross(along_y, n), side_x = cross(n, along_x);
	vec3 u = side_y * across_x.x + side_x * across_y.x;
	vec3 v = side_y * across_x.y + side_x * across_y.y;
	float longest = max(dot(u, u), dot(v, v));
	if (longest > 0.0) normal = normalize(n + (u * grain.x + v * grain.y) * (grain_depth * inversesqrt(longest)));
}
#endif
