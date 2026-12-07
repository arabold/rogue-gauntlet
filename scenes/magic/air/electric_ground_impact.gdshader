shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"

uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float effect_fade = 1.0;
uniform vec3 primary_color : source_color = vec3(0.90, 0.97, 1.0);
uniform vec3 secondary_color : source_color = vec3(0.24, 0.55, 1.0);
uniform float emission = 3.0;
uniform float impact_frequency = 4.0;
uniform float grow_amount : hint_range(0.0, 1.0, 0.01) = 0.65;

void vertex() {
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	if (effect_fade <= 0.005 || progress >= 1.0) discard;
	vec2 centered_uv = UV * 2.0 - 1.0;
	float radius = length(centered_uv);
	if (radius > 1.0) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;

	float angle = atan(centered_uv.x, centered_uv.y);
	float t = floor(TIME * 14.0);
	float wave1 = (sin(angle * impact_frequency + radius * 3.0 + t * 1.7) * 0.5 + 0.5) * 2.0;
	float wave2 = (sin(angle * impact_frequency * 1.76 - radius * 2.5 - t * 2.3) * 0.5 + 0.5) * 1.5;
	float wave3 = sin(angle * impact_frequency * 3.14 + radius * 4.0 + t) * 0.5 + 0.5;
	float wave4 = (sin(angle * (impact_frequency * 10.0 + 1.0) - radius * 5.0) * 0.5 + 0.5) * 0.35;
	float wave = wave1 + wave2 + wave3 + wave4;

	float ring_radius = mix(0.18, 0.85, 1.0 - pow(1.0 - min(progress * 2.2, 1.0), 2.0)) * grow_amount;
	float band = abs(radius - ring_radius + (wave - 2.5) * 0.055);
	float ring = exp(-pow(band / 0.075, 2.0));

	float spokes = pow(clamp((wave - 2.6) / 2.4, 0.0, 1.0), 2.0) * smoothstep(0.92, 0.15, radius);
	float core = exp(-radius * radius * 8.0) * (1.0 - smoothstep(0.0, 0.4, progress));

	float value = clamp(ring + spokes * 0.85 + core, 0.0, 1.3);
	float fade = (1.0 - smoothstep(0.35, 1.0, progress)) * effect_fade;

	ALBEDO = mix(secondary_color, primary_color, clamp(value, 0.0, 1.0)) * emission;
	ALPHA = clamp(value * fade, 0.0, 1.0);
}
