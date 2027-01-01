extends SceneTree
## Bakes the spider nest's sac splitting open (`SacRupture`): the sac and its silk, cut from the crown down into flaps, each
## with two blend shapes, "open" (peeled away from the middle) and "lying" (dropped flat and wrinkled on the floor).
## Run it again after the sac or its silk changed.
## scripts/godot.sh --headless --path "$PWD" --script asset-studio/godot/build_sac_rupture.gd

const OUT := "res://scenes/levels/encounters/debris/"
const SAC := "res://assets/custom-props/spider/spider_nest_sac.glb"
const SILK := "res://scenes/props/spider/silk/spider_nest_sac.res"
const FLAPS := 7
const STEPS := 48

# The sac's outline: how far its wall stands out, and how far along the wall one has climbed, by height.
var _reach := PackedFloat32Array()
var _climb := PackedFloat32Array()
var _top := 0.0
var _edges := PackedFloat32Array()


func _init() -> void:
	seed(7)
	for flap in FLAPS: _edges.append((flap + randf_range(-0.22, 0.22)) * TAU / FLAPS)
	var sac: Node = load(SAC).instantiate()
	var wall: MeshInstance3D = sac.find_children("*", "MeshInstance3D", true, false)[0]
	_measure(wall.mesh.surface_get_arrays(0)[Mesh.ARRAY_VERTEX])
	var skin: BaseMaterial3D = wall.get_active_material(0).duplicate()
	# The torn edges show the wall from both sides.
	skin.cull_mode = BaseMaterial3D.CULL_DISABLED
	_save("sac_flaps", wall.mesh, [Mesh.ARRAY_VERTEX, Mesh.ARRAY_NORMAL, Mesh.ARRAY_TEX_UV, Mesh.ARRAY_TEX_UV2], skin)
	_save("sac_flaps_silk", load(SILK), [Mesh.ARRAY_VERTEX, Mesh.ARRAY_NORMAL, Mesh.ARRAY_TEX_UV, Mesh.ARRAY_TEX_UV2, Mesh.ARRAY_COLOR, Mesh.ARRAY_CUSTOM0], null)
	sac.free()
	quit()


func _measure(points: PackedVector3Array) -> void:
	for point in points: _top = maxf(_top, point.y)
	_reach.resize(STEPS + 1)
	for point in points:
		var step := clampi(roundi(point.y / _top * STEPS), 0, STEPS)
		_reach[step] = maxf(_reach[step], Vector2(point.x, point.z).length())
	for step in range(1, STEPS + 1):
		if _reach[step] == 0: _reach[step] = _reach[step - 1]
	_reach[0] = _reach[2]
	_reach[1] = _reach[2]
	_climb.resize(STEPS + 1)
	for step in range(1, STEPS + 1): _climb[step] = _climb[step - 1] + Vector2(_top / STEPS, _reach[step] - _reach[step - 1]).length()


func _at(table: PackedFloat32Array, y: float) -> float:
	var step := clampf(y / _top * STEPS, 0, STEPS)
	return lerpf(table[floori(step)], table[ceili(step)], fposmod(step, 1))


func _flap(point: Vector3) -> int:
	# The tears run ragged.
	var turn := fposmod(atan2(point.x, point.z) + 0.09 * sin(point.y * 11.0) - _edges[0], TAU)
	for flap in range(FLAPS - 1, 0, -1):
		if turn >= _edges[flap] - _edges[0]: return flap
	return 0


## Where a point of `flap` goes, and how far its wall has tipped over there, for one of the two shapes.
func _bent(point: Vector3, flap: int, lying: bool) -> Array:
	var next := _edges[flap + 1] if flap < FLAPS - 1 else _edges[0] + TAU
	var middle := (_edges[flap] + next) / 2
	var out := Vector3(sin(middle), 0, cos(middle))
	var side := Vector3(out.z, 0, -out.x)
	var climbed := _at(_climb, point.y)
	var whole := _climb[STEPS]
	var share := climbed / whole
	var depth := point.dot(out) - _at(_reach, point.y)
	var across := point.dot(side)
	var own := sin(flap * 2.4)
	var at := Vector2(_reach[0], 0.05)
	var lean := 0.0
	if lying:
		# Slack without its tension: shorter, narrower toward the tip, in soft folds over the floor.
		var length := climbed * (0.62 + 0.1 * own)
		lean = PI * 0.5
		at.x += length
		at.y = 0.07 + 0.1 * (1 - share) + 0.07 * absf(sin(climbed * 4.2 + flap)) + 0.05 * sin(across * 7 + flap * 1.7)
		across *= 1.0 - 0.25 * share
		at.y += depth * -0.18
		return [out * at.x + side * (across + 0.22 * own * share * share) + Vector3.UP * maxf(at.y, 0.03), side, lean]
	# Peeled: the wall bows out more and more toward its tip.
	var pieces := 24
	for k in pieces:
		lean = lerpf(0.25, 2.0 + 0.3 * own, float(k) / pieces * share)
		at += Vector2(sin(lean), cos(lean)) * climbed / pieces * 0.92
	at += Vector2(cos(lean), -sin(lean)) * depth * 0.6
	return [out * at.x + side * across + Vector3.UP * maxf(at.y, 0.03), side, lean]


## The sac is dark inside, so its glowing eggs stand out; laid open, its flaps are the pale silk of its crown all over.
func _line(arrays: Array) -> void:
	var points: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
	var colors: PackedVector2Array = arrays[Mesh.ARRAY_TEX_UV]
	var crown := 0
	for i in points.size():
		if points[i].y > points[crown].y: crown = i
	# Each color is a column of the shared sheet.
	for i in colors.size():
		if absf(colors[i].x - colors[crown].x) > 0.01: colors[i] = colors[crown]
	arrays[Mesh.ARRAY_TEX_UV] = colors


func _save(piece: String, source: Mesh, channels: Array, material: Material) -> void:
	var arrays := source.surface_get_arrays(0)
	var points: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
	var index: PackedInt32Array = arrays[Mesh.ARRAY_INDEX]
	var used := {}
	var from := PackedInt32Array()
	var flaps := PackedInt32Array()
	var own := PackedInt32Array()
	# A thread's two sides share their centre line, so its cuts fall between whole pairs of points.
	for i in range(0, index.size(), 3):
		var flap := _flap((points[index[i]] + points[index[i + 1]] + points[index[i + 2]]) / 3)
		for j in 3:
			var key := Vector2i(index[i + j], flap)
			if not used.has(key):
				used[key] = from.size()
				from.append(key.x)
				flaps.append(flap)
			own.append(used[key])
	var kept := []
	kept.resize(Mesh.ARRAY_MAX)
	for channel: int in channels:
		if arrays[channel] == null: continue
		var width: int = arrays[channel].size() / points.size()
		var values = arrays[channel].duplicate()
		values.resize(from.size() * width)
		for i in from.size():
			for k in width: values[i * width + k] = arrays[channel][from[i] * width + k]
		kept[channel] = values
	if material: _line(kept)
	kept[Mesh.ARRAY_INDEX] = own
	var shapes: Array[Array] = []
	for lying: bool in [false, true]:
		var shape := []
		shape.resize(Mesh.ARRAY_MAX)
		var moved := PackedVector3Array()
		var turned := PackedVector3Array()
		for i in from.size():
			var bent := _bent(points[from[i]], flaps[i], lying)
			moved.append(bent[0])
			# The wall stood upright and leans now, about the line along the flap's foot.
			turned.append((kept[Mesh.ARRAY_NORMAL][i] as Vector3).rotated(bent[1], bent[2]))
		shape[Mesh.ARRAY_VERTEX] = moved
		shape[Mesh.ARRAY_NORMAL] = turned
		shapes.append(shape)
	var mesh := ArrayMesh.new()
	mesh.add_blend_shape("open")
	mesh.add_blend_shape("lying")
	mesh.blend_shape_mode = Mesh.BLEND_SHAPE_MODE_NORMALIZED
	var custom: int = source.surface_get_format(0) & (0xFFF << Mesh.ARRAY_FORMAT_CUSTOM_BASE) if Mesh.ARRAY_CUSTOM0 in channels else 0
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, kept, shapes, {}, custom)
	if material: mesh.surface_set_material(0, material)
	mesh.custom_aabb = AABB(Vector3(-4, -0.2, -4), Vector3(8, 4, 8))
	print(piece, " ", from.size(), " vertices ", error_string(ResourceSaver.save(mesh, OUT + piece + ".res", ResourceSaver.FLAG_COMPRESS)))
