shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

// Fear above a cowering head: three short strokes fanning out and quivering, turned to the camera.
uniform float envelope = 1.0;
uniform float effect_time = 0.0;
uniform float phase = 0.0;
uniform vec4 stroke_color : source_color = vec4(0.86, 0.92, 1.0, 1.0);
uniform vec4 edge_color : source_color = vec4(0.12, 0.16, 0.34, 1.0);
uniform float brightness = 1.25;

void vertex() {
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
}

// Distance to a tapered stroke from a to b, thick at a.
float stroke(vec2 p, vec2 a, vec2 b, float width) {
	vec2 way = b - a;
	float along = clamp(dot(p - a, way) / dot(way, way), 0.0, 1.0);
	return length(p - a - way * along) - width * mix(0.55, 1.0, along);
}

void fragment() {
	vec2 p = vec2(UV.x - 0.5, 0.5 - UV.y) * 2.0;
	float nearest = 1.0;
	for (int i = 0; i < 3; i++) {
		float side = float(i) - 1.0;
		float beat = effect_time * 23.0 + phase + float(i) * 2.1;
		float angle = side * 0.62 + 0.09 * sin(beat);
		vec2 way = vec2(sin(angle), cos(angle));
		float reach = (abs(side) < 0.5 ? 0.78 : 0.62) + 0.05 * sin(beat * 0.7);
		nearest = min(nearest, stroke(p + vec2(0.0, 0.62), way * 0.5, way * (0.5 + reach * envelope), 0.085));
	}
	float soft = fwidth(nearest) + 0.01;
	float body = 1.0 - smoothstep(-soft, soft, nearest);
	float edge = 1.0 - smoothstep(0.05, 0.05 + soft * 2.0, nearest);
	if (edge <= 0.01) discard;
	ALBEDO = mix(edge_color.rgb, stroke_color.rgb * brightness, body);
	ALPHA = max(body, edge * 0.7) * envelope;
}
