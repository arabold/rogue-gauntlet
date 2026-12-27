// A teleporting body comes apart in motes, from the feet up unless told otherwise. Both teleport passes cut the same pixels, so the depth of a
// part that is gone never hides what stands behind it.
#ifndef TELEPORT_DISSOLVE_GDSHADERINC
#define TELEPORT_DISSOLVE_GDSHADERINC
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Off, the body only fades, as an arriving monster's spawn fade does.
uniform bool dissolves = false;
// How far the body's height decides what goes first, over `body_height` metres; the rest is up to the grain.
uniform float sweep = 0.32;
uniform float body_height = 2.0;
// It crumbles from the head down instead of the feet up.
uniform bool from_top = false;
varying vec3 body;

// How far this point still is from dissolving at `amount`: gone at 0 and below.
float dissolve_left(vec3 at, float amount) {
	float grain = toon_noise3(at * 5.5) * 0.62 + toon_noise3(at * 15.0 + 4.0) * 0.38;
	float height = clamp(at.y / body_height, 0.0, 1.0);
	return grain + (from_top ? 1.0 - height : height) * sweep - mix(-0.02, 1.02 + sweep, smoothstep(0.22, 1.0, amount));
}
#endif
