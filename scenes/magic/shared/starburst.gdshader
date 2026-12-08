shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/overlay_blend.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Camera-facing starburst: a four-point star over a hot core, crossed by two counter-turning fans of streaks.
// A burst (expand_burst) pops open and fades out over progress; a held star stays, faded only by effect_fade
// (spell timelines) or envelope (world effects), and may pulse. phase offsets a world effect's spin and pulse.
uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float effect_fade = 1.0;
uniform float envelope = 1.0;
uniform float phase = 0.0;
uniform bool expand_burst = true;
uniform vec3 primary_color : source_color = vec3(1.0);
uniform vec3 secondary_color : source_color = vec3(1.0);
uniform float emission = 3.0;
// Star arm thinness: lower exponents draw slimmer arms. A burst's arms thin further as it opens.
uniform float star_shape : hint_range(0.1, 2.0, 0.01) = 0.55;
uniform float star_strength = 0.95;
uniform float core_strength = 1.0;
uniform float streaks1_count = 14.0;
uniform float streaks2_count = 22.4;
uniform float streak_strength = 0.55;
// Turn rate of the first streak fan in radians per second; the second turns the other way, 1.4 times as fast.
uniform float streak_speed = 10.0;
// Brightness swing of a slow 5 Hz shimmer: 0 holds steady.
uniform float pulse : hint_range(0.0, 1.0) = 0.0;

void vertex() {
	if (expand_burst) VERTEX *= mix(0.45, 1.35, 1.0 - pow(1.0 - progress, 2.4));
	MODELVIEW_MATRIX = VIEW_MATRIX * toon_billboard(MODEL_MATRIX, MAIN_CAM_INV_VIEW_MATRIX, 0.0);
	MODELVIEW_NORMAL_MATRIX = mat3(MODELVIEW_MATRIX);
}

void fragment() {
	float fade = effect_fade * envelope * (expand_burst ? 1.0 - smoothstep(0.3, 1.0, progress) : 1.0);
	if (fade <= 0.005) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;

	vec2 uv = UV * 2.0 - 1.0;
	float r = length(uv);
	if (r > 1.0) discard;

	vec2 auv = abs(uv);
	float arm = star_shape * (expand_burst ? mix(1.0, 0.65, progress) : 1.0);
	float star = smoothstep(0.95, 0.45, clamp(pow(auv.x, arm) + pow(auv.y, arm), 0.0, 2.0));

	float angle = atan(uv.x, uv.y);
	float spin = TIME * streak_speed + phase;
	float s1 = sin(angle * streaks1_count + spin);
	float s2 = sin(angle * streaks2_count - spin * 1.4 - phase);
	float streaks = smoothstep(0.2, 0.95, overlay(s1, s2)) * pow(max(1.0 - r, 0.0), 1.5);

	float core = exp(-r * r * 11.0);
	float value = core * core_strength + star * star_strength + streaks * streak_strength;
	value = clamp(value * (1.0 - pulse + pulse * sin(TIME * 5.0 + phase)), 0.0, 1.5);

	ALBEDO = mix(secondary_color, primary_color, clamp(value * 0.85, 0.0, 1.0)) * emission;
	ALPHA = clamp(value * fade, 0.0, 1.0);
}
