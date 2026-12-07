shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"

uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float effect_fade = 1.0;
uniform vec3 primary_color : source_color = vec3(1.0, 0.92, 0.65);
uniform vec3 secondary_color : source_color = vec3(1.0, 0.38, 0.06);
uniform float emission = 3.0;
uniform float streaks1_count = 14.0;
uniform float streaks2_count = 22.0;

float overlay(float base, float blend) {
	float limit = step(0.5, base);
	return mix(2.0 * base * blend, 1.0 - 2.0 * (1.0 - base) * (1.0 - blend), limit);
}

void vertex() {
	float pop = mix(0.35, 1.35, 1.0 - pow(1.0 - progress, 2.4));
	VERTEX *= pop;
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(
		MAIN_CAM_INV_VIEW_MATRIX[0] * length(MODEL_MATRIX[0]),
		MAIN_CAM_INV_VIEW_MATRIX[1] * length(MODEL_MATRIX[1]),
		MAIN_CAM_INV_VIEW_MATRIX[2] * length(MODEL_MATRIX[2]),
		MODEL_MATRIX[3]);
	MODELVIEW_NORMAL_MATRIX = mat3(MODELVIEW_MATRIX);
}

void fragment() {
	if (effect_fade <= 0.005 || progress >= 1.0) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;

	vec2 uv = UV * 2.0 - 1.0;
	float r = length(uv);
	if (r > 1.0) discard;
	float angle = atan(uv.x, uv.y);

	float s1 = sin(angle * streaks1_count + progress * 2.5);
	float s2 = sin(angle * streaks2_count - progress * 3.5);
	float streaks = smoothstep(0.15, 0.95, overlay(s1, s2)) * pow(clamp(1.0 - r, 0.0, 1.0), 1.4);

	vec2 auv = abs(uv);
	float star = smoothstep(0.95, 0.55, clamp(pow(auv.x, 0.55) + pow(auv.y, 0.55), 0.0, 2.0));
	float core = exp(-r * r * 9.0) * (1.0 - smoothstep(0.0, 0.55, progress));

	float value = clamp(core + star * 0.85 + streaks * 0.95, 0.0, 1.5);
	float fade = (1.0 - smoothstep(0.2, 1.0, progress)) * effect_fade;

	ALBEDO = mix(secondary_color, primary_color, clamp(value, 0.0, 1.0)) * emission;
	ALPHA = clamp(value * fade, 0.0, 1.0);
}
