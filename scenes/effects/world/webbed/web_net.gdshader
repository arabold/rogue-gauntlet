shader_type spatial;
render_mode cull_disabled, shadows_disabled, skip_vertex_transform;
#include "res://scenes/effects/world/webbed/silk_thread.gdshaderinc"

// The net that pins a caught body to the floor. The spider's flying web settles into exactly this shape, so it appears
// only as that lands, strains and trembles as the body struggles, and dissolves where it stands as it gives.
uniform float envelope : hint_range(0.0, 1.0) = 1.0;
uniform float effect_time = 0.0;
uniform float phase = 0.0;

vec3 net(vec3 p) {
	float strain = pow(abs(sin(effect_time * 2.3 + phase)), 6.0) * smoothstep(SILK_LANDING, SILK_LANDING + 0.4, effect_time);
	float out_there = length(p.xz);
	float loose = 1.0 - smoothstep(0.9, 1.5, out_there);
	p.x += (sin(effect_time * 31.0 + p.z * 9.0) * 0.012 + sin(effect_time * 4.1) * 0.02) * strain * loose;
	p.y += sin(effect_time * 27.0 + out_there * 11.0) * 0.012 * strain * loose;
	return p;
}

void vertex() {
	silk_rest = silk_net_rest(VERTEX);
	vec3 at = net(VERTEX);
	vec3 center = (MODELVIEW_MATRIX * vec4(at, 1.0)).xyz;
	silk_across = silk_facing(center, (MODELVIEW_MATRIX * vec4(net(VERTEX + NORMAL * 0.02), 1.0)).xyz);
	silk_point = UV2.y > 0.5 ? vec3(NORMAL.xy, 1.0) : vec3(UV.x, 0.0, 0.0);
	VERTEX = center + silk_offset(silk_across, NORMAL, UV, UV2.y);
	POSITION = silk_on_floor(PROJECTION_MATRIX, VERTEX, 1.0 - smoothstep(0.05, 0.3, at.y));
	NORMAL = vec3(0.0, 0.0, 1.0);
}

void fragment() {
	float landed = smoothstep(SILK_LANDING - 0.06, SILK_LANDING, effect_time);
	if (!silk_remains(silk_point, silk_rest, 1.0 - envelope * landed)) discard;
	float height = silk_round(silk_point);
	NORMAL = silk_normal(silk_across, silk_point, height);
	ALBEDO = silk_color(silk_point, height);
	EMISSION = ALBEDO * sheen;
	ROUGHNESS = mix(0.45, 0.12, silk_point.z);
	SPECULAR = 0.5;
}
