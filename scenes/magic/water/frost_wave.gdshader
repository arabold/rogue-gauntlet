shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Crisp faceted glacial frost sheet: hexagonal crystalline edge, straight radial ice fractures,
// and an inner frost ring without swirling distortion.
uniform sampler2D color_ramp : source_color, filter_linear, repeat_disable;
// Fraction of the gameplay radius the wave has reached, fed by its timeline's WaveFront so hits follow the drawn front.
uniform float wave_front = 0.0;
// Plane distance (0 centre, 1 border) at which the gameplay radius lies.
uniform float wave_edge = 0.875;
uniform float effect_fade = 1.0;
uniform float brightness = 0.75;

void vertex() {
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p);
	float front = wave_front * wave_edge;
	if (r > front + 0.06 || effect_fade <= 0.005) discard;
	float angle = atan(p.y, p.x);
	float hex = abs(cos(angle * 3.0)) * 0.035;
	float edge = front + hex;
	if (r > edge) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	float n = toon_fbm3(vec3(p * 4.5, 0.0));
	float fractures = pow(abs(sin(angle * 6.0)), 22.0) * smoothstep(0.08, 0.25, r) * (1.0 - smoothstep(edge - 0.04, edge, r));
	float inner_ring = 1.0 - smoothstep(0.0, 0.055, abs(r - front * 0.65));
	float rim = 1.0 - smoothstep(0.0, 0.06, edge - r);
	float glint = smoothstep(0.58, 0.82, n);
	vec3 color = toon_ramp(color_ramp, clamp(0.42 + glint * 0.22 + fractures * 0.26 + max(rim, inner_ring * 0.65) * 0.32, 0.0, 1.0));
	float boost = mix(0.06, 0.72, max(rim, max(fractures * 0.85, inner_ring * 0.65)));
	float fade = smoothstep(0.0, 0.4, effect_fade);
	ALBEDO = color * (1.0 + boost * brightness);
	ALPHA = clamp(0.22 + glint * 0.2 + fractures * 0.35 + inner_ring * 0.25 + rim * 0.55, 0.0, 0.88) * fade;
}
