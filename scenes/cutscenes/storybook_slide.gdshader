shader_type canvas_item;

uniform sampler2D plate_tex : source_color, filter_linear_mipmap, repeat_disable;
uniform sampler2D noise_tex : repeat_enable, filter_linear;
uniform vec2 viewport_size = vec2(1920.0, 1080.0);
uniform vec2 texture_size = vec2(1344.0, 756.0);
uniform int mood = 0;
uniform float elapsed = 0.0;
uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float opacity : hint_range(0.0, 1.0) = 1.0;
uniform float zoom = 1.06;
uniform vec2 pan = vec2(0.0, 0.0);

void fragment() {
	float vp_aspect = viewport_size.x / max(viewport_size.y, 1.0);
	float tex_aspect = texture_size.x / max(texture_size.y, 1.0);
	vec2 cover_scale = vp_aspect > tex_aspect
		? vec2(1.0, tex_aspect / vp_aspect)
		: vec2(vp_aspect / tex_aspect, 1.0);

	vec2 raw_uv = (UV - 0.5) * (cover_scale / max(zoom, 1.0)) + 0.5 + pan;
	vec2 plate_uv = clamp(raw_uv, vec2(0.001), vec2(0.999));

	// Mood 1 (BuriedAges): gentle water caustic ripple across the flooded lower vault band.
	vec2 sample_uv = plate_uv;
	if (mood == 1) {
		float water_band = smoothstep(0.55, 0.63, plate_uv.y) * (1.0 - smoothstep(0.75, 0.82, plate_uv.y));
		float ripple = sin(plate_uv.y * 95.0 - elapsed * 2.2) * cos(plate_uv.x * 42.0 + elapsed * 1.1);
		sample_uv.x = clamp(sample_uv.x + ripple * 0.0012 * water_band, 0.001, 0.999);
	}

	vec3 col = texture(plate_tex, sample_uv).rgb;

	// Shared subtle paper grain shimmer.
	float grain = texture(noise_tex, plate_uv * 3.4 + vec2(elapsed * 0.008, -elapsed * 0.005)).r;
	col *= 0.97 + 0.06 * grain;

	// Mood 0 (AbyssalFall): warm ember pulse on bright fissures + slowly drifting gold-ash motes.
	if (mood == 0) {
		float warm_mask = smoothstep(0.45, 0.72, col.r) * smoothstep(0.08, 0.32, col.r - col.b);
		float ember_pulse = 0.78 + 0.28 * sin(elapsed * 2.1 + plate_uv.y * 9.0 + grain * 4.0);
		col += vec3(0.28, 0.12, 0.03) * warm_mask * ember_pulse;

		float ash_field = texture(noise_tex, plate_uv * vec2(5.2, 3.6) + vec2(-elapsed * 0.018, -elapsed * 0.045)).r;
		float ash = smoothstep(0.84, 0.96, ash_field) * smoothstep(0.20, 0.85, plate_uv.y);
		col += vec3(0.26, 0.16, 0.07) * ash * 0.55;
	}

	// Mood 1 (BuriedAges): subtle cool shimmer on flooded vault + creeping dark abyssal mist at bottom.
	if (mood == 1) {
		float water_band = smoothstep(0.56, 0.64, plate_uv.y) * (1.0 - smoothstep(0.75, 0.82, plate_uv.y));
		float cool_mask = smoothstep(0.02, 0.18, col.b - col.r * 0.65) * water_band;
		float shimmer = texture(noise_tex, vec2(plate_uv.x * 6.0 + elapsed * 0.05, plate_uv.y * 9.0 - elapsed * 0.025)).r;
		col += vec3(0.08, 0.16, 0.18) * cool_mask * smoothstep(0.52, 0.92, shimmer);

		float mist_noise = texture(noise_tex, plate_uv * vec2(2.6, 2.0) + vec2(elapsed * 0.024, -elapsed * 0.008)).r;
		float abyss_band = smoothstep(0.68, 0.96, plate_uv.y);
		col = mix(col, col * 0.42 + vec3(0.025, 0.022, 0.02), abyss_band * mist_noise * 0.45);
	}

	// Mood 2 (SurfaceAwakening): flickering amber lanterns/fissures + pale-dark mist drifting over the cracked road.
	if (mood == 2) {
		float lantern_mask = smoothstep(0.52, 0.80, col.r) * smoothstep(0.10, 0.36, col.r - col.b);
		float flicker = 0.82 + 0.24 * sin(elapsed * 5.2 + plate_uv.x * 16.0) * cos(elapsed * 3.1 + grain * 5.0);
		col += vec3(0.32, 0.16, 0.04) * lantern_mask * flicker;

		float road_zone = smoothstep(0.42, 0.58, plate_uv.x)
			* smoothstep(0.42, 0.54, plate_uv.y)
			* (1.0 - smoothstep(0.76, 0.88, plate_uv.y));
		float road_mist = texture(noise_tex, plate_uv * vec2(3.2, 2.4) + vec2(-elapsed * 0.035, elapsed * 0.012)).r;
		col += vec3(0.14, 0.12, 0.09) * road_zone * smoothstep(0.48, 0.88, road_mist) * 0.42;
	}

	// Mood 3 (DawnReturn): soft diagonal golden sunbeam sweep + faint rising cyan-gold wisp sparkles above the keep.
	if (mood == 3) {
		float sky_mask = 1.0 - smoothstep(0.36, 0.62, plate_uv.y);
		float ray_coord = plate_uv.x * 1.15 - plate_uv.y * 0.85;
		float rays = 0.5 + 0.5 * sin(ray_coord * 14.0 - elapsed * 0.45);
		float ray_noise = texture(noise_tex, vec2(ray_coord * 2.5 + elapsed * 0.015, plate_uv.y * 1.5)).r;
		col += vec3(0.24, 0.18, 0.08) * sky_mask * rays * ray_noise * 0.32;

		float keep_sky = smoothstep(0.48, 0.64, plate_uv.x) * (1.0 - smoothstep(0.30, 0.48, plate_uv.y));
		float wisp_spark = texture(noise_tex, plate_uv * vec2(6.5, 4.5) + vec2(elapsed * 0.01, elapsed * 0.055)).r;
		col += vec3(0.14, 0.24, 0.24) * keep_sky * smoothstep(0.72, 0.95, wisp_spark) * 0.48;
	}

	// Mood 4 (PeacefulDaylight): gentle warm sunlit sky sheen with zero dark mist or embers.
	if (mood == 4) {
		float sky_mask = 1.0 - smoothstep(0.45, 0.72, plate_uv.y);
		float ray_coord = plate_uv.x * 1.15 - plate_uv.y * 0.85;
		float rays = 0.5 + 0.5 * sin(ray_coord * 14.0 - elapsed * 0.45);
		float ray_noise = texture(noise_tex, vec2(ray_coord * 2.5 + elapsed * 0.015, plate_uv.y * 1.5)).r;
		col += vec3(0.22, 0.16, 0.07) * sky_mask * rays * ray_noise * 0.28;
	}

	// Mood 5 (DyingDusk): daylight drains from the horizon as the sky cools and darkens across the beat.
	if (mood == 5) {
		float dusk_t = smoothstep(0.06, 0.92, progress);
		float sky_band = 1.0 - smoothstep(0.20, 0.72, plate_uv.y);
		col = mix(col, col * vec3(0.46, 0.44, 0.50), dusk_t * 0.58);
		col *= 1.0 - sky_band * dusk_t * 0.34;
	}

	// Mood 6 (ReturningLight): desolate wasteland starts cold and dim, then warms gently along the far horizon.
	if (mood == 6) {
		float wake_t = smoothstep(0.18, 0.96, progress);
		float horizon_band = (1.0 - smoothstep(0.22, 0.68, plate_uv.y));
		col = mix(col * vec3(0.68, 0.70, 0.76), col, wake_t);
		col += vec3(0.14, 0.11, 0.05) * horizon_band * wake_t;
	}

	// Soft parchment radial vignette and darker lower fifth for overlaid Alegreya serif captions.
	vec2 centered = UV - 0.5;
	float radial = clamp(dot(centered, centered) * 1.55, 0.0, 1.0);
	float bottom_scrim = smoothstep(0.66, 0.94, UV.y);
	float shade = 1.0 - radial * 0.28;
	col *= shade;
	col = mix(col, vec3(0.035, 0.026, 0.018), bottom_scrim * 0.25);

	// Mood 7 (EndlessDark): fades the town/clouds into pitch black while keeping ONLY the twin glowing eyes bright.
	if (mood == 7) {
		float black_t = smoothstep(0.34, 0.84, progress);
		vec2 eye_region = smoothstep(vec2(0.34, 0.14), vec2(0.40, 0.19), plate_uv)
			* (1.0 - smoothstep(vec2(0.60, 0.26), vec2(0.66, 0.31), plate_uv));
		float eye_zone = eye_region.x * eye_region.y;
		float luma = dot(col, vec3(0.299, 0.587, 0.114));
		float warm = smoothstep(0.02, 0.10, col.r - col.b);
		float eye_mask = eye_zone * smoothstep(0.20, 0.44, luma) * (0.35 + 0.65 * warm);
		float eye_pulse = 1.0 + 0.10 * sin(elapsed * 2.6);
		vec3 kept_eyes = col * (1.0 + 0.45 * black_t) * eye_pulse;
		col = mix(col, kept_eyes * eye_mask, black_t);
	}

	COLOR = vec4(col, opacity);
}
