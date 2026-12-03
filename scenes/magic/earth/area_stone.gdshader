shader_type spatial;
#include "res://scenes/magic/area_visibility.gdshaderinc"
uniform vec4 stone_color : source_color = vec4(0.33, 0.26, 0.19, 1.0);
varying vec3 local_pos;
void vertex() {
	local_pos = VERTEX;
}
void fragment() {
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	ALBEDO = stone_color.rgb;
	ROUGHNESS = 0.78;
	float base_glow = 1.0 - smoothstep(0.0, 0.45, local_pos.y);
	EMISSION = vec3(1.0, 0.42, 0.08) * base_glow * 1.4;
}
