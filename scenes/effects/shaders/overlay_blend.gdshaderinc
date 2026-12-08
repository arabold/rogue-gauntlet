// Overlay blend of one channel onto another, as in image editors: darkens below mid grey and brightens above it, so a
// streak or noise layer adds contrast to a glow without washing it out.
float overlay(float base, float blend) {
	float limit = step(0.5, base);
	return mix(2.0 * base * blend, 1.0 - 2.0 * (1.0 - base) * (1.0 - blend), limit);
}
