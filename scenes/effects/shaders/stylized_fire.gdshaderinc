// The game's fire look, after Minionsart's stylized fire (https://twitter.com/minionsart/status/1132593681452683264):
// camera-facing particle blobs whose round mask is eroded by panning world-space noise as the particle's color ramp
// lowers its alpha, so flames break up and shrink instead of fading. Torches, braziers, hearths, candles, lava flames
// and burning ground all draw through it; tune a fire with its material and particle ramps, not a copy of this code.

// This texture must be seamless.
uniform sampler2D noise_texture;
// Round, black and white, so particles never show their square shape.
uniform sampler2D texture_mask;
uniform float emission_intensity = 2.0;
uniform float time_scale = 3.0;
uniform vec2 texture_scale = vec2(1.0);
uniform float edge_softness = 0.1;

// The world point the noise pans across (xyz) and how squarely the billboard faces the x axis (w), which picks the
// noise plane. Assign it in vertex() from stylized_fire_noise_frame().
varying vec4 fire_noise_frame;

// A view-facing billboard at origin, size wide, turned by the particle's angle.
mat4 stylized_fire_billboard(mat4 inverse_view, vec3 origin, float size, float depth_size, float angle) {
	mat4 world = mat4(normalize(inverse_view[0]) * size, normalize(inverse_view[1]) * size,
			normalize(inverse_view[2]) * depth_size, vec4(origin, 1.0));
	return world * mat4(vec4(cos(angle), -sin(angle), 0.0, 0.0), vec4(sin(angle), cos(angle), 0.0, 0.0),
			vec4(0.0, 0.0, 1.0, 0.0), vec4(0.0, 0.0, 0.0, 1.0));
}

vec4 stylized_fire_noise_frame(mat4 billboard, vec3 vertex, vec3 normal) {
	return vec4((billboard * vec4(vertex, 1.0)).xyz,
			abs(dot(normalize((billboard * vec4(normal, 0.0)).xyz), vec3(1.0, 0.0, 0.0))));
}

// The particle's mask at uv. A fragment whose mask + erosion_alpha <= 1 is eroded whatever the noise: discard it
// before stylized_fire_alpha() samples the noise.
float stylized_fire_mask(vec2 uv) {
	return texture(texture_mask, uv).r;
}

// Coverage of a fragment whose particle ramp alpha is erosion_alpha: the noise, panned over time so holes do not sit
// still in world space, keeps only its brightest parts as the alpha drops, with a soft stylized edge.
float stylized_fire_alpha(vec4 frame, float mask, float erosion_alpha, float time) {
	vec2 pan = vec2(0.2, 1.0) * (-time * time_scale);
	// Sampled on the world xy and zy planes, blended by which one the billboard faces.
	float noise_xy = texture(noise_texture, frame.xy * texture_scale + pan).r;
	// The offset keeps the zy plane from mirroring the xy one when the view sits between same-sign x and z axes.
	float noise_zy = texture(noise_texture, frame.zy * texture_scale + pan + vec2(0.7, 0.3)).r;
	float noise = mix(noise_xy, noise_zy, clamp(frame.w, 0.0, 1.0));
	return smoothstep(0.0, edge_softness, clamp(noise * mask + erosion_alpha - 1.0, 0.0, 1.0));
}

// Unshaded fire ignores EMISSION, so its intensity and an ambient offset fold into the albedo.
vec3 stylized_fire_color(vec3 particle_color) {
	return particle_color * (emission_intensity + 0.35);
}
