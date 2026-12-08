shader_type spatial;
render_mode depth_draw_opaque, cull_disabled;
#include "res://scenes/effects/world/shaders/source_surface.gdshaderinc"

// Possessed enemy appearance: a permanent green hit-flash-style tint with an emerald rim pulse so possessed allies
// read clearly at a glance and contrast against the red enemy x-ray silhouette while preserving hit flash feedback.
uniform float amount : hint_range(0.0, 1.0) = 0.0;
uniform vec4 tint_color : source_color = vec4(0.22, 0.92, 0.34, 1.0);
uniform float tint_strength : hint_range(0.0, 1.0) = 0.58;
uniform vec4 hit_flash_color : source_color = vec4(1.0);
uniform float hit_flash_amount : hint_range(0.0, 1.0) = 0.0;

void fragment() {
	if (source_is_hidden(FRONT_FACING, VERTEX, INV_VIEW_MATRIX)) discard;
	vec2 uv = source_uv(UV);
	vec4 original = source_albedo(uv);
	if (source_is_cutout(original.a)) discard;
	float rim = pow(1.0 - abs(dot(normalize(NORMAL), normalize(VIEW))), 2.2);
	float pulse = 0.85 + 0.15 * sin(TIME * 4.0);
	vec3 tinted = mix(original.rgb, tint_color.rgb, tint_strength * amount);
	ALBEDO = mix(tinted, hit_flash_color.rgb, hit_flash_amount);
	ROUGHNESS = source_roughness;
	METALLIC = source_metallic;
	SPECULAR = source_specular;
	if (source_normal_enabled) { NORMAL_MAP = source_normal_map(uv); NORMAL_MAP_DEPTH = source_normal_scale; }
	EMISSION = vec3(0.14, 0.72, 0.24) * (0.28 + rim * 0.72) * pulse * amount;
}