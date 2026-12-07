shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"

uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float effect_fade = 1.0;
uniform bool expand_burst = true;
uniform vec3 primary_color : source_color = vec3(0.92, 0.97, 1.0);
uniform vec3 secondary_color : source_color = vec3(0.28, 0.58, 1.0);
uniform float emission = 3.2;
uniform float star_shape : hint_range(0.1, 2.0, 0.01) = 0.55;
uniform float streaks_count = 14.0;

float overlay(float base, float blend) {
	float limit = step(0.5, base);
	return mix(2.0 * base * blend, 1.0 - 2.0 * (1.0 - base) * (1.0 - blend), limit);
}

void vertex() {
	if (expand_burst) {
		float pop = mix(0.45, 1.35, 1.0 - pow(1.0 - progress, 2.4));
		VERTEX *= pop;
	}
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(
		MAIN_CAM_INV_VIEW_MATRIX[0] * length(MODEL_MATRIX[0]),
		MAIN_CAM_INV_VIEW_MATRIX[1] * length(MODEL_MATRIX[1]),
		MAIN_CAM_INV_VIEW_MATRIX[2] * length(MODEL_MATRIX[2]),
		MODEL_MATRIX[3]);
	MODELVIEW_NORMAL_MATRIX = mat3(MODELVIEW_MATRIX);
}

void fragment() {
	if (effect_fade <= 0.005 || (expand_burst && progress >= 1.0)) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;

	vec2 uv = UV * 2.0 - 1.0;
	float r = length(uv);
	if (r > 1.0) discard;

	vec2 auv = abs(uv);
	float decay = expand_burst ? mix(1.0, 0.65, progress) : 0.9;
	float star_dist = clamp(pow(auv.x, star_shape * decay) + pow(auv.y, star_shape * decay), 0.0, 2.0);
	float star = smoothstep(0.95, 0.45, star_dist);

	float angle = atan(uv.x, uv.y);
	float s1 = sin(angle * streaks_count + TIME * 10.0);
	float s2 = sin(angle * (streaks_count * 1.6) - TIME * 14.0);
	float streaks = smoothstep(0.25, 0.95, overlay(s1, s2)) * pow(max(1.0 - r, 0.0), 1.6);

	float core = exp(-r * r * 11.0);
	float value = clamp(core + star * 0.95 + streaks * 0.55, 0.0, 1.4);
	float fade = expand_burst ? (1.0 - smoothstep(0.3, 1.0, progress)) * effect_fade : effect_fade;

	ALBEDO = mix(secondary_color, primary_color, clamp(value * 0.85, 0.0, 1.0)) * emission;
	ALPHA = clamp(value * fade, 0.0, 1.0);
}
