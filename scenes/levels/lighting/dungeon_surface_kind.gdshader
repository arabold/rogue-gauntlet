shader_type spatial;
// Dungeon surfaces whose meshes carry a material kind per face: UV2's u holds kind / 255 (`MaterialKind`), read once
// per vertex into a flat varying, and the kind selects the response `MaterialKindProfile` gives it. A face of kind 0
// (none) draws plain, with its material's own roughness and metal, and so does a value outside the table, negative or
// past its end. Meshes without kinds are drawn by `dungeon_surface.gdshader`; both share `dungeon_surface.gdshaderinc`.
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

#include "dungeon_surface.gdshaderinc"

const int MAX_KINDS = 32;

/// Per kind: relief, roughness, metallic, damp. Kind 0 holds the source material's own roughness and metallic.
uniform vec4 kinds[MAX_KINDS];
/// Per kind: how strongly fine grit mottles the color (x), and the size of its grain against stone's (y).
uniform vec4 kind_detail[MAX_KINDS];

varying flat int kind;

void vertex() {
	world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = MODEL_NORMAL_MATRIX * NORMAL;
	int baked = int(round(UV2.x * 255.0));
	kind = baked >= 0 && baked < MAX_KINDS ? baked : 0;
}

void fragment() {
	vec4 response = kinds[kind];
	vec4 detail = kind_detail[kind];
	SurfaceMaterial material = SurfaceMaterial(response.x, response.y, response.z, response.w, detail.x, detail.y, specular);
	SurfaceLook look = shade_surface(material, UV, world_position, world_normal, VIEW_MATRIX);
	ALBEDO = look.albedo;
	ROUGHNESS = look.roughness;
	METALLIC = look.metallic;
	SPECULAR = look.specular;
	NORMAL = look.normal;
}
