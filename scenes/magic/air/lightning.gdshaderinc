// Shared lightning look for the additive air shaders: a blinding white core blending through
// electric cyan into a violet-indigo outer bloom halo, with no dark toon outline.
uniform vec4 core_color : source_color = vec4(0.95, 1, 0.99, 1.0);
uniform vec4 mid_color : source_color = vec4(0.36, 0.94, 0.9, 1.0);
uniform vec4 glow_color : source_color = vec4(0.26, 0.69, 0.66, 1.0);

vec3 lightning_hdr(float core, float glow, float brightness) {
	vec3 edge = mix(glow_color.rgb, mid_color.rgb, smoothstep(0.15, 0.72, glow));
	vec3 col = mix(edge * glow, core_color.rgb * 1.8, core);
	return col * brightness;
}

float lightning_alpha(float core, float glow) {
	return clamp(max(core, glow), 0.0, 1.0);
}
