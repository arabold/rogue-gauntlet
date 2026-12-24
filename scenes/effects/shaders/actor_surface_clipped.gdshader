shader_type spatial;
// actor_surface.gdshader for monsters that stop at walls (`WallClipComponent`), and for alpha-scissor sources.
render_mode cull_disabled;
#define ACTOR_KINDS
#include "res://scenes/effects/shaders/wall_clipped.gdshaderinc"
