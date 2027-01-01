// What the sheets of a HitEffect share: its age and seed, a hash seeded per burst, and the quad that lies along the burst.
instance uniform float age : hint_range(0.0, 1.0) = 1.0;
instance uniform float seed = 0.0;

float hash(float n) { return fract(sin(n * 127.1 + seed * 311.7) * 43758.5453); }

// The world position of a unit quad along the node's -Z, turned about it to face the camera. The node stands at `anchor`
// (0..1) along the quad, which is `width` times as wide as long.
vec3 burst_sheet_position(mat4 model, mat4 inv_view, vec2 uv, float anchor, float width) {
	float size = length(model[2].xyz);
	vec3 along = -normalize(model[2].xyz);
	vec3 side = cross(inv_view[2].xyz, along);
	side = length(side) > 0.05 ? normalize(side) : inv_view[0].xyz;
	return model[3].xyz + (along * (uv.x - anchor) + side * (uv.y - 0.5) * width) * size;
}
