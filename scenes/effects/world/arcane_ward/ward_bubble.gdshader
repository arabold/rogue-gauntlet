shader_type spatial;
render_mode unshaded, blend_add, cull_back, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// An arcane bubble that never hides who stands in it: light gathers in a thin rim and in a few strokes gliding near it,
// and the middle stays clear. Now and then one crooked arc runs across it. As it starts, the bubble snaps shut from the
// floor up behind a bright edge, then settles.
uniform float envelope = 1.0;
uniform float effect_time = 0.0;
uniform float phase = 0.0;
uniform vec4 rim_color : source_color = vec4(0.58, 0.28, 1.0, 1.0);
uniform vec4 light_color : source_color = vec4(0.86, 0.72, 1.0, 1.0);
uniform float brightness = 1.25;
// Seconds the bubble takes to close.
uniform float closing = 0.34;
// Seconds between the arcs that run over it, and how long one lasts.
uniform float arc_every = 2.3;
uniform float arc_life = 0.55;
varying vec3 point;

void vertex() {
	point = normalize(VERTEX);
}

vec3 random_axis(float seed) {
	float z = toon_hash1(seed) * 2.0 - 1.0;
	float a = toon_hash1(seed + 3.1) * TAU;
	return vec3(sqrt(1.0 - z * z) * vec2(cos(a), sin(a)), z).xzy;
}

// Distance from a circle on the sphere and the angle along it.
vec2 circle(vec3 p, vec3 axis, float lift) {
	vec3 side = normalize(cross(axis, abs(axis.y) < 0.9 ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0)));
	return vec2(dot(p, axis) - lift, atan(dot(p, cross(axis, side)), dot(p, side)));
}

// A stroke tapering at both ends whose middle stands at `head` along its circle.
float stroke(vec2 c, float head, float span, float width) {
	float along = abs(mod(c.y - head + PI, TAU) - PI) / span;
	float w = width * (1.0 - along);
	return along >= 1.0 ? 0.0 : 1.0 - smoothstep(w * 0.45, w, abs(c.x));
}

void fragment() {
	vec3 p = normalize(point);
	float shut = clamp(effect_time / closing, 0.0, 1.0);
	float level = mix(-1.05, 1.1, shut * shut * (3.0 - 2.0 * shut));
	if (p.y > level || envelope <= 0.004) discard;
	float flash = exp(-max(effect_time - closing * 0.6, 0.0) * 4.2);
	float edge = 1.0 - clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0);
	float rim = pow(edge, 7.0) * (0.62 + 0.38 * sin(p.y * 5.0 + p.x * 3.0 + effect_time * 1.3 + phase));
	float haze = pow(edge, 2.6) * 0.2 * (0.45 + 1.1 * toon_noise3(p * 3.2 + vec3(phase, -effect_time * 0.45, effect_time * 0.2)));
	float near_rim = smoothstep(0.22, 0.62, edge);
	float strokes = 0.0;
	if (near_rim > 0.0) {
		for (int i = 0; i < 4; i++) {
			float f = float(i);
			vec3 axis = random_axis(f * 7.7 + floor(phase * 10.0));
			vec2 c = circle(p, axis, mix(-0.35, 0.35, toon_hash1(f + 2.0)));
			strokes = max(strokes, stroke(c, effect_time * mix(0.5, 0.95, toon_hash1(f + 5.0)) + f * 2.1, 0.8, 0.026));
		}
	}
	strokes *= near_rim;
	float beat = effect_time / arc_every + fract(phase);
	float age = fract(beat) * arc_every / arc_life;
	float arc = 0.0, arc_glow = 0.0;
	if (age < 1.0) {
		float seed = floor(beat) * 13.7 + phase;
		vec2 c = circle(p, random_axis(seed), (toon_hash1(seed + 1.0) - 0.5) * 0.7);
		float jump = floor(effect_time * 15.0) * 0.61;
		c.x += (toon_zigzag(c.y * 7.0, seed + jump) - 0.5) * 0.13 + (toon_zigzag(c.y * 19.0, seed + jump + 4.0) - 0.5) * 0.045;
		float head = toon_hash1(seed + 2.0) * TAU + age * 2.4;
		float life = smoothstep(0.0, 0.12, age) * (1.0 - smoothstep(0.7, 1.0, age));
		arc = stroke(c, head, 1.05, 0.02) * life;
		arc_glow = stroke(c, head, 1.1, 0.085) * life;
	}
	float seam = (1.0 - smoothstep(0.0, 0.09, level - p.y)) * step(shut, 0.999);
	vec3 light = rim_color.rgb * (rim * (0.5 + 2.7 * flash) + haze * (1.0 + 2.0 * flash) + arc_glow * 0.32 + strokes * 0.4);
	light += light_color.rgb * (strokes * (0.65 + 1.5 * flash) + arc * 1.7 + seam * 1.8 + rim * flash * 1.2);
	ALBEDO = light * brightness;
	ALPHA = envelope;
}
