shader_type spatial;
render_mode unshaded, cull_disabled, blend_add, depth_draw_never, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"

uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float effect_fade = 1.0;
uniform vec3 primary_color : source_color = vec3(0.88, 0.96, 1.0);
uniform vec3 secondary_color : source_color = vec3(0.28, 0.62, 1.0);
uniform float emission = 3.2;
uniform float streaks_frequency = 7.0;

void fragment() {
	if (effect_fade <= 0.005 || progress >= 1.0) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;

	// CylinderMesh UV.y = 0 at top, 1 at bottom; streaks rise from the ground contact up into the air.
	float h = 1.0 - UV.y;
	float snap = floor(TIME * 16.0);
	float wave1 = (sin(UV.x * TAU * streaks_frequency + snap * 1.9) * 0.5 + 0.5) * 2.0;
	float wave2 = (sin(UV.x * TAU * (streaks_frequency + 2.0) - snap * 2.7) * 0.5 + 0.5) * 2.0;
	float wave3 = sin(UV.x * TAU * (streaks_frequency * 5.0) + TIME * 12.0) * 0.5 + 0.5;
	float wave = (wave1 + wave2 + wave3) / 5.0;

	float height_reach = mix(0.25, 1.0, min(progress * 3.0, 1.0));
	float mask = smoothstep(0.0, 0.14, h) * (1.0 - smoothstep(height_reach * 0.35, height_reach, h));
	float streak = smoothstep(0.45, 0.92, wave) * mask;
	float fade = (1.0 - smoothstep(0.18, 0.85, progress)) * effect_fade;

	ALBEDO = mix(secondary_color, primary_color, streak) * emission;
	ALPHA = clamp(streak * fade, 0.0, 1.0);
}
