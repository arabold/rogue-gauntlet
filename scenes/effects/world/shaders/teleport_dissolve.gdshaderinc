// A teleporting body comes apart in motes from the feet up. Both teleport passes cut the same pixels, so the depth of a
// part that is gone never hides what stands behind it.
#ifndef TELEPORT_DISSOLVE_GDSHADERINC
#define TELEPORT_DISSOLVE_GDSHADERINC
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Off, the body only fades, as an arriving monster's spawn fade does.
uniform bool dissolves = false;
varying vec3 body;

// How far this point still is from dissolving at `amount`: gone at 0 and below.
float dissolve_left(vec3 at, float amount) {
	float grain = toon_noise3(at * 5.5) * 0.62 + toon_noise3(at * 15.0 + 4.0) * 0.38;
	return grain + clamp(at.y, 0.0, 2.0) * 0.16 - mix(-0.02, 1.34, smoothstep(0.22, 1.0, amount));
}
#endif
