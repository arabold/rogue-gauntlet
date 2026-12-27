shader_type spatial;
render_mode unshaded, depth_draw_never, blend_mix, shadows_disabled;

#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"

uniform vec3 shadow_color : source_color = vec3(0.02, 0.02, 0.04);
uniform float opacity : hint_range(0.0, 1.0) = 0.22;
uniform float inner_radius : hint_range(0.0, 0.5) = 0.16;
uniform float outer_radius : hint_range(0.05, 0.5) = 0.50;
instance uniform float visibility_scale = 1.0;

void vertex() {
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	float dist = length(UV - vec2(0.5));
	float falloff = 1.0 - smoothstep(inner_radius, outer_radius, dist);
	falloff *= falloff;
	ALBEDO = shadow_color;
	ALPHA = falloff * opacity * visibility_scale;
}
