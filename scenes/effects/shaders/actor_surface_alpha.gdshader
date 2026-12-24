shader_type spatial;
// actor_surface_clipped.gdshader for depth-prepass alpha sources and death fades.
render_mode depth_prepass_alpha, cull_disabled;
#define ACTOR_KINDS
#define WALL_CLIPPED_ALPHA
#include "res://scenes/effects/shaders/wall_clipped.gdshaderinc"
