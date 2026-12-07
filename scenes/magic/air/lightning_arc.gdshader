shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/magic/air/lightning.gdshaderinc"

// Sharp Diablo-2 style electric bolt: blinding white razor core with crackling micro-flicker and indigo-cyan bloom.
uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float effect_fade = 1.0;
uniform float brightness = 2.4;
uniform float core_width = 0.16;

void fragment() {
	if (effect_fade <= 0.005) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;

	float flicker = 0.85 + 0.15 * sin(UV.x * 42.0 + TIME * 55.0);
	float d = abs(UV.y * 2.0 - 1.0);
	float end_taper = smoothstep(0.0, 0.08, UV.x) * (1.0 - smoothstep(0.92, 1.0, UV.x));
	float core = (1.0 - smoothstep(core_width * 0.5, core_width, d)) * effect_fade * flicker * mix(0.6, 1.0, end_taper);
	float glow = pow(1.0 - d, 2.5) * effect_fade * flicker;

	ALBEDO = lightning_hdr(core, glow, brightness);
	ALPHA = lightning_alpha(core, glow);
}
