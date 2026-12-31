shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Air bursting outward: an open wall of pressure standing on the floor, thick and dusty at its foot and torn into
// streaks above. Author the mesh as an open cylinder of radius and height 1 around its origin; the wave widens it to `wave_front` and it
// sinks as it spreads.
uniform sampler2D noise_texture : repeat_enable, filter_linear;
uniform vec4 crest_color : source_color = vec4(0.93, 0.98, 0.98, 1.0);
uniform vec4 body_color : source_color = vec4(0.5, 0.74, 0.76, 1.0);
uniform float brightness = 1.1;
uniform float opacity : hint_range(0.0, 1.0) = 0.55;
uniform float progress = 0.0;
uniform float wave_front = 0.0;
uniform float effect_fade = 1.0;
// Metres the wall stands at its start and end.
uniform vec2 wall_height = vec2(1.15, 0.4);
// How far the wall leans outward at its top, as a share of its radius.
uniform float lean = 0.16;

varying float up;

void vertex() {
	up = VERTEX.y + 0.5;
	VERTEX.xz *= wave_front * (1.0 + lean * up);
	VERTEX.y = up * mix(wall_height.x, wall_height.y, progress);
}

void fragment() {
	if (effect_fade <= 0.005 || area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	float coarse = texture(noise_texture, vec2(UV.x * 3.0, up * 0.35 - progress * 0.8)).r;
	float fine = texture(noise_texture, vec2(UV.x * 8.0 + 0.4, up * 0.7 - progress * 1.6)).r;
	float torn = coarse * 0.6 + fine * 0.4;
	// The foot holds together, the top frays, and the whole wall tears open as it ages.
	float body = smoothstep(0.0, 0.35, torn + 0.18 - up * 0.7 - progress * 0.35);
	float foot = 1.0 - smoothstep(0.0, 0.22, up);
	float shape = body * (1.0 - smoothstep(0.7, 1.0, up));
	if (shape <= 0.01) discard;
	ALBEDO = mix(body_color.rgb, crest_color.rgb, clamp(foot * 0.8 + fine * 0.5, 0.0, 1.0)) * brightness;
	ALPHA = shape * opacity * effect_fade;
}
