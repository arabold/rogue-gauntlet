shader_type spatial;
render_mode depth_draw_opaque, cull_disabled;
#include "res://scenes/effects/world/shaders/source_surface.gdshaderinc"
#include "res://scenes/effects/shaders/hit_flash.gdshaderinc"

// Possessed actor: an arcane violet tint with a pulsing violet rim, so a possessed ally reads at a glance and stands
// apart from the red enemy x-ray silhouette. It keeps the actor's own colors under the tint, unlike paralysis, which
// drains them to grey.
uniform float amount : hint_range(0.0, 1.0) = 0.0;
uniform vec4 tint_color : source_color = vec4(0.56, 0.3, 0.96, 1.0);
uniform float tint_strength : hint_range(0.0, 1.0) = 0.58;

void fragment() {
	if (source_is_hidden(FRONT_FACING, VERTEX, INV_VIEW_MATRIX)) discard;
	vec2 uv = source_uv(UV);
	vec4 original = source_albedo(uv);
	if (source_is_cutout(original.a)) discard;
	float rim = pow(1.0 - abs(dot(normalize(NORMAL), normalize(VIEW))), 2.2);
	float pulse = 0.85 + 0.15 * sin(TIME * 4.0);
	vec3 albedo = mix(original.rgb, tint_color.rgb, tint_strength * amount);
	vec3 emission = vec3(0.42, 0.18, 0.9) * (0.28 + rim * 0.72) * pulse * amount;
	hit_flash(albedo, emission, NORMAL, VIEW, INV_VIEW_MATRIX);
	ALBEDO = albedo;
	EMISSION = emission;
	ROUGHNESS = source_roughness;
	METALLIC = source_metallic;
	SPECULAR = source_specular;
	if (source_normal_enabled) { NORMAL_MAP = source_normal_map(uv); NORMAL_MAP_DEPTH = source_normal_scale; }
}
