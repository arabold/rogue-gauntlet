shader_type spatial;
// Molten or red-hot parts of a gatekeeper's door: they breathe slowly and come down with the door when it is cut away
// from before the hero (`wall_cutaway.gdshaderinc`), which the pack's plain glowing material does not.
render_mode unshaded, cull_back;

#include "res://scenes/levels/wall_cutaway.gdshaderinc"
#include "res://scenes/magic/shared/toon/toon.gdshaderinc"

uniform vec3 core_color : source_color = vec3(1.0, 0.62, 0.2);
uniform vec3 edge_color : source_color = vec3(0.86, 0.17, 0.03);
uniform float brightness : hint_range(0.5, 4.0) = 1.4;
uniform float breath_seconds : hint_range(0.5, 10.0) = 3.2;
// Burns it out, from whole (1) to nothing (0); `FadeOutComponent` drives it.
uniform float fade : hint_range(0.0, 1.0) = 1.0;

varying vec3 world_position;

void vertex() {
	world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	if (!IN_SHADOW_PASS && wall_cutaway_above(world_position) > 0.0) discard;
	if (fade < 1.0 && toon_noise3(world_position * 5.0) * 0.8 + 0.1 < 1.0 - fade) discard;
	float breath = 0.5 + 0.5 * sin((TIME / breath_seconds + world_position.y * 0.13) * TAU);
	float heat = clamp(pow(max(dot(NORMAL, VIEW), 0.0), 1.5) * (0.65 + 0.35 * breath), 0.0, 1.0);
	ALBEDO = mix(edge_color, core_color, heat) * brightness * (0.25 + 0.75 * fade);
}
