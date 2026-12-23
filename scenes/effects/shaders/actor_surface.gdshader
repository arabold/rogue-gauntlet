shader_type spatial;
// A monster's opaque surfaces, finished by the material kinds baked into them; see wall_clipped.gdshaderinc.
render_mode cull_disabled;
#define ACTOR_KINDS
#define UNCLIPPED
#include "res://scenes/effects/shaders/wall_clipped.gdshaderinc"
