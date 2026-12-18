shader_type canvas_item;

// Fit the transparent crop to the niche, keeping the feet on the same soft shadow.
uniform bool live = false;
uniform bool unknown = false;

void fragment() {
	vec2 p = UV - 0.5;
	vec2 aspect = vec2(176.0, 144.0) * TEXTURE_PIXEL_SIZE;
	vec2 uv = (UV - vec2(0.5, 0.91)) * aspect / min(aspect.x, aspect.y) / 0.86 + vec2(0.5, 1.0);
	if (live) uv = UV;
	vec4 subject = texture(TEXTURE, uv);
	if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) {
		subject.a = 0.0;
	}
	float light = 1.0 - smoothstep(0.0, 0.86, length(p - vec2(0.0, 0.23)));
	vec3 stage = mix(vec3(0.23, 0.22, 0.24), vec3(0.84, 0.81, 0.78), light);
	vec2 shadow = (p - vec2(0.0, 0.38)) * vec2(3.0, 12.0);
	stage *= 1.0 - 0.58 * exp(-dot(shadow, shadow));
	if (unknown) {
		stage *= vec3(0.46, 0.49, 0.58);
		subject.rgb = vec3(0.035);
		subject.a *= 0.96 - 0.51 * smoothstep(0.52, 1.0, UV.y + 0.05 * sin(UV.x * 7.0));
	}
	vec2 q = abs(p) * vec2(176.0, 144.0) - vec2(74.0, 58.0);
	float edge = length(max(q, vec2(0.0))) - 14.0;
	vec3 border = unknown ? vec3(0.33, 0.31, 0.35) : vec3(0.76, 0.58, 0.32);
	vec3 rgb = mix(stage, subject.rgb, subject.a);
	COLOR = vec4(mix(rgb, border, smoothstep(-3.0, -1.5, edge)), 1.0 - smoothstep(-1.0, 0.0, edge));
}
