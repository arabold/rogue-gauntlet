shader_type spatial;
render_mode unshaded, blend_add, cull_back, depth_draw_never, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"
#include "res://scenes/magic/air/lightning.gdshaderinc"

uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float effect_fade = 1.0;
uniform sampler2D noise_texture : repeat_enable, filter_linear;
uniform vec2 noise_scale = vec2(2.0, 2.0);
uniform float brightness = 2.6;
uniform float strike_rate = 14.0;
uniform float arc_width = 0.032;

varying vec3 object_direction;

void vertex() {
	object_direction = normalize(VERTEX);
}

void fragment() {
	if (effect_fade <= 0.005) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;

	float strike = floor(TIME * strike_rate);
	float core = 0.0;
	float glow = 0.0;
	for (int k = 0; k < 4; k++) {
		float seed = strike * 1.43 + float(k) * 7.9;
		float lane = (float(k) + 0.5) / 4.0 + (toon_hash1(seed) - 0.5) * 0.22;
		float d = abs(UV.y - lane - (toon_zigzag(UV.x * 16.0, seed) - 0.5) * 0.16) / arc_width;
		float piece = step(0.35, toon_zigzag(UV.x * 3.0, seed + 5.0));
		core = max(core, (1.0 - smoothstep(0.2, 0.42, d)) * piece);
		glow = max(glow, pow(max(0.0, 1.0 - d * 0.5), 2.0) * piece);
	}

	float tex_noise = texture(noise_texture, UV * noise_scale + vec2(TIME * 0.5, -TIME * 0.4)).r;
	float n = toon_noise3(object_direction * 4.5 + vec3(0.0, 0.0, strike * 0.71));
	float vein = pow(1.0 - abs(n * 2.0 - 1.0), 12.0) * smoothstep(0.25, 0.8, tex_noise);
	float rim = pow(1.0 - abs(dot(normalize(NORMAL), normalize(VIEW))), 2.6);

	glow = max(glow, max(vein * 0.9, rim * 0.75)) * effect_fade;
	core *= effect_fade;
	if (max(core, glow) <= 0.003) discard;

	ALBEDO = lightning_hdr(core, glow, brightness) * (0.8 + 0.4 * toon_hash1(strike * 3.1));
	ALPHA = lightning_alpha(core, glow);
}
