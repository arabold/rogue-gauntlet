extends SceneTree
## Registers the Asset Studio tiles exported to res://assets/custom-tiles/dungeon in the dungeon mesh libraries.
##
## Run headless from the project root after `studio.py tile export`:
##   godot --headless --path . --script res://scenes/levels/dungeon/custom_tiles/register_custom_tiles.gd
##
## Each tile's mesh and collision are saved as resources beside this script (the GLBs stay art only), then added to
## the floor, wall or decoration library under the tile's name. Existing items keep their ids, so GridMap cells and
## the KayKit items are untouched; re-running updates studio items in place. Walls get a convex hull, rugs no
## collision (actors walk over them). Every walkable floor item in the floor library, KayKit's included, collides as
## one flat box at the shared floor height: surface detail stays visual, because a trimesh's lips and seams stop small
## bodies that monster navigation treats as free to walk. No item carries a navigation mesh: monsters navigate on the
## floor's clearance grid. Bridges collide as flat boxes under their deck only (the `deck_spans` extras the studio
## exports), so nothing stands on invisible floor over the water or lava beside them. Pool pieces are laid as props by
## `PoolStep` over a pit with no floor: they get one box from their bed to a low curb above the floor, so actors stop at
## the edge while missiles fly over; lake and lava pieces other than centers collide by their exported basin outline
## instead (`_shore_shapes`), which `MapGenerator.Basin` splits into floor and actor-only barrier. Raised
## foundations keep their own collision. Every translucent surface (water, lava) is drawn with its liquid shader.
## Doorway B and gate leaf parts only get their meshes saved for door scenes; gated walls, endcaps and cave pillars have no
## generator use yet, so they stay out of the libraries.

const SOURCE := "res://assets/custom-tiles/dungeon"
const OUTPUT := "res://scenes/levels/dungeon/custom_tiles"
const FLOORS := "res://scenes/levels/dungeon/FloorMeshLibrary.tres"
const WALLS := "res://scenes/levels/dungeon/WallsMeshLibrary.tres"
const DECORATION := "res://scenes/levels/dungeon/DecorationMeshLibrary.tres"
const SKIPPED := ["_gated_", "_half_endcap_", "_cave_pillar_"]
const DOOR_PARTS := ["_doorway_B", "_gate_leaf_"]
## Target of pieces that only get their mesh saved.
const DOOR_PART := "door part"
const WATER := "res://scenes/levels/dungeon/water/water.tres"
const LAKE := "res://scenes/levels/dungeon/water/lake.tres"
const LAVA := "res://scenes/levels/dungeon/water/lava.tres"
const POOL_SHADERS := {"floor_pool_": WATER, "floor_lake_": LAKE, "floor_lava_": LAVA, "floor_basin_blood_": BLOOD, "floor_basin_lava_": LAVA,
	"floor_slime_": SLIME}
## Liquids let into walkable floor tiles, which keep the flat floor's collision; any other one is water.
const BLOOD := "res://scenes/levels/dungeon/water/blood.tres"
const SLIME := "res://scenes/levels/dungeon/water/slime.tres"
const LAVA_FLOW := "res://scenes/levels/dungeon/water/lava_flow.tres"
const CHANNEL_SHADERS := {"floor_blood_": BLOOD, "floor_magma_": LAVA_FLOW, "floor_molten_": LAVA_FLOW}
## Pool collision: the whole tile, from below the bed to this height above the floor.
const POOL_CURB := 0.35
## Bottom of pool and shore curbs, below every bed.
const POOL_BED := -1.7
## Raised structure rather than walkable floor; keeps its own collision.
const FOUNDATION := "floor_foundation_"
const BRIDGE := "floor_bridge_"
## Flat floor collision: every walkable floor tile shares one top height (KayKit's floor surface), so seams between
## different tiles are perfectly flush; tiles with a higher surface (dirt, rubble) show the difference only visually.
const FLOOR_TOP := 0.05
const FLOOR_BOTTOM := -0.1

var _started := false


func _process(_delta: float) -> bool:
	# Wait one frame: the UID cache is not ready while _init runs.
	if _started:
		return false
	_started = true
	quit(0 if _register() else 1)
	return false


func _register() -> bool:
	var libraries := {FLOORS: load(FLOORS) as MeshLibrary, WALLS: load(WALLS) as MeshLibrary,
		DECORATION: load(DECORATION) as MeshLibrary}
	DirAccess.make_dir_recursive_absolute(OUTPUT + "/meshes")
	DirAccess.make_dir_recursive_absolute(OUTPUT + "/shapes")
	var pool := _pool_shape()
	var count := 0
	for file in DirAccess.get_files_at(SOURCE):
		if file.get_extension() != "glb":
			continue
		var name := file.get_basename()
		var target := _library_for(name)
		if target.is_empty():
			continue
		var library: MeshLibrary = libraries.get(target)
		var id := library.find_item_by_name(name) if library != null else -1
		if id >= 0 and not library.get_item_mesh(id).resource_path.begins_with(OUTPUT):
			push_error("%s would replace the library's own item of that name; rename the tile family." % name)
			return false
		var mesh := _extract_mesh(SOURCE + "/" + file)
		if mesh == null:
			push_error("No mesh in %s" % file)
			return false
		_draw_water(name, mesh)
		var mesh_path := "%s/meshes/%s.res" % [OUTPUT, name]
		if ResourceSaver.save(mesh, mesh_path, ResourceSaver.FLAG_COMPRESS) != OK:
			return false
		# The libraries already cached the previous mesh at this path: refresh that instance, so the library and the
		# collision built below see the new mesh and its extras.
		mesh = ResourceLoader.load(mesh_path, "", ResourceLoader.CACHE_MODE_REPLACE)
		count += 1
		if library == null:
			continue
		if id < 0:
			id = library.get_last_unused_item_id()
			library.create_item(id)
		library.set_item_name(id, name)
		library.set_item_mesh(id, mesh)
		library.set_item_mesh_transform(id, Transform3D.IDENTITY)
		library.set_item_mesh_cast_shadow(id, RenderingServer.SHADOW_CASTING_SETTING_ON)
		library.set_item_shapes(id, [])
		library.set_item_navigation_mesh(id, null)
		if _is_pool(name):
			# Shore pieces export their basin outline; centers and quay pools fill their tile with the pool box.
			var shapes: Array = _shore_shapes(name, mesh) if (mesh.get_meta("extras", {}) as Dictionary).has("basin_outline") \
				else [pool, Transform3D(Basis.IDENTITY, Vector3(0, (POOL_CURB + POOL_BED) / 2, 0))]
			if shapes.is_empty():
				return false
			library.set_item_shapes(id, shapes)
			continue
		if target == WALLS:
			var shapes := _wall_shapes(name, mesh)
			if shapes.is_empty():
				return false
			library.set_item_shapes(id, shapes)
	if not _flatten_floors(libraries[FLOORS]):
		return false
	for path in libraries:
		if not _save_keeping_uid(libraries[path], path):
			return false
	print("Saved %d custom tiles." % count)
	return true


func _library_for(name: String) -> String:
	for marker in SKIPPED:
		if marker in name:
			return ""
	for marker in DOOR_PARTS:
		if marker in name:
			return DOOR_PART
	if name.begins_with("floor_"):
		return FLOORS
	if name.begins_with("wall_"):
		return WALLS
	if name.begins_with("carpet_") or name.begins_with("candle_"):
		return DECORATION
	return ""


## Compound BoxShape3D colliders for corners, T-splits, crossings, junctions and doorways so interior spaces stay walkable.
func _wall_shapes(name: String, mesh: Mesh) -> Array:
	var specs := []
	if "_junction_short_" in name:
		var bounds := mesh.get_aabb()
		specs = [[bounds.size, bounds.get_center()]]
	elif "_corner_" in name:
		specs = [[Vector3(2.5, 4.0, 1.0), Vector3(-0.75, 2.0, 0.0)],
			[Vector3(1.0, 4.0, 2.5), Vector3(0.0, 2.0, 0.75)]]
	elif "_Tsplit_" in name:
		specs = [[Vector3(4.0, 4.0, 1.0), Vector3(0.0, 2.0, 0.0)],
			[Vector3(1.0, 4.0, 2.5), Vector3(0.0, 2.0, 0.75)]]
	elif "_crossing_" in name:
		specs = [[Vector3(4.0, 4.0, 1.0), Vector3(0.0, 2.0, 0.0)],
			[Vector3(1.0, 4.0, 4.0), Vector3(0.0, 2.0, 0.0)]]
	elif "_doorway_" in name:
		specs = [[Vector3(1.0, 4.0, 1.0), Vector3(-1.5, 2.0, 0.0)],
			[Vector3(1.0, 4.0, 1.0), Vector3(1.5, 2.0, 0.0)]]
	if not specs.is_empty():
		var shapes := []
		for i in specs.size():
			var box := BoxShape3D.new()
			box.size = specs[i][0]
			var suffix := "" if specs.size() == 1 else "_%d" % i
			var saved := _save_shape(box, "%s/shapes/%s%s.res" % [OUTPUT, name, suffix])
			if saved == null:
				return []
			shapes.append(saved)
			shapes.append(Transform3D(Basis.IDENTITY, specs[i][1]))
		return shapes
	var convex := _save_shape(mesh.create_convex_shape(true, true), "%s/shapes/%s.res" % [OUTPUT, name])
	return [convex, Transform3D.IDENTITY] if convex != null else []


func _save_shape(shape: Shape3D, path: String) -> Shape3D:
	if ResourceSaver.save(shape, path, ResourceSaver.FLAG_COMPRESS) != OK:
		return null
	return load(path)


## One box over a whole pool tile, from under its bed to the curb; saved once so the libraries reference it.
func _pool_shape() -> Shape3D:
	var box := BoxShape3D.new()
	box.size = Vector3(4, POOL_CURB - POOL_BED, 4)
	return _save_shape(box, "%s/shapes/floor_pool.res" % OUTPUT)


## Shared flat floor box per XZ footprint, reused by walkable floors and bridge decks.
func _flat_box_shape(size: Vector3, cache: Dictionary) -> Shape3D:
	var path := "%s/shapes/floor_flat_%dx%d.res" % [OUTPUT, roundi(size.x * 100), roundi(size.z * 100)]
	if not cache.has(path):
		var box := BoxShape3D.new()
		box.size = size
		var saved := _save_shape(box, path)
		if saved == null:
			return null
		cache[path] = saved
	return cache[path]


## Lake and lava shore pieces collide by the basin outline the Asset Studio exports (`basin_outline` extras, where
## the bank drops below walking depth): a curb over the basin stops actors at the water while missiles fly over, and
## flat floor lies under the dry ground beside it only. Every dry bay stays walkable, and nothing stands on invisible
## floor over the liquid. Returns [] when the outline cannot become collision.
func _shore_shapes(name: String, mesh: Mesh) -> Array:
	var basin: Array[PackedVector2Array] = []
	for outline in (mesh.get_meta("extras") as Dictionary)["basin_outline"]:
		var polygon := PackedVector2Array()
		for point in outline:
			polygon.append(Vector2(point[0], point[1]))
		basin.append(polygon)
	# The Studio guarantees every basin reaches a tile edge, so the dry rest has no holes.
	var dry: Array[PackedVector2Array] = [PackedVector2Array([Vector2(-2, -2), Vector2(2, -2), Vector2(2, 2), Vector2(-2, 2)])]
	for polygon in basin:
		var rest: Array[PackedVector2Array] = []
		for area in dry:
			rest.append_array(Geometry2D.clip_polygons(area, polygon))
		dry = rest
	var floors := _prisms(dry, FLOOR_BOTTOM, FLOOR_TOP, "%s_floor" % name)
	var curbs := _prisms(basin, POOL_BED, POOL_CURB, "%s_curb" % name)
	if floors.is_empty() or curbs.is_empty():
		push_error("%s: its basin outline leaves no dry ground or no basin." % name)
		return []
	return floors + curbs


## Convex prisms between two heights over XZ polygons, split into convex pieces and saved as `<prefix>_<i>.res`;
## slivers under .01 square meters are left out.
func _prisms(polygons: Array[PackedVector2Array], bottom: float, top: float, prefix: String) -> Array:
	var shapes := []
	var index := 0
	for polygon in polygons:
		for convex in Geometry2D.decompose_polygon_in_convex(polygon):
			if _polygon_area(convex) < 0.01:
				continue
			var shape := _prism_shape(convex, bottom, top, "%s_%d.res" % [prefix, index])
			if shape == null:
				return []
			shapes.append_array([shape, Transform3D.IDENTITY])
			index += 1
	return shapes


func _polygon_area(poly: PackedVector2Array) -> float:
	var area := 0.0
	for i in poly.size():
		var a := poly[i]
		var b := poly[(i + 1) % poly.size()]
		area += a.x * b.y - b.x * a.y
	return absf(area) * 0.5


## Vertical convex prism between two heights over a 2D XZ outline.
func _prism_shape(xz: PackedVector2Array, bottom: float, top: float, filename: String) -> Shape3D:
	var pts := PackedVector3Array()
	for p in xz:
		pts.append(Vector3(p.x, bottom, p.y))
		pts.append(Vector3(p.x, top, p.y))
	var convex := ConvexPolygonShape3D.new()
	convex.points = pts
	return _save_shape(convex, "%s/shapes/%s" % [OUTPUT, filename])


## Gives every walkable floor item one flat box over its footprint, studio and KayKit items alike, and clears every
## floor item's navigation mesh. Boxes are shared per footprint, so the library references a handful of resources.
func _flatten_floors(library: MeshLibrary) -> bool:
	var boxes := {}
	for id in library.get_item_list():
		var name := library.get_item_name(id)
		var mesh := library.get_item_mesh(id)
		library.set_item_navigation_mesh(id, null)
		if mesh == null or _is_pool(name) or name.begins_with(FOUNDATION):
			continue
		var bounds := mesh.get_aabb()
		var shapes := _deck_shapes(name, mesh, boxes) if name.begins_with(BRIDGE) \
			else _floor_box(Rect2(bounds.position.x, bounds.position.z, bounds.size.x, bounds.size.z), boxes)
		if shapes.is_empty():
			return false
		library.set_item_shapes(id, shapes)
	return true


## A bridge collides only under its deck: one flat box per rectangle of the `deck_spans` extras the Asset Studio exports
## (the center span plus an arm toward each open end), never over the water or lava beside the deck or in the corners
## between its arms.
func _deck_shapes(name: String, mesh: Mesh, boxes: Dictionary) -> Array:
	var spans: Array = (mesh.get_meta("extras", {}) as Dictionary).get("deck_spans", [])
	if spans.is_empty():
		push_error("%s has no deck_spans extras; export it again with `studio.py tile export`." % name)
		return []
	var shapes := []
	for span in spans:
		var box := _floor_box(Rect2(span[0], span[1], span[2] - span[0], span[3] - span[1]), boxes)
		if box.is_empty():
			return []
		shapes.append_array(box)
	return shapes


## A flat floor box over an XZ rectangle at the shared floor height, as `[shape, transform]`; [] when it cannot be saved.
func _floor_box(area: Rect2, boxes: Dictionary) -> Array:
	var box := _flat_box_shape(Vector3(snappedf(area.size.x, 0.01), FLOOR_TOP - FLOOR_BOTTOM, snappedf(area.size.y, 0.01)), boxes)
	if box == null:
		return []
	var center := area.get_center()
	return [box, Transform3D(Basis.IDENTITY, Vector3(center.x, (FLOOR_TOP + FLOOR_BOTTOM) / 2, center.y))]


func _pool_shader_for(name: String) -> String:
	for prefix in POOL_SHADERS:
		if name.begins_with(prefix):
			return POOL_SHADERS[prefix]
	return ""


func _is_pool(name: String) -> bool:
	return not _pool_shader_for(name).is_empty()


## The studio exports liquids as a translucent stand-in; the game draws them with the water, lake or lava shader.
## Opaque rock/dirt banks keep their authored recipe materials; `DungeonSurfaceFinish` finishes them by the kinds they
## carry in both generated floors and harnesses.
func _draw_water(name: String, mesh: Mesh) -> void:
	var shader_path := _pool_shader_for(name)
	for prefix in CHANNEL_SHADERS:
		if name.begins_with(prefix):
			shader_path = CHANNEL_SHADERS[prefix]
	if shader_path.is_empty():
		shader_path = WATER
	var liquid: Material = null
	for surface in mesh.get_surface_count():
		var material := mesh.surface_get_material(surface) as BaseMaterial3D
		if material != null and material.transparency != BaseMaterial3D.TRANSPARENCY_DISABLED:
			liquid = liquid if liquid != null else load(shader_path)
			mesh.surface_set_material(surface, liquid)


## The tile's single mesh, detached from the imported scene so it saves as its own resource.
func _extract_mesh(path: String) -> Mesh:
	var scene := (load(path) as PackedScene).instantiate()
	var instances := scene.find_children("*", "MeshInstance3D", true, false)
	var mesh: Mesh = null
	if not instances.is_empty():
		mesh = (instances[0] as MeshInstance3D).mesh.duplicate()
	scene.free()
	return mesh


## Headless saves drop UIDs: the file's own, and those of the imported files it references (the KayKit atlas), which
## only the editor's importer saver writes. Restore both, so uid:// references to the library keep resolving and a
## re-run leaves the library's header as it was.
func _save_keeping_uid(library: MeshLibrary, path: String) -> bool:
	var uid := ResourceLoader.get_resource_uid(path)
	var reference_uids := _reference_uids(FileAccess.get_file_as_string(path))
	if ResourceSaver.save(library, path) != OK:
		return false
	if not reference_uids.is_empty() and not _restore_reference_uids(path, reference_uids):
		return false
	return uid == ResourceUID.INVALID_ID or ResourceSaver.set_uid(path, uid) == OK


## The uid of every external resource a saved text resource names, by path.
func _reference_uids(text: String) -> Dictionary:
	var uids := {}
	var pattern := RegEx.create_from_string("(?m)^\\[ext_resource [^\\n]*?uid=\"([^\"]+)\" path=\"([^\"]+)\"")
	for found in pattern.search_all(text):
		uids[found.get_string(2)] = found.get_string(1)
	return uids


## Puts the known uids back on the external resources the saver wrote without one.
func _restore_reference_uids(path: String, uids: Dictionary) -> bool:
	var text := FileAccess.get_file_as_string(path)
	var pattern := RegEx.create_from_string("(?m)^(\\[ext_resource type=\"[^\"]+\") path=\"([^\"]+)\"")
	var restored := ""
	var end := 0
	for found in pattern.search_all(text):
		var reference := found.get_string(2)
		if not uids.has(reference):
			continue
		restored += text.substr(end, found.get_start() - end) + "%s uid=\"%s\" path=\"%s\"" % [found.get_string(1), uids[reference], reference]
		end = found.get_end()
	if end == 0:
		return true
	var file := FileAccess.open(path, FileAccess.WRITE)
	if file == null:
		return false
	file.store_string(restored + text.substr(end))
	return true
