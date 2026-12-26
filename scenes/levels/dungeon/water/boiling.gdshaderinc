// Value noise and the bubbles that swell and pop on a thick liquid, lava or goo. Drawn into the surface itself, so they
// cost no particles and no overdraw.
// World size of one bubble's cell: each cell holds at most one bubble, so only the cell under a pixel is looked up.
uniform float bubble_cell : hint_range(0.4, 4.0) = 1.5;
// Share of cells that boil at all.
uniform float bubble_density : hint_range(0.0, 1.0) = 0.3;
// Seconds a bubble takes to swell and pop, varied per cell between these two; it rests as long again before the next.
uniform vec2 bubble_period = vec2(1.4, 3.2);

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
