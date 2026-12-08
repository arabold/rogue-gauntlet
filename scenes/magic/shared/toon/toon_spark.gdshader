shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Crisp diamond sparks stretched along their velocity. Particles enable align_y, so the instance
// Y axis follows velocity; the card turns around that axis to face the camera.
uniform float brightness = 2.4;
// How far the spark's heart whitens and glows; zero draws a matte chip in its own color.
uniform float glow = 1.0;
uniform float effect_fade = 1.0;
varying vec3 spark_color;

void vertex() {
	spark_color = toon_srgb_to_linear(COLOR.rgb);
	vec3 axis = MODEL_MATRIX[1].xyz;
	float length_y = length(axis);
	axis = length_y > 0.0001 ? axis / length_y : vec3(0.0, 1.0, 0.0);
	vec3 view_axis = normalize(INV_VIEW_MATRIX[2].xyz);
	vec3 side = cross(axis, view_axis);
	side = length(side) > 0.0001 ? normalize(side) : normalize(INV_VIEW_MATRIX[0].xyz);
	float width = length(MODEL_MATRIX[0].xyz);
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(vec4(side * width, 0.0), vec4(axis * length_y, 0.0),
		vec4(view_axis * width, 0.0), MODEL_MATRIX[3]);
}

void fragment() {
	vec2 p = abs((UV - 0.5) * 2.0);
	float d = p.x + p.y;
	if (d >= 1.0 || effect_fade <= 0.005 || COLOR.a <= 0.005) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	float hot = pow(1.0 - d, 1.8);
	ALBEDO = mix(spark_color, vec3(1.0), hot * 0.55 * glow) * brightness * (1.0 + hot * 1.2 * glow);
	ALPHA = (1.0 - smoothstep(0.8, 1.0, d)) * COLOR.a * effect_fade;
}
