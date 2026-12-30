shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;

// Sleek, high-contrast Ark-of-the-Covenant plasma ribbon extruded along analytic 3D vortex curves.
uniform sampler2D noise_texture : repeat_enable, filter_linear;
uniform sampler2D color_ramp : source_color, filter_linear, repeat_disable;
uniform float brightness = 2.4;
uniform float opacity = 1.0;
uniform float animation_speed = 1.5;

void fragment() {
	float ribbon_alpha = COLOR.a;
	if (ribbon_alpha <= 0.005) discard;

	float phase = COLOR.r * 6.2831853;
	float t = TIME * animation_speed + phase;
	float along = UV.x;
	float across = abs(UV.y * 2.0 - 1.0);

	// Smooth head arrival and long graceful tail taper.
	float long_fade = smoothstep(0.0, 0.04, along) * pow(clamp(1.0 - along, 0.0, 1.0), 0.75);

	// Undulating dual-octave plasma turbulence flowing back along the arc.
	vec2 flow = vec2(along * 2.6 + t, UV.y * 1.35);
	float n = texture(noise_texture, flow).r;
	float detail = texture(noise_texture, flow * 2.2 + vec2(-t * 0.6, 0.41)).g;
	float ripple = sin(along * 14.0 - t * 4.5 + phase) * 0.14;
	float centered = clamp(abs((UV.y + ripple * (0.25 + 0.75 * along)) * 2.0 - 1.0), 0.0, 1.0);

	// Crisp hot inner filament + soft billowing ethereal outer aura.
	float filament = pow(1.0 - centered, 3.2);
	float aura = pow(1.0 - across, 1.35) * smoothstep(0.10, 0.85, n * 0.6 + detail * 0.4 + 0.25);
	float mask = long_fade * (filament * 0.95 + aura * 0.48);
	if (mask <= 0.012) discard;

	float ramp_u = clamp(0.12 + filament * 0.62 + (1.0 - along) * 0.24, 0.02, 0.98);
	vec3 col = texture(color_ramp, vec2(ramp_u, 0.5)).rgb;
	ALBEDO = col * brightness * (0.75 + 0.85 * filament + 0.45 * (1.0 - along));
	ALPHA = clamp(mask * opacity * ribbon_alpha, 0.0, 1.0);
}
