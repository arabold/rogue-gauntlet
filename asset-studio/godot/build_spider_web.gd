extends SceneTree
## Bakes the Giant Spider's silk: the cone of threads she shoots, the net that pins the hero, and the clip that curls her
## abdomen over her back to shoot it. Run after changing a shape here:
##   .agents/skills/godot-mcp/scripts/godot.sh --headless --path "$PWD" --script asset-studio/godot/build_spider_web.gd
##
## A thread is a strip of point pairs that `silk_thread.gdshaderinc` turns to the camera and rounds off, so a shader can
## bend and stretch a whole web while its threads keep their thickness. VERTEX holds the thread's centre line, NORMAL its
## direction, UV the side (-1 or 1) and half width in metres, UV2.y whether it is a droplet instead (see _droplet).

## The flying web and the net on the floor are one web in two poses, so the shot can settle into the net thread by thread:
## `web_shot.res` flies in VERTEX and NORMAL and keeps the net's point in CUSTOM0 and its direction in CUSTOM1, whose alpha
## marks the threads only the flight has. `web_net.res` holds the net alone.

const SPIDER := "res://assets/custom-monsters/beasts/spider.glb"
const OUT := "res://scenes/enemies/spider/"
const NET := "res://scenes/effects/world/webbed/web_net.res"
const RIBS := 9
## How much closer to the spinneret a stay's point lies than its rib's.
const SPREAD := 1.667

var _rng := RandomNumberGenerator.new()
var _shot := SurfaceTool.new()
var _net := SurfaceTool.new()
var _shot_count := 0
var _net_count := 0


func _init() -> void:
	_shot.begin(Mesh.PRIMITIVE_TRIANGLES)
	_shot.set_custom_format(0, SurfaceTool.CUSTOM_RGB_FLOAT)
	_shot.set_custom_format(1, SurfaceTool.CUSTOM_RGBA_FLOAT)
	_net.begin(Mesh.PRIMITIVE_TRIANGLES)
	_weave()
	_save_mesh(_shot.commit(), OUT + "web_shot.res")
	_save_mesh(_net.commit(), NET)
	_bake_clip.call_deferred()


## One vertex in both poses; an empty `landed` belongs to the flight alone.
func _vertex(at: Vector3, normal: Vector3, landed: Variant, landed_normal: Vector3, uv: Vector2, uv2: Vector2) -> void:
	var rest: Vector3 = at if landed == null else landed
	_shot.set_normal(normal); _shot.set_uv(uv); _shot.set_uv2(uv2)
	_shot.set_custom(0, Color(rest.x, rest.y, rest.z)); _shot.set_custom(1, Color(landed_normal.x, landed_normal.y, landed_normal.z, 1.0 if landed == null else 0.0))
	_shot.add_vertex(at)
	if landed == null: return
	_net.set_normal(landed_normal); _net.set_uv(uv); _net.set_uv2(uv2); _net.add_vertex(rest)


func _curve(points: PackedVector3Array) -> Curve3D:
	var curve := Curve3D.new()
	for i in points.size():
		var tangent := (points[mini(i + 1, points.size() - 1)] - points[maxi(i - 1, 0)]) / 6.0
		curve.add_point(points[i], -tangent, tangent)
	return curve


func _along(curve: Curve3D, share: float) -> Vector3:
	return curve.sample_baked(clampf(share, 0.0, 1.0) * curve.get_baked_length(), true)


## Adds one thread through `points` (smoothed) in flight and through `landing` in the net, `width` half wide, thickened at
## the ends that join another thread, with a droplet at each share in `beads`. `ease` bends how the two poses' lengths match.
func _thread(points: PackedVector3Array, landing: PackedVector3Array, width: float, joins := Vector2.ONE, beads := [], tip := 1.0, ease := 1.0) -> void:
	var flight := _curve(points)
	var landed := _curve(landing) if landing.size() > 0 else null
	var length := (landed if landed else flight).get_baked_length()
	if length < 0.001 or flight.get_baked_length() < 0.001: return
	var phase := _rng.randf() * TAU
	for i in 19:
		var t := i / 18.0
		var u := pow(t, ease)
		var direction := (_along(flight, t + 0.01) - _along(flight, t - 0.01)).normalized()
		var landed_direction := (_along(landed, u + 0.01) - _along(landed, u - 0.01)).normalized() if landed else direction
		var half := width * lerpf(1.0, tip, t) * (1.0 + 0.16 * sin(t * length * 41.0 + phase) + 0.1 * sin(t * length * 97.0))
		half *= 1.0 + joins.x * exp(-t * length / 0.035) * 0.7 + joins.y * exp(-(1.0 - t) * length / 0.035) * 0.7
		for side in [-1.0, 1.0]:
			_vertex(_along(flight, t), direction, _along(landed, u) if landed else null, landed_direction, Vector2(side, half), Vector2.ZERO)
		if i > 0:
			for k in [0, 1, 2, 1, 3, 2]: _shot.add_index(_shot_count + k - 2)
			if landed: for k in [0, 1, 2, 1, 3, 2]: _net.add_index(_net_count + k - 2)
		_shot_count += 2
		if landed: _net_count += 2
	for bead: float in beads:
		_droplet(_along(flight, bead), _along(landed, pow(bead, ease)) if landed else null, _rng.randf_range(0.026, 0.038))


## Adds a round droplet: a square around one point, its corners in NORMAL, which the shader faces to the camera.
func _droplet(at: Vector3, landed: Variant, radius: float) -> void:
	for corner: Vector3 in [Vector3(-1, -1, 0), Vector3(1, -1, 0), Vector3(-1, 1, 0), Vector3(1, 1, 0)]:
		_vertex(at, corner, landed, corner, Vector2(0, radius), Vector2(0, 1))
	for k in [0, 1, 2, 1, 3, 2]: _shot.add_index(_shot_count + k)
	_shot_count += 4
	if landed == null: return
	for k in [0, 1, 2, 1, 3, 2]: _net.add_index(_net_count + k)
	_net_count += 4


## The points of a thread that hangs between two others, its middle displaced by `sag`.
func _hang(from: Vector3, to: Vector3, sag: Vector3) -> PackedVector3Array:
	var points := PackedVector3Array()
	for k in 9: points.append(from.lerp(to, k / 8.0) + sag * 4.0 * (k / 8.0) * (1.0 - k / 8.0))
	return points


## A point on a rib in flight, `z` of the way from the spinneret (0) to the front (1).
func _rib(rib: Dictionary, z: float) -> Vector3:
	return Vector3(cos(rib.around), sin(rib.around), 0) * rib.fan * pow(z / rib.end, 1.35) + Vector3(0, 0, z)


## The same rib as a stay of the net: from the hero's hips it sweeps down and out to the floor.
func _stay(rib: Dictionary, t: float) -> Vector3:
	var out := lerpf(0.27, rib.reach, t)
	return Vector3(sin(rib.angle) * out, 0.035 + rib.height * pow(1.0 - t, 1.55), cos(rib.angle) * out)


## Where a point `t` down a stay sits along its rib in flight: the lace near the hips opens out toward the front.
func _flown(rib: Dictionary, t: float) -> Vector3:
	return _rib(rib, rib.end * pow(clampf(t, 0.0, 1.0), 1.0 / SPREAD))


## Weaves the web. In flight, threads bundled at the spinneret (z 0) fan out to the front (z 1), one unit long and about one
## wide; on the floor, in metres, stays run from the hips to the floor. A flight along +Z throws the front's upper edge over
## the hero to the net's far side (+Z), so `around` is a quarter turn less `angle`.
func _weave() -> void:
	_rng.seed = 11
	var ribs := []
	for i in RIBS:
		var angle := TAU * (i + _rng.randf_range(-0.2, 0.2)) / RIBS
		ribs.append({angle = angle, reach = _rng.randf_range(1.15, 1.6), height = _rng.randf_range(0.7, 1.0),
			around = PI / 2.0 - angle, fan = _rng.randf_range(0.8, 1.0), end = _rng.randf_range(0.86, 1.0)})
	for rib: Dictionary in ribs:
		var flight := PackedVector3Array()
		var stay := PackedVector3Array()
		for k in 7:
			flight.append(_rib(rib, rib.end * k / 6.0)); stay.append(_stay(rib, k / 6.0))
		_thread(flight, stay, 0.021, Vector2.ZERO, [_rng.randf_range(0.6, 0.85)] if _rng.randf() < 0.5 else [], 0.65, SPREAD)
	for level: float in [0.02, 0.13, 0.25, 0.38, 0.52, 0.68]:
		for i in RIBS:
			var a: Dictionary = ribs[i]
			var b: Dictionary = ribs[(i + 1) % RIBS]
			if level > 0.5 and _rng.randf() < 0.2: continue
			var from := level + _rng.randf_range(-0.025, 0.025) if level > 0.05 else 0.0
			var to := level + _rng.randf_range(-0.025, 0.025) if level > 0.05 else 0.0
			var middle := (_stay(a, from) + _stay(b, to)) / 2.0
			var sag := 0.8 if level > 0.05 else 1.04
			_thread(_lace(_flown(a, maxf(from, 0.01)), _flown(b, maxf(to, 0.01))),
				_hang(_stay(a, from), _stay(b, to), Vector3(middle.x * (sag - 1.0), maxf(-0.03, 0.03 - middle.y), middle.z * (sag - 1.0))),
				0.0145, Vector2.ONE, [_rng.randf_range(0.25, 0.75)] if _rng.randf() < 0.22 else [])
	# A few threads cross the lace, as a web torn and tangled by the struggle.
	for i in 12:
		var a: Dictionary = ribs[_rng.randi() % RIBS]
		var b: Dictionary = ribs[(ribs.find(a) + 1) % RIBS]
		var t := _rng.randf_range(0.05, 0.45)
		_thread(_lace(_flown(a, t), _flown(b, t + 0.2)),
			PackedVector3Array([_stay(a, t), (_stay(a, t) + _stay(b, t + 0.2)) / 2.0 * Vector3(0.92, 0.9, 0.92), _stay(b, t + 0.2)]), 0.012)
	_weave_flight(ribs)


## The lace between two ribs in flight, drawn back and in by its own slack.
func _lace(from: Vector3, to: Vector3) -> PackedVector3Array:
	var middle := (from + to) / 2.0
	return _hang(from, to, Vector3(-middle.x * 0.2, -middle.y * 0.2, -0.055))


## The threads that only fill the shot: a last row of lace at its front, and a heart of thicker strands tied to its rim.
func _weave_flight(ribs: Array) -> void:
	for i in RIBS:
		_thread(_lace(_rib(ribs[i], ribs[i].end * 0.95), _rib(ribs[(i + 1) % RIBS], ribs[(i + 1) % RIBS].end * 0.95)), [], 0.014)
	var inner := []
	for i in 7:
		inner.append({around = TAU * (i + _rng.randf_range(-0.3, 0.3)) / 7, fan = _rng.randf_range(0.14, 0.52), end = _rng.randf_range(0.66, 0.95)})
	for rib: Dictionary in inner:
		var points := PackedVector3Array()
		for k in 7: points.append(_rib(rib, rib.end * k / 6.0))
		_thread(points, [], 0.026, Vector2.ZERO, [1.0], 0.6)
	for i in 34:
		var a: Dictionary = inner[i % inner.size()]
		var b: Dictionary = ribs[_rng.randi() % RIBS] if i % 3 else inner[_rng.randi() % inner.size()]
		if a == b: continue
		var from := _rib(a, a.end * _rng.randf_range(0.45, 1.0))
		var to := _rib(b, clampf(from.z + _rng.randf_range(-0.12, 0.16), 0.2, b.end))
		_thread(_hang(from, to, Vector3(_rng.randf_range(-0.09, 0.09), _rng.randf_range(-0.12, 0.03), _rng.randf_range(-0.05, 0.0))), [],
			_rng.randf_range(0.01, 0.016), Vector2.ONE, [_rng.randf_range(0.3, 0.7)] if i % 4 == 0 else [])


func _save_mesh(mesh: ArrayMesh, path: String) -> void:
	print(path, " ", mesh.surface_get_array_len(0), " vertices ", mesh.get_aabb(), " ", error_string(ResourceSaver.save(mesh, path, ResourceSaver.FLAG_COMPRESS)))


## The web clip: the Idle's own stance, feet planted, with the abdomen dipping, whipping up over the back, holding while the
## silk is out and settling again. Only the abdomen's bone turns, about its joint, so nothing stretches.
func _bake_clip() -> void:
	var model: Node3D = load(SPIDER).instantiate()
	root.add_child(model)
	await process_frame
	var player: AnimationPlayer = model.find_children("*", "AnimationPlayer", true, false)[0]
	var skeleton: Skeleton3D = model.find_children("*", "Skeleton3D", true, false)[0]
	var idle := player.get_animation("Idle")
	var bone := skeleton.find_bone("Abdomen")
	var angles := Curve.new()
	angles.min_value = -30; angles.max_value = 150
	# Time (1 s clip) and degrees; the attack's ContactStart is where the silk leaves.
	for key: Vector2 in [Vector2(0, 0), Vector2(0.13, -14), Vector2(0.31, 124), Vector2(0.39, 110), Vector2(0.44, 118), Vector2(0.52, 112), Vector2(0.84, 112), Vector2(0.96, -4), Vector2(1, 0)]:
		angles.add_point(key, 0, 0)
	var clip := Animation.new()
	clip.length = 1.0; clip.step = 1.0 / 30.0
	for track in idle.get_track_count():
		clip.add_track(idle.track_get_type(track), track); clip.track_set_path(track, idle.track_get_path(track))
	var to_model := model.global_transform.affine_inverse() * skeleton.global_transform
	player.play("Idle"); player.pause()
	for frame in 31:
		var time := frame / 30.0
		player.seek(time, true)
		for track in idle.get_track_count():
			match idle.track_get_type(track):
				Animation.TYPE_POSITION_3D: clip.position_track_insert_key(track, time, idle.position_track_interpolate(track, time))
				Animation.TYPE_SCALE_3D: clip.scale_track_insert_key(track, time, idle.scale_track_interpolate(track, time))
				Animation.TYPE_ROTATION_3D:
					var turn := idle.rotation_track_interpolate(track, time)
					if idle.track_get_path(track).get_concatenated_subnames() == "Abdomen":
						var parent := (to_model * skeleton.get_bone_global_pose(skeleton.get_bone_parent(bone))).basis.get_rotation_quaternion()
						turn = parent.inverse() * Quaternion(Vector3.RIGHT, deg_to_rad(angles.sample(time))) * parent * turn
					clip.rotation_track_insert_key(track, time, turn)
	var library := AnimationLibrary.new()
	library.add_animation("Shoot", clip)
	print(OUT + "web_shot_clip.res ", error_string(ResourceSaver.save(library, OUT + "web_shot_clip.res", ResourceSaver.FLAG_COMPRESS)))
	# Where the silk leaves her, for the scene's Muzzle marker (the giant is 2.2 times this size).
	player.seek(0, true)
	var pose := to_model * skeleton.get_bone_global_pose(bone)
	player.add_animation_library("web", library)
	for t in [0.39, 0.6]:
		player.play("web/Shoot"); player.seek(t, true)
		print("spinneret at ", t, " ", to_model * skeleton.get_bone_global_pose(bone) * (pose.affine_inverse() * (pose.origin + Vector3(0, -0.056, -0.268))))
	quit()
