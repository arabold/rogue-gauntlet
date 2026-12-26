shader_type spatial;
// Short claw-like streaks that snap together from both sides on one quad and interlock like a crocodile's teeth.
// A rolled bite tilts on screen.
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

#include "res://scenes/effects/combat/shaders/contact_mark.gdshaderinc"

const int STREAKS = 4;
const float START = 0.85;
// How far each side's tips reach past the middle, into the gaps of the other side.
const float OVERLAP = 0.32;
// A quarter of the spacing each way puts every streak in the middle of the other side's gap.
const float STAGGER = 0.5 / float(STREAKS);

void vertex() {
	POSITION = PROJECTION_MATRIX * facing_quad(MODELVIEW_MATRIX, VERTEX, vec3(0.0, 1.0, 0.0));
}

// One side's streaks, running down past y = 0: a bright tip that thins out into its trail, as a swoosh does. Only the
// nearest streak is worked out, so a streak must stay narrower than the gap between two.
float side(vec2 p, float tip, float tail, float shift) {
	float spread = 0.8 - 0.5 * p.y * p.y;
	float nearest = clamp(floor((p.x / spread - shift + 1.0) * 0.5 * float(STREAKS)), 0.0, float(STREAKS - 1));
	float slot = (nearest + 0.5) / float(STREAKS) * 2.0 - 1.0 + shift;
	// The outer streaks stop short, so the two sides close on an oval like jaws.
	float arc = 0.1 * slot * slot;
	float along = clamp((p.y - tip - arc) / max(tail - tip, 0.001), 0.0, 1.0);
	float width = 0.085 * pow(along, 0.6) * pow(1.0 - along, 0.35) * 1.5;
	float edge = 1.0 - smoothstep(width * 0.55, width + 0.004, abs(p.x - slot * spread));
	return edge * step(0.004, width) * pow(1.0 - along, 1.3);
}

void fragment() {
	vec2 p = vec2(UV.x * 2.0 - 1.0, 1.0 - UV.y * 2.0);
	float tip = mix(START, -OVERLAP, closing());
	float tail = mix(START, 0.25, smoothstep(0.3, 1.0, snap_factor));
	float mark = max(side(p, tip, tail, -STAGGER), side(vec2(p.x, -p.y), tip, tail, STAGGER));
	ALBEDO = mark_color(mark);
	ALPHA = mark_alpha(mark);
}
