// The hit flash every actor surface shares: a hot tint on the struck side, a rim glow and a ripple that crosses the body
// away from the blow. Every shader an actor can wear includes it (its own look, wall-clipped, every skin), so a hit
// flashes whatever the actor looks like. SurfaceAppearanceController drives it per mesh through instance uniforms; at
// rest the amount is zero and the surface draws unchanged.
#ifndef HIT_FLASH_GDSHADERINC
#define HIT_FLASH_GDSHADERINC
// Instance uniforms take indices in declaration order and every material on a mesh must agree on them: declaring the
// wall clip's anchor first keeps these at the same index in every shader, whichever include comes first.
#include "res://scenes/levels/wall_clip.gdshaderinc"

instance uniform vec4 hit_flash_color : source_color = vec4(1.0);
// Zero at rest; the flash fades from its strength to zero over the pulse.
instance uniform float hit_flash_amount = 0.0;
// From zero at the blow to one as the ripple leaves the far side.
instance uniform float hit_progress = 0.0;
// World direction the blow travels, from the attacker into the body.
instance uniform vec3 hit_direction = vec3(0.0, 0.0, 1.0);

// Adds the flash to a lit surface's final albedo and emission. Pass NORMAL, VIEW and INV_VIEW_MATRIX.
void hit_flash(inout vec3 albedo, inout vec3 emission, vec3 normal, vec3 view, mat4 inv_view) {
	if (hit_flash_amount <= 0.0) return;
	vec3 n = normalize(normal);
	vec3 world_normal = normalize((inv_view * vec4(n, 0.0)).xyz);
	vec3 dir = length(hit_direction) > 0.01 ? normalize(hit_direction) : vec3(0.0, 0.0, 1.0);
	float rim = pow(1.0 - abs(dot(n, normalize(view))), 2.1);
	float strike_side = clamp(dot(world_normal, -dir) * 0.5 + 0.5, 0.0, 1.0);
	float ripple = exp(-pow((1.0 - strike_side - hit_progress) / 0.18, 2.0));
	float peak = hit_flash_amount * hit_flash_amount;
	albedo = mix(albedo, mix(hit_flash_color.rgb, vec3(1.0), 0.45), hit_flash_amount * (0.22 + strike_side * 0.28));
	vec3 glow = mix(hit_flash_color.rgb, vec3(1.0, 0.97, 0.9), peak * 0.65);
	emission += glow * ((rim * 1.45 + ripple * 1.25 + strike_side * peak * 1.1) * hit_flash_amount * 1.55);
}
#endif
