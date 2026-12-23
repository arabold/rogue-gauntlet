shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

instance uniform float strand = 0.0;
instance uniform float travel = 0.0;
uniform sampler2D color_ramp : source_color, filter_linear, repeat_disable;
uniform float length_m = 2.29;
uniform float radius = 0.215;
uniform float turns = 1.57;

// The projectile pivot faces +Z. Rotate the second strip by half a turn around it.
vec3 helix(float u) {
	float angle = TAU * turns * u - travel * 1.42 + 0.32 * sin(9.0 * u + travel + strand);
	float r = radius * (1.0 - 0.56 * u) * smoothstep(0.0, 0.14, u);
	return vec3(r * cos(angle), r * sin(angle), -u * length_m);
}

void vertex() {
	float u = UV.y;
	vec3 p = (MODELVIEW_MATRIX * vec4(helix(u), 1.0)).xyz;
	vec3 tangent = mat3(MODELVIEW_MATRIX) * (helix(u + 0.005) - helix(u - 0.005));
	vec2 side = vec2(-tangent.y, tangent.x) / max(length(tangent.xy), 0.004);
	p.xy += side * (UV.x * 2.0 - 1.0) * 0.153;
	POSITION = PROJECTION_MATRIX * vec4(p, 1.0);
}

void fragment() {
	float u = UV.y;
	float x = UV.x * 2.0 - 1.0;
	float flow = u * 19.0 - travel * 3.0 + strand * 2.7;
	float line = x + 0.14 * sin(flow);
	float wisp = x - 0.48 * sin(flow * 1.4);
	float core = exp2(-line * line * (24.0 + u * 130.0));
	float halo = exp2(-x * x * 5.0);
	float thread = exp2(-wisp * wisp * 125.0);
	float glint = fract(flow * 0.34) - 0.5;
	float sparkle = exp2(-glint * glint * 485.0 - wisp * wisp * 88.0);
	float fade = smoothstep(0.0, 0.29, travel - u * length_m) * (1.0 - smoothstep(0.26, 1.0, u));
	ALBEDO = toon_hdr(color_ramp, 0.42 + (0.53 - 0.13 * strand) * core, 1.0, 0.42)
		* (0.36 * halo + 0.73 * core + 0.74 * thread) + vec3(1.0, 0.56, 1.5) * sparkle;
	ALPHA = fade * (1.0 - 0.35 * u);
}
