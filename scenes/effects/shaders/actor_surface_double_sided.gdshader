shader_type spatial;
// actor_surface.gdshader for sources that show both sides of a face, such as capes and open shells.
render_mode cull_disabled;
#define ACTOR_KINDS
#define UNCLIPPED
#include "res://scenes/effects/shaders/wall_clipped.gdshaderinc"
