shader_type canvas_item;

const vec2 DIRS[16] = {
	vec2(1.000000, 0.000000),
	vec2(0.923880, 0.382683),
	vec2(0.707107, 0.707107),
	vec2(0.382683, 0.923880),
	vec2(0.000000, 1.000000),
	vec2(-0.382683, 0.923880),
	vec2(-0.707107, 0.707107),
	vec2(-0.923880, 0.382683),
	vec2(-1.000000, 0.000000),
	vec2(-0.923880, -0.382683),
	vec2(-0.707107, -0.707107),
	vec2(-0.382683, -0.923880),
	vec2(0.000000, -1.000000),
	vec2(0.382683, -0.923880),
	vec2(0.707107, -0.707107),
	vec2(0.923880, -0.382683)
};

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
	if (ink.a >= 0.999) {
		COLOR = vec4(ink.rgb, 1.0) * tint;
	} else {
		float outline = ink.a;
		for (int i = 0; i < 16; i += 2) {
			vec4 nearby = texture(TEXTURE, uv + DIRS[i] * 0.026);
			if (nearby.a > ink.a) {
				ink = nearby;
			}
		}
		for (int i = 0; i < 16; i++) {
			outline = max(outline, texture(TEXTURE, uv + DIRS[i] * 0.105).a);
			if (outline >= 0.999) {
				break;
			}
		}
		COLOR = vec4(ink.rgb * ink.a, max(ink.a, outline)) * tint;
	}
}
