extends SceneTree
#
# Measures each bestiary entry's monster (Body, Axis) and renders its still portrait, both from the first frame of the
# bestiary's own preview stage, so a selected niche comes alive without a cut. The page places and scales every monster
# from those measurements. Rerun it after changing a monster scene, the preview's camera or its lighting. Windowed only:
# headless renders are blank.
#
#   .agents/skills/godot-mcp/scripts/godot.sh --path "$PWD" \
#     --script asset-studio/godot/render_bestiary_portraits.gd [-- <monster id>...]
#
# Writes the roster's measurements and each entry's Portrait file. Entries sharing a portrait must render alike, or the run fails.

const ROSTER := "res://scenes/ui/bestiary/bestiary_roster.tres"
const PREVIEW := "res://scenes/ui/bestiary/bestiary_preview.tscn"
const STILL := Vector2i(448, 360)
## The view that measures: wide enough for the largest monster, centered this high above its floor point.
const MEASURE := Vector2i(1200, 960)
const MEASURE_HEIGHT := 8.0
const MEASURE_CENTER := 1.5


func _initialize() -> void:
	_render.call_deferred()


func _render() -> void:
	var only := OS.get_cmdline_user_args()
	var preview: SubViewport = load(PREVIEW).instantiate()
	root.add_child(preview)
	await process_frame
	var rendered := {}  # portrait path -> its image
	var failed := false
	var roster := FileAccess.get_file_as_string(ROSTER)
	for entry in load(ROSTER).Entries:
		var id: String = entry.Monster.Id
		if not only.is_empty() and not only.has(id):
			continue
		var path: String = entry.Portrait.resource_path
		if not preview.Show(entry):
			push_error("%s: its scene has no combat idle to render" % id)
			failed = true
			continue
		# Hold the idle at its start: this runs after a draw, so the next frame's animations would advance before it.
		preview.process_mode = Node.PROCESS_MODE_DISABLED
		preview.size = MEASURE
		preview.Look(Vector3(0, MEASURE_CENTER, MEASURE_HEIGHT))
		await preview.Drawn
		_measure(entry, preview.get_texture().get_image())
		roster = _write(roster, entry)
		preview.size = STILL
		preview.Look(entry.Still)
		preview.render_target_update_mode = SubViewport.UPDATE_ALWAYS
		await RenderingServer.frame_post_draw
		await RenderingServer.frame_post_draw
		var image := preview.get_texture().get_image()
		preview.Clear()
		if rendered.has(path):
			# A few edge pixels differ between any two renders; a different model differs far more.
			if rendered[path].compute_image_metrics(image, false)["mean"] > 0.5:
				push_error("%s: shares %s with another entry but renders differently; give it its own portrait" % [id, path])
				failed = true
			continue
		rendered[path] = image
		var error := image.save_png(ProjectSettings.globalize_path(path))
		if error != OK:
			push_error("%s: could not write %s (%s)" % [id, path, error_string(error)])
			failed = true
			continue
		print("%s -> %s" % [id, path])
	FileAccess.open(ROSTER, FileAccess.WRITE).store_string(roster)
	quit(1 if failed else 0)


## Reads the body's bounds and the middle of its mass off the measuring view.
func _measure(entry: Resource, image: Image) -> void:
	var meters := MEASURE_HEIGHT / MEASURE.y
	var used := image.get_used_rect()
	entry.Body = Rect2((used.position.x - MEASURE.x / 2.0) * meters, MEASURE_CENTER - (used.end.y - MEASURE.y / 2.0) * meters,
		used.size.x * meters, used.size.y * meters)
	var body := image.get_region(used)
	body.resize(maxi(1, used.size.x / 4), maxi(1, used.size.y / 4))
	var mass := 0.0
	var moment := 0.0
	for x in body.get_width():
		for y in body.get_height():
			var alpha := body.get_pixel(x, y).a
			mass += alpha
			moment += alpha * (x + 0.5) / body.get_width()
	entry.Axis = entry.Body.position.x + entry.Body.size.x * moment / mass


## Replaces the entry's measurements in the roster's text; saving the resource would rewrite the whole file.
func _write(roster: String, entry: Resource) -> String:
	var start := roster.find('id="%s"]' % entry.resource_scene_unique_id)
	var end := roster.find("\n[", start)
	var block := roster.substr(start, end - start)
	var body: Rect2 = entry.Body
	var measured := "Body = Rect2(%.3f, %.3f, %.3f, %.3f)\nAxis = %.3f" % [body.position.x, body.position.y, body.size.x, body.size.y, entry.Axis]
	var pattern := RegEx.create_from_string("Body = Rect2\\([^)]*\\)\nAxis = [-0-9.]+")
	return roster.substr(0, start) + pattern.sub(block, measured) + roster.substr(end)
