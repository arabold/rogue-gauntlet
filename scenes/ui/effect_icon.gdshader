shader_type canvas_item;

// Thicken the line art and give it a solid black keyline, including inside the strokes.
// Sample in badge space so the same proportions survive HUD scaling and the larger detail view.
varying vec4 tint;

void vertex() {
	tint = COLOR;
}

void fragment() {
	// Leave room for the outline even on art that runs almost to the texture edge.
	vec2 uv = (UV - 0.5) * 1.2 + 0.5;
	vec4 ink = texture(TEXTURE, uv);
	float outline = ink.a;
	for (int i = 0; i < 16; i++) {
		float angle = TAU * float(i) / 16.0;
		vec2 direction = vec2(cos(angle), sin(angle));
		outline = max(outline, texture(TEXTURE, uv + direction * 0.105).a);
		if (i % 2 == 0) {
			vec4 nearby = texture(TEXTURE, uv + direction * 0.026);
			if (nearby.a > ink.a) {
				ink = nearby;
			}
		}
	}
	COLOR = vec4(ink.rgb * ink.a, max(ink.a, outline)) * tint;
}
