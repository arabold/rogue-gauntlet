shader_type canvas_item;

// A bestiary portrait inside its kit niche: the preview's transparent render, still or live, on a lit stage with a soft
// shadow, or, while unknown, a dark shape that blurs and wavers in a drifting fog, a body sensed but not yet seen.
uniform bool unknown = false;
// Sets each unknown niche's fog apart, so neighbours never drift in step.
uniform float seed = 0.0;
// Off, the picture fills no niche: it melts into what is behind it.
uniform bool framed = true;

// The portrait's size in pixels inside the niche's frame (bestiary_slot.tscn), and its rounded corners.
const vec2 SIZE = vec2(144.0, 116.0);
const float RADIUS = 8.0;
// The unknown shape's blur, in pixels of the still, and the fog over it.
const float BLUR = 18.0;
const vec3 FOG = vec3(0.40, 0.42, 0.49);
const vec2 DISK[12] = {
	vec2(-0.326, -0.406), vec2(-0.840, -0.074), vec2(-0.696, 0.457), vec2(-0.203, 0.621),
	vec2(0.962, -0.195), vec2(0.473, -0.480), vec2(0.519, 0.767), vec2(0.185, -0.893),
	vec2(0.507, 0.064), vec2(0.896, 0.412), vec2(-0.322, -0.933), vec2(-0.792, -0.598)
};

float hash(vec2 p) {
	vec3 q = fract(vec3(p.xyx) * 0.1031);
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}

float noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0)), u.x), u.y);
}

float fbm(vec2 p) {
	return 0.55 * noise(p) + 0.3 * noise(p * 2.03 + 3.1) + 0.15 * noise(p * 4.1 + 7.7);
}

void fragment() {
	vec2 p = UV - 0.5;
	float light = 1.0 - smoothstep(0.0, 0.86, length(p - vec2(0.0, 0.23)));
	// The unknown shape is nearly black, so it needs a lighter, colder backdrop than a known portrait to be seen at all.
	vec3 stage = unknown ? mix(vec3(0.078, 0.079, 0.106), vec3(0.286, 0.292, 0.343), light)
		: mix(vec3(0.095, 0.055, 0.035), vec3(0.37, 0.255, 0.18), light);
	vec2 shadow = (p - vec2(0.0, 0.38)) * vec2(3.0, 12.0);
	stage *= 1.0 - 0.58 * exp(-dot(shadow, shadow));
	vec3 color;
	if (unknown) {
		// Fog cells are square across the niche and drift slowly; the shape is read through the same currents.
		vec2 f = p * vec2(SIZE.x / SIZE.y, 1.0) * 2.2 + vec2(seed * 7.3, seed * 3.1);
		float t = TIME * 0.1;
		vec2 warp = vec2(fbm(f + vec2(t, 0.0)), fbm(f + vec2(4.7, 1.9) - vec2(0.0, t))) - 0.5;
		// A disk turned per pixel trades the blur's ghost copies for fine grain.
		float angle = hash(UV * SIZE * 2.0) * TAU;
		mat2 turn = mat2(vec2(cos(angle), sin(angle)), vec2(-sin(angle), cos(angle)));
		vec2 centre = UV + warp * 0.025;
		float shape = 0.0;
		for (int i = 0; i < 12; i++) {
			shape += texture(TEXTURE, centre + turn * DISK[i] * BLUR * TEXTURE_PIXEL_SIZE).a;
		}
		shape *= (0.96 - 0.51 * smoothstep(0.52, 1.0, UV.y + 0.05 * sin(UV.x * 7.0))) / 12.0;
		color = mix(stage, vec3(0.03), shape);
		float mist = fbm(f * 1.1 + warp * 1.5 + vec2(-t * 1.3, t * 0.4));
		// Wisps over the shape, thickening into a ground mist.
		color = mix(color, FOG, min(0.8, 0.05 + 0.5 * smoothstep(0.3, 0.8, mist) + 0.3 * smoothstep(0.6, 1.0, UV.y)));
	} else {
		vec4 subject = texture(TEXTURE, UV);
		color = mix(stage, subject.rgb, subject.a);
	}
	vec2 q = abs(p) * SIZE - (SIZE * 0.5 - RADIUS);
	float edge = length(max(q, vec2(0.0))) - RADIUS;
	COLOR = vec4(color, framed ? 1.0 - smoothstep(-1.0, 0.0, edge) : 1.0 - smoothstep(0.22, 0.4, length(p)));
}
