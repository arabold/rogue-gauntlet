shader_type spatial;
render_mode depth_draw_opaque, cull_disabled;
#include "res://scenes/effects/world/shaders/source_surface.gdshaderinc"
#include "res://scenes/effects/world/shaders/skin_transition.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"
#include "res://scenes/effects/shaders/hit_flash.gdshaderinc"
// A spider's web over an actor's own surfaces: pale silk threads wound around the body at uneven slants, wavy and
// broken, with thin sheets of film and dense wads between them, rising from the feet as `amount` grows.
uniform float amount : hint_range(0.0, 1.0) = 0.0;
varying vec3 local_position;
void vertex() { local_position = VERTEX; }

// One family of threads: where a set of parallel planes at `slant` cuts the body, shifted by the shared `warp` so the
// threads wander, `thick` along their length, and only where `present`.
float threads(vec3 p, vec3 slant, float spacing, float width, float warp, float thick, float present) {
	float u = dot(p, normalize(slant)) / spacing + warp;
	float half_width = width * thick;
	return (1.0 - smoothstep(half_width * 0.5, half_width, abs(fract(u) - 0.5))) * smoothstep(0.28, 0.48, present);
}

void fragment() {
	if (source_is_hidden(FRONT_FACING, VERTEX, INV_VIEW_MATRIX)) discard;
	vec2 uv = source_uv(UV);
	vec4 original = source_albedo(uv);
	if (source_is_cutout(original.a)) discard;
	vec3 p = local_position;
	float reveal = skin_transition(p, amount);
	vec3 webbed = original.rgb;
	if (reveal > 0.0) {
		// The families share their wander, thickness and gaps (two gap fields, each family taking one or its
		// complement), so seven noise lookups serve four families of threads, the film and the wads.
		float warp = toon_noise3(p * 2.3) * 0.9 + toon_noise3(p * 5.7) * 0.3;
		float thick = 0.5 + toon_noise3(p * 4.1);
		float gaps = toon_noise3(p * 3.3 + 1.7);
		float other_gaps = toon_noise3(p * 2.9 + 8.3);
		float silk = max(max(threads(p, vec3(0.3, 1.0, 0.2), 0.23, 0.11, warp, thick, gaps),
				threads(p, vec3(-0.6, 1.0, 0.45), 0.29, 0.09, warp * 1.3, thick, 1.0 - gaps)),
			max(threads(p, vec3(0.9, 0.45, -0.7), 0.37, 0.08, warp * 0.8, thick, other_gaps),
				threads(p, vec3(-0.25, 0.35, 1.0), 0.19, 0.06, warp * 1.6, thick, 1.0 - other_gaps) * 0.7));
		float film = smoothstep(0.55, 0.8, toon_noise3(p * 1.7 + 3.3)) * 0.5;
		float wad = smoothstep(0.72, 0.88, toon_noise3(p * 4.3 + 7.1));
		float cover = clamp(max(silk, film) + wad, 0.0, 1.0);
		vec3 white = mix(vec3(0.8, 0.8, 0.76), vec3(0.95, 0.95, 0.9), silk);
		webbed = mix(original.rgb * 0.7 + vec3(0.06), white, cover);
	}
	ROUGHNESS = mix(source_roughness, 0.65, reveal);
	METALLIC = mix(source_metallic, 0.0, reveal);
	SPECULAR = mix(source_specular, 0.35, reveal);
	if (source_normal_enabled) { NORMAL_MAP = source_normal_map(uv); NORMAL_MAP_DEPTH = source_normal_scale * (1.0 - reveal); }
	vec3 albedo = mix(original.rgb, webbed, reveal);
	vec3 emission = vec3(0.0);
	hit_flash(albedo, emission, NORMAL, VIEW, INV_VIEW_MATRIX);
	ALBEDO = albedo;
	EMISSION = emission;
}
