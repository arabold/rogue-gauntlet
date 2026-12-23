shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;

uniform vec4 tint : source_color = vec4(1.0);
uniform float brightness = 1.0;
uniform float phase;
uniform float effect_time;
uniform float envelope = 1.0;
uniform int current : hint_enum("Gather","Rise","Blessing") = 0;
uniform float span = 0.4;
uniform float lift = 1.0;

// From the chest out to the tail for healing, from the feet up otherwise.
vec3 spine(float u) {
	float t = effect_time;
	float a, r, h;
	if (current == 0) {
		float reach = 1.0 - 0.86 * smoothstep(0.38, 1.08, t);
		a = phase + 2.45 * t + u * 2.32 - 0.32;
		r = 0.12 + reach * u * 3.45;
		h = 0.98 + reach * (0.23 * sin(u * TAU) - 0.34 * u);
	} else if (current == 1) {
		float rise = smoothstep(0.0, 0.43, t);
		a = phase - 4.2 * t + u * 7.5 - 0.78;
		r = (0.42 + 1.8 * sin(2.45 * u) + 0.19 * cos(u * 15.0)) * (0.5 + 0.5 * rise);
		h = 0.32 + lift * (u * u * 3.45 * rise + 0.58 * sin(u * 10.0) + u * 0.48 * cos(a))
			+ smoothstep(0.5, 1.1, t) * 1.5;
	} else {
		a = phase + t * 1.1 - u * 6.5 + 1.05;
		r = 1.13 + 0.13 * sin(u * 10.0) - 0.92 * smoothstep(0.46, 1.0, u);
		h = 0.12 + 3.85 * u;
	}
	return vec3(r * cos(a), h, r * sin(a));
}

void vertex() {
	// Give each sample a camera-facing cross section while retaining its world depth.
	float u = UV.y;
	vec3 center = (MODELVIEW_MATRIX * vec4(spine(u), 1.0)).xyz;
	vec3 tangent = mat3(MODELVIEW_MATRIX) * (spine(u + 0.005) - spine(u - 0.005));
	vec2 normal = vec2(-tangent.y, tangent.x) / max(length(tangent.xy), 0.27 * length(tangent) + 0.00001);
	center.xy += normal * span * (UV.x * 2.0 - 1.0);
	POSITION = PROJECTION_MATRIX * vec4(center, 1.0);
}

float profile(float x) {
	return exp2(-x * x);
}

void fragment() {
	float u = UV.y;
	float x = UV.x * 2.0 - 1.0;
	float speed = current == 0 ? 6.0 : (current == 1 ? -9.0 : -2.0);
	float flow = u * 12.0 + effect_time * speed + phase;
	float fade = smoothstep(0.0, 0.11, u) * (1.0 - smoothstep(0.49, 1.0, u));
	float ribbon = x - 0.23 * sin(flow);
	float thread = x + 0.46 * sin(flow * 0.78);
	float shine = 0.55 + 0.45 * cos(flow * 1.73);
	float haze = profile(x * 2.5);
	float silk = profile(ribbon * 5.0) + 0.52 * profile(thread * 7.0);
	float core = profile(ribbon * 21.0) * (0.32 + shine)
		+ profile(thread * 27.0) * 0.55;
	float fibers = pow(abs(cos(41.0 * x + 2.0 * sin(flow + x * 4.0))), 12.0);
	vec3 highlight = current == 1 ? vec3(0.16, 0.86, 1.0) : mix(tint.rgb, vec3(1.0), 0.55);
	if (current == 0) {
		core *= 1.0 + 0.85 * (1.0 - smoothstep(0.24, 0.65, u));
	}
	ALBEDO = brightness * (tint.rgb * (0.085 * haze + 0.26 * silk + 0.18 * fibers * haze)
		+ highlight * (core * 0.37 + silk * 0.04));
	// Short glints follow the same flow as the fine threads.
	float bead = fract(flow * 1.3) - 0.5;
	float offset = x - 0.62 * cos(floor(flow * 1.3) * 17.0);
	ALBEDO += mix(tint.rgb, vec3(1.0), 0.6) * profile(bead * 21.0) * profile(offset * 21.0);
	ALPHA = envelope * tint.a * fade;
}
