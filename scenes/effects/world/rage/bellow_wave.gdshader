shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://scenes/effects/world/resonance.gdshaderinc"

// A roar's shock front: shimmering waves leaving the mouth one after another along +Z and spreading as they run. Drawn
// on a flat card at the mouth.
uniform float envelope = 1.0;
uniform float effect_time = 0.0;
uniform float phase = 0.0;
uniform vec4 wave_color : source_color = vec4(1.0, 0.1, 0.06, 1.0);
uniform vec4 crest_color : source_color = vec4(1.0, 0.66, 0.52, 1.0);
uniform float brightness = 2.1;
uniform float spacing = 0.14;
uniform float travel = 0.72;
const int WAVES = 3;

void fragment() {
	// The card's far edge (+Z) is UV.y = 1.
	vec2 p = (UV - 0.5) * 2.0;
	float a = abs(atan(p.x, p.y));
	float light = 0.0;
	for (int i = 0; i < WAVES; i++) {
		float age = (effect_time - float(i) * spacing) / travel;
		if (age <= 0.0 || age >= 1.0) continue;
		float span = mix(1.5, 1.1, age);
		if (a >= span) continue;
		float radius = mix(0.08, 0.9, 1.0 - pow(1.0 - age, 1.7));
		light += resonance(p, radius, effect_time, phase + float(i) * 2.3, age)
			* (1.0 - smoothstep(span * 0.3, span, a)) * (1.0 - 0.18 * float(i));
	}
	if (light <= 0.003) discard;
	ALBEDO = mix(wave_color.rgb, crest_color.rgb, smoothstep(0.35, 1.3, light)) * light * brightness;
	ALPHA = envelope;
}
