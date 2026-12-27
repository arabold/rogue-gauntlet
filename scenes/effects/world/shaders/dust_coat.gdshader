shader_type spatial;
// Dust that has settled on an actor for years: thick on everything that faces up, a grey film elsewhere.
render_mode depth_draw_opaque, cull_disabled;
#include "res://scenes/effects/world/shaders/source_surface.gdshaderinc"
#include "res://scenes/effects/shaders/hit_flash.gdshaderinc"
uniform float amount : hint_range(0, 1) = 1;
uniform vec3 dust_color : source_color = vec3(0.72, 0.69, 0.64);
uniform float film : hint_range(0, 1) = 0.6;
varying vec3 local_position;

void vertex() { local_position = VERTEX; }

void fragment() {
	if (source_is_hidden(FRONT_FACING, VERTEX, INV_VIEW_MATRIX)) discard;
	vec2 uv = source_uv(UV);
	vec4 original = source_albedo(uv);
	if (source_is_cutout(original.a)) discard;
	float up = (INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).y;
	vec3 p = local_position;
	float patches = 0.5 + 0.25 * sin(p.x * 7.0 + p.y * 3.0) + 0.25 * sin(p.z * 8.0 - p.y * 5.0 + p.x * 2.0);
	float settled = smoothstep(0.15, 0.6, up + (patches - 0.5) * 0.5);
	// The thick layer comes off last, patch by patch.
	float cover = mix(film, 0.94, settled) * smoothstep(0.0, 0.5, amount * 1.5 - patches * 0.5);
	vec3 albedo = mix(original.rgb, dust_color * mix(0.72, 1.0, settled), cover);
	METALLIC = source_metallic * (1.0 - cover);
	ROUGHNESS = mix(source_roughness, 1.0, cover);
	SPECULAR = mix(source_specular, 0.1, cover);
	vec3 emission = vec3(0.0);
	hit_flash(albedo, emission, NORMAL, VIEW, INV_VIEW_MATRIX);
	ALBEDO = albedo;
	EMISSION = emission;
	if (source_normal_enabled) { NORMAL_MAP = source_normal_map(uv); NORMAL_MAP_DEPTH = source_normal_scale; }
}
