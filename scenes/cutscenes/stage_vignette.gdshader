shader_type canvas_item;
render_mode unshaded;

// Shade only the 3D stage, below the story plates and controls. No screen copy on mobile.
uniform float title_shade : hint_range(0.0, 1.0) = 0.0;

void fragment() {
	vec2 p = (UV - vec2(0.5 + title_shade * 0.16, 0.48)) * vec2(1.35, 1.0);
	float edge = smoothstep(0.32, 0.91, length(p)) * 0.58;
	float foot = smoothstep(0.8, 1.0, UV.y) * 0.43;
	float shade = (1.0 - smoothstep(0.08, 0.645, UV.x)) * title_shade * 0.91;
	float opacity = 1.0 - (1.0 - shade) * (1.0 - edge) * (1.0 - foot);
	COLOR = vec4(mix(vec3(0.018, 0.012, 0.035), vec3(0.067, 0.033, 0.019), shade), opacity * COLOR.a);
}
