shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://scenes/magic/area_visibility.gdshaderinc"

uniform float progress = 0.0;
uniform float wave_front = 0.0;
uniform float effect_fade = 1.0;
uniform bool crown = false;
uniform bool tips = false;
varying float lip;

void vertex() {
	lip = 0.0;
	if (crown || tips) {
		// Pull a scalloped sheet from the blob, then let the tall jets fold back to the floor.
		float angle = atan(VERTEX.z, VERTEX.x);
		float t = clamp(VERTEX.y + 0.5, 0.0, 1.0);
		if (tips) {
			// Invert the sheet's angular ripple to seat a glob on each of its seven crests.
			float center = float(INSTANCE_ID) * TAU / 7.0;
			angle = center;
			for (int i = 0; i < 4; i++) angle = center - 0.8 * sin(3.0 * angle) / 7.0;
			t = 1.0;
		}
		vec2 dir = vec2(cos(angle), sin(angle));
		float arc = max(0.0, 4.0 * progress * (1.0 - progress));
		float phase = 7.0 * angle + 0.8 * sin(3.0 * angle);
		float crest = 0.5 + 0.5 * cos(phase);
		float jet = t * pow(crest, 5.0);
		float reach = 0.52 + wave_front * (0.25 + t * 0.18 + jet * jet * 1.33);
		float height = t * (0.38 + crest * 0.22) + jet * (2.54 + 0.49 * cos(4.0 * angle)) - 1.57 * jet * jet;
		// Pinch the neck and widen the drop at each tip.
		float bulb = smoothstep(0.78, 0.98, jet);
		dir += vec2(-dir.y, dir.x) * sin(phase) * (0.09 * bulb - 0.064 * jet);
		vec3 drop = tips ? VERTEX * (1.45 + 0.4 * cos(4.0 * angle)) * arc : vec3(0.0);
		VERTEX = drop + vec3(dir.x * reach, 0.1 + height * arc - jet * progress * 0.46, dir.y * reach);
		lip = tips ? 0.0 : smoothstep(0.93, 1.0, t);
	}
}

void fragment() {
	if (area_is_blocked(VERTEX, INV_VIEW_MATRIX)) discard;
	vec3 n = crown ? normalize(cross(dFdx(VERTEX), dFdy(VERTEX))) : NORMAL;
	float rim = pow(1.0 - abs(dot(n, VIEW)), 2.0);
	float sheen = pow(abs(dot(n, normalize(vec3(-0.25, 0.5, 0.84)))), 38.0);
	float edge = max(rim, lip);
	ALBEDO = vec3(0.048, 0.094, 0.002) + vec3(0.34, 0.51, 0.03) * edge + vec3(0.85, 0.95, 0.54) * sheen;
	ALPHA = effect_fade * (0.84 + edge * 0.16);
}
