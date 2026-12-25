extends RefCounted
## Shared runtime GLB loader for Studio renderers and comparison scripts.
## Staged GLBs may reference external textures relative to their target export folder (`base_path`).

const SurfaceColors = preload("res://asset-studio/godot/item_surface_colors.gd")
## Godot's `EditorSceneFormatImporter.IMPORT_USE_NAMED_SKIN_BINDS`, which exists only in the editor. The project imports
## models with it, so a suit moved onto the hero's skeleton finds its bones by name.
const NAMED_SKIN_BINDS = 16

static func load_glb(path: String, base_path: String = "") -> Node3D:
	var document := GLTFDocument.new()
	var state := GLTFState.new()
	var resolved_base := base_path if not base_path.is_empty() else path.get_base_dir()
	if document.append_from_file(path, state, NAMED_SKIN_BINDS, resolved_base) != OK:
		push_error("Cannot load GLB: " + path)
		return null
	var scene := document.generate_scene(state) as Node3D
	SurfaceColors.apply(scene)
	return scene

## A copy of `item` that shows the staged model at `path` where its own model stands, turned and moved as its scene does.
static func staged(item: Resource, path: String) -> Resource:
	var slot := "WornScene" if "WornScene" in item else "Scene"
	var model := load_glb(path)
	var own: Node3D = item.get(slot).instantiate()
	for child in own.get_children():
		if child is Node3D and child.scene_file_path.ends_with(".glb") and child.transform != Transform3D.IDENTITY:
			var mount := Node3D.new()
			model.transform = child.transform
			mount.add_child(model)
			for node in model.find_children("*", "", true, false) + [model]:
				node.owner = mount
			model = mount
			break
	own.free()
	var packed := PackedScene.new()
	packed.pack(model)
	model.free()
	var result := item.duplicate()
	result.set(slot, packed)
	return result
