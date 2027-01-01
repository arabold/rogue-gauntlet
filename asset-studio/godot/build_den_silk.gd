extends SceneTree
## Bakes the spider den's threads, woven by `asset-studio/items/spider_silk.py`, into one strip mesh per piece in the format
## of `build_spider_web.gd`: VERTEX the thread's centre line, NORMAL its direction, UV the side (-1 or 1) and half width in
## metres, UV2.y whether it is a droplet, whose corners lie in NORMAL. COLOR holds how far
## it sways with the web around it, how far it flutters by itself (1 is `LOOSE` metres), when, and how bright it is; CUSTOM0
## the way the body it lies on faces, zero for a free thread. Pass the woven JSON after `--`.

const OUT := "res://scenes/props/spider/silk/"
const LOOSE := 0.15

var _rng := RandomNumberGenerator.new()
var _tool: SurfaceTool
var _count := 0


func _init() -> void:
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(OUT))
	var pieces: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(OS.get_cmdline_user_args()[0]))
	for piece: String in pieces:
		_rng.seed = hash(piece)
		_tool = SurfaceTool.new()
		_tool.begin(Mesh.PRIMITIVE_TRIANGLES)
		_tool.set_custom_format(0, SurfaceTool.CUSTOM_RGBA8_SNORM)
		_count = 0
		for thread: Dictionary in pieces[piece]: _thread(thread)
		var mesh := _tool.commit()
		print(piece, " ", pieces[piece].size(), " threads ", _count, " vertices ", mesh.get_aabb(), " ", error_string(ResourceSaver.save(mesh, OUT + piece + ".res", ResourceSaver.FLAG_COMPRESS)))
	quit()


func _thread(thread: Dictionary) -> void:
	var points := PackedVector3Array()
	for p: Array in thread.points: points.append(Vector3(p[0], p[1], p[2]))
	var last := points.size() - 1
	var phase := _rng.randf() * TAU
	var tone := _rng.randf_range(0.45, 1.0)
	for i in points.size():
		_carry(thread, i, phase, tone)
		var direction := (points[mini(i + 1, last)] - points[maxi(i - 1, 0)]).normalized()
		# Spun silk is never quite even.
		var half: float = thread.width * lerpf(thread.start, thread.end, float(i) / last) * (1.0 + 0.2 * sin(i * 2.3 + phase))
		for side in [-1.0, 1.0]: _vertex(points[i], direction, Vector2(side, half), Vector2.ZERO)
		if i > 0:
			for k in [0, 1, 2, 1, 3, 2]: _tool.add_index(_count + k - 2)
		_count += 2
	for bead: float in thread.beads:
		var radius := _rng.randf_range(0.024, 0.036)
		_carry(thread, roundi(bead * last), phase, 1.0)
		for corner: Vector3 in [Vector3(-1, -1, 0), Vector3(1, -1, 0), Vector3(-1, 1, 0), Vector3(1, 1, 0)]:
			_vertex(points[roundi(bead * last)], corner, Vector2(0, radius), Vector2(0, 1))
		for k in [0, 1, 2, 1, 3, 2]: _tool.add_index(_count + k)
		_count += 4


func _carry(thread: Dictionary, i: int, phase: float, tone: float) -> void:
	var out: Array = thread.out[i]
	_tool.set_color(Color(thread.sway[i], thread.loose[i] / LOOSE, phase / TAU, tone))
	_tool.set_custom(0, Color(out[0], out[1], out[2], 0))


func _vertex(at: Vector3, normal: Vector3, uv: Vector2, uv2: Vector2) -> void:
	_tool.set_normal(normal); _tool.set_uv(uv); _tool.set_uv2(uv2); _tool.add_vertex(at)
