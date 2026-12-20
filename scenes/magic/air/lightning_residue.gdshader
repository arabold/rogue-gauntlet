shader_type spatial;
render_mode unshaded, cull_disabled, blend_add, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"
#include "res://scenes/magic/air/lightning.gdshaderinc"

// The static a lightning strike leaves on a body, drawn on an open mantle around it: a few long arcs roll round and over
// the body, jittering as they go, each dying and striking again elsewhere. The body hides the mantle's far side, so the
// arcs wrap round it. As the envelope dies fewer arcs strike and those that do run shorter, until the charge is spent.
uniform float envelope = 1.0;
uniform float effect_time = 0.0;
uniform float phase = 0.0;
uniform float brightness = 2.4;
// The mantle's mean circumference and height in metres, so the arcs keep their shape on any mantle.
uniform vec2 mantle_size = vec2(3.7, 1.7);
// Share of the circumference an arc rolls round in one life.
uniform float crawl = 0.3;
// How often the arcs' kinks jump, per second.
uniform float crackle_rate = 14.0;
uniform float charge : hint_range(0.0, 1.0) = 0.0;
const int ARCS = 5;

// Pull in at the shins, flare around the shoulders, and break up the outline at grazing angles.
void vertex() {
	float h = 1.0 - UV.y;
	float contour = 0.9 + 0.21 * smoothstep(0.26, 0.67, h) - 0.19 * smoothstep(0.77, 1.0, h);
	float ripple = sin(6.0 * PI * UV.x + h * 17.0 + phase + floor(effect_time * 7.0));
	VERTEX.xz *= contour + 0.07 * ripple;
}

// A short return stroke crawls down the armour in sharp steps. Hold its route for a few crackles,
// then pick a new contact point. The fork follows the same bend before peeling away.
vec2 discharge(vec2 uv, float age, float seed, float jitter) {
	float y = 1.0 - uv.y;
	float head = smoothstep(0.0, 0.24, age);
	float tail = smoothstep(0.28, 0.86, age);
	float fade = smoothstep(tail - 0.14, tail + 0.06, y) * (1.0 - smoothstep(head, head + 0.08, y));
	float lean = (toon_hash1(seed + 2.1) - 0.5) * 0.54;
	float centre = toon_hash1(seed) + lean * y + 0.06 * sin(y * 7.0 + seed);
	float kink = (toon_zigzag(y * 11.0, seed + jitter) - 0.5) * 0.095;
	kink += (toon_zigzag(y * 23.0, seed + jitter + 1.8) - 0.5) * 0.033;
	float x = fract(uv.x - centre - kink + 0.5) - 0.5;
	float split = max(0.0, y - 0.36);
	float branch = abs(x + sign(lean) * split * 0.37 + kink * split) * 1.65 + split * 0.022;
	float spur = max(0.0, 0.66 - y);
	float secondary = abs(x - sign(lean) * spur * 0.32 - kink * spur) * 1.9 + spur * 0.065;
	float d = min(abs(x), min(branch, secondary)) * mantle_size.x;
	float width = mix(0.024, 0.034, charge) * (1.0 - y * 0.36);
	return vec2(1.0 - smoothstep(0.006, width, d), 1.0 - smoothstep(width, width * 3.2, d)) * fade;
}

void fragment() {
	if (envelope <= 0.004) discard;
	float height = 1.0 - UV.y;
	vec2 p = vec2(UV.x, height) * mantle_size;
	float crackle = floor(effect_time * crackle_rate);
	float core = 0.0;
	float glow = 0.0;
	for (int i = 0; i < ARCS; i++) {
		float arc = float(i) + phase * 3.1;
		float clock = effect_time * (1.0 + 0.28 * charge) / mix(0.4, 0.75, toon_hash1(arc + 0.5)) + toon_hash1(arc);
		float seed = arc * 31.0 + floor(clock) * 7.3;
		if (toon_hash1(seed) > envelope * (1.1 + 0.68 * charge)) continue;
		float age = fract(clock);
		float span = mix(0.9, 1.8, toon_hash1(seed + 2.0)) * mix(0.55, 1.0 + 0.22 * charge, envelope);
		float roll = (toon_hash1(seed + 5.0) < 0.5 ? -1.0 : 1.0) * crawl * mantle_size.x * age;
		float centre = toon_hash1(seed + 1.0) * mantle_size.x + roll;
		// Across the arc, wrapped round the mantle's seam.
		float x = mod(p.x - centre + mantle_size.x * 0.5, mantle_size.x) - mantle_size.x * 0.5;
		float t = x / span + 0.5;
		if (t <= 0.0 || t >= 1.0) continue;
		float rise = mix(0.49, 1.48, toon_hash1(seed + 3.0));
		float tilt = (toon_hash1(seed + 4.0) - 0.5) * 0.9;
		float bow = sin(PI * t) * (toon_hash1(seed + 6.0) - 0.5) * 0.5;
		float jag = (toon_zigzag(t * span / 0.13, seed + crackle * 3.7) - 0.5) * 0.16;
		float distance_to_arc = abs(p.y - (rise + tilt * x + bow + jag));
		float life = smoothstep(0.0, 0.08, age) * (1.0 - smoothstep(0.65, 1.0, age));
		float width = (0.026 + 0.007 * charge) * sin(PI * t) + 0.0001;
		core = max(core, (1.0 - smoothstep(width * 0.35, width, distance_to_arc)) * life);
		glow = max(glow, (1.0 - smoothstep(width, width * 3.0 + 0.013, distance_to_arc)) * 0.7 * life);
	}
	// Offset the second path by half a turn so a strike can be seen from either side.
	float cycle = effect_time * (2.1 + 0.8 * charge) + phase;
	for (int i = 0; i < 2; i++) {
		float beat = cycle + float(i) * 0.27;
		float seed = floor(beat) * 7.1 + phase;
		if (toon_hash1(seed + 9.0) > envelope * (1.2 + charge)) continue;
		vec2 stroke = discharge(vec2(UV.x + 0.5 * float(i), height), fract(beat), seed, crackle);
		core = max(core, stroke.x);
		glow = max(glow, stroke.y * 0.85);
	}
	// The mantle's rims fade out; each crackle flashes a little brighter or dimmer.
	float rims = smoothstep(0.0, 0.12, height) * (1.0 - smoothstep(0.85, 1.0, height));
	float facing = smoothstep(0.025, 0.32, abs(dot(NORMAL, VIEW)));
	float strength = facing * rims * mix(0.64, 1.0, envelope) * mix(0.7, 1.0, toon_hash1(crackle + phase));
	if (max(core, glow) * strength <= 0.003) discard;
	ALBEDO = lightning_hdr(core, max(core, glow), brightness) * strength;
	ALPHA = lightning_alpha(core, glow) * strength;
}
