shader_type particles;
render_mode disable_velocity, disable_force;

// The bank of dust Tremor's wave throws up: every puff is loosed at once and given its own place around the ring and
// depth within the bank, then rides the bank's radius outward each frame, so the bank rolls out behind the stone lip as
// one billowing ring rather than a trail of puffs left where the front passed. Drawn with the soft cloud material, which
// reads CUSTOM.x as a puff's spin and CUSTOM.y as its age. Needs local coordinates.
uniform float count = 64.0;
uniform float bank_radius = 1.0;
// How deep the bank is, from the puffs trailing behind to those rolling ahead.
uniform float thickness = 0.8;
uniform float puff_size = 1.4;
// 0 is gone, 1 the full bank.
uniform float density = 1.0;

float bank_hash(float n) { return fract(sin(n * 12.9898) * 43758.5453); }

// A puff's transform at its place in the ring: <depth> and <bulk> are its own random draws (CUSTOM.z and CUSTOM.w).
mat4 place(float seed, float age, float depth_draw, float bulk) {
	float angle = (seed + (bank_hash(seed * 7.7) - 0.5) * 0.9) / count * TAU;
	// Adjacent puffs rise in groups and curl back over the low, fast dust at the outside.
	float billow = 0.5 + 0.28 * sin(angle * 7.0 + age * 3.0) + 0.22 * sin(angle * 13.0 - age * 4.0);
	float roll = age * 6.0 + depth_draw * TAU;
	float depth = (depth_draw - 0.5) * thickness + cos(roll) * 0.22;
	float radius = max(0.3, bank_radius + depth - 0.45 * billow);
	float height = 0.18 + bulk * 0.46 + sin(roll) * 0.16 - depth * 0.18 + age * 0.48;
	float size = puff_size * mix(0.52, 1.18, bulk) * (0.66 + billow * 0.72) * mix(0.83, 1.28, age);
	return mat4(vec4(size, 0.0, 0.0, 0.0), vec4(0.0, size, 0.0, 0.0), vec4(0.0, 0.0, size, 0.0),
		vec4(cos(angle) * radius, height, sin(angle) * radius, 1.0));
}

void start() {
	float seed = float(INDEX) + 0.5;
	CUSTOM = vec4(bank_hash(seed * 1.7) * TAU, 0.0, bank_hash(seed * 3.1), bank_hash(seed * 5.3));
	TRANSFORM = place(seed, 0.0, CUSTOM.z, CUSTOM.w);
	COLOR = vec4(1.0, 1.0, 1.0, 0.0);
}

void process() {
	CUSTOM.y = clamp(CUSTOM.y + DELTA / max(LIFETIME, 0.001), 0.0, 1.0);
	if (CUSTOM.y >= 1.0) ACTIVE = false;
	TRANSFORM = place(float(INDEX) + 0.5, CUSTOM.y, CUSTOM.z, CUSTOM.w);
	CUSTOM.x += DELTA * (CUSTOM.z - 0.5) * 2.8;
	float shade = mix(0.62, 0.99, CUSTOM.w);
	COLOR = vec4(vec3(shade), smoothstep(0.0, 0.06, CUSTOM.y) * density);
}
