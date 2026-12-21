// Distribute tiny glints along the wave, each following its own arc as it fades.
float rim_glints(float angle, float distance_from_crest, float time) {
	float cell = angle * (144.0 / TAU);
	float id = mod(floor(cell), 144.0);
	vec3 seed = fract(vec3(id) * vec3(0.1031, 0.11369, 0.13787));
	seed += dot(seed, seed.yzx + 33.33);
	vec3 offset = fract((seed.xxy + seed.yzz) * seed.zyx);
	float life = time * 5.2 + offset.z * TAU;
	float x = (fract(cell) - 0.25 - offset.x * 0.5) * 0.036;
	float y = distance_from_crest - (offset.y - 0.5) * 0.16 - 0.021 * sin(life);
	return (1.0 - smoothstep(0.001, 0.006, length(vec2(x, y)))) * pow(0.5 + 0.5 * cos(life), 3.0);
}

// Signed distance from the advancing crest. Fold the fine threads back into
// the wave so its bright stretches can move independently of the radius.
float resonance(vec2 p, float radius, float time, float phase, float travel) {
	float r = length(p);
	float d = r - radius;
	if (abs(d) > 0.26) return 0.0;

	float a = atan(p.y, p.x + 0.00001) + phase;
	float fold = sin(5.0*a + time*2.7) + 0.52*sin(9.0*a - time*3.4);
	float drift = 0.5 + 0.5*sin(3.0*a + time*3.0 + fold);
	float shimmer = 0.5 + 0.5*sin(23.0*a + fold*4.0 - time*6.0);
	float edge = d + 0.012*fold;
	float glint = smoothstep(0.48, 1.0, drift) * (0.32 + shimmer);
	float crest = (0.11 + 0.82 * glint) * exp(-abs(edge)*104.0);
	float thread = edge + 0.034*sin(4.0*a - time*3.5 + fold);
	float curl = exp(-abs(thread)*155.0) * (0.13 + 0.40*drift);
	float haze = exp(-abs(edge)*19.0) * (0.15 + 0.24*drift);

	// Soft, combed light on the trailing side, fading into the stone.
	float streak = 0.5 + 0.5*sin(161.0*a + 24.0*d + fold*9.0 + 2.4*sin(77.0*a + time*2.0));
	float mist = smoothstep(-0.25, 0.0, edge) * (1.0 - smoothstep(-0.02, 0.03, edge));
	float wake = mist * (0.08 + 0.21*streak*shimmer) * (0.3 + drift);
	// Keep the fade pattern anchored to the wave. Each arc fades only once,
	// with the fine trailing threads lingering just behind the broken crest.
	float arc = 0.5 + 0.30*sin(5.0*a + sin(3.0*a)) + 0.14*sin(11.0*a) + 0.06*sin(29.0*a);
	float end = min(1.0, 0.70 + 0.30*arc - 0.32*edge);
	float remaining = 1.0 - smoothstep(end - 0.31, end, travel);
	float light = crest + curl + haze + wake + 1.65 * rim_glints(a, edge, time);
	return light * remaining * (1.0 - smoothstep(0.96, 1.0, r));
}
