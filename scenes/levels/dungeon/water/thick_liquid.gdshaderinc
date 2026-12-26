// The look of a thick liquid: glossy blood, sewer goo, or lava as a glowing stream. Lying surfaces churn slowly in broad
// folds and may bubble; falling ones carry long streaks downward; a rounded heap blends from one into the other. The
// liquid's own shader and the slime faces of `dungeon_surface.gdshader` share it, so goo is one substance everywhere.
#include "res://scenes/levels/dungeon/water/boiling.gdshaderinc"

group_uniforms liquid;
uniform vec3 deep_color : source_color = vec3(0.33, 0.006, 0.018);
uniform vec3 bright_color : source_color = vec3(0.62, 0.02, 0.045);
// A little of the color shines by itself, so it still reads in unlit corners.
uniform float glow : hint_range(0.0, 3.0) = 0.12;
uniform float fold_scale : hint_range(0.1, 6.0) = 1.9;
uniform float fold_speed : hint_range(0.0, 2.0) = 0.22;
uniform float fold_strength : hint_range(0.0, 1.0) = 0.3;
/// Streaks across and along a stream, per metre.
uniform vec2 fall_scale = vec2(22.0, 2.6);
uniform float fall_speed : hint_range(0.0, 6.0) = 1.5;
/// How much brighter than a lying surface a stream shines.
uniform float fall_glow : hint_range(0.0, 4.0) = 2.0;
uniform float surface_roughness : hint_range(0.0, 1.0) = 0.16;
group_uniforms;

struct Liquid {
	vec3 color;
	vec3 emission;
	// In world space.
	vec3 normal;
};

// Folds: noise bent by slower noise, which draws it out into curling ridges.
float folds(vec2 p, float t) {
	float bend = noise(p * 0.6 + vec2(t, -0.7 * t));
	return noise(p + vec2(bend * 2.2 - t * 0.5, bend * 1.7 + t * 0.4));
}

// `form` is the light the model was painted with, from its foot (0) to its top (1), and `formed` how much it shows through
// the folds: a heap of goo needs it to keep its shape, a flat pool has none.
Liquid thick_liquid(vec3 world, vec3 normal, float form, float formed) {
	float lying = smoothstep(0.35, 0.75, normal.y);
	float height = 0.0, ridge = 0.0;
	vec2 boil = vec2(0.0);
	vec3 tilted = normal;
	if (lying > 0.0) {
		vec2 p = world.xz * fold_scale;
		float t = TIME * fold_speed;
		height = folds(p, t);
		vec2 slope = vec2(folds(p + vec2(0.12, 0.0), t) - height, folds(p + vec2(0.0, 0.12), t) - height) / 0.12;
		tilted = normalize(normal - vec3(slope.x, 0.0, slope.y) * fold_strength * lying);
		// Thin bright lines where the folds meet, drawn like the pack's painted highlights.
		ridge = (1.0 - smoothstep(0.015, 0.05, abs(height - 0.56))) * lying;
		if (bubble_density > 0.0) boil = bubble(world.xz) * lying;
	}
	if (lying < 1.0) {
		// Streaks run round the stream (x + z) and stretch along its fall.
		float streak = noise(vec2((world.x + world.z) * fall_scale.x, world.y * fall_scale.y + TIME * fall_speed)) * 0.6 + 0.35;
		height = mix(streak, height, lying);
	}
	Liquid liquid;
	formed *= mix(0.7, 1.0, lying); // A stream shows its flow above all.
	ridge *= 1.0 - formed * 0.5;
	float shade = mix(smoothstep(0.25, 0.8, height), form, formed);
	liquid.color = mix(deep_color, bright_color, clamp(shade * (1.0 - boil.y * 0.6) + boil.x, 0.0, 1.0));
	liquid.color += bright_color * (ridge + boil.x * 0.6) * 0.45;
	liquid.emission = liquid.color * glow * mix(fall_glow, 1.0, lying);
	liquid.normal = tilted;
	return liquid;
}
