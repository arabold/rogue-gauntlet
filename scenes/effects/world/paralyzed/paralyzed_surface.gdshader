shader_type spatial;
render_mode depth_draw_opaque, cull_disabled;
#include "res://scenes/effects/world/shaders/source_surface.gdshaderinc"
#include "res://scenes/effects/shaders/hit_flash.gdshaderinc"
// Paralysis over an actor's own surfaces: its colours drain to a cold violet grey while the Vigil Eye's violet glow
// shivers along the rim and sweeps up the body in thin bands. It reads as seized in a gaze, apart from stone, silk,
// goo and ice.
uniform float amount : hint_range(0.0, 1.0) = 0.0;
varying vec3 local_position;
void vertex() { local_position = VERTEX; }
void fragment() {
	if (source_is_hidden(FRONT_FACING, VERTEX, INV_VIEW_MATRIX)) discard;
	vec2 uv = source_uv(UV);
	vec4 original = source_albedo(uv);
	if (source_is_cutout(original.a)) discard;
	float grey = dot(original.rgb, vec3(0.3, 0.59, 0.11));
	vec3 drained = grey * vec3(0.48, 0.42, 0.6);
	float rim = pow(1.0 - abs(dot(normalize(NORMAL), normalize(VIEW))), 2.0);
	float bands = smoothstep(0.78, 1.0, 0.5 + 0.5 * sin(local_position.y * 14.0 - TIME * 5.0));
	float shiver = 0.75 + 0.25 * sin(TIME * 31.0 + local_position.x * 9.0);
	ROUGHNESS = source_roughness;
	METALLIC = source_metallic;
	SPECULAR = source_specular;
	if (source_normal_enabled) { NORMAL_MAP = source_normal_map(uv); NORMAL_MAP_DEPTH = source_normal_scale; }
	vec3 albedo = mix(original.rgb, drained, amount);
	vec3 emission = vec3(0.7, 0.55, 1.0) * (rim * 1.2 + bands * 0.55) * shiver * amount;
	hit_flash(albedo, emission, NORMAL, VIEW, INV_VIEW_MATRIX);
	ALBEDO = albedo;
	EMISSION = emission;
}
