@tool
extends RefCounted
## Resolves the `MaterialKind` of every face of a KayKit environment mesh from `kaykit_material_kinds.json`, and bakes
## it into the mesh's UV2 the way the Asset Studio bakes its own (`u = kind / 255`, `v = 0`; see `MaterialKind.cs`).
## The KayKit import (`kaykit_environment_import.gd`) tags imported models with it, and
## `tag_kaykit_embedded_meshes.gd` tags the copies embedded in the mesh libraries and prop scenes.
##
## The table names a kind per atlas cell of a pack's texture, by material name for the untextured legacy pack, and
## exceptions per family: the mesh's resource name (`wall_shelves_wall_shelves`) or model file name (`banner_red`),
## matched by the longest family name it starts with. Where one cell means two materials inside one mesh, a `parts`
## entry picks the loose parts (faces joined by shared positions) whose bounds' centre lies inside a box. A face the
## table does not cover gets kind 0 (`None`) and a warning naming the mesh and cell.

const TABLE_PATH := "res://assets/kaykit_material_kinds.json"
const _FLAGS := Mesh.ARRAY_FLAG_USE_2D_VERTICES | Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE \
	| Mesh.ARRAY_FLAG_USE_8_BONE_WEIGHTS | Mesh.ARRAY_FLAG_USES_EMPTY_VERTEX_ARRAY | Mesh.ARRAY_FLAG_COMPRESS_ATTRIBUTES


static func load_table() -> Dictionary:
	var table: Variant = JSON.parse_string(FileAccess.get_file_as_string(TABLE_PATH))
	assert(table is Dictionary, "Unreadable %s" % TABLE_PATH)
	return table


## A digest of the table's content, independent of its formatting. `tag_kaykit_embedded_meshes.gd` stamps it into
## every environment model's `.import` (`_subresources["kaykit_kinds"]`): Godot re-imports a model whose import
## settings changed, so a table edit reaches the imported models of every checkout that pulls it.
static func table_hash(table: Dictionary) -> String:
	return JSON.stringify(table, "", true).md5_text()


## The pack a surface belongs to: by its albedo texture, or by the folder of the model it was imported from (the
## legacy pack has no texture). Empty when the surface is not KayKit environment art.
static func pack_for(table: Dictionary, material: Material, source_file: String) -> Dictionary:
	var texture := ""
	if material is BaseMaterial3D and (material as BaseMaterial3D).albedo_texture != null:
		texture = (material as BaseMaterial3D).albedo_texture.resource_path
	for pack: Dictionary in table["packs"]:
		if pack.has("texture") and pack["texture"] == texture:
			return pack
		if pack.has("folder") and texture.is_empty() and source_file.begins_with(pack["folder"]):
			return pack
	return {}


## The entry of `entries` whose name `family` starts with, the longest one; null without one.
static func family_entry(entries: Dictionary, family: String) -> Variant:
	var best := ""
	for name: String in entries:
		if family.begins_with(name) and name.length() > best.length():
			best = name
	return entries[best] if not best.is_empty() else null


## The kind of every vertex of `arrays` (a triangle surface), or an empty array, with an error in `log`, when a vertex
## would carry two kinds. A face the table does not cover gets 0 and a warning in `log`. A vertex no face draws belongs
## to a LOD and takes the kind of the drawn vertex it copies (`_with_lod_vertices`).
static func vertex_kinds(table: Dictionary, pack: Dictionary, family: String, material: Material,
		arrays: Array, log: PackedStringArray) -> PackedInt32Array:
	var vertices: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
	var indices: PackedInt32Array = arrays[Mesh.ARRAY_INDEX] if arrays[Mesh.ARRAY_INDEX] != null else PackedInt32Array()
	if indices.is_empty():
		indices.resize(vertices.size())
		for i in vertices.size():
			indices[i] = i
	var kinds := PackedInt32Array()
	kinds.resize(vertices.size())
	kinds.fill(-1)
	var face_kinds := _face_kinds(table, pack, family, material, arrays, indices, log)
	for t in face_kinds.size():
		for c in 3:
			var v := indices[t * 3 + c]
			if kinds[v] >= 0 and kinds[v] != face_kinds[t]:
				log.append("ERROR %s: vertex %d is shared by kinds %d and %d" % [family, v, kinds[v], face_kinds[t]])
				return PackedInt32Array()
			kinds[v] = face_kinds[t]
	return _with_lod_vertices(family, arrays, kinds, log)


## `kinds` with every vertex no face draws (-1) given the kind of the drawn vertex it copies. Godot's LOD generation
## adds such vertices to a surface: a drawn vertex again with another normal, at the same position and UV, which only a
## LOD's indices use. Left at 0 they would drop the surface's finish wherever the LOD is drawn. One that copies no
## drawn vertex stays 0, with a warning in `log`.
static func _with_lod_vertices(family: String, arrays: Array, kinds: PackedInt32Array,
		log: PackedStringArray) -> PackedInt32Array:
	if kinds.find(-1) < 0:
		return kinds
	var vertices: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
	var uvs: PackedVector2Array = arrays[Mesh.ARRAY_TEX_UV] if arrays[Mesh.ARRAY_TEX_UV] != null else PackedVector2Array()
	var drawn := {}
	for v in kinds.size():
		if kinds[v] >= 0:
			drawn[[vertices[v], uvs[v] if v < uvs.size() else Vector2.ZERO]] = kinds[v]
	var unmatched := 0
	for v in kinds.size():
		if kinds[v] >= 0:
			continue
		var kind: int = drawn.get([vertices[v], uvs[v] if v < uvs.size() else Vector2.ZERO], -1)
		unmatched += 1 if kind < 0 else 0
		kinds[v] = maxi(kind, 0)
	if unmatched:
		log.append("WARNING %s: %d vertices only a LOD draws copy no drawn vertex and have no kind" % [family, unmatched])
	return kinds


static func _face_kinds(table: Dictionary, pack: Dictionary, family: String, material: Material, arrays: Array,
		indices: PackedInt32Array, log: PackedStringArray) -> PackedInt32Array:
	var names: Dictionary = table["kinds"]
	var faces := PackedInt32Array()
	faces.resize(indices.size() / 3)
	var exceptions: Variant = family_entry(pack.get("families", {}), family)
	if pack.has("materials"):
		var material_name := material.resource_name if material != null else ""
		var kind: Variant = exceptions.get(material_name) if exceptions != null else null
		kind = kind if kind != null else pack["materials"].get(material_name)
		if kind == null:
			log.append("WARNING %s: material %s has no kind" % [family, material_name])
		faces.fill(names[kind] if kind != null else 0)
		return faces
	var uvs: PackedVector2Array = arrays[Mesh.ARRAY_TEX_UV]
	var grid: Array = pack["grid"]
	var parts: Variant = family_entry(pack.get("parts", {}), family)
	var centres := _part_centres(arrays[Mesh.ARRAY_VERTEX], indices) if parts != null else PackedVector3Array()
	var missing := {}
	for t in faces.size():
		var uv := (uvs[indices[t * 3]] + uvs[indices[t * 3 + 1]] + uvs[indices[t * 3 + 2]]) / 3.0
		var cell := "%d,%d" % [clampi(int(fposmod(uv.x, 1.0) * grid[0]), 0, grid[0] - 1),
			clampi(int(fposmod(uv.y, 1.0) * grid[1]), 0, grid[1] - 1)]
		var kind: Variant = exceptions.get(cell) if exceptions != null else null
		if parts != null:
			for part: Dictionary in parts:
				if cell in part["cells"] and _inside(centres[t], part["inside"]):
					kind = part["kind"]
		if kind == null:
			kind = pack.get("cells", {}).get(cell, pack.get("whole_texture"))
		if kind == null:
			missing[cell] = missing.get(cell, 0) + 1
		faces[t] = names[kind] if kind != null else 0
	for cell: String in missing:
		log.append("WARNING %s: %d faces on cell %s have no kind" % [family, missing[cell], cell])
	return faces


## The centre of the bounds of the loose part each triangle belongs to; parts are joined by shared positions, so a
## UV seam does not split one.
static func _part_centres(vertices: PackedVector3Array, indices: PackedInt32Array) -> PackedVector3Array:
	var welded := {}
	var point := PackedInt32Array()
	point.resize(vertices.size())
	for v in vertices.size():
		if not welded.has(vertices[v]):
			welded[vertices[v]] = welded.size()
		point[v] = welded[vertices[v]]
	var parent := PackedInt32Array()
	parent.resize(welded.size())
	for p in parent.size():
		parent[p] = p
	for t in range(0, indices.size(), 3):
		var root := _root(parent, point[indices[t]])
		for c in [1, 2]:
			var other := _root(parent, point[indices[t + c]])
			if other != root:
				parent[other] = root
	var bounds := {}
	for t in range(0, indices.size(), 3):
		var root := _root(parent, point[indices[t]])
		for c in 3:
			var p := vertices[indices[t + c]]
			bounds[root] = AABB(p, Vector3.ZERO) if not bounds.has(root) else (bounds[root] as AABB).expand(p)
	var centres := PackedVector3Array()
	centres.resize(indices.size() / 3)
	for t in centres.size():
		centres[t] = (bounds[_root(parent, point[indices[t * 3]])] as AABB).get_center()
	return centres


static func _root(parent: PackedInt32Array, p: int) -> int:
	while parent[p] != p:
		p = parent[p]
	return p


static func _inside(p: Vector3, box: Array) -> bool:
	return p.x >= box[0] and p.y >= box[1] and p.z >= box[2] and p.x <= box[3] and p.y <= box[4] and p.z <= box[5]


## Surface `surface` of `mesh` as `ArrayMesh._surfaces` stores it, with `kinds` added as UV2. Only the attribute
## stream (UV, UV2), the format and the UV scale change: the vertex stream (positions, normals, tangents) and the
## indices, LODs and material are kept as stored, since re-encoding normals can move them by a bit. Returns {} unless
## the result reads back with every other array exactly as before.
static func tagged_surface(mesh: ArrayMesh, surface: int, kinds: PackedInt32Array) -> Dictionary:
	if mesh.get_blend_shape_count() > 0:
		return {}
	var arrays := mesh.surface_get_arrays(surface)
	var uv2 := PackedVector2Array()
	uv2.resize(kinds.size())
	for v in kinds.size():
		uv2[v] = Vector2(kinds[v] / 255.0, 0.0)
	var with_uv2 := arrays.duplicate()
	with_uv2[Mesh.ARRAY_TEX_UV2] = uv2
	var probe := ArrayMesh.new()
	probe.add_surface_from_arrays(mesh.surface_get_primitive_type(surface), with_uv2, [], {},
		mesh.surface_get_format(surface) & _FLAGS)
	var encoded: Dictionary = probe.get("_surfaces")[0]
	var tagged: Dictionary = mesh.get("_surfaces")[surface].duplicate()
	tagged["attribute_data"] = encoded["attribute_data"]
	tagged["format"] = encoded["format"]
	tagged["uv_scale"] = encoded["uv_scale"]
	var check := ArrayMesh.new()
	check.set("_surfaces", [tagged])
	var read := check.surface_get_arrays(0)
	for a in Mesh.ARRAY_MAX:
		if read[a] != (uv2 if a == Mesh.ARRAY_TEX_UV2 else arrays[a]):
			return {}
	return tagged


## Tags every KayKit surface of `mesh` in place; `family` names it for the table. Returns how many surfaces changed;
## errors and warnings go to `log`.
static func tag_mesh(table: Dictionary, mesh: ArrayMesh, family: String, source_file: String,
		log: PackedStringArray) -> int:
	var surfaces: Array = mesh.get("_surfaces")
	var changed := 0
	for s in surfaces.size():
		var material := mesh.surface_get_material(s)
		var pack := pack_for(table, material, source_file)
		if pack.is_empty() or mesh.surface_get_primitive_type(s) != Mesh.PRIMITIVE_TRIANGLES:
			continue
		var kinds := vertex_kinds(table, pack, family, material, mesh.surface_get_arrays(s), log)
		if kinds.is_empty():
			continue
		var tagged := tagged_surface(mesh, s, kinds)
		if tagged.is_empty():
			log.append("ERROR %s: surface %d would not re-encode unchanged" % [family, s])
			continue
		surfaces[s] = tagged
		changed += 1
	if changed:
		mesh.set("_surfaces", surfaces)
	return changed
