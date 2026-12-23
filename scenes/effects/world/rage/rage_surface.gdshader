shader_type spatial;
render_mode depth_draw_opaque, cull_disabled;
#include "res://scenes/effects/world/shaders/source_surface.gdshaderinc"
#include "res://scenes/effects/world/shaders/skin_transition.gdshaderinc"
#include "res://scenes/effects/shaders/hit_flash.gdshaderinc"
#include "res://scenes/effects/world/shaders/energy_flow.gdshaderinc"

// An enraged actor: crimson light smoulders along its edges and threads of energy crawl up over body, armor and weapon.
// It needs nothing from the model but its surface, so it reads the same on every monster and on the hero, whose own
// colors stay underneath.
uniform float amount : hint_range(0.0, 1.0) = 0.0;
uniform float thread_strength = 0.55;
uniform float edge_strength = 1.0;
// A slow swell for rage, a hard double heartbeat for bloodlust.
uniform bool heartbeat = false;
uniform float pulse_rate = 0.7;
varying vec3 body;

void vertex() {
	body = body_metres(VERTEX, MODEL_MATRIX);
}

float beat(float time) {
	float t = fract(time);
	if (!heartbeat) return 0.78 + 0.22 * sin(t * TAU);
	return 0.5 + 0.75 * exp(-t * 8.0) + 0.5 * exp(-max(t - 0.24, 0.0) * 9.0) * smoothstep(0.2, 0.26, t);
}

void fragment() {
	if (source_is_hidden(FRONT_FACING, VERTEX, INV_VIEW_MATRIX)) discard;
	vec2 uv = source_uv(UV);
	vec4 original = source_albedo(uv);
	if (source_is_cutout(original.a)) discard;
	float shown = skin_transition(body, amount);
	float grazing = 1.0 - abs(dot(normalize(NORMAL), normalize(VIEW)));
	vec2 flow = energy_flow(body * vec3(2.6, 1.5, 2.6) - vec3(0.0, TIME * 0.75, 0.0), 17.0);
	// Threads come and go in patches and gather toward the silhouette, so the face of the body stays readable.
	float patches = smoothstep(0.42, 0.75, toon_noise3(body * 1.3 + vec3(3.0, -TIME * 0.35, 9.0)));
	float gather = mix(0.3, 1.0, smoothstep(0.1, 0.75, grazing));
	float edge = pow(grazing, 2.6) * (0.45 + 0.9 * flow.y);
	float pulse = beat(TIME * pulse_rate);
	vec3 albedo = mix(original.rgb, original.rgb * vec3(1.0, 0.66, 0.62), 0.5 * shown);
	vec3 emission = energy_light(vec2(flow.x * patches * gather, 0.0)) * thread_strength;
	emission += mix(haze_color.rgb, glow_color.rgb, grazing) * edge * edge_strength;
	emission *= pulse * shown;
	hit_flash(albedo, emission, NORMAL, VIEW, INV_VIEW_MATRIX);
	ALBEDO = albedo;
	EMISSION = emission;
	ROUGHNESS = source_roughness;
	METALLIC = source_metallic;
	SPECULAR = source_specular;
	if (source_normal_enabled) { NORMAL_MAP = source_normal_map(uv); NORMAL_MAP_DEPTH = source_normal_scale; }
}
