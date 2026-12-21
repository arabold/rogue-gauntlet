shader_type spatial;
render_mode blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"
#include "res://scenes/effects/shaders/ground_overlay.gdshaderinc"

// Tremor's crater: the floor the staff struck, broken into flagstone shards that sank and tipped, each lit at its own
// angle, inside a rim of heaved stone, with fissures running out past it. It cracks open from the centre, holds still
// while the zone lasts, and fades with it. Muted and matte, so monster telegraphs read cleanly on top.
uniform float progress = 0.0;
uniform float effect_fade = 1.0;
// Seconds since the staff struck, set by QuakingGroundVisual; the cracks run out from the centre over the first moments.
uniform float age = 10.0;
// Flagstone shards across the radius.
uniform float shards = 4.5;
uniform vec4 floor_color : source_color = vec4(0.4, 0.36, 0.31, 1.0);
uniform vec4 rim_color : source_color = vec4(0.55, 0.5, 0.43, 1.0);
uniform vec4 crack_color : source_color = vec4(0.05, 0.04, 0.035, 1.0);

float crater_hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
vec2 crater_hash2(vec2 p) { return fract(sin(vec2(dot(p, vec2(127.1, 311.7)), dot(p, vec2(269.5, 183.3)))) * 43758.5453); }
float crater_noise(vec2 p) {
	vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
	return mix(mix(crater_hash(i), crater_hash(i + vec2(1.0, 0.0)), f.x), mix(crater_hash(i + vec2(0.0, 1.0)), crater_hash(i + vec2(1.0, 1.0)), f.x), f.y);
}
// The shard a point lies in, and how far it is from the shard's edge.
void shard_at(vec2 x, out vec2 shard, out float edge) {
	vec2 n = floor(x), f = fract(x);
	float d1 = 8.0, d2 = 8.0;
	shard = n;
	for (int j = -1; j <= 1; j++)
		for (int i = -1; i <= 1; i++) {
			vec2 g = vec2(float(i), float(j));
			vec2 r = g + crater_hash2(n + g) * 0.85 - f;
			float d = dot(r, r);
			if (d < d1) { d2 = d1; d1 = d; shard = n + g; } else if (d < d2) { d2 = d; }
		}
	edge = sqrt(d2) - sqrt(d1);
}

void vertex() {
	POSITION = ground_overlay_position(MODELVIEW_MATRIX, PROJECTION_MATRIX, VERTEX);
}

void fragment() {
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p);
	if (r > 1.0 || effect_fade <= 0.005) discard;
	float reach = clamp(age / 0.22, 0.0, 1.0) * 1.08;
	if (r > reach + 0.04) discard;
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;

	vec2 q = p;
	float wobble = crater_noise(q * 3.0);
	float rim_r = 0.9 + (wobble - 0.5) * 0.14;
	vec2 shard; float edge;
	shard_at(q * shards + 3.1, shard, edge);
	float h = crater_hash(shard);
	vec2 tip = crater_hash2(shard + 7.0) * 2.0 - 1.0;

	// The floor sinks toward the centre in a bowl, every shard tipped its own way; the rim's stones lean outward.
	float rim = smoothstep(rim_r - 0.2, rim_r - 0.07, r) * (1.0 - smoothstep(rim_r - 0.02, rim_r + 0.06, r));
	vec2 slope = mix(-q * 0.45, q / max(r, 0.001) * 0.5, rim) + tip * 0.28;
	vec3 normal = normalize(vec3(slope.x, 1.0, slope.y));
	NORMAL = normalize(mat3(VIEW_MATRIX) * (MODEL_NORMAL_MATRIX * normal));

	vec3 color = floor_color.rgb * (0.72 + 0.42 * h);
	// Shadow pools inside the rim, where the floor drops away under the heaved stones.
	float pooled = smoothstep(rim_r - 0.34, rim_r - 0.17, r) * (1.0 - smoothstep(rim_r - 0.17, rim_r - 0.08, r));
	color *= 1.0 - 0.35 * pooled;
	color = mix(color, rim_color.rgb * (0.78 + 0.38 * h), rim);
	float grit = step(0.84, crater_hash(floor(q * 55.0)));
	color = mix(color, rim_color.rgb * 1.08, grit * 0.45);

	// Cracks between the shards, gaping where the staff struck; long fissures run on past the rim.
	float width = mix(0.08, 0.035, r);
	float crack = 1.0 - smoothstep(width * 0.45, width, edge);
	float arms = pow(abs(sin(atan(q.y, q.x) * 5.0 + wobble * 3.0 + r * 2.0)), 36.0) * (1.0 - smoothstep(0.82, 1.0, r));
	crack = max(crack, arms);
	ALBEDO = mix(color, crack_color.rgb, crack * 0.85);
	ROUGHNESS = 0.92;
	SPECULAR = 0.2;

	float inside = 1.0 - smoothstep(rim_r, rim_r + 0.06, r);
	float coverage = max(inside * 0.9, crack * 0.85);
	float opening = 1.0 - smoothstep(reach - 0.05, reach + 0.04, r);
	ALPHA = clamp(coverage * opening * effect_fade, 0.0, 1.0);
}
