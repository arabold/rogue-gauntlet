shader_type spatial;
render_mode unshaded, shadows_disabled;
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// The projectile pivot turns its local +Z into the tangent of the lob.
uniform bool droplet = false;
varying vec3 fluid;
varying float neck;

void vertex() {
	fluid = VERTEX;
	neck = 0.0;
	if (!droplet) {
		float beat = TIME * 14.0;
		float wobble = sin(beat + VERTEX.z * 4.0);
		float t = clamp(0.5 - VERTEX.z * 0.5, 0.0, 1.0);
		neck = smoothstep(0.38, 1.0, t);
		VERTEX.xy *= vec2(1.0 + 0.12 * wobble, 1.0 - 0.12 * wobble) * 0.32 * (1.0 - 0.82 * neck);
		VERTEX.xy += vec2(sin(beat + 9.0 * t), cos(beat * 0.7 + 7.0 * t)) * (0.014 + 0.07 * neck);
		VERTEX.z = 0.34 * VERTEX.z - neck * neck * (0.58 + 0.14 * sin(beat));
	}
}

void fragment() {
	vec3 n = normalize(NORMAL);
	float rim = pow(1.0 - abs(dot(n, VIEW)), 2.4);
	float specular = pow(max(0.0, dot(n, normalize(vec3(-0.43, 0.53, 0.74)))), 46.0);
	float swirl = toon_fbm3(fluid * 2.2 + vec3(0.0, TIME * 1.7, TIME * 2.4));
	vec3 acid = mix(vec3(0.039, 0.092, 0.001), vec3(0.25, 0.51, 0.006), smoothstep(0.34, 0.7, swirl));
	ALBEDO = acid + vec3(0.48, 0.78, 0.045) * (rim + 0.16 * neck) + vec3(1.8, 2.1, 1.1) * specular;
}
