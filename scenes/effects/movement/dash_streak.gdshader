// The motion-blur smear behind a dodging or rushing actor, drawn on a camera-facing Trail3D about the body's height. It
// grows out of the body instead of covering it, thins and fades toward the tail, and carries speed lines of uneven reach
// along the motion.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://scenes/effects/shaders/trail_billboard.gdshaderinc"

uniform vec4 streak_color : source_color = vec4(0.72, 0.69, 0.59, 0.58);
/// Speed lines across the smear's height.
uniform float line_count = 7.0;
/// The faint body of the smear between its speed lines.
uniform float haze = 0.35;

void vertex() {
	trail_billboard(VERTEX, NORMAL, CUSTOM0, MODELVIEW_MATRIX);
}

void fragment() {
	float along = UV.x; // 0 at the actor, 1 at the tail
	float across = UV.y * 2.0 - 1.0;
	float body = smoothstep(0.0, 0.2, along) * pow(1.0 - along, 1.4);
	float edge = 1.0 - smoothstep(0.25, 1.0, abs(across));
	float lanes = UV.y * line_count;
	float lane = floor(lanes);
	float reach = mix(0.35, 1.0, fract(sin(lane * 78.233 + 12.9898) * 43758.5453));
	float line = smoothstep(0.1, 0.4, fract(lanes)) * (1.0 - smoothstep(0.6, 0.9, fract(lanes)))
		* (1.0 - smoothstep(reach * 0.7, reach, along));
	float alpha = COLOR.a * body * edge * mix(haze, 1.0, line);
	if (alpha < 0.01) discard;
	ALBEDO = streak_color.rgb;
	ALPHA = alpha * streak_color.a;
}
