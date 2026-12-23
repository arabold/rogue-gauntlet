shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://scenes/effects/world/resonance.gdshaderinc"

uniform float phase;
uniform float effect_time;
uniform vec4 tint : source_color = vec4(1.0);
uniform float envelope;
uniform float release_amount;

void fragment() {
	float rim = resonance(UV * 2.0 - 1.0, 0.87, effect_time, phase, release_amount);
	ALBEDO = mix(tint.rgb, vec3(1.0), min(0.45, rim * 0.32)) * 1.55;
	ALPHA = rim * smoothstep(0.0, 0.07, release_amount) * envelope;
}
