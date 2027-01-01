shader_type spatial;
// Dungeon environment surfaces, drawn by the material kind baked into each face: UV2's u holds kind / 255
// (`MaterialKind`), read once per vertex into a flat varying, and the kind selects the response `MaterialKindProfile`
// gives it. A face of kind 0 (none) draws plain, with its material's own roughness and metal, and so does a value
// outside the table, negative or past its end. UV2's v is 1 on a face that stands in water, which stays damp in a dry
// realm. Over the material's color this lays world-anchored grain, grit and damp patches, so neighbouring tiles share
// one continuous surface whatever their rotation. One texture read beside the color and, but for cut walls, no
// discard, so floors keep early depth rejection.
// The SURFACE_* defines are comparison builds, switched from the debug menu (`SurfaceShaderComparison`) until a test
// on a phone settles which of them ship; the file as written is what floors draw.
#ifdef SURFACE_LAMBERT
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_lambert, specular_schlick_ggx;
#else
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;
#endif
// Walls build with CUTAWAY_WALL, which cuts down what hides the hero and paints the broken top, and props hanging on
// them with CUTAWAY_MOUNTED, which fades them out in place
// (`wall_cutaway.gdshaderinc`, `SurfaceShaderBuilds`). Shadows keep both whole, so the light does not change.
#if defined(CUTAWAY_WALL) || defined(CUTAWAY_MOUNTED)
#include "res://scenes/levels/wall_cutaway.gdshaderinc"
#endif
// Colors, masks and tilts fit 16 bits; positions and texture coordinates keep full precision.
#ifdef SURFACE_RELAXED_PRECISION
#define COARSE mediump
#else
#define COARSE
#endif

// Slime faces are drawn as the game's one goo, animated like the pools of it. Only they pay for it.
#include "res://scenes/levels/dungeon/water/thick_liquid.gdshaderinc"

const int MAX_KINDS = 32;
/// `MaterialKind.Slime`.
const int SLIME = 19;

uniform sampler2D albedo_texture : source_color, filter_linear_mipmap, repeat_enable;
uniform vec4 albedo : source_color = vec4(1.0);

/// Per kind: relief, roughness, metallic, damp. Kind 0 holds the source material's own roughness and metallic.
uniform vec4 kinds[MAX_KINDS];
/// Per kind: how strongly fine grit mottles the color (x), the size of its grain against stone's (y), and the
/// specular it shows dry (z).
uniform vec4 kind_detail[MAX_KINDS];

group_uniforms relief;
/// Tiling relief: the grain's normal in red and green, the damp mask in blue, the grit in alpha (`surface_relief.py`).
uniform sampler2D relief_texture : hint_default_black, filter_linear_mipmap, repeat_enable;
/// Metres one repeat covers.
uniform float relief_size = 10.0;
/// How far the grain tilts a surface of full relief.
uniform float grain_depth : hint_range(0.0, 3.0) = 1.0;
/// How much the grain lightens and darkens the color.
uniform float grain_shade : hint_range(0.0, 1.0) = 0.2;
/// How much grit lightens and darkens a surface of full grit.
uniform float grit_shade : hint_range(0.0, 1.0) = 0.35;

group_uniforms damp;
/// How wet the world is, set per realm: dry (0) leaves no damp patch, soaked (1) reaches `damp_cover`.
uniform float wetness : hint_range(0.0, 1.0) = 0.35;
/// Share of a fully absorbent surface that is damp in a soaked world.
uniform float damp_cover : hint_range(0.0, 1.0) = 0.65;
/// Softness of a damp patch's edge.
uniform float damp_edge : hint_range(0.01, 0.5) = 0.12;
uniform float damp_roughness : hint_range(0.0, 1.0) = 0.26;
uniform float damp_specular : hint_range(0.0, 1.0) = 0.65;
/// How much moisture darkens the surface.
uniform float damp_shade : hint_range(0.0, 1.0) = 0.25;
/// Share of a face standing in water that is damp whatever the realm: pool rims, shores and fountain basins. Above
/// `damp_cover`, so such a face is wetter than its surroundings in a soaked realm too.
uniform float standing_cover : hint_range(0.0, 1.0) = 0.9;
group_uniforms;

varying vec3 world_position;
varying vec3 world_normal;
varying flat int kind;
varying flat float standing;

#ifdef CUTAWAY_MOUNTED
varying flat float mount_solid;
#endif

void vertex() {
#ifdef CUTAWAY_MOUNTED
	mount_solid = IN_SHADOW_PASS ? 1.0 : wall_cutaway_mount(MODEL_MATRIX[3].xz);
#endif
	world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = MODEL_NORMAL_MATRIX * NORMAL;
	int baked = int(round(UV2.x * 255.0));
	kind = baked >= 0 && baked < MAX_KINDS ? baked : 0;
	standing = clamp(UV2.y, 0.0, 1.0);
#ifdef CUTAWAY_MOUNTED
	// Nothing of it shows, so nothing of it is drawn.
	if (mount_solid <= 0.0) VERTEX = vec3(0.0);
#endif
}

void fragment() {
#ifdef CUTAWAY_MOUNTED
	if (wall_cutaway_faded(FRAGCOORD.xy, mount_solid)) discard;
#endif
#ifdef CUTAWAY_WALL
	float above_cut = IN_SHADOW_PASS ? -1.0 : wall_cutaway_above(world_position);
	if (above_cut > 0.0 && !wall_cutaway_core(world_position, above_cut, -INV_VIEW_MATRIX[2].xyz)) discard;
#endif
	COARSE vec4 response = kinds[kind];
	COARSE vec4 detail = kind_detail[kind];
	COARSE float relief_amount = response.x, roughness = response.y, metallic = response.z, absorbs = response.w;
	COARSE float grit_amount = detail.x, dry_specular = detail.z;
	float grain_size = detail.y;

	vec3 n = normalize(world_normal);
	bool level = abs(n.y) > 0.6;
	// Walls stand on the grid's axes, so one diagonal projection serves both directions.
	vec2 plane = level ? world_position.xz : vec2(world_position.x + world_position.z, world_position.y);
	// Each material reads the relief at its own size. Explicit gradients keep the texture's level of detail steady
	// where two materials meet, which the jump in coordinates would otherwise blur into a seam.
	vec2 at = plane / relief_size;
	float size = max(grain_size, 0.05);
#ifdef SURFACE_LOD_SAMPLING
	// The level of detail those gradients select, worked out here for a plain lookup.
	vec2 across_x = dFdx(at) / size, across_y = dFdy(at) / size;
	float texels = float(textureSize(relief_texture, 0).x);
	float level_of_detail = log2(texels) + 0.5 * log2(max(dot(across_x, across_x), dot(across_y, across_y)));
	COARSE vec4 relief = textureLod(relief_texture, at / size, level_of_detail);
#else
	COARSE vec4 relief = textureGrad(relief_texture, at / size, dFdx(at) / size, dFdy(at) / size);
#endif
	COARSE vec2 grain = (relief.rg * 2.0 - 1.0) * relief_amount;
	COARSE float grit = (relief.a * 2.0 - 1.0) * grit_amount;
	// No cover leaves no patch at all, so a dry world pays for none of the sheen.
	COARSE float cover = max(damp_cover * wetness, standing * standing_cover);
	// Walls are as damp as the floor at their foot: wetness is the level's, so no wall differs from the one beside it.
	COARSE float damp = smoothstep(1.0 - cover, 1.0 - cover + damp_edge, relief.b) * absorbs;
	// Sparse patches are only damp and dark; where they spread, water stands and shines.
	COARSE float sheen = damp * mix(0.5, 1.0, cover);

	COARSE vec3 color = texture(albedo_texture, UV).rgb * albedo.rgb;
	ALBEDO = color * (1.0 + grain.x * grain_shade + grit * grit_shade) * (1.0 - damp * damp_shade);
	ROUGHNESS = mix(roughness, damp_roughness, sheen);
	METALLIC = metallic;
	SPECULAR = mix(dry_specular, damp_specular, sheen);

	// Water fills the pores, so a wet patch is smoother than dry stone.
	COARSE vec2 tilt = grain * grain_depth * (1.0 - 0.6 * sheen);
	vec3 along = level ? vec3(1.0, 0.0, 0.0) : normalize(vec3(n.z, 0.0, -n.x));
	vec3 across = level ? vec3(0.0, 0.0, 1.0) : vec3(0.0, 1.0, 0.0);
	NORMAL = normalize((VIEW_MATRIX * vec4(n + along * tilt.x + across * tilt.y, 0.0)).xyz);
	if (kind == SLIME) {
		// The swatch under it still tells the model's painted light: its green climbs from foot to top.
		float form = smoothstep(0.24, 0.52, color.g) * (0.55 + 0.45 * n.y);
		Liquid goo = thick_liquid(world_position, n, form, 0.5);
		ALBEDO = goo.color;
		EMISSION = goo.emission;
		NORMAL = normalize(mat3(VIEW_MATRIX) * goo.normal);
		ROUGHNESS = surface_roughness;
		METALLIC = 0.0;
		SPECULAR = 0.6;
	}
#ifdef CUTAWAY_WALL
	if (above_cut > 0.0) EMISSION = vec3(0.0);
	wall_cutaway_paint(above_cut, mat3(VIEW_MATRIX) * vec3(0.0, 1.0, 0.0), ALBEDO, ROUGHNESS, METALLIC, SPECULAR, NORMAL);
#endif
}
