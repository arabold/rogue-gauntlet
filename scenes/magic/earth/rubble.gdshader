shader_type spatial;
#include "res://scenes/magic/area_visibility.gdshaderinc"

// Broken floor stone: Tremor's flung gravel and the slabs and pebbles left around its crater. Matte and lit like the
// floor it was torn from; each piece's colour (particle or instance) shades it, and walls clip what lies past them.
uniform vec4 stone_color : source_color = vec4(0.44, 0.39, 0.33, 1.0);

void fragment() {
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	ALBEDO = stone_color.rgb * COLOR.rgb;
	ROUGHNESS = 0.88;
}
