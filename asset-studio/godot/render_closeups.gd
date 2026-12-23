extends SceneTree
#
# Renders close-ups of finished monsters, one sheet per model, to review the faces and hands the game-camera lineup is
# too far away to show. Each sheet holds the head from the front, both sides and above, the whole body and the right
# hand, posed on the first frame of the idle clip, drawn with the game's material kinds under a soft light close to
# the game's brightness. Windowed only: headless renders come out blank.
#
#   .agents/skills/godot-mcp/scripts/godot.sh --path "$PWD" \
#     --script asset-studio/godot/render_closeups.gd -- <outdir> <model.glb> [more...]
#
# A model is a `res://` path, or an absolute path to a staged GLB. Produces <outdir>/<model name>.png.

const TILE = 560
const COLUMNS = 3
const FOV = 25.0
const HEAD = ["head", "jaw", "eye", "snake", "lid"] # words in the names of the bones a face hangs on
# (what to frame, the direction to look from)
const SHOTS = [
	["head", Vector3(0, 0.08, 1)],
	["head", Vector3(0.8, 0.12, 0.7)],
	["head", Vector3(-0.8, 0.12, 0.7)],
	["head", Vector3(0.25, 0.8, 0.8)],
	["body", Vector3(0.45, 0.3, 1)],
	["hand", Vector3(-0.7, 0.2, 0.8)],
]

var _viewport: SubViewport
var _camera: Camera3D


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() < 2:
		push_error("usage: render_closeups.gd -- <outdir> <model.glb> [more...]")
		quit(1)
		return
	DirAccess.make_dir_recursive_absolute(args[0])
	_stage()
	var failed := false
	for path in args.slice(1):
		var model := _load_model(path)
		if model == null:
			push_error("cannot load " + path)
			failed = true
			continue
		await _render(model, args[0].path_join(path.get_file().get_basename() + ".png"))
	quit(1 if failed else 0)


func _stage() -> void:
	_viewport = SubViewport.new()
	_viewport.size = Vector2i(TILE, TILE)
	_viewport.own_world_3d = true
	_viewport.msaa_3d = Viewport.MSAA_4X
	_viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	root.add_child(_viewport)
	var environment := Environment.new()
	environment.background_mode = Environment.BG_COLOR
	environment.background_color = Color(0.16, 0.17, 0.2)
	environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	environment.ambient_light_color = Color(0.8, 0.85, 1)
	environment.ambient_light_energy = 0.3
	environment.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	var world := WorldEnvironment.new()
	world.environment = environment
	_viewport.add_child(world)
	_add_light(Vector3(-35, 30, 0), 0.55, true)
	_add_light(Vector3(-20, -60, 0), 0.15, false)
	_camera = Camera3D.new()
	_camera.fov = FOV
	_camera.near = 0.02
	# Each shot jumps the camera; interpolated, it would be caught on the way.
	_camera.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF
	_viewport.add_child(_camera)
	_camera.current = true


func _add_light(degrees: Vector3, energy: float, shadow: bool) -> void:
	var light := DirectionalLight3D.new()
	light.rotation_degrees = degrees
	light.light_energy = energy
	light.shadow_enabled = shadow
	_viewport.add_child(light)


func _load_model(path: String) -> Node3D:
	if path.begins_with("res://"):
		var scene: PackedScene = load(path)
		return scene.instantiate() if scene else null
	var document := GLTFDocument.new()
	var state := GLTFState.new()
	return document.generate_scene(state) if document.append_from_file(path, state) == OK else null


func _render(model: Node3D, out: String) -> void:
	_viewport.add_child(model)
	var finish: Node = load("res://scenes/components/ActorSurfaceFinish.cs").new()
	finish.set("Target", model)
	finish.set("Kinds", load("res://scenes/levels/lighting/surface_finishes/material_kinds.tres"))
	model.add_child(finish)
	for player: AnimationPlayer in model.find_children("*", "AnimationPlayer", true, false):
		for clip in player.get_animation_list():
			if "idle" in clip.to_lower():
				player.play(clip)
				player.seek(0, true)
				player.pause()
				break
	await process_frame

	var boxes := {
		"body": _bounds(model, func(_bone): return true),
		"head": _bounds(model, func(bone): return HEAD.any(func(word): return word in bone)),
		"hand": _bounds(model, func(bone): return ("hand" in bone or "wrist" in bone) and bone.ends_with("r")),
	}
	var rows := ceili(float(SHOTS.size()) / COLUMNS)
	var sheet := Image.create(TILE * COLUMNS, TILE * rows, false, Image.FORMAT_RGBA8)
	for i in SHOTS.size():
		var box: AABB = boxes[SHOTS[i][0]]
		if box.size.length() < 0.02:
			box = boxes["body"]
		var distance := box.size.length() * 0.43 / sin(deg_to_rad(FOV / 2))
		var center := box.get_center()
		_camera.look_at_from_position(center + SHOTS[i][1].normalized() * distance, center)
		for frame in 2:
			await process_frame
		await RenderingServer.frame_post_draw
		var shot := _viewport.get_texture().get_image()
		shot.convert(Image.FORMAT_RGBA8)
		sheet.blit_rect(shot, Rect2i(0, 0, TILE, TILE), Vector2i(i % COLUMNS, i / COLUMNS) * TILE)
	sheet.save_png(out)
	print(out)
	_viewport.remove_child(model)
	model.queue_free()


# The posed bounds of the vertices skinned mostly to bones whose lowercase name passes `pick`.
func _bounds(model: Node3D, pick: Callable) -> AABB:
	var points := PackedVector3Array()
	for mesh: MeshInstance3D in model.find_children("*", "MeshInstance3D", true, false):
		var skeleton := mesh.get_node_or_null(mesh.skeleton) as Skeleton3D
		if mesh.skin == null or skeleton == null:
			continue
		var poses: Array[Transform3D] = []
		var picked: Array[bool] = []
		for i in mesh.skin.get_bind_count():
			var bone := mesh.skin.get_bind_bone(i)
			if bone < 0:
				bone = skeleton.find_bone(mesh.skin.get_bind_name(i))
			poses.append(skeleton.global_transform * skeleton.get_bone_global_pose(bone) * mesh.skin.get_bind_pose(i))
			picked.append(pick.call(skeleton.get_bone_name(bone).to_lower()))
		for surface in mesh.mesh.get_surface_count():
			var arrays := mesh.mesh.surface_get_arrays(surface)
			var vertices: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
			var bones = arrays[Mesh.ARRAY_BONES]
			var weights = arrays[Mesh.ARRAY_WEIGHTS]
			var influences: int = bones.size() / vertices.size()
			for v in vertices.size():
				var point := Vector3.ZERO
				var share := 0.0
				for k in range(v * influences, (v + 1) * influences):
					if weights[k] > 0.0:
						point += poses[bones[k]] * vertices[v] * weights[k]
						if picked[bones[k]]:
							share += weights[k]
				if share >= 0.6:
					points.append(point)
	if points.is_empty():
		return AABB()
	var box := AABB(points[0], Vector3.ZERO)
	for point in points:
		box = box.expand(point)
	return box
