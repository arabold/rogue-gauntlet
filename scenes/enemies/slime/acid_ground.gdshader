shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

uniform float effect_fade = 1.0;
uniform bool is_trail = false;
varying float opacity;
uniform float wave_front = 1.0;

void vertex() {
	opacity = is_trail ? INSTANCE_CUSTOM.r : effect_fade;
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p);
	if (opacity <= 0.0 || r > wave_front || area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	// World-space noise makes overlapping trail stamps read as one continuous slick.
	vec2 flow = is_trail ? (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xz * 0.62 : p;
	float swirl = toon_fbm3(vec3(flow * 4.0, TIME * 0.52));
	float folds = toon_noise3(vec3(flow * 12.0, TIME * 0.37));
	float edge = wave_front - r - 0.13 + 0.18 * (swirl - 0.5) + 0.13 * (folds - 0.5);
	float body = smoothstep(-0.02, is_trail ? 0.21 : 0.0, edge);
	float rim = is_trail ? 0.0 : 1.0 - smoothstep(0.0, 0.048, edge);
	vec3 liquid = mix(vec3(0.022, 0.051, 0.002), vec3(0.14, 0.25, 0.005), smoothstep(0.25, 0.8, swirl));
	if (is_trail) liquid += vec3(0.043, 0.084, 0.0);
	liquid += vec3(0.28, 0.40, 0.02) * (rim + 0.32 * smoothstep(0.67, 0.77, folds));

	// Bubbles swell, catch a small highlight and burst into expanding rings.
	vec2 grid = flow * 5.2;
	float seed = toon_hash3(vec3(floor(grid), 3.0));
	float age = fract(TIME * (0.55 + seed * 0.4) + seed * 17.0);
	vec2 q = fract(grid) - 0.5 + 0.38 * (vec2(seed, fract(seed * 23.0)) - 0.5);
	float radius = age * (0.12 + seed * 0.19);
	float d = length(q) - radius;
	float bubble = (1.0 - smoothstep(0.0, 0.032, abs(d))) * (1.0 - smoothstep(0.72, 1.0, age));
	float glint = 1.0 - smoothstep(0.0, 0.055, length(q + vec2(0.48) * radius));
	float foam = smoothstep(0.12, 0.35, age) * smoothstep(0.3, 0.55, seed);
	liquid += vec3(0.56, 0.73, 0.11) * foam * (bubble + glint * (1.0 - smoothstep(0.58, 0.7, age)));
	ALBEDO = liquid;
	ALPHA = opacity * body * (0.54 + 0.29 * max(rim, bubble));
}
