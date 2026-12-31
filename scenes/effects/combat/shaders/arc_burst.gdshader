shader_type spatial;
// Lightning leaping off a struck body: one quad along the burst (-Z of its node), turned to face the camera, on which a few
// jagged bolts fork out from the contact and jump to a new path several times before they die. HitEffect drives age and seed.
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, fog_disabled;

uniform vec4 core : source_color = vec4(0.95, 1.0, 1.0, 1.0);
uniform vec4 halo : source_color = vec4(0.3, 0.75, 1.0, 1.0);
uniform float energy : hint_range(0.0, 12.0) = 2.6;
uniform float fan : hint_range(0.1, 3.0) = 1.1;
uniform float width : hint_range(0.001, 0.05) = 0.009;
instance uniform float age : hint_range(0.0, 1.0) = 1.0;
instance uniform float seed = 0.0;

const int BOLTS = 5;
const float JUMPS = 5.0;

float hash(float n) { return fract(sin(n * 127.1 + seed * 311.7) * 43758.5453); }
// Straight runs between random kinks, as lightning bends.
float kinks(float x, float lane) {
	float i = floor(x);
	return mix(hash(i + lane), hash(i + 1.0 + lane), fract(x)) - 0.5;
}

void vertex() {
	float size = length(MODEL_MATRIX[2].xyz);
	vec3 along = -normalize(MODEL_MATRIX[2].xyz);
	vec3 side = cross(INV_VIEW_MATRIX[2].xyz, along);
	side = length(side) > 0.05 ? normalize(side) : INV_VIEW_MATRIX[0].xyz;
	vec3 world = MODEL_MATRIX[3].xyz + (along * (UV.x - 0.25) + side * (UV.y - 0.5)) * size;
	POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(world, 1.0);
}

void fragment() {
	vec2 p = vec2(UV.x - 0.25, UV.y - 0.5);
	float jump = floor(age * JUMPS);
	float needle = 0.0, glow = 0.0;
	for (int i = 0; i < BOLTS; i++) {
		float lane = float(i) * 17.0 + jump * 53.0;
		float angle = ((float(i) + hash(lane)) / float(BOLTS) - 0.5) * 2.0 * fan;
		vec2 heading = vec2(cos(angle), sin(angle));
		float reach = mix(0.22, 0.5, hash(lane + 3.0));
		float x = dot(p, heading) / reach;
		float y = dot(p, vec2(-heading.y, heading.x));
		if (x < 0.0 || x > 1.0) continue;
		y -= (kinks(x * 5.0, lane) * 0.13 + kinks(x * 13.0, lane + 7.0) * 0.045) * smoothstep(0.0, 0.2, x);
		float w = width * (1.0 - x * 0.75);
		needle = max(needle, smoothstep(w, w * 0.4, abs(y)));
		glow = max(glow, pow(max(0.0, 1.0 - abs(y) / (w * 6.0)), 2.0) * (1.0 - x));
	}
	// Each jump flares up and dims before the next.
	float flicker = mix(1.0, 0.35, fract(age * JUMPS)) * (1.0 - age * age);
	ALBEDO = (core.rgb * needle + halo.rgb * glow * 0.6) * energy;
	ALPHA = clamp(needle + glow * 0.5, 0.0, 1.0) * flicker;
}
