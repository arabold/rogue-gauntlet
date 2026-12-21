shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;

uniform sampler2D noise_tex : repeat_enable, filter_linear;
uniform float effect_fade = 1.0;
varying float phase;

void vertex() {
	// Keep the wake trailing up the drop path even while the parent spins.
	vec3 up = normalize(vec3(-0.24, 1.0, 0.0));
	vec3 side = normalize(cross(up, INV_VIEW_MATRIX[2].xyz));
	vec3 origin = MODEL_MATRIX[3].xyz;
	phase = dot(origin.xz, vec2(0.37, 0.23));
	vec3 offset = side * VERTEX.x + up * (VERTEX.y + 1.66);
	VERTEX = (VIEW_MATRIX * vec4(origin + offset * length(MODEL_MATRIX[1].xyz), 1.0)).xyz;
	MODELVIEW_MATRIX = mat4(1.0);
}

void fragment() {
	float h = 1.0 - UV.y;
	float x = UV.x * 2.0 - 1.0;
	// Narrow tongues pull away from a continuous hot center, breaking into ember tips.
	vec2 flow = vec2(x * 1.15 + phase, h * 0.62 - TIME * 1.6);
	float turbulence = texture(noise_tex, flow).r - 0.5;
	float teeth = abs(fract(3.2 * x + phase + 0.17 * turbulence) - 0.5);
	float heat = 0.66 - h * 0.73 - abs(x) * 0.92 + turbulence * 0.55 - teeth * 0.54;
	heat -= (1.0 - smoothstep(0.0, 0.19, h)) * abs(x) * 0.95;
	if (heat < 0.0) discard;
	ALBEDO = mix(vec3(1.05, 0.085, 0.008), vec3(1.95, 0.95, 0.15), smoothstep(0.035, 0.47, heat));
	ALPHA = effect_fade * smoothstep(0.0, 0.08, h) * smoothstep(0.0, 0.055, heat) * (1.0 - smoothstep(0.64, 1.0, h));
}
