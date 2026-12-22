// Soft streaming energy: fine hot filaments drifting through a haze. Rage is drawn with its crimson defaults; other
// effects, such as teleports, set their own three colors.
#ifndef ENERGY_FLOW_GDSHADERINC
#define ENERGY_FLOW_GDSHADERINC
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

uniform vec4 haze_color : source_color = vec4(0.62, 0.015, 0.03, 1.0);
uniform vec4 glow_color : source_color = vec4(1.0, 0.09, 0.05, 1.0);
uniform vec4 core_color : source_color = vec4(1.0, 0.62, 0.46, 1.0);

// Filaments (x) and haze (y) of the energy at a point of its flow. `fineness` narrows the filaments.
vec2 energy_flow(vec3 p, float fineness) {
	float warp = toon_noise3(p * 0.7 + 5.0);
	vec3 q = p + vec3(warp, 0.5 * warp, -warp) * 1.5;
	float a = 1.0 - abs(toon_noise3(q) * 2.0 - 1.0);
	float b = 1.0 - abs(toon_noise3(q * 2.1 + 13.0) * 2.0 - 1.0);
	float threads = pow(a, fineness) + 0.55 * pow(b, fineness) * (0.35 + 0.65 * a);
	return vec2(threads, warp * (0.35 + 0.65 * a * a));
}

// Brightness shifts the light from the deep haze to the pale core, never through another hue.
vec3 energy_light(vec2 flow) {
	return haze_color.rgb * flow.y + glow_color.rgb * flow.x + core_color.rgb * pow(min(flow.x, 1.6), 3.0) * 0.8;
}
#endif
