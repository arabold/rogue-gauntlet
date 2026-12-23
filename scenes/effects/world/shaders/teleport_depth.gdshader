shader_type spatial;
// Invisible additive pass writes the nearest actor depth before any fade colors are drawn.
// It must stay colorless in both depth fog and volumetric fog.
render_mode unshaded, blend_add, depth_draw_always, cull_disabled, shadows_disabled, fog_disabled;
#include "res://scenes/effects/world/shaders/source_surface.gdshaderinc"
#include "res://scenes/effects/world/shaders/teleport_dissolve.gdshaderinc"
uniform float amount = 0;
void vertex() { body=body_metres(VERTEX, MODEL_MATRIX); }
void fragment() {
 if(amount>=0.999) discard;
 if (source_is_hidden(FRONT_FACING, VERTEX, INV_VIEW_MATRIX)) discard;
 vec4 original=source_albedo(source_uv(UV));
 if(source_is_cutout(original.a)) discard;
 // Nothing comes apart before this amount, so the noise can wait.
 if(dissolves && amount>0.22 && dissolve_left(body,amount)<=0.0) discard;
 ALBEDO=vec3(0);
 ALPHA=1.0;
}
