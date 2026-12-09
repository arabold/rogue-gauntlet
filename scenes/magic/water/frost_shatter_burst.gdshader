shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"

// Tight, luminous icy-white caster release ring at the caster's feet when Flash Freeze fires.
uniform float progress = 0.0;
uniform float effect_fade = 1.0;
uniform vec4 tint : source_color = vec4(0.82, 0.96, 1.0, 1.0);
uniform float brightness = 1.35;

void vertex() {
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	float life = clamp(progress / 0.38, 0.0, 1.0);
	if (life >= 1.0 || effect_fade <= 0.005) discard;
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p);
	if (r > 1.0) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;

	float fade = (1.0 - smoothstep(0.32, 1.0, life)) * effect_fade;
	float ring_r = mix(0.28, 0.68, sqrt(life));
	float ring = exp(-pow((r - ring_r) / mix(0.11, 0.06, life), 2.0));
	float soft_core = exp(-pow(r / max(ring_r * 0.8, 0.05), 2.0)) * 0.28;

	float mask = (ring + soft_core) * fade;
	if (mask <= 0.02) discard;

	vec3 color = mix(tint.rgb, vec3(0.97, 0.99, 1.0), clamp(ring * 0.85, 0.0, 1.0));
	ALBEDO = color * brightness;
	ALPHA = clamp(mask * tint.a, 0.0, 0.88);
}
