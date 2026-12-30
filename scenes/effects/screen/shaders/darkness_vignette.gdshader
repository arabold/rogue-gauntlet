// UV space keeps the open oval proportional to the viewport, including on wide phones.
shader_type canvas_item;
render_mode unshaded;

uniform float intensity : hint_range(0.0, 1.0) = 0.0;
uniform float softness : hint_range(0.01, 0.2) = 0.11;
uniform float opacity : hint_range(0.0, 1.0) = 0.92;

void fragment() {
	// At half opacity the ellipse encloses the uncovered fraction of the view.
	float radius = sqrt((1.0 - intensity) / PI);
	float edge = smoothstep(radius - softness, radius + softness, length(UV - vec2(0.5)));
	COLOR = vec4(vec3(0.0), edge * opacity * smoothstep(0.0, 0.25, intensity));
}
