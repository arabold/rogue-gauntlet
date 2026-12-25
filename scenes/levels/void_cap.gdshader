shader_type spatial;
// The black roof over the void between rooms, opened where the wall in front of the hero is cut away.
render_mode unshaded, cull_disabled;
#include "res://scenes/levels/wall_cutaway.gdshaderinc"

varying vec3 world_position;

void vertex() {
	world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	if (!IN_SHADOW_PASS && wall_cutaway_above(world_position) > 0.0) discard;
	ALBEDO = vec3(0.0);
}
