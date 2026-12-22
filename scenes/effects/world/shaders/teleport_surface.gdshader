shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled;
#include "res://scenes/effects/world/shaders/source_surface.gdshaderinc"
#include "res://scenes/effects/world/shaders/teleport_dissolve.gdshaderinc"
#include "res://scenes/effects/world/shaders/energy_flow.gdshaderinc"
// The second teleport pass, drawn over the depth of the first. A dissolving body darkens while energy floods up over it,
// and burns away in motes with a bright edge; otherwise it fades in its own colors.
uniform float amount : hint_range(0,1) = 0;
// How brightly the energy streams over the body and burns at its dissolving edge; low, the body just goes dark.
uniform float energy_strength = 0.75;

void vertex() { body = body_metres(VERTEX, MODEL_MATRIX); }

void fragment() {
	if (source_is_hidden(FRONT_FACING, VERTEX, INV_VIEW_MATRIX)) discard;
	vec2 uv = source_uv(UV);
	vec4 original = source_albedo(uv);
	if (source_is_cutout(original.a)) discard;
	vec3 albedo = original.rgb;
	vec3 emission = vec3(0.0);
	float opacity = 1.0 - smoothstep(0.25, 1.0, amount);
	float flooded = 0.0;
	if (dissolves) {
		float left = dissolve_left(body, amount);
		if (left <= 0.0) discard;
		flooded = smoothstep(0.0, 0.4, amount);
		float grazing = 1.0 - abs(dot(normalize(NORMAL), normalize(VIEW)));
		vec2 flow = energy_flow(body * vec3(2.6, 1.6, 2.6) - vec3(0.0, TIME * 2.2, 0.0), 11.0);
		emission = energy_light(vec2(flow.x * 0.8 + pow(grazing, 2.2) * 0.7, flow.y * 0.55));
		// The burning edge runs ahead of the part that is gone.
		float edge = 1.0 - smoothstep(0.0, 0.2, left);
		emission += mix(glow_color.rgb, core_color.rgb, edge * edge) * edge * edge * 2.2;
		emission *= flooded * energy_strength;
		albedo = mix(albedo, haze_color.rgb * 0.35, 0.8 * flooded);
		opacity = 1.0;
	}
	ALBEDO = albedo;
	EMISSION = emission;
	// Match the original PBR response at zero glow so restoration has no lighting pop.
	ROUGHNESS = mix(source_roughness, 0.8, flooded);
	METALLIC = source_metallic * (1.0 - flooded);
	SPECULAR = source_specular;
	if (source_normal_enabled) { NORMAL_MAP = source_normal_map(uv); NORMAL_MAP_DEPTH = source_normal_scale; }
	ALPHA = original.a * opacity;
}
