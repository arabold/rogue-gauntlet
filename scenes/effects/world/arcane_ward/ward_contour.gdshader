shader_type spatial;
render_mode unshaded, blend_mix, cull_front, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://scenes/effects/world/shaders/source_surface.gdshaderinc"

// The bright violet contour hugging a warded actor and its weapon: the body's back faces pushed out a little, so they
// only show past the silhouette. It breathes slowly.
uniform float amount : hint_range(0.0, 1.0) = 0.0;
uniform vec4 contour_color : source_color = vec4(0.72, 0.42, 1.0, 1.0);
uniform float brightness = 1.25;
// Contour width in metres.
uniform float width = 0.017;

void vertex() {
	vec3 outward = normalize(mat3(MODELVIEW_MATRIX) * NORMAL);
	vec4 view = MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
	view.xyz += outward * width * amount;
	POSITION = PROJECTION_MATRIX * view;
}

void fragment() {
	if (amount <= 0.004 || wall_clip_beyond_wall((INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xz)) discard;
	if (source_is_cutout(source_albedo(source_uv(UV)).a)) discard;
	ALBEDO = contour_color.rgb * brightness * (0.86 + 0.14 * sin(TIME * 2.6));
	ALPHA = 0.42 * amount;
}
