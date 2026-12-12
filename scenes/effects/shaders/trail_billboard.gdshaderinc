// Faces a Trail3D ribbon to the camera. In its default Billboard alignment a Trail3D leaves the spread to its
// material: each section's two vertices sit on the trail's centre line with its tangent in CUSTOM0.xyz and a signed
// half width in CUSTOM0.w. Call trail_billboard() from vertex() in every shader a billboarded Trail3D draws with.
// Meshes without CUSTOM0, such as other users of a shared ribbon shader, pass through unchanged.
void trail_billboard(inout vec3 vertex, inout vec3 normal, vec4 custom0, mat4 modelview) {
	if (dot(custom0.xyz, custom0.xyz) <= 0.0) {
		return;
	}
	vec3 eye = (inverse(modelview) * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	vec3 side = normalize(cross(vertex - eye, custom0.xyz));
	vertex += custom0.w * side;
	normal = normalize(cross(custom0.xyz, side));
}
