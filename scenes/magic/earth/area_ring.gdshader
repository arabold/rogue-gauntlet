shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
uniform vec4 tint : source_color = vec4(0.45, 0.36, 0.22, 0.8);
uniform float brightness = 1.2;
void fragment() {
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	ALBEDO = mix(tint.rgb, vec3(0.6, 0.5, 0.32), 0.45) * (brightness * 1.6);
	ALPHA = tint.a;
}
