shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, shadows_disabled;
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"

#include "res://scenes/effects/world/resonance.gdshaderinc"

uniform float effect_time;
uniform float phase;
uniform float envelope;
uniform float spread_seconds = 0.85;
varying float travel;
uniform vec3 gold : source_color = vec3(1.0, 0.84, 0.56);

void vertex() {
	travel = clamp(effect_time / spread_seconds, 0.0, 1.0);
	// Leave the ease-out at its midpoint and carry that velocity through the fade.
	float brake = min(travel, 0.5);
	vec3 point = VERTEX;
	point.xz *= 0.18 + 0.82 * (travel + brake * (1.0 - brake));
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, point);
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float glow = resonance(p, 0.82, effect_time, phase, travel);
	ALBEDO = mix(gold, vec3(1.0, 0.91, 0.72), min(glow * 0.6, 1.0)) * 1.4;
	ALPHA = glow * envelope;
}
