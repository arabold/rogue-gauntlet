// Lightweight edge vignette: tints the screen edges without reading screen_texture or needing a BackBufferCopy.
shader_type canvas_item;
render_mode blend_mix, unshaded;

uniform vec4 vignette_color : source_color = vec4(0.02, 0.02, 0.04, 1.0);
uniform float intensity : hint_range(0.0, 1.0) = 0.45;
uniform float inner_radius : hint_range(0.0, 1.0) = 0.48;
uniform float outer_radius : hint_range(0.1, 1.5) = 0.92;

void fragment() {
	float dist = length((UV - vec2(0.5)) * 2.0);
	float edge = smoothstep(inner_radius, max(outer_radius, inner_radius + 0.001), dist);
	COLOR = vec4(vignette_color.rgb, edge * intensity * vignette_color.a);
}
