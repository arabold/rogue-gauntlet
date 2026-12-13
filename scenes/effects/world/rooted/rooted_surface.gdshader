shader_type spatial;
render_mode depth_draw_opaque, cull_disabled;
#include "res://scenes/effects/world/shaders/source_surface.gdshaderinc"
#include "res://scenes/effects/world/shaders/skin_transition.gdshaderinc"
#include "res://scenes/effects/shaders/hit_flash.gdshaderinc"
// The lichen's root over an actor's own surfaces: matte, speckled moss-green growth that climbs the feet and legs (to
// `reach` above the actor's feet) as `amount` grows, leaving the arms and weapon clean, since a rooted actor still fights.
// Height is measured in the world from `target_ground`, which SurfaceAppearanceController sets to the actor's height, so
// a held weapon or shield, whose own origin is at the hand, measures from the feet like the body.
uniform float amount : hint_range(0.0, 1.0) = 0.0;
uniform float reach : hint_range(0.1, 2.0) = 0.8;
uniform float target_ground = 0.0;
varying vec3 local_position;
varying float height;
void vertex() {
	local_position = VERTEX;
	height = (MODEL_MATRIX * vec4(VERTEX, 1.0)).y - target_ground;
}
void fragment() {
	if (source_is_hidden(FRONT_FACING, VERTEX, INV_VIEW_MATRIX)) discard;
	vec2 uv = source_uv(UV);
	vec4 original = source_albedo(uv);
	if (source_is_cutout(original.a)) discard;
	float climb = 1.0 - smoothstep(reach * 0.55, reach, height);
	float reveal = skin_transition(local_position, amount) * climb;
	float speckle = fract(sin(dot(floor(local_position * 38.0), vec3(12.9898, 78.233, 37.719))) * 43758.5453);
	vec3 moss = mix(vec3(0.24, 0.32, 0.14), vec3(0.52, 0.6, 0.3), speckle * 0.7);
	moss = mix(moss, vec3(0.82, 0.8, 0.6), step(0.93, speckle) * 0.8);
	ROUGHNESS = mix(source_roughness, 0.95, reveal);
	METALLIC = mix(source_metallic, 0.0, reveal);
	SPECULAR = mix(source_specular, 0.2, reveal);
	if (source_normal_enabled) { NORMAL_MAP = source_normal_map(uv); NORMAL_MAP_DEPTH = source_normal_scale * (1.0 - reveal); }
	vec3 albedo = mix(original.rgb, moss, reveal * 0.9);
	vec3 emission = vec3(0.0);
	hit_flash(albedo, emission, NORMAL, VIEW, INV_VIEW_MATRIX);
	ALBEDO = albedo;
	EMISSION = emission;
}
