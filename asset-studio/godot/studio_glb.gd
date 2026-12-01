extends RefCounted
## Shared runtime GLB loader for Studio renderers and comparison scripts.
## Staged GLBs may reference external textures relative to their target export folder (`base_path`).

const SurfaceColors = preload("res://asset-studio/godot/item_surface_colors.gd")

static func load_glb(path: String, base_path: String = "") -> Node3D:
	var document := GLTFDocument.new()
	var state := GLTFState.new()
	var resolved_base := base_path if not base_path.is_empty() else path.get_base_dir()
	if document.append_from_file(path, state, 0, resolved_base) != OK:
		push_error("Cannot load GLB: " + path)
		return null
	var scene := document.generate_scene(state) as Node3D
	SurfaceColors.apply(scene)
	return scene
