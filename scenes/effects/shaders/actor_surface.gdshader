shader_type spatial;
// A monster's opaque surfaces, finished by the material kinds baked into them; see wall_clipped.gdshaderinc. Sources that
// show both sides use actor_surface_double_sided.gdshader.
render_mode cull_back;
#define ACTOR_KINDS
#define UNCLIPPED
#include "res://scenes/effects/shaders/wall_clipped.gdshaderinc"
