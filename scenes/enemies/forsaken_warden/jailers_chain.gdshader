shader_type spatial;

// The Warden's chain in flight: only as much of it shows as has left his hand. The baked chain runs from its head at z 0
// back along -Z, and the projectile's pivot faces +Z.
instance uniform float travel = 0.0;
uniform vec3 iron : source_color = vec3(0.3, 0.32, 0.35);
varying float behind;

void vertex() {
	behind = -VERTEX.z;
}

void fragment() {
	if (behind > travel) discard;
	ALBEDO = iron;
	METALLIC = 0.55;
	ROUGHNESS = 0.45;
}
