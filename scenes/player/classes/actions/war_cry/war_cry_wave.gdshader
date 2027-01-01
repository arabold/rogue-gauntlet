shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"
#include "res://scenes/effects/world/resonance.gdshaderinc"

// The cry rolling over the floor: shimmering waves that leave the hero one after another, the first at the wave front,
// and fade at the edge of what they reach. Author the mesh as a flat quad two metres wide.
uniform vec4 wave_color : source_color = vec4(1.0, 0.1, 0.06, 1.0);
uniform vec4 crest_color : source_color = vec4(1.0, 0.66, 0.52, 1.0);
uniform float brightness = 1.9;
uniform float lag = 0.17;
uniform float progress = 0.0;
uniform float wave_front = 0.0;
uniform float effect_fade = 1.0;
const int WAVES = 3;

void vertex() {
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	if (effect_fade <= 0.005 || area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	vec2 p = (UV - 0.5) * 2.0;
	float light = 0.0;
	for (int i = 0; i < WAVES; i++) {
		float radius = wave_front - float(i) * lag;
		if (radius <= 0.06) continue;
		light += resonance(p, radius * 0.94, progress, float(i) * 2.3, radius * 0.75) * (1.0 - 0.22 * float(i));
	}
	if (light <= 0.003) discard;
	ALBEDO = mix(wave_color.rgb, crest_color.rgb, smoothstep(0.35, 1.3, light)) * light * brightness;
	ALPHA = effect_fade;
}
