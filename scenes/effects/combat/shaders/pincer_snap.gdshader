shader_type spatial;
// Two curved pincers in the claw marks' look that swing shut around whoever is struck, like an ant's or a spider's
// mandibles. They hinge on the attacker's side and point along the attack.
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

#include "res://scenes/effects/combat/shaders/contact_mark.gdshaderinc"

const vec2 HINGE = vec2(0.3, -0.72);
const float LENGTH = 1.4;
// Radians a pincer bows outward, and how far toward the tip the bow sits (above 1), so the tip hooks inward.
const float BOW = 0.3;
const float HOOK = 1.7;
const float WIDTH = 0.1;
// Radians each pincer swings out from the middle, and past it once shut, so the tips cross.
const float OPEN = 0.45;
const float CROSSED = 0.25;

void vertex() {
	POSITION = PROJECTION_MATRIX * facing_quad(MODELVIEW_MATRIX, VERTEX, vec3(0.0, 0.0, -1.0));
}

// The right pincer: a leading edge that thins toward its hinge and melts into the trail of its swing, which reaches back to
// the angle `trail`.
float pincer(vec2 p, float angle, float trail) {
	p -= HINGE;
	float reach = length(p) / LENGTH;
	float along = clamp(reach, 0.0, 1.0);
	float behind = atan(p.x, p.y) - angle - BOW * sin(PI * pow(along, HOOK));
	float slope = BOW * PI * HOOK * pow(along, HOOK) * cos(PI * pow(along, HOOK));
	float off = abs(behind) * reach * LENGTH / sqrt(1.0 + slope * slope);
	float width = WIDTH * pow(along, 0.5) * pow(1.0 - along, 0.6) * 1.9;
	// Crisp on the leading side only: a rim on both sides reads as a solid thing instead of a swing.
	float edge = (1.0 - smoothstep(0.0, behind < 0.0 ? width * 0.5 : width * 2.2, off)) * step(0.004, width);
	float swept = step(0.0, behind) * clamp(1.0 - behind / max(trail - angle, 0.001), 0.0, 1.0);
	// The trail tapers with the pincer, so it ends in the tip rather than on a hard rim.
	float wake = swept * swept * 0.45 * (1.0 - smoothstep(0.8, 1.0, reach));
	return max(edge, wake) * smoothstep(0.05, 0.7, along) * step(reach, 1.0);
}

void fragment() {
	vec2 p = vec2(UV.x * 2.0 - 1.0, 1.0 - UV.y * 2.0);
	float angle = mix(OPEN, -CROSSED, closing());
	float trail = mix(OPEN, -CROSSED, smoothstep(0.2, 0.75, snap_factor));
	float mark = max(pincer(p, angle, trail), pincer(vec2(-p.x, p.y), angle, trail));
	ALBEDO = mark_color(mark);
	ALPHA = mark_alpha(mark);
}
