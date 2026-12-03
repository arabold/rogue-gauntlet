shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

// Stylized particle cards (flame, smoke, mist, dust) fading softly through radial wisps: the
// particle colour sets the hue and its alpha drives smooth dissolve, with an inner glow withheld
// from dark smoke cards.
uniform sampler2D noise_texture : repeat_enable, filter_linear;
uniform vec4 inner_color : source_color = vec4(1.0, 0.92, 0.55, 1.0);
uniform float brightness = 1.55;
uniform float noise_scale = 0.75;
uniform float scroll_speed = 1.4;
uniform float effect_fade = 1.0;
varying float seed;
varying vec3 base_color;
varying float glow;

void vertex() {
	seed = INSTANCE_CUSTOM.x;
	base_color = toon_srgb_to_linear(COLOR.rgb);
	glow = smoothstep(0.3, 0.5, max(COLOR.r, COLOR.g));
	MODELVIEW_MATRIX = VIEW_MATRIX * toon_billboard(MODEL_MATRIX, INV_VIEW_MATRIX, seed);
}

void fragment() {
	float life_fade = clamp(COLOR.a * effect_fade, 0.0, 1.0);
	if (effect_fade <= 0.005 || life_fade <= 0.005) discard;
	float radius = length((UV - 0.5) * 2.0);
	if (radius >= 1.0) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	float n = texture(noise_texture, UV * noise_scale + vec2(seed * 0.37, seed * 0.11 - TIME * scroll_speed)).r;
	float n2 = texture(noise_texture, UV * noise_scale * 1.8 + vec2(-seed * 0.23, -TIME * scroll_speed * 1.4)).g;
	float radial = 1.0 - smoothstep(0.1, 1.0, radius);
	float wisp = clamp(radial * (0.45 + (n * 0.65 + n2 * 0.35) * 1.15), 0.0, 1.0);
	if (wisp <= 0.02) discard;
	float inner = pow(clamp(wisp * radial, 0.0, 1.0), 1.35) * glow;
	vec3 color = mix(base_color, inner_color.rgb, inner);
	ALBEDO = color * mix(1.0, brightness * (0.85 + inner * 1.2), glow);
	ALPHA = smoothstep(0.04, 0.72, wisp) * life_fade;
}
