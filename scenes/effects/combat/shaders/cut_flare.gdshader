shader_type spatial;
// The flash of a blade through a body: a needle of light along the cut (-Z of its node), turned to face the camera. It snaps to
// full length at once, then thins away from its tail. HitEffect drives age.
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, fog_disabled;

uniform vec4 core : source_color = vec4(1.0, 0.98, 0.92, 1.0);
uniform vec4 halo : source_color = vec4(1.0, 0.55, 0.25, 1.0);
uniform float energy : hint_range(0.0, 12.0) = 4.0;
uniform float width : hint_range(0.01, 1.0) = 0.2;
instance uniform float age : hint_range(0.0, 1.0) = 1.0;
instance uniform float seed = 0.0;

void vertex() {
	float size = length(MODEL_MATRIX[2].xyz);
	vec3 along = -normalize(MODEL_MATRIX[2].xyz);
	vec3 side = cross(INV_VIEW_MATRIX[2].xyz, along);
	side = length(side) > 0.05 ? normalize(side) : INV_VIEW_MATRIX[0].xyz;
	vec3 world = MODEL_MATRIX[3].xyz + (along * (UV.x - 0.5) + side * (UV.y - 0.5) * width) * size;
	POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(world, 1.0);
}

void fragment() {
	float tail = smoothstep(0.15, 1.0, age);
	float x = clamp((UV.x - tail) / max(1.0 - tail, 0.001), 0.0, 1.0);
	float taper = pow(sin(x * PI), 0.7) * step(tail, UV.x) * (1.0 - age * age);
	float across = abs(UV.y - 0.5) * 2.0;
	float needle = smoothstep(taper * 0.22, 0.0, across);
	float glow = pow(max(0.0, 1.0 - across / max(taper, 0.001)), 2.5) * step(0.001, taper);
	ALBEDO = (core.rgb * needle + halo.rgb * glow * 0.25) * energy;
	ALPHA = clamp(needle + glow * 0.4, 0.0, 1.0) * (1.0 - age);
}
