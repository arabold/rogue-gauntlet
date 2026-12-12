shader_type spatial;
render_mode blend_mix, depth_draw_always, cull_back, shadows_disabled;

// Animated molten lava on a sunken basin surface: domain-warped dark basalt crust plates drifting over blazing
// orange-red magma and hot yellow-white veins, with glowing shoreline heat where lava meets rock. Bubbles boil up
// all over it: each swells as a glowing dome with a dark stretched rim, then pops in a hot ring.
uniform vec3 crust_color : source_color = vec3(0.16, 0.09, 0.08);
uniform vec3 magma_color : source_color = vec3(0.95, 0.28, 0.04);
uniform vec3 core_color : source_color = vec3(1.0, 0.82, 0.26);
uniform float flow_scale : hint_range(0.1, 4.0) = 0.62;
uniform float flow_speed : hint_range(0.0, 1.0) = 0.08;
uniform float crust_threshold : hint_range(0.0, 1.0) = 0.50;
uniform float emission_strength : hint_range(0.0, 4.0) = 1.85;
uniform float shore_glow_width : hint_range(0.0, 0.8) = 0.22;
// World size of one bubble's cell: each cell holds at most one bubble, so only the cell under a pixel is looked up.
uniform float bubble_cell : hint_range(0.4, 4.0) = 1.5;
// Share of cells that boil at all.
uniform float bubble_density : hint_range(0.0, 1.0) = 0.3;
// Seconds a bubble takes to swell and pop, varied per cell between these two; it rests as long again before the next.
uniform vec2 bubble_period = vec2(1.4, 3.2);
uniform sampler2D depth_texture : hint_depth_texture, filter_nearest, repeat_disable;

varying vec2 world_xz;

// Pure-ALU 2D hash (avoids transcendental sin() bottlenecks on Mobile GPUs).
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

float fbm2(vec2 p) {
	mat2 rot = mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8));
	return 0.62 * noise(p) + 0.34 * noise(rot * p * 1.92 + vec2(4.1, 7.3));
}

float fbm3(vec2 p) {
	mat2 rot = mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8));
	float v = 0.55 * noise(p);
	p = rot * p * 1.92 + vec2(4.1, 7.3);
	v += 0.264 * noise(p);
	p = rot * p * 1.92 + vec2(4.1, 7.3);
	return v + 0.127 * noise(p);
}

void vertex() {
	world_xz = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
}

// The bubble in this pixel's cell: x is its glow (the swelling dome and the ring it pops into), y the dark rim of
// skin stretched around the dome. Every bubble, wobble and ring included, stays inside its cell.
vec2 bubble(vec2 world) {
	vec2 cell = floor(world / bubble_cell);
	if (hash(cell) > bubble_density) return vec2(0.0);
	float period = mix(bubble_period.x, bubble_period.y, hash(cell + 7.7));
	float life = fract(TIME / (period * 2.0) + hash(cell + 3.1)) * 2.0;
	if (life >= 1.0) return vec2(0.0);
	vec2 local = fract(world / bubble_cell) - 0.5 - (vec2(hash(cell + 17.3), hash(cell + 41.9)) - 0.5) * 0.16;
	float d = length(local);
	// A lumpy outline: the radius wanders with a noise sampled around the bubble's center.
	float wobble = noise(local / max(d, 1e-4) * 1.7 + cell * 3.1 + TIME * 0.9);
	float swell = smoothstep(0.0, 0.8, life);
	float r = mix(0.04, mix(0.14, 0.26, hash(cell + 11.1)), swell) * (0.88 + 0.24 * wobble);
	float pop = smoothstep(0.8, 1.0, life);
	float dome = (1.0 - smoothstep(r * 0.7, r, d)) * (1.0 - pop);
	float rim = smoothstep(r * 0.55, r * 0.9, d) * (1.0 - smoothstep(r * 0.9, r * 1.1, d)) * (1.0 - pop);
	float ring = (1.0 - smoothstep(0.0, 0.06, abs(d - r * (1.0 + pop * 0.35)))) * pop * (1.0 - pop) * 3.0;
	return vec2(max(dome * mix(0.35, 0.9, swell) * (1.0 - 0.6 * d / r), ring), rim * swell);
}

void fragment() {
	float d = texture(depth_texture, SCREEN_UV).r;
	vec2 zw = INV_PROJECTION_MATRIX[2].zw * d + INV_PROJECTION_MATRIX[3].zw;
	float behind_z = zw.x / zw.y;
	float thickness = max(VERTEX.z - behind_z, 0.0);
	float shore = 1.0 - smoothstep(0.0, shore_glow_width, thickness);

	vec2 p = world_xz * flow_scale;
	float t = TIME * flow_speed;
	vec2 warp = vec2(fbm2(p + vec2(t, -0.7 * t)), fbm2(p + vec2(-0.6 * t, 0.9 * t) + vec2(5.2, 1.3)));
	float field = fbm3(p * 1.15 + warp * 1.45 - vec2(t * 0.5, t * 0.35));
	float pulse = 0.88 + 0.12 * sin(TIME * 1.6 + warp.x * 6.28);

	// Bright molten veins where the noise ridge peaks; cooled dark basalt plates in the troughs.
	float molten = smoothstep(crust_threshold - 0.18, crust_threshold + 0.16, field);
	float hot = smoothstep(crust_threshold + 0.14, crust_threshold + 0.34, field);
	// Bright molten meniscus hugging rocky shores and protruding basalt rocks.
	float edge_heat = shore * (0.65 + 0.35 * molten);
	float heat = clamp(molten + edge_heat * 0.55, 0.0, 1.0);
	float core = clamp(hot + shore * 0.35, 0.0, 1.0);
	// Bubbles rise only through molten patches, never through cooled crust or the thin shore.
	vec2 boil = vec2(0.0);
	float boiling = (1.0 - shore) * smoothstep(0.25, 0.75, molten);
	if (boiling > 0.0) boil = bubble(world_xz) * boiling;
	heat = clamp(heat * (1.0 - boil.y * 0.7) + boil.x, 0.0, 1.0);
	core = clamp(core * (1.0 - boil.y) + boil.x * 0.8, 0.0, 1.0);

	vec3 base = mix(crust_color, magma_color, heat);
	vec3 glowing = mix(base, core_color, core) * pulse;
	ALBEDO = mix(crust_color, glowing, 0.55);
	EMISSION = mix(vec3(0.0), glowing * emission_strength, smoothstep(0.18, 0.85, heat));
	ALPHA = 1.0;
	ROUGHNESS = mix(0.88, 0.32, heat);
	SPECULAR = 0.25;
}
