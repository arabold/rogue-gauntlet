shader_type spatial;
// Writes the nearest surface's depth for Model/CapstanHead before capstan_fade.gdshader colours it.
// Fragments faded out above the tier-1 beams or near the camera plane are discarded so the invisible upper tower
// never occludes walls or wisps behind it.
render_mode unshaded, blend_add, depth_draw_always, cull_back, shadows_disabled, fog_disabled;

uniform float fade_start = 6.8;
uniform float fade_end = 10.4;
uniform float near_fade_end = 0.5;
uniform float near_fade_start = 3.2;

varying float local_height;

void vertex() {
	local_height = VERTEX.y;
}

void fragment() {
	float height_alpha = 1.0 - smoothstep(fade_start, fade_end, local_height);
	float near_alpha = smoothstep(near_fade_end, near_fade_start, -VERTEX.z);
	if (height_alpha * near_alpha <= 0.01) {
		discard;
	}
	ALBEDO = vec3(0.0);
	ALPHA = 1.0;
}
