shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"
#include "res://scenes/magic/air/lightning.gdshaderinc"

// The burn a lightning strike leaves on the floor: a soot blot split by jagged cracks that glow with the bolt's charge,
// then cool to dark seams while the soot fades.
uniform float progress = 0.0;
uniform float effect_fade = 1.0;
uniform float brightness = 2.2;
// Share of the burn's life its cracks glow before they have cooled.
uniform float cooling = 0.75;
const float CRACKS = 7.0;
varying vec2 strike_seed;

void vertex() {
	// Every strike's own pattern, from where it landed.
	strike_seed = fract(MODEL_MATRIX[3].xz * 0.37) * 61.0;
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p);
	if (r > 1.0 || effect_fade <= 0.005) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;

	float rough = toon_noise3(vec3(p * 4.5 + strike_seed, 0.0));
	float soot = 1.0 - smoothstep(0.3, 0.8, r + 0.3 * (rough - 0.5));

	// One crack per sector, zigzagging about its centre line out to its own reach and thinning as it goes.
	float turns = atan(p.y, p.x) / TAU * CRACKS + strike_seed.x;
	float sector = floor(turns);
	float reach = mix(0.6, 1.0, toon_hash1(sector + strike_seed.y));
	float offset = (toon_zigzag(r * 7.0, sector * 13.0 + strike_seed.y) - 0.5) * 0.6;
	float distance_to_crack = abs(fract(turns) - 0.5 - offset) * TAU / CRACKS * r;
	float width = mix(0.07, 0.02, clamp(r / reach, 0.0, 1.0));
	float along = 1.0 - smoothstep(reach * 0.75, reach, r);
	float crack = (1.0 - smoothstep(width * 0.5, width, distance_to_crack)) * along;
	float halo = (1.0 - smoothstep(width, width * 5.0, distance_to_crack)) * along * 0.45;
	float centre = 1.0 - smoothstep(0.0, 0.14, r);

	// The cracks dim as they cool; only the first moments burn white.
	float heat = 1.0 - smoothstep(0.0, cooling, progress);
	float charge = max(crack, centre) * heat;
	vec3 hot = lightning_hdr(charge * heat * heat * heat, max(charge, halo * heat), brightness);
	float glow = clamp(max(charge, halo * heat), 0.0, 1.0);
	ALBEDO = mix(vec3(0.022, 0.024, 0.027), hot, glow);
	ALPHA = clamp(max(max(soot * 0.72, crack * 0.9), glow), 0.0, 1.0) * effect_fade * smoothstep(0.0, 0.03, progress);
}
