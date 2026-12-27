extends SceneTree
## Shows gear as the game camera sees it: the hero wears each item, at the camera profile's own angle, facing eight ways.
##
## Writes one transparent strip per item (eight square cells) at SCALE times the size of a 1080p game view, so the alpha
## channel is the outline. `silhouettes.py` turns the strips into sheets and measures how far each outline stands apart.
## Every strip shares one frozen pose, so only the gear differs. Windowed only: headless renders are blank.
##
##   godot --path . --script asset-studio/godot/render_silhouettes.gd -- <outdir> <class.tres> <outfit> [more...]
##
## An outfit is one item path, or several joined by "+" (a suit, its helmet and its weapon). "item.tres=model.glb" shows a staged
## model in that item's place; the word "bare" shows the hero without gear. "suit.tres@blockout.glb" adds rough shapes
## to a worn suit, to try an outline before modeling it: each mesh, in the hero's rest space, follows the bone it is named
## after (dots as underscores). "--pose=<clip>:<seconds>" before the outfits holds an animation's frame instead of the idle.

const StudioGlb = preload("res://asset-studio/godot/studio_glb.gd")
const FACINGS := 8
const CELL_METRES := 7.0
const SCALE := 2.0
const GAME_HEIGHT := 1080.0
const SETTLE_FRAMES := 30
const SHOT_FRAMES := 3

var _outdir: String
var _outfits: Array
var _viewport: SubViewport
var _player: Node3D
var _strip: Image
var _cell: int
var _outfit := 0
var _facing := 0
var _wait := SETTLE_FRAMES
var _ready_to_shoot := false
var _pose := PackedStringArray()
var _blockout: Array[Node] = []

func _initialize() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() < 3:
		push_error("usage: <outdir> <class.tres> <outfit> [more...]")
		quit(1)
		return
	_outdir = args[0]
	_outfits = Array(args.slice(2))
	if _outfits[0].begins_with("--pose="):
		_pose = _outfits.pop_front().trim_prefix("--pose=").split(":")
	DirAccess.make_dir_recursive_absolute(_outdir)

	var profile = load("res://scenes/main/camera/game_camera_profile.tres")
	_cell = roundi(CELL_METRES * GAME_HEIGHT / profile.Size * SCALE)
	_viewport = SubViewport.new()
	_viewport.size = Vector2i(_cell, _cell)
	_viewport.transparent_bg = true
	_viewport.own_world_3d = true
	_viewport.msaa_3d = Viewport.MSAA_4X
	_viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	root.add_child(_viewport)

	var camera := Camera3D.new()
	camera.projection = Camera3D.PROJECTION_ORTHOGONAL
	camera.size = CELL_METRES
	camera.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF
	_viewport.add_child(camera)
	var view: Basis = profile.ViewBasis
	camera.transform = Transform3D(view, Vector3(0, 1.1, 0) + view.z * profile.Distance)

	var environment := Environment.new()
	environment.background_mode = Environment.BG_COLOR
	environment.background_color = Color(0, 0, 0, 0)
	environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	environment.ambient_light_color = Color(0.65, 0.65, 0.7)
	var world := WorldEnvironment.new()
	world.environment = environment
	_viewport.add_child(world)
	var key := DirectionalLight3D.new()
	key.rotation_degrees = Vector3(-50, 10, 0)
	_viewport.add_child(key)

	var ground := StaticBody3D.new()
	var shape := CollisionShape3D.new()
	shape.shape = BoxShape3D.new()
	shape.shape.size = Vector3(20, 1, 20)
	ground.add_child(shape)
	ground.position.y = -0.5
	_viewport.add_child(ground)

	_player = load("res://scenes/player/player.tscn").instantiate()
	_player.DefaultClass = load(args[1])
	_viewport.add_child(_player)

## Holds the hero in one frame of a clip; the animation tree would blend it away.
func _strike_pose() -> void:
	_player.get_node("AnimationTree").active = false
	var animation: AnimationPlayer = _player.find_children("*", "AnimationPlayer", true, false)[0]
	animation.play(_pose[0])
	animation.seek(float(_pose[1]), true)
	animation.pause()

func _add_blockout(path: String) -> void:
	var skeleton: Skeleton3D = _player.find_children("*", "Skeleton3D", true, false)[0]
	var model := StudioGlb.load_glb(path)
	for mesh: MeshInstance3D in model.find_children("*", "MeshInstance3D", true, false):
		var bone := -1
		for index in skeleton.get_bone_count():
			if skeleton.get_bone_name(index).replace(".", "_") == mesh.name:
				bone = index
		if bone < 0:
			push_error("%s: no bone named %s" % [path, mesh.name])
			continue
		var mount := BoneAttachment3D.new()
		mount.bone_name = skeleton.get_bone_name(bone)
		skeleton.add_child(mount)
		var shape := MeshInstance3D.new()
		shape.mesh = mesh.mesh
		shape.transform = skeleton.get_bone_global_rest(bone).affine_inverse()
		mount.add_child(shape)
		_blockout.append(mount)
	model.free()

func _wear(outfit: String) -> void:
	for mount in _blockout:
		mount.free()
	_blockout.clear()
	var inventory = _player.Inventory
	for slot in inventory.Items.duplicate():
		inventory.RemoveItem(slot, slot.Quantity)
	if outfit == "bare":
		return
	for part in outfit.get_slice("@", 0).split("+"):
		var source := part.split("=")
		var item: Resource = load(source[0])
		if source.size() > 1:
			item = StudioGlb.staged(item, source[1])
		inventory.AddItem(item, 1)
	_player.InventoryController.AutoEquipItems()
	if outfit.contains("@"):
		_add_blockout(outfit.get_slice("@", 1))

func _process(_delta: float) -> bool:
	if _wait > 0:
		_wait -= 1
		return false
	if not _ready_to_shoot:
		_ready_to_shoot = true
		_player.process_mode = Node.PROCESS_MODE_DISABLED
		_player.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF
		_player.position = Vector3.ZERO
		if not _pose.is_empty():
			_strike_pose()
		_begin_outfit()
		return false
	_strip.blit_rect(_viewport.get_texture().get_image(), Rect2i(0, 0, _cell, _cell), Vector2i(_facing * _cell, 0))
	_facing += 1
	if _facing == FACINGS:
		_strip.save_png(_outdir.path_join(_label(_outfits[_outfit]) + ".png"))
		_outfit += 1
		if _outfit == _outfits.size():
			_player.free()
			return true
		_begin_outfit()
		return false
	_turn()
	return false

func _begin_outfit() -> void:
	_facing = 0
	_strip = Image.create_empty(_cell * FACINGS, _cell, false, Image.FORMAT_RGBA8)
	_wear(_outfits[_outfit])
	_turn()

func _turn() -> void:
	_player.rotation.y = TAU * _facing / FACINGS
	_wait = SHOT_FRAMES

func _label(outfit: String) -> String:
	if outfit.contains("@"):
		return outfit.get_slice("@", 1).get_file().get_basename()
	var first := outfit.get_slice("+", 0)
	return first.get_slice("=", first.count("=")).get_file().get_basename()
