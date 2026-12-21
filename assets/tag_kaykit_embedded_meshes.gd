extends SceneTree
## Bakes the KayKit material kinds (`kaykit_material_kinds.json`) into the KayKit meshes embedded in the dungeon mesh
## libraries and the prop scenes, which the KayKit import (`kaykit_environment_import.gd`) never sees, and stamps the
## table's digest into every environment model's `.import` so that Godot re-imports those with the new kinds. Re-run
## it after changing the table or re-embedding a KayKit mesh, and commit the `.import` files it changes:
##
##   godot --headless --path . --script res://assets/tag_kaykit_embedded_meshes.gd [-- --check]
##
## Each mesh's new UV2 is spliced into the file's text: only a surface's `attribute_data`, `format` and `uv_scale`
## change, so vertex order, positions, normals, indices, LODs, materials, ids and uids stay byte for byte. Nothing is
## saved through `ResourceSaver`, which would renumber resource ids and drop uids. `--check` reports without writing.
## Exits 1 on any error.

const Kinds := preload("res://assets/kaykit_material_kinds.gd")
const IMPORT_SCRIPT := 'import_script/path="res://assets/kaykit_environment_import.gd"'
const IMPORT_FOLDERS := ["res://assets/kaykit-dungeon-remastered/", "res://assets/kaykit-dungeon-legacy/",
	"res://assets/kaykit-skeletons/"]
const TARGETS := [
	"res://scenes/levels/dungeon/FloorMeshLibrary.tres",
	"res://scenes/levels/dungeon/WallsMeshLibrary.tres",
	"res://scenes/levels/dungeon/DecorationMeshLibrary.tres",
	"res://scenes/props/barrel.tscn",
	"res://scenes/props/candle.tscn",
	"res://scenes/props/chair.tscn",
	"res://scenes/props/chest.tscn",
	"res://scenes/props/chest_gold.tscn",
	"res://scenes/props/door.tscn",
	"res://scenes/props/stool.tscn",
	"res://scenes/props/torch_mounted.tscn",
	"res://scenes/props/traps/pressure_plate_spikes.tscn",
	"res://scenes/levels/stairs/stairs_up.tscn",
	"res://scenes/levels/stairs/stairs_down.tscn",
]

var _done := false


func _process(_delta: float) -> bool:
	if _done:
		return true
	_done = true
	var check := "--check" in OS.get_cmdline_user_args()
	var table := Kinds.load_table()
	var log := PackedStringArray()
	var meshes := 0
	for path: String in TARGETS:
		meshes += _tag_file(table, path, check, log)
	var stamped := _stamp_imports(Kinds.table_hash(table), check, log)
	for line in log:
		print(line)
	var errors := Array(log).filter(func(l: String) -> bool: return l.begins_with("ERROR")).size()
	print("TAGGED %d meshes in %d files, %d imports stamped, %d errors%s" % [meshes, TARGETS.size(), stamped, errors,
		" (check only)" if check else ""])
	quit(1 if errors else 0)
	return true


## Tags the embedded KayKit meshes of one file and splices them into its text. Returns how many meshes it tagged.
func _tag_file(table: Dictionary, path: String, check: bool, log: PackedStringArray) -> int:
	var text := FileAccess.get_file_as_string(path)
	var tagged := 0
	for mesh: ArrayMesh in _embedded_meshes(load(path)):
		var originals: Array = mesh.get("_surfaces").duplicate(true)
		if Kinds.tag_mesh(table, mesh, mesh.resource_name, path, log) == 0:
			continue
		var spliced := _splice(text, mesh.resource_path.get_slice("::", 1), originals, mesh.get("_surfaces"))
		if spliced.is_empty():
			log.append("ERROR %s: %s does not match its text" % [path, mesh.resource_name])
			continue
		text = spliced
		tagged += 1
	if tagged and not check:
		var file := FileAccess.open(path, FileAccess.WRITE)
		file.store_string(text)
	return tagged


## Writes `digest` into the import settings of every model imported with `kaykit_environment_import.gd`; returns how
## many changed. A changed setting is what makes Godot re-import a model, where a changed import script or table is not.
func _stamp_imports(digest: String, check: bool, log: PackedStringArray) -> int:
	var stamp := '_subresources={\n"kaykit_kinds": "%s"\n}' % digest
	var pattern := RegEx.create_from_string("(?m)^_subresources=\\{[^{}]*\\}")
	var changed := 0
	for folder: String in IMPORT_FOLDERS:
		for file in DirAccess.get_files_at(folder):
			if not file.ends_with(".import"):
				continue
			var path: String = folder + file
			var text := FileAccess.get_file_as_string(path)
			if IMPORT_SCRIPT not in text:
				continue
			var found := pattern.search(text)
			if found == null:
				log.append("ERROR %s: no plain _subresources setting to stamp" % path)
				continue
			if found.get_string() == stamp:
				continue
			changed += 1
			if not check:
				var out := FileAccess.open(path, FileAccess.WRITE)
				out.store_string(text.substr(0, found.get_start()) + stamp + text.substr(found.get_end()))
	return changed


## The meshes a library or scene embeds (a `::` sub-resource of its own file), each once.
func _embedded_meshes(resource: Resource) -> Array[ArrayMesh]:
	var found: Array[ArrayMesh] = []
	var candidates: Array = []
	if resource is MeshLibrary:
		for id in (resource as MeshLibrary).get_item_list():
			candidates.append((resource as MeshLibrary).get_item_mesh(id))
	elif resource is PackedScene:
		var state := (resource as PackedScene).get_state()
		for node in state.get_node_count():
			for p in state.get_node_property_count(node):
				candidates.append(state.get_node_property_value(node, p))
	for mesh: Variant in candidates:
		if mesh is ArrayMesh and (mesh as ArrayMesh).resource_path.begins_with(resource.resource_path + "::") \
				and mesh not in found:
			found.append(mesh)
	return found


## `text` with the surfaces of sub-resource `id` changed from `before` to `after`, or "" when the text does not hold
## exactly `before`.
func _splice(text: String, id: String, before: Array, after: Array) -> String:
	var start := text.find('[sub_resource type="ArrayMesh" id="%s"]' % id)
	if start < 0:
		return ""
	var end := text.find("\n[", start + 1)
	end = text.length() if end < 0 else end
	var block := text.substr(start, end - start)
	for key in ["attribute_data", "format", "uv_scale"]:
		var pattern := RegEx.create_from_string('"%s": ([^\\n]*),\\n' % key)
		var matches := pattern.search_all(block)
		if matches.size() != before.size():
			return ""
		var out := ""
		var at := 0
		for s in matches.size():
			var found := matches[s]
			if found.get_string(1) != _value(before[s][key]):
				return ""
			out += block.substr(at, found.get_start(1) - at) + _value(after[s][key])
			at = found.get_end(1)
		block = out + block.substr(at)
	return text.substr(0, start) + block + text.substr(end)


## A surface value as the text resource format writes it.
func _value(value: Variant) -> String:
	if value is PackedByteArray:
		return 'PackedByteArray("%s")' % Marshalls.raw_to_base64(value)
	return var_to_str(value)
