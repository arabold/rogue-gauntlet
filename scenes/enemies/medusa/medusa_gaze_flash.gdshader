shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, fog_disabled;

uniform float progress = 0.0;
uniform float effect_fade = 1.0;
uniform vec3 core : source_color = vec3(0.94, 0.86, 1.0);
uniform vec3 corona : source_color = vec3(0.58, 0.24, 1.0);
varying vec2 point;
varying float span;

void vertex() {
	// Pad both ends in world units so close casts keep the same glint size.
	span = max(length(MODEL_MATRIX[0].xyz), 0.001);
	VERTEX.x *= (span + 1.6) / span;
	VERTEX.y *= 1.6;
	point = vec2((VERTEX.x + 0.5) * span, VERTEX.y);
}

float glint(vec2 p) {
	vec2 a = abs(p);
	return exp(-8.0 * length(p)) + exp(-a.x * 4.5 - a.y * 65.0) + exp(-a.y * 8.0 - a.x * 50.0);
}

float jag(float t) {
	float k = floor(t);
	return mix(fract(sin(k * 34.1) * 517.0), fract(sin((k + 1.0) * 34.1) * 517.0), fract(t)) - 0.5;
}

void fragment() {
	float u = clamp(point.x / span, 0.0, 1.0);
	float front = smoothstep(0.0, 0.30, progress);
	float bolt = smoothstep(-0.02, 0.0, point.x) * (1.0 - smoothstep(span * front, span * front + 0.07, point.x));
	float bend = sin(u * PI) * (0.16 * jag(point.x * 4.0 + floor(progress * 5.0)) + 0.05 * jag(point.x * 14.0));
	float d = abs(point.y - bend);
	float origin = glint(point) * (1.0 - smoothstep(0.1, 0.6, progress));
	float tip = glint(point - vec2(front * span, 0.0)) * smoothstep(0.0, 0.18, progress);
	float spark = origin + tip;
	ALBEDO = core * (bolt * (1.0 - smoothstep(0.008, 0.026, d)) + spark * 0.5)
		+ corona * (bolt * exp(-16.0 * d) + spark) * 1.8;
	ALPHA = effect_fade;
}
