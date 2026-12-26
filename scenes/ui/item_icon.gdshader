shader_type canvas_item;
// Draws an item icon (a model rendered on a transparent viewport) with a soft dark halo around its silhouette, so it
// stands off whatever lies behind it: a slot's niche, the lit gold of a worn slot, or the game itself.

/** The halo's color; its alpha is the halo's strength right at the silhouette. */
uniform vec4 halo_color : source_color = vec4(0.04, 0.025, 0.015, 0.9);
/** How far the halo reaches, in pixels of the icon's texture. */
uniform float halo_radius : hint_range(0.0, 32.0) = 11.0;

// 2 staggered rings of 8 taps (inner at 0.5x radius, outer at 1.0x radius) to avoid runtime sin/cos.
const vec2 HALO_OFFSETS[16] = {
	vec2(0.500000, 0.000000),
	vec2(0.353553, 0.353553),
	vec2(0.000000, 0.500000),
	vec2(-0.353553, 0.353553),
	vec2(-0.500000, 0.000000),
	vec2(-0.353553, -0.353553),
	vec2(0.000000, -0.500000),
	vec2(0.353553, -0.353553),
	vec2(0.923880, 0.382683),
	vec2(0.382683, 0.923880),
	vec2(-0.382683, 0.923880),
	vec2(-0.923880, 0.382683),
	vec2(-0.923880, -0.382683),
	vec2(-0.382683, -0.923880),
	vec2(0.382683, -0.923880),
	vec2(0.923880, -0.382683)
};

// The node's and its parents' modulate: writing COLOR below would otherwise drop it, and slots dim through it.
varying vec4 tint;

void vertex() {
	tint = COLOR;
}

void fragment() {
	vec4 item = texture(TEXTURE, UV);
	// Opaque interior pixels are unaffected by an outer halo; skip all neighbor taps.
	if (item.a >= 0.99) {
		COLOR = item * tint;
	} else {
		// The silhouette spread outward: its coverage sampled on two staggered rings around the pixel.
		vec2 step_uv = halo_radius * TEXTURE_PIXEL_SIZE;
		float spread = 0.0;
		for (int i = 0; i < 16; i++) {
			spread += texture(TEXTURE, UV + HALO_OFFSETS[i] * step_uv).a;
		}
		float halo = smoothstep(0.0, 0.6, spread * (1.0 / 16.0)) * halo_color.a;
		float alpha = item.a + halo * (1.0 - item.a);
		COLOR = vec4(mix(halo_color.rgb, item.rgb, item.a / max(alpha, 0.0001)), alpha) * tint;
	}
}
