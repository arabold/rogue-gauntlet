extends SceneTree
## Bakes the single pieces that fly when a nest breaks (`DebrisBurst`), each about its own middle, from models the game
## already has: a skeleton's skull and limbs, and the rocks a roost is piled of. Also shapes the newborn spiders of a dying
## spider nest, running (`BroodSwarm`) and dead with their legs drawn in, the baby rats and bats of the other great nests, and
## a shard of eggshell.
## scripts/godot.sh --headless --path "$PWD" --script asset-studio/godot/build_nest_debris.gd

const OUT := "res://scenes/levels/encounters/debris/"
const SKELETON := "res://assets/kaykit-skeletons/Skeleton_Minion.glb"
const BONES := {"skull": "Skeleton_Minion_Head", "arm_bone": "Skeleton_Minion_ArmLeft", "leg_bone": "Skeleton_Minion_LegLeft"}
const ROOST := "res://assets/custom-props/ruins/rubble_large.glb"
const RIB := "res://assets/custom-props/rat_den/rat_burrow_rib.glb"
const TAIL := "res://assets/custom-props/rat_den/rat_burrow_tail.glb"
const ROCKS := 6
# Vertices this close are the same corner.
const WELD := Vector3.ONE * 0.0005

var _models: Array[Node] = []


func _init() -> void:
	DirAccess.make_dir_recursive_absolute(OUT)
	var skeleton: Node = load(SKELETON).instantiate()
	for bone: String in BONES:
		var source: MeshInstance3D = skeleton.find_children(BONES[bone], "MeshInstance3D", true, false)[0]
		var arrays := source.mesh.surface_get_arrays(0)
		_save(bone, source, arrays[Mesh.ARRAY_INDEX])
	skeleton.free()
	var pile := _mesh_of(ROOST)
	var rocks := _loose_parts(pile.mesh)
	rocks.sort_custom(func(a: PackedInt32Array, b: PackedInt32Array) -> bool: return _size(pile.mesh, a) > _size(pile.mesh, b))
	for i in ROCKS: _save("rock_%d" % (i + 1), pile, rocks[i])
	var rib := _mesh_of(RIB)
	_save("rib", rib, rib.mesh.surface_get_arrays(0)[Mesh.ARRAY_INDEX])
	_store("rat_tail", _mesh_of(TAIL).mesh)
	for model in _models: model.free()
	_spider("newborn_spider", false)
	_spider("dead_hatchling", true)
	_rat()
	_bat()
	_shard()
	quit()


## A jagged piece of an egg's shell, bulging a little.
func _shard() -> void:
	seed(11)
	var tool := SurfaceTool.new()
	tool.begin(Mesh.PRIMITIVE_TRIANGLES)
	var rim := PackedVector3Array()
	for k in 7:
		var out := Vector2.from_angle(TAU * k / 7) * randf_range(0.09, 0.2)
		rim.append(Vector3(out.x, -1.6 * out.length_squared(), out.y))
	for k in 7:
		for corner: Vector3 in [Vector3.ZERO, rim[k], rim[(k + 1) % 7]]: tool.add_vertex(corner)
	tool.generate_normals()
	_store("shell_shard", tool.commit())


## A spider the size of a hand, facing +Z, its feet on the floor. COLOR.r is how far a point swings with its leg, 0 at the
## body, and COLOR.g when the leg steps (`newborn.gdshader`).
func _spider(piece: String, dead: bool) -> void:
	var tool := SurfaceTool.new()
	tool.begin(Mesh.PRIMITIVE_TRIANGLES)
	var lift := 0.075
	tool.set_color(Color(0, 0, 0))
	_blob(tool, Vector3(0, lift + 0.02, -0.075), Vector3(0.075, 0.066, 0.09))
	_blob(tool, Vector3(0, lift, 0.045), Vector3(0.046, 0.04, 0.05))
	for side: float in [-1, 1]:
		for k in 4:
			var out := Vector3(side, 0, 0).rotated(Vector3.UP, -side * lerpf(0.9, -0.9, k / 3.0))
			var hip := Vector3(side * 0.03, lift, 0.05 - 0.02 * k)
			var knee := hip + out * (0.07 if dead else 0.11) + Vector3.UP * (0.07 if dead else 0.075)
			var foot := hip + (out * 0.02 + Vector3.UP * 0.12 if dead else out * 0.23 + Vector3.DOWN * lift)
			var step := float((k + int(side > 0)) % 2)
			_limb(tool, hip, knee, 0.014, 0.012, Color(0, step, 0), Color(0.5, step, 0))
			_limb(tool, knee, foot, 0.012, 0.004, Color(0.5, step, 0), Color(1, step, 0))
	tool.generate_normals()
	_store(piece, tool.commit())


## A baby rat, 0.4 m with its tail, running toward +Z. Colored like the spider: legs, ears and tail swing and are bare.
func _rat() -> void:
	var tool := SurfaceTool.new()
	tool.begin(Mesh.PRIMITIVE_TRIANGLES)
	tool.set_color(Color(0, 0, 0))
	_blob(tool, Vector3(0, 0.085, -0.03), Vector3(0.062, 0.06, 0.1))
	_blob(tool, Vector3(0, 0.095, 0.09), Vector3(0.044, 0.042, 0.062))
	for side: float in [-1, 1]:
		tool.set_color(Color(0.3, 0, 0))
		_blob(tool, Vector3(side * 0.04, 0.14, 0.07), Vector3(0.026, 0.028, 0.01))
		for k in 2:
			var hip := Vector3(side * 0.04, 0.06, 0.04 - 0.11 * k)
			_limb(tool, hip, hip + Vector3(side * 0.02, -0.06, 0.02), 0.016, 0.01, Color(0.2, k, 0), Color(1, k, 0))
	_limb(tool, Vector3(0, 0.08, -0.11), Vector3(0, 0.05, -0.2), 0.014, 0.01, Color(0.3, 0, 0), Color(0.5, 0, 0))
	_limb(tool, Vector3(0, 0.05, -0.2), Vector3(0, 0.07, -0.3), 0.01, 0.003, Color(0.5, 0, 0), Color(1, 0, 0))
	tool.generate_normals()
	_store("newborn_rat", tool.commit())


## A young bat, 0.5 m across, flying toward +Z about its middle. COLOR.r is how far a point beats with its wing
## (`newborn_bat.gdshader`).
func _bat() -> void:
	var tool := SurfaceTool.new()
	tool.begin(Mesh.PRIMITIVE_TRIANGLES)
	tool.set_color(Color(0, 0, 0))
	_blob(tool, Vector3(0, 0, -0.01), Vector3(0.045, 0.042, 0.075))
	_blob(tool, Vector3(0, 0.02, 0.08), Vector3(0.036, 0.034, 0.036))
	for side: float in [-1, 1]:
		_limb(tool, Vector3(side * 0.02, 0.04, 0.08), Vector3(side * 0.032, 0.095, 0.075), 0.017, 0.002, Color(0, 0, 0), Color(0, 0, 0))
		var points := [[0.02, 0.05, 0.02], [0.13, 0.1, 0.5], [0.27, 0.02, 1.0], [0.18, -0.03, 0.65], [0.14, -0.1, 0.5], [0.08, -0.04, 0.3], [0.02, -0.07, 0.02]]
		for k in range(1, points.size() - 1):
			for corner: Array in [points[0], points[k], points[k + 1]]:
				tool.set_color(Color(corner[2], 0, 0))
				tool.add_vertex(Vector3(side * corner[0], 0.01, corner[1]))
	tool.generate_normals()
	_store("newborn_bat", tool.commit())


func _blob(tool: SurfaceTool, middle: Vector3, size: Vector3) -> void:
	var at := func(ring: int, side: int) -> Vector3:
		var up := PI * ring / 4.0
		var turn := TAU * side / 7.0
		return middle + Vector3(sin(up) * cos(turn), cos(up), sin(up) * sin(turn)) * size
	for ring in 4:
		for side in 7:
			if ring > 0:
				for corner: Vector2i in [Vector2i(ring, side), Vector2i(ring, side + 1), Vector2i(ring + 1, side)]: tool.add_vertex(at.call(corner.x, corner.y))
			if ring < 3:
				for corner: Vector2i in [Vector2i(ring, side + 1), Vector2i(ring + 1, side + 1), Vector2i(ring + 1, side)]: tool.add_vertex(at.call(corner.x, corner.y))


func _limb(tool: SurfaceTool, from: Vector3, to: Vector3, thick: float, thin: float, near: Color, far: Color) -> void:
	var along := (to - from).normalized()
	var x := along.cross(Vector3.FORWARD if absf(along.z) < 0.9 else Vector3.UP).normalized()
	var y := along.cross(x)
	for k in 3:
		var a := x * cos(TAU * k / 3) + y * sin(TAU * k / 3)
		var b := x * cos(TAU * (k + 1) / 3) + y * sin(TAU * (k + 1) / 3)
		for corner: Array in [[from + a * thick, near], [from + b * thick, near], [to + a * thin, far], [from + b * thick, near], [to + b * thin, far], [to + a * thin, far]]:
			tool.set_color(corner[1])
			tool.add_vertex(corner[0])


## The triangles of each part of `mesh` that touches no other.
func _loose_parts(mesh: Mesh) -> Array:
	var arrays := mesh.surface_get_arrays(0)
	var points: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
	var index: PackedInt32Array = arrays[Mesh.ARRAY_INDEX]
	var parent := {}
	for point in points: parent[point.snapped(WELD)] = point.snapped(WELD)
	for i in range(0, index.size(), 3):
		var first := _root(parent, points[index[i]])
		for j in [1, 2]: parent[_root(parent, points[index[i + j]])] = first
	var parts := {}
	for i in range(0, index.size(), 3):
		var part := _root(parent, points[index[i]])
		if not parts.has(part): parts[part] = PackedInt32Array()
		for j in 3: parts[part].append(index[i + j])
	return parts.values()


func _root(parent: Dictionary, point: Vector3) -> Vector3:
	var at := point.snapped(WELD)
	while parent[at] != at: at = parent[at]
	return at


func _bounds(points: PackedVector3Array, index: PackedInt32Array) -> AABB:
	var box := AABB(points[index[0]], Vector3.ZERO)
	for i in index: box = box.expand(points[i])
	return box


func _size(mesh: Mesh, index: PackedInt32Array) -> float:
	return _bounds(mesh.surface_get_arrays(0)[Mesh.ARRAY_VERTEX], index).get_volume()


func _save(piece: String, source: MeshInstance3D, index: PackedInt32Array) -> void:
	var arrays := source.mesh.surface_get_arrays(0)
	var points: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
	var middle := _bounds(points, index).get_center()
	# Only the vertices this piece uses; lying about by itself, a bone follows no skeleton.
	var used := {}
	var own := PackedInt32Array()
	for i in index:
		if not used.has(i): used[i] = used.size()
		own.append(used[i])
	var kept := []
	kept.resize(Mesh.ARRAY_MAX)
	for channel in [Mesh.ARRAY_VERTEX, Mesh.ARRAY_NORMAL, Mesh.ARRAY_TEX_UV, Mesh.ARRAY_TEX_UV2]:
		if arrays[channel] == null: continue
		var values = arrays[channel].duplicate()
		values.resize(used.size())
		for i: int in used: values[used[i]] = arrays[channel][i] - (middle if channel == Mesh.ARRAY_VERTEX else arrays[channel][i] * 0.0)
		kept[channel] = values
	kept[Mesh.ARRAY_INDEX] = own
	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, kept)
	mesh.surface_set_material(0, source.get_active_material(0).duplicate())
	_store(piece, mesh)


func _store(piece: String, mesh: Mesh) -> void:
	print(piece, " ", mesh.get_aabb().size, " ", error_string(ResourceSaver.save(mesh, OUT + piece + ".res", ResourceSaver.FLAG_COMPRESS)))


## The one mesh of a model, which stays loaded until all pieces are baked.
func _mesh_of(path: String) -> MeshInstance3D:
	var model: Node = load(path).instantiate()
	_models.append(model)
	return model.find_children("*", "MeshInstance3D", true, false)[0]
