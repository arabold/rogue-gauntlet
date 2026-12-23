shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, fog_disabled;

uniform float progress = 0.0;
uniform float effect_fade = 0.0;

void vertex() {
	// Keep the glint centred on the socket and just clear of the eyelid.
	MODELVIEW_MATRIX = mat4(vec4(1.,0.,0.,0.), vec4(0.,1.,0.,0.), vec4(0.,0.,1.,0.),
		MODELVIEW_MATRIX[3] + vec4(0.,0.,0.08,0.));
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float r = max(length(p), 0.0001);
	float t = progress;
	float span = 0.58 + 0.32 * exp(-10.0 * t);
	vec2 axes = abs(p);
	float star = exp(-min(axes.x, axes.y) * (65.0 + r * 190.0)) * (1.0 - smoothstep(0.0, span, r));
	float halo = exp(-abs(r - 0.205 - 0.04 * t) * 112.0);
	float angle = atan(p.y, p.x) * (6.0 / TAU);
	float sector = floor(angle + 0.5);
	float seed = fract(sin(sector * 78.26) * 4317.1);
	float ray = abs(fract(angle + 0.5 + seed * 0.23) - 0.5);
	float tail = 0.14 + t * (0.32 + seed * 0.23);
	float streak = (1.0 - smoothstep(0.0, 0.038, ray)) * smoothstep(tail, tail + 0.10, r)
		* (1.0 - smoothstep(tail + 0.10, tail + 0.21 + 0.14 * seed, r));
	vec3 pink = vec3(1.0, 0.045, 0.54);
	ALBEDO = pink * (1.5 * halo + 1.8 * exp(-r * 7.8))
		+ vec3(1.0, 0.65, 0.89) * (star * 4.0 + 2.6 * exp(-r * r * 240.0) + streak * 2.1);
	ALPHA = effect_fade;
}
