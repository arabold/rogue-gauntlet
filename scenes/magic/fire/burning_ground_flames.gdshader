shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/levels/fog_of_war.gdshaderinc"

uniform sampler2D turbulence : repeat_enable, filter_linear_mipmap;
uniform sampler2D depth_texture : hint_depth_texture, filter_nearest, repeat_disable;
uniform float effect_fade = 1.0;
varying float phase;
varying float visible_flame;

void vertex() {
	// Keep each tongue rooted on its own patch of floor as the camera turns.
	vec3 anchor = MODEL_MATRIX[3].xyz;
	phase = fract(float(INSTANCE_ID) * 0.618034);
	visible_flame = 1.0 - fog_alpha(anchor.xz);
	vec3 right = normalize(vec3(INV_VIEW_MATRIX[0].x, 0.0, INV_VIEW_MATRIX[0].z));
	vec3 up = vec3(0.0, 1.0, 0.0);
	float width = length(MODEL_MATRIX[0].xyz);
	// Keep the wider Brimstone patch from stretching tongues into horizontal streaks.
	float height = (0.72 + 0.5 * phase) * length(MODEL_MATRIX[1].xyz);
	height *= clamp(sqrt(width / 1.2), 1.0, 1.3);
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(vec4(right * width, 0.0), vec4(up * height, 0.0),
		vec4(cross(right, up), 0.0), vec4(anchor, 1.0));
}

void fragment() {
	if (visible_flame < 0.01 || effect_fade < 0.005 || area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	float h = 1.0 - UV.y;
	float t = TIME * (0.72 + 0.28 * phase);
	vec2 flow = vec2(UV.x * 0.15 + phase, h * 0.15 - t * 0.25);
	float curl = texture(turbulence, flow * 0.55 + phase).r - 0.5;
	float x = UV.x * 2.0 - 1.0;
	float bent = x + h * (1.65 * curl + 0.18 * sin(phase * TAU + t * 5.0));
	float n = texture(turbulence, flow + vec2(curl * 0.125,0.0)).r;
	float detail = texture(turbulence, flow * 2.2 + vec2(0.26,t * 0.23)).r;
	float fuel = 0.96 - abs(bent) * 1.14 - h * 1.07 + 1.14 * (n - 0.5) + 0.24 * (detail - 0.5);
	// Fade into uneven tiles, steps and bodies instead of slicing off the billboard at the depth boundary.
	float depth = texture(depth_texture, SCREEN_UV).r;
	vec4 scene = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
	float contact = smoothstep(0.0, 0.29, VERTEX.z - scene.z / scene.w);
	// Vary the lower contour so overlapping tongues blend into the coal bed.
	float base = h - 0.18 * x * x + 0.12 * (detail - 0.5) + 0.07 * x * sin(phase * TAU);
	float edge = contact * smoothstep(0.045, 0.26, base)
		* (1.0 - smoothstep(0.72, 1.0, abs(x))) * (1.0 - smoothstep(0.7, 1.0, h));
	float heat = smoothstep(0.15,0.96,fuel);
	vec3 flame = mix(vec3(0.85,0.028,0.003), vec3(1.52,0.32,0.014), smoothstep(0.0,0.52,heat));
	ALBEDO = mix(flame, vec3(2.1,1.02,0.19), smoothstep(0.48,1.0,heat));
	ALPHA = smoothstep(0.09,0.28,fuel) * edge * effect_fade * visible_flame * 0.93;
}
