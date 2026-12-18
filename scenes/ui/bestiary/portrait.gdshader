shader_type canvas_item;

// A bestiary portrait inside its kit niche: the transparent crop fitted feet-down onto a lit stage with a soft
// shadow, a dark silhouette while unknown, or the live preview as rendered.
uniform bool live = false;
uniform bool unknown = false;

// The portrait's size in pixels inside the niche's frame (bestiary_slot.tscn), and its rounded corners.
const vec2 SIZE = vec2(160.0, 128.0);
const float RADIUS = 8.0;

void fragment() {
	vec2 p = UV - 0.5;
	vec2 aspect = SIZE * TEXTURE_PIXEL_SIZE;
	vec2 uv = live ? UV : (UV - vec2(0.5, 0.91)) * aspect / min(aspect.x, aspect.y) / 0.86 + vec2(0.5, 1.0);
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
	vec2 q = abs(p) * SIZE - (SIZE * 0.5 - RADIUS);
	float edge = length(max(q, vec2(0.0))) - RADIUS;
	COLOR = vec4(mix(stage, subject.rgb, subject.a), 1.0 - smoothstep(-1.0, 0.0, edge));
}
