shader_type spatial;
render_mode cull_back, shadows_disabled;

// Thick liquids in channels, basins and the streams that feed them: glossy blood, or lava as a glowing one. Opaque, unlike the water, so it reads no
// depth and blends nothing. Lying surfaces churn slowly in broad folds; falling ones carry long streaks downward.
uniform vec3 deep_color : source_color = vec3(0.33, 0.006, 0.018);
uniform vec3 bright_color : source_color = vec3(0.62, 0.02, 0.045);
// A little of the color shines by itself, so it still reads in unlit corners.
uniform float glow : hint_range(0.0, 3.0) = 0.12;
uniform float fold_scale : hint_range(0.1, 6.0) = 1.9;
uniform float fold_speed : hint_range(0.0, 2.0) = 0.22;
uniform float fold_strength : hint_range(0.0, 1.0) = 0.3;
uniform float fall_speed : hint_range(0.0, 6.0) = 1.5;
uniform float surface_roughness : hint_range(0.0, 1.0) = 0.16;

varying vec3 world;
varying vec3 world_normal;

// Pure-ALU hash like the lava's: a lying surface draws 24 of them per pixel, and sin() is slow on phones.
float hash(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

float noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0)), u.x), u.y);
}

// Folds: noise bent by slower noise, which draws it out into curling ridges.
float folds(vec2 p, float t) {
	float bend = noise(p * 0.6 + vec2(t, -0.7 * t));
	return noise(p + vec2(bend * 2.2 - t * 0.5, bend * 1.7 + t * 0.4));
}

void vertex() {
	world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = normalize(mat3(MODEL_MATRIX) * NORMAL);
}

void fragment() {
	float height;
	float shine = glow;
	float ridge = 0.0;
	if (world_normal.y > 0.6) {
		vec2 p = world.xz * fold_scale;
		float t = TIME * fold_speed;
		height = folds(p, t);
		vec2 slope = vec2(folds(p + vec2(0.12, 0.0), t) - height, folds(p + vec2(0.0, 0.12), t) - height) / 0.12;
		// Thin bright lines where the folds meet, drawn like the pack's painted highlights.
		ridge = 1.0 - smoothstep(0.015, 0.05, abs(height - 0.56));
		NORMAL = normalize(mat3(VIEW_MATRIX) * normalize(vec3(-slope.x * fold_strength, 1.0, -slope.y * fold_strength)));
	} else {
		// Streaks run round the stream (x + z) and stretch along its fall.
		height = noise(vec2((world.x + world.z) * 22.0, world.y * 2.6 + TIME * fall_speed)) * 0.6 + 0.35;
		shine *= 2.0;
	}
	vec3 color = mix(deep_color, bright_color, smoothstep(0.25, 0.8, height));
	color += bright_color * ridge * 0.45;
	ALBEDO = color;
	EMISSION = color * shine;
	ROUGHNESS = surface_roughness;
	SPECULAR = 0.6;
}
