shader_type spatial;
render_mode unshaded, blend_mix, cull_back, depth_draw_never, shadows_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// A nearly solid hot flash blooms into a ball of fire that erodes into crisp tongues while it
// cools through the smooth ramp. The ground-wave variant is a broken ring of flame on the floor.
// Both cover a lot of screen, so they sample a noise texture instead of per-pixel hash noise.
uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float effect_fade = 1.0;
uniform bool ground_wave = false;
uniform sampler2D color_ramp : source_color, filter_linear, repeat_disable;
uniform sampler2D noise_texture : repeat_enable, filter_linear;
uniform float brightness = 1.75;
// Off when a motion component already scales the mesh with the effect.
uniform bool self_grow = true;
// How far the ground wave cools down the ramp as it spreads; a splash into lava stays molten.
uniform float ground_cooling = 0.6;
varying vec3 object_position;

void vertex() {
	object_position = VERTEX;
	if (self_grow) VERTEX *= mix(0.22, 1.0, 1.0 - pow(1.0 - progress, 3.0));
	if (ground_wave) POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	if (effect_fade <= 0.005 || progress >= 1.0) discard;
	float body;
	float heat;
	float fade = (1.0 - smoothstep(0.45, 1.0, progress)) * effect_fade;
	float alpha;
	if (ground_wave) {
		vec2 p = (UV - 0.5) * 2.0;
		float r = length(p);
		if (r < 0.38 || r > 1.0) discard;
		if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
		float n = texture(noise_texture, p * 1.3 + vec2(progress * 0.4, -progress * 0.3)).r * 0.7
			+ texture(noise_texture, p * 2.7 - vec2(progress * 0.6, 0.0)).g * 0.3;
		float band = exp(-pow((r - 0.72 + (n - 0.5) * 0.18) / 0.22, 2.0));
		body = band * (0.65 + 0.6 * n);
		heat = clamp(0.92 - progress * ground_cooling + (n - 0.5) * 0.35, 0.12, 1.0);
		alpha = clamp(body * fade, 0.0, 0.9);
	} else {
		if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
		vec3 d = normalize(object_position);
		float n = texture(noise_texture, d.xz * 0.9 + vec2(0.0, -progress * 0.8)).r * 0.7
			+ texture(noise_texture, d.xy * 1.3 + vec2(progress * 0.4, 0.0)).g * 0.3;
		float rim = 1.0 - abs(dot(NORMAL, VIEW));
		body = clamp((n * 0.75 + 0.45 - rim * 0.55) * (1.0 - progress * 0.65), 0.0, 1.0);
		heat = clamp(0.92 - progress * 0.85 + (n - 0.5) * 0.45 - rim * 0.25, 0.15, 1.0);
		alpha = smoothstep(0.04, 0.62, body) * fade;
	}
	ALBEDO = toon_hdr(color_ramp, heat, brightness, 1.1);
	ALPHA = alpha;
}
