// Burning ground's flames: the game's stylized fire, licking up all over the patch, cut to the cast's area and the fog.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
#include "res://scenes/effects/shaders/stylized_fire.gdshaderinc"
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/levels/fog_of_war.gdshaderinc"

uniform sampler2D depth_texture : hint_depth_texture, filter_nearest, repeat_disable;
uniform float effect_fade = 1.0;
varying float visible_flame;

void vertex() {
	// The area visual stretches only X and Z, so the particle's own size is its Y scale. A wider patch spreads its
	// flames out, so they grow a little with it to keep the ground covered.
	float size = length(MODEL_MATRIX[1].xyz);
	size *= clamp(sqrt(length(MODEL_MATRIX[0].xyz) / size), 1.0, 1.3);
	mat4 billboard = stylized_fire_billboard(INV_VIEW_MATRIX, MODEL_MATRIX[3].xyz, size, size, INSTANCE_CUSTOM.x);
	MODELVIEW_MATRIX = VIEW_MATRIX * billboard;
	fire_noise_frame = stylized_fire_noise_frame(billboard, VERTEX, NORMAL);
	visible_flame = 1.0 - fog_alpha(MODEL_MATRIX[3].xz);
}

void fragment() {
	// Fading erodes the flames like their own lifetime does, so the fire dies down instead of turning see-through.
	float erosion = COLOR.a - (1.0 - effect_fade);
	float mask = stylized_fire_mask(UV);
	if (visible_flame < 0.01 || mask + erosion <= 1.0 || area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	// Melt into uneven tiles, steps and bodies instead of slicing the billboard off where it meets them.
	float depth = texture(depth_texture, SCREEN_UV).r;
	vec4 scene = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
	float contact = smoothstep(0.0, 0.25, VERTEX.z - scene.z / scene.w);
	ALBEDO = stylized_fire_color(COLOR.rgb);
	ALPHA = stylized_fire_alpha(fire_noise_frame, mask, erosion, TIME) * contact * visible_flame;
}
