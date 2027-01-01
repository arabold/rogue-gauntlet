shader_type spatial;
// A shaft of light standing on the floor under loot, on a QuadMesh one unit tall whose bottom edge lies at its origin;
// the node's scale sets its width and height. It turns about
// the vertical axis to face the camera, and thins out with height until nothing is left above the walls. The color
// comes per instance, so every beam shares one material.
render_mode unshaded, cull_disabled, blend_add, depth_draw_never, shadows_disabled, fog_disabled;

instance uniform vec4 tint : source_color = vec4(1.0);
// How bright it stands out: less for everyday finds.
instance uniform float strength : hint_range(0.0, 2.0) = 1.0;
uniform float brightness : hint_range(0.0, 4.0) = 0.9;
// Width of the bright middle and of the haze around it, as shares of the half width.
uniform float core_width : hint_range(0.02, 1.0) = 0.16;
uniform float haze_width : hint_range(0.05, 1.0) = 0.42;
// How fast it thins out on its way up.
uniform float fade : hint_range(0.5, 4.0) = 1.15;
uniform float shimmer_speed : hint_range(0.0, 2.0) = 0.35;

varying float seed;
varying float meters;

void vertex() {
	vec3 origin = MODEL_MATRIX[3].xyz;
	vec3 to_camera = INV_VIEW_MATRIX[2].xyz;
	vec3 right = normalize(vec3(to_camera.z, 0.0, -to_camera.x));
	float tall = length(MODEL_MATRIX[1].xyz);
	vec3 world = origin + right * VERTEX.x * length(MODEL_MATRIX[0].xyz) + vec3(0.0, VERTEX.y * tall, 0.0);
	MODELVIEW_MATRIX = VIEW_MATRIX;
	meters = VERTEX.y * tall;
	VERTEX = world;
	seed = fract(dot(origin.xz, vec2(0.37, 0.61)));
}

void fragment() {
	float side = (UV.x - 0.5) * 2.0;
	float height = 1.0 - UV.y;
	// Opens slightly toward the top, as light from a spot on the floor does.
	float spread = side / mix(0.8, 1.0, height);
	float core = exp(-pow(spread / core_width, 2.0));
	float haze = exp(-pow(spread / haze_width, 2.0));
	// Soft streaks that drift up inside the shaft.
	float drift = meters * 0.4 - TIME * shimmer_speed + seed * 17.0;
	float streaks = 0.85 + 0.15 * sin(side * 9.0 + seed * 6.28 + sin(drift * 2.1) * 1.3) * sin(drift * 3.7);
	float edge = 1.0 - smoothstep(0.75, 1.0, abs(side));
	float rise = pow(1.0 - height, fade) * smoothstep(0.0, 0.2, meters);
	ALBEDO = mix(tint.rgb, vec3(1.0), 0.35 * core * rise) * brightness;
	ALPHA = clamp((core * 0.55 + haze * 0.3) * streaks * edge * rise * strength, 0.0, 1.0);
}
