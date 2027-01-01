shader_type canvas_item;
// Draws an item icon as a flat shape in one color, with no light or detail, for a niche that waits for such an item.

uniform vec4 shape_color : source_color = vec4(0.04, 0.022, 0.012, 0.8);

varying vec4 tint;

void vertex() {
	tint = COLOR;
}

void fragment() {
	COLOR = vec4(shape_color.rgb, shape_color.a * smoothstep(0.2, 0.8, texture(TEXTURE, UV).a)) * tint;
}
