// Shared smooth energy ribbon body for toon_ribbon (blended) and toon_ribbon_glow (additive). UV.x runs from
// the travelling head to the fading tail: a noise-broken mask shapes soft-edged tongues, and heat glides
// smoothly across the element's colour ramp. A spell's wake draws it on a Trail3D, which it faces to the camera.
#include "res://scenes/effects/shaders/trail_billboard.gdshaderinc"
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

uniform sampler2D noise_texture : repeat_enable, filter_linear;
uniform sampler2D color_ramp : source_color, filter_linear, repeat_disable;
uniform float brightness = 1.8;
// Shifts the ribbon up the ramp; hot inner ribbons use a positive bias.
uniform float heat_bias = 0.0;
uniform float opacity = 1.0;
uniform float effect_fade = 1.0;
uniform float animation_speed = 1.0;
uniform bool closed_loop = false;

void vertex() {
	trail_billboard(VERTEX, NORMAL, CUSTOM0, MODELVIEW_MATRIX);
	float t = TIME * animation_speed;
	if (closed_loop) {
		float angle = UV.x * 6.2831853;
		float flicker = 0.5 + 0.5 * sin(angle * 13.0 - t * 8.0 + sin(angle * 7.0 + t * 3.0) * 1.4);
		VERTEX.y += max(VERTEX.y, 0.0) * flicker * 1.5;
	}
}

void fragment() {
	if (effect_fade <= 0.005) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	float t = TIME * animation_speed;
	float along = UV.x;
	float across = abs(UV.y * 2.0 - 1.0);
	float fade = closed_loop ? 1.0 : pow(1.0 - along, 1.25) * smoothstep(0.0, 0.06, along);
	float n;
	float detail;
	if (closed_loop) {
		vec2 ring_flow = vec2(cos(along * 6.2831853), sin(along * 6.2831853)) * 2.4 + vec2(t * 0.25, -t * 0.4) + UV.y;
		n = texture(noise_texture, ring_flow).r;
		detail = texture(noise_texture, ring_flow * 1.9).g;
	} else {
		vec2 flow = vec2(along * 2.8 + t * 1.8, UV.y * 1.5);
		n = texture(noise_texture, flow).r;
		detail = texture(noise_texture, flow * 1.9 + vec2(-t * 0.8, 0.37)).g;
	}
	float tongues = smoothstep(0.08, 0.85, n * 0.65 + detail * 0.35 + (closed_loop ? 0.15 : (1.0 - across) * 0.35));
	float edge = pow(clamp(1.0 - across, 0.0, 1.0), 1.35);
	float mask = fade * edge * tongues;
	if (mask <= 0.015) discard;
	float heat = pow(clamp(1.0 - across, 0.0, 1.0), 1.9) * smoothstep(0.15, 0.8, n + 0.25);
	float filament = pow(max(0.0, sin(UV.y * 30.0 + n * 2.0 - along * 9.0 + t * 7.0)), 10.0);
	ALBEDO = toon_hdr(color_ramp, 0.18 + heat * 0.68 + filament * 0.22 + heat_bias, brightness, 1.1);
	ALPHA = smoothstep(0.02, 0.56, mask) * opacity * COLOR.a * effect_fade;
}
