shader_type spatial;
// The sheet of liquid a blow tears out of a body: one quad that lies along the spray (-Z of its node) and turns about it to
// face the camera. Tongues of different length shoot out from the wound, then tear apart from the wound outward while the
// drops fly on. Lit like the drops, with a little glow of its own so it reads in the dark. HitEffect drives age and seed.
render_mode blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;

uniform vec4 tint : source_color = vec4(0.6, 0.01, 0.02, 1.0);
uniform vec4 highlight : source_color = vec4(1.0, 0.16, 0.12, 1.0);
uniform float glow : hint_range(0.0, 4.0) = 0.6;
// Half the angle the sheet fans over, in radians.
uniform float fan : hint_range(0.1, 1.5) = 0.55;
uniform float tongues : hint_range(2.0, 24.0) = 9.0;
instance uniform float age : hint_range(0.0, 1.0) = 1.0;
instance uniform float seed = 0.0;

float hash(float n) { return fract(sin(n * 127.1 + seed * 311.7) * 43758.5453); }
float noise1(float x) {
	float i = floor(x), f = fract(x);
	return mix(hash(i), hash(i + 1.0), f * f * (3.0 - 2.0 * f));
}
float hash2(vec2 p) { return fract(sin(dot(p, vec2(127.1, 269.5)) + seed * 311.7) * 43758.5453); }
float noise2(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash2(i), hash2(i + vec2(1.0, 0.0)), f.x), mix(hash2(i + vec2(0.0, 1.0)), hash2(i + vec2(1.0)), f.x), f.y);
}

void vertex() {
	vec3 origin = MODEL_MATRIX[3].xyz;
	float size = length(MODEL_MATRIX[2].xyz);
	vec3 along = -normalize(MODEL_MATRIX[2].xyz);
	vec3 view = INV_VIEW_MATRIX[2].xyz;
	vec3 side = cross(view, along);
	side = length(side) > 0.05 ? normalize(side) : INV_VIEW_MATRIX[0].xyz;
	// The quad spans 0..1 along the spray and -0.5..0.5 across it.
	vec3 world = origin + (along * (UV.x - 0.06) + side * (UV.y - 0.5)) * size;
	POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(world, 1.0);
	NORMAL = normalize(mat3(VIEW_MATRIX) * (view + vec3(0.0, 1.0, 0.0)));
}

void fragment() {
	vec2 p = vec2(UV.x - 0.06, UV.y - 0.5);
	float radius = length(p);
	float angle = atan(p.y, p.x) / fan;
	// Uneven, wandering lanes, so no two tongues are alike and none runs straight.
	float lane = angle * tongues * 0.5 + (noise2(vec2(angle * 3.0, radius * 7.0)) - 0.5) * 1.3;
	// Out at once, then slowing down.
	float out_to = 1.0 - pow(1.0 - age, 4.0);
	float reach = (0.25 + 0.75 * noise1(lane + 20.0)) * (1.0 - 0.5 * angle * angle);
	float front = reach * out_to;
	float along = clamp(radius / max(front, 0.001), 0.0, 1.2);
	// A sheet near the wound, necks further out, and a rounded drop at each tongue's end.
	float ridge = abs(fract(lane) - 0.5) * 2.0;
	float neck = mix(1.1, 0.3, smoothstep(0.15, 0.6, along));
	float bulb = 0.62 * sqrt(max(0.0, 1.0 - pow((along - 0.84) / 0.17, 2.0)));
	float body = smoothstep(0.0, 0.14, max(neck * step(along, 0.86), bulb) - ridge);
	float torn = noise2(vec2(lane * 1.7, radius * 13.0 - age * 3.0));
	float holes = smoothstep(age * 1.1 - 0.2, age * 1.1 - 0.08, torn);
	float back = 0.9 * smoothstep(0.1, 1.0, age) * reach;
	float mask = body * holes * smoothstep(back - 0.03, back + 0.02, radius)
		* smoothstep(1.0, 0.85, abs(angle)) * step(0.0, p.x);
	if (mask < 0.35) discard;
	float lit = smoothstep(0.6, 1.0, bulb * 1.5) * 0.35 * (1.0 - ridge) + smoothstep(0.6, 0.9, torn) * 0.35;
	ALBEDO = mix(tint.rgb, highlight.rgb, clamp(lit, 0.0, 1.0));
	EMISSION = ALBEDO * glow;
	ROUGHNESS = 0.25;
	ALPHA = smoothstep(0.35, 0.5, mask);
}
