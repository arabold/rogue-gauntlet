extends SceneTree
#
# Renders each bestiary entry's still portrait from the bestiary's own preview stage: the first frame the live preview
# draws, its idle's start at the entry's frame, so a selected niche comes alive without a cut. Rerun it after changing a
# frame, a monster scene, the preview's size or its lighting. Windowed only: headless renders are blank.
#
#   .agents/skills/godot-mcp/scripts/godot.sh --path "$PWD" \
#     --script asset-studio/godot/render_bestiary_portraits.gd [-- <monster id>...]
#
# Writes each entry's Portrait file. Entries sharing a portrait must render alike, or the run fails.

const ROSTER := "res://scenes/ui/bestiary/bestiary_roster.tres"
const PREVIEW := "res://scenes/ui/bestiary/bestiary_preview.tscn"


func _initialize() -> void:
	_render.call_deferred()


func _render() -> void:
	var only := OS.get_cmdline_user_args()
	var preview: SubViewport = load(PREVIEW).instantiate()
	root.add_child(preview)
	await process_frame
	var rendered := {}  # portrait path -> its image
	var failed := false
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
		await preview.Drawn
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
	quit(1 if failed else 0)
