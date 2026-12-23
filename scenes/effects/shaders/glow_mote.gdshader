shader_type spatial;
render_mode blend_add, depth_draw_never, cull_disabled, unshaded, fog_disabled;

#include "res://scenes/levels/fog_of_war.gdshaderinc"
#include "res://scenes/effects/shaders/air_particle.gdshaderinc"

uniform float emission_energy : hint_range(0.0, 8.0) = 2.8;
/// How fast a mote's glow swells and fades, in radians per second.
uniform float pulse_speed : hint_range(0.0, 20.0) = 0.7;

void fragment() {
	float coverage = COLOR.a * air_particle_shape(UV);
	if (coverage == 0.0) discard;
	float pulse = 0.65 + 0.35 * sin(TIME * pulse_speed + particle_phase);
	// Unshaded surfaces draw their albedo alone and drop emission, so the glow goes there.
	ALBEDO = COLOR.rgb * emission_energy * pulse;
	ALPHA = coverage * (1.0 - fog_alpha(world_position.xz));
	if (ALPHA == 0.0) discard;
}
