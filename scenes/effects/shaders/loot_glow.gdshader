shader_type spatial;
// The pool of light a loot beam stands in, on a flat QuadMesh: a soft pool inside a thin ring, in the loot's own color.
// The color comes per instance, so every glow shares one material.
render_mode unshaded, cull_disabled, blend_add, depth_draw_never, shadows_disabled, fog_disabled;

#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"

instance uniform vec4 tint : source_color = vec4(1.0);
instance uniform float strength : hint_range(0.0, 2.0) = 1.0;
uniform float brightness : hint_range(0.0, 4.0) = 0.9;
uniform float ring_radius : hint_range(0.1, 0.95) = 0.62;
uniform float ring_width : hint_range(0.01, 0.3) = 0.05;

void vertex() {
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	float r = length(UV - vec2(0.5)) * 2.0;
	float pool = pow(clamp(1.0 - r, 0.0, 1.0), 1.6) * 0.55;
	float ring = exp(-pow((r - ring_radius) / ring_width, 2.0)) * (0.3 + 0.06 * sin(TIME * 2.0));
	ALBEDO = tint.rgb * brightness;
	ALPHA = clamp((pool + ring) * strength, 0.0, 1.0);
}
