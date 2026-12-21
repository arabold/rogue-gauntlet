shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, fog_disabled;

uniform float progress = 0.0;
uniform float effect_fade = 1.0;
uniform vec3 core : source_color = vec3(1.0, 0.94, 0.97);
uniform vec3 corona : source_color = vec3(0.92, 0.34, 0.58);
varying vec2 point;
varying float span;

void vertex() {
	span = max(length(MODEL_MATRIX[0].xyz), 0.001);
	VERTEX.x *= (span + 1.2) / span;
	VERTEX.y *= 1.4;
	point = vec2((VERTEX.x + 0.5) * span, VERTEX.y);
}

float glint(vec2 p) {
	vec2 a = abs(p);
	return exp(-7.0 * length(p)) + exp(-a.x * 4.5 - a.y * 55.0) + exp(-a.y * 8.0 - a.x * 40.0);
}

void fragment() {
	float u = clamp(point.x / span, 0.0, 1.0);
	float front = smoothstep(0.0, 0.16, progress);
	float beam_mask = smoothstep(-0.02, 0.0, point.x) * (1.0 - smoothstep(span * front, span * front + 0.08, point.x));
	float shimmer = 0.025 * sin(point.x * 9.0 - TIME * 28.0) * sin(u * PI);
	float d = abs(point.y - shimmer);
	float half_core = mix(0.035, 0.015, progress);
	float line_core = beam_mask * (1.0 - smoothstep(half_core, half_core + 0.03, d));
	float line_glow = beam_mask * exp(-10.5 * d) * (0.85 + 0.25 * sin(point.x * 5.0 - TIME * 22.0));
	float origin = glint(point) * (1.0 - smoothstep(0.25, 0.85, progress));
	float tip = glint(point - vec2(front * span, 0.0)) * smoothstep(0.05, 0.22, progress);
	float flare = origin * 0.9 + tip * 1.1;
	ALBEDO = core * (line_core + flare * 0.65) + corona * (line_glow + flare) * 1.9;
	ALPHA = effect_fade;
}
