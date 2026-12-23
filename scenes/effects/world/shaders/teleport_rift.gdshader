shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://scenes/effects/world/shaders/energy_flow.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"
// The tear a teleport leaves in the floor: energy swirling around a bright heart, which closes thread by thread long
// after the actor has gone.
uniform float effect_time = 0.0;
uniform float envelope = 1.0;
uniform float phase = 0.0;
uniform float brightness = 1.0;
uniform float open_time = 0.16;

void vertex() { POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX); }

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float r = length(p);
	float reach = mix(0.3, 1.0, 1.0 - pow(1.0 - clamp(effect_time / open_time, 0.0, 1.0), 3.0));
	if (r >= reach || envelope <= 0.004) discard;
	float spin = effect_time * (3.4 - 1.6 * clamp(effect_time, 0.0, 1.0));
	float a = atan(p.y, p.x) + 2.4 * log(r + 0.12) + spin;
	vec2 dir = vec2(cos(a), sin(a));
	vec2 flow = energy_flow(vec3(dir * (0.7 + 1.9 * r), log(r + 0.08) * 1.3 + effect_time * 1.1) + phase, 7.0);
	float soft = 1.0 - smoothstep(0.3 * reach, reach, r);
	// Closing eats the haze first and the brightest threads last.
	float closing = 1.0 - envelope;
	flow = max(flow - vec2(0.75, 0.9) * closing, 0.0);
	float heart = exp(-r * r * 16.0) * envelope * envelope;
	ALBEDO = (energy_light(vec2(flow.x * (0.35 + flow.y), flow.y * 0.55)) + mix(glow_color.rgb, core_color.rgb, 0.5) * heart * 0.6) * brightness;
	ALPHA = soft * min(1.0, envelope * 3.0);
}
