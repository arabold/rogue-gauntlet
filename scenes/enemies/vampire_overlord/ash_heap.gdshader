// A heap of ash on the floor: it piles up with `amount` and blows away as that falls again.
shader_type spatial;
render_mode depth_draw_opaque, cull_disabled, specular_disabled;
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

uniform float amount : hint_range(0.0, 1.0) = 0.0;
uniform float height = 0.4;
uniform vec3 light_ash : source_color = vec3(0.95, 0.92, 0.88);
uniform vec3 dark_ash : source_color = vec3(0.5, 0.47, 0.45);
varying float pile;
varying vec2 at;

// The shared noise is the same with x and y swapped, which would mirror the heap: the offset keeps them apart.
float ash_noise(vec2 uv, float layer) { return toon_noise3(vec3(uv.x, uv.y + 37.0, layer)); }

// The mesh lies on y = 0 and its UV spans it once.
float ash_height(vec2 uv) {
	// Noise frays the outline, so the ash lies as it fell rather than in a round dome.
	float away = length(uv - 0.5) * 2.0;
	away = min(1.0, away * (0.6 + ash_noise(uv * 5.0, 7.3) * 0.6 + ash_noise(uv * 13.0, 2.1) * 0.45));
	float lumps = ash_noise(uv * 4.0, 1.7);
	float mound = pow(max(0.0, 1.0 - away), 1.6) + lumps * 0.45 * (1.0 - away) - 0.05 - away * 0.03;
	return (mound - (1.0 - amount) * 1.2) * height;
}

void vertex() {
	at = UV;
	pile = ash_height(UV);
	float e = 0.02;
	vec2 slope = vec2(ash_height(UV + vec2(e, 0.0)) - pile, ash_height(UV + vec2(0.0, e)) - pile) / (e * 3.2);
	VERTEX.y += pile;
	NORMAL = normalize(vec3(-slope.x, 1.0, -slope.y));
}

void fragment() {
	float grain = ash_noise(at * 18.0, 4.0) * 0.45 + ash_noise(at * 75.0, 9.0) * 0.55;
	// It thins out into loose flecks towards the edge.
	if (pile < grain * grain * 0.22) discard;
	ALBEDO = mix(dark_ash, light_ash, clamp(grain * 0.7 + pile * 0.7, 0.0, 1.0));
	ROUGHNESS = 1.0;
}
