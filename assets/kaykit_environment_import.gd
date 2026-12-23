@tool
extends "res://assets/kaykit_matte_import.gd"
## Post-import script for the KayKit environment models: the dungeon packs and the skeleton pack's props
## (`import_script/path` in their `.import`). On top of the matte finish it bakes each face's `MaterialKind` into UV2
## from `kaykit_material_kinds.json` (`kaykit_material_kinds.gd`), so the game finishes them by kind like the Asset
## Studio's own exports. The model's file name (`banner_red`) is its family in the table. The copies of these meshes
## embedded in the mesh libraries and prop scenes are tagged by `tag_kaykit_embedded_meshes.gd` instead.

const Kinds := preload("res://assets/kaykit_material_kinds.gd")


func _post_import(scene: Node) -> Object:
	super(scene)
	var table := Kinds.load_table()
	var source := get_source_file()
	var family := source.get_file().get_slice(".", 0)
	var log := PackedStringArray()
	var tagged := {}
	for node in scene.find_children("*", "MeshInstance3D", true, false):
		var mesh := (node as MeshInstance3D).mesh as ArrayMesh
		if mesh == null or tagged.has(mesh):
			continue
		tagged[mesh] = true
		Kinds.tag_mesh(table, mesh, family, source, log)
	for line in log:
		if line.begins_with("ERROR"):
			push_error("%s: %s" % [source, line])
		else:
			push_warning("%s: %s" % [source, line])
	return scene
