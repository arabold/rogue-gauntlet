extends SceneTree
## Lists every moment the content gives a sound to, and which recording it resolves to today, read from the same
## resources and with the same fallbacks the game uses (docs/audio-system.md). It is a review list, not a runtime
## catalog: run it after assigning cues, and before commissioning recordings.
##
##   scripts/godot.sh --headless --path "$PWD" --script scripts/audio_coverage.gd -- <out.csv>
##
## Each row's status is one of:
##   original     every take was made for this game (ORIGINAL_DIRS)
##   provisional  plays a stand-in from a third-party pack
##   quiet        nothing assigned on a beat that may stay silent: a wind-up, an effort voice
##   missing      nothing assigned where a sound is expected
##   no hook      the moment has no cue field yet, so it cannot sound until code adds one
##   invalid      the profile has no takes or an empty one, so it is skipped in play

const ORIGINAL_DIRS := ["res://assets/custom-"]
const CRYSTAL_SPELLS := "res://scenes/magic/spells/"
const PROFILES := "res://scenes/audio/sound_cue_profiles"
## DamageElement, apart from None: a hit without an element is a surface's plain damage.
const ELEMENTS := {"Fire": 1, "Earth": 2, "Air": 3, "Water": 4, "Arcane": 5}
## The capability each optional ActorAudioComponent cue belongs to.
const NEEDS := {"FootstepCue": "Movement", "RushCue": "Dodge", "GuardCue": "Guard"}
const STATUSES := ["original", "provisional", "quiet", "missing", "no hook", "invalid"]
const COLUMNS := ["group", "owner", "action", "beat", "status", "cue", "takes", "source"]

var _rows: Array[Dictionary] = []
## Every resource stays referenced until the end: a collected C# wrapper comes back empty (godotengine/godot#83762).
var _held: Array[Resource] = []
## Spells some monster or class move owns; the others are the hero's crystals and consumables.
var _owned_spells := {}


func _init() -> void:
	var out := OS.get_cmdline_user_args()
	if out.size() != 1:
		print("usage: ... --script scripts/audio_coverage.gd -- <out.csv>")
		quit(1)
		return

	var resources := {}
	for path in _files("res://scenes", ".tres"):
		var script := _script_of(path)
		if script in ["MonsterDefinition", "Weapon", "MagicStaff", "MeleeWeapon", "RangedWeapon", "CrossbowBolt", "CharacterClass",
				"SpellDefinition", "ImpactSurfaceProfile", "FloorMaterial", "CutsceneSequence"] or path.begins_with("res://scenes/items/weapons/"):
			resources[path] = _load(path)

	_monsters(resources)
	_heroes(resources)
	_world(resources)
	_scenes()
	_write(out[0])
	quit()


func _monsters(resources: Dictionary) -> void:
	for path: String in resources:
		var monster: Resource = resources[path]
		if _type(monster) != "MonsterDefinition": continue
		var boss := _enum_name(monster, "Archetype") == "Boss"
		var group := "Gatekeeper" if boss else "Monster"
		var owner := path.get_file().get_basename()
		_row(group, owner, "", "death", monster.get("DeathCue"), "missing", path)
		_gap(group, owner, "", "rise", path)
		if boss: _music(group, owner, "battle theme", monster.get("BossMusic"), path)
		var behavior: Resource = monster.get("Behavior")
		var combat: Resource = behavior.get("Combat") if behavior else null
		if combat == null: continue
		for action: Resource in combat.get("Actions"):
			var type := _type(action)
			var title := action.resource_name if action.resource_name else type
			var definition: Resource = null
			match type:
				"MonsterAttackAction":
					definition = action.get("Attack")
				"MonsterSpellAction":
					var spell: Resource = action.get("Spell")
					definition = action.get("Cast")
					if spell:
						_owned_spells[spell] = true
						if definition == null: definition = spell.get("Cast")
				_:
					_gap(group, owner, title, "travel", path)
					continue
			_attack(group, owner, title, definition, null, path)
			_row(group, owner, title, "voice", action.get("VoiceCue"), "quiet", path)
			if type == "MonsterSpellAction": _gap(group, owner, title, "effect", path)
			var retreat: Resource = action.get("Retreat")
			if retreat: _row(group, owner, title, "retreat", retreat.get("TravelCue"), "missing", path)


func _heroes(resources: Dictionary) -> void:
	var spell_fallback: Resource = null
	for path: String in resources:
		var weapon: Resource = resources[path]
		if weapon == null or not "PrimaryReleaseCue" in weapon: continue
		var owner := path.get_file().get_basename()
		var primary: Resource = weapon.get("PrimaryReleaseCue")
		var secondary: Resource = weapon.get("SecondaryReleaseCue")
		if _type(weapon) == "MagicStaff":
			spell_fallback = secondary if secondary else spell_fallback
			_attack("Weapon", owner, "missile", null, primary, path)
			_attack("Weapon", owner, "crystal spell fallback", null, secondary, path)
			continue
		var combo: Resource = weapon.get("PrimaryCombo")
		var steps: Array = combo.get("Steps") if combo else []
		for step in maxi(1, steps.size()):
			_attack("Weapon", owner, "step %d" % (step + 1), weapon.get("CustomAttackDefinition"), primary, path)
		_attack("Weapon", owner, "technique", weapon.get("SecondaryCustomAttackDefinition"), secondary, path)

	for path: String in resources:
		var resource: Resource = resources[path]
		var owner := path.get_file().get_basename()
		match _type(resource):
			# A bolt reshapes its crossbow's shot and keeps the crossbow's cue.
			"CrossbowBolt": _gap("Bolt", owner, "", "release", path)
			"CharacterClass":
				var move: Resource = resource.get("Action")
				if move == null: continue
				var spell: Resource = move.get("Spell")
				if spell: _owned_spells[spell] = true
				_attack("Class move", owner, _type(move), spell.get("Cast") if spell else move.get("Attack"), null, path)

	for path: String in resources:
		var spell: Resource = resources[path]
		if _type(spell) != "SpellDefinition" or _owned_spells.has(spell): continue
		var owner := path.get_file().get_basename()
		if path.begins_with(CRYSTAL_SPELLS):
			_attack("Crystal spell", owner, "", spell.get("Cast"), spell_fallback, path)
			_gap("Crystal spell", owner, "", "effect", path)
		else:
			# A consumable takes effect at once, without the attack that sounds a cast.
			_gap("Consumable", owner, "", "use", path)


func _world(resources: Dictionary) -> void:
	for path: String in resources:
		var resource: Resource = resources[path]
		var owner := path.get_file().get_basename()
		match _type(resource):
			"ImpactSurfaceProfile":
				for beat in ["Damage", "Guard", "Parry", "GuardBreak"]:
					_row("Impact", owner, "", beat, resource.get(beat + "Sound"), "missing", path)
				var by_element: Dictionary = resource.get("ElementDamageSounds")
				for element: String in ELEMENTS:
					var cue: Resource = by_element.get(ELEMENTS[element])
					_row("Impact", owner, element, "Damage", cue if cue else resource.get("DamageSound"), "missing", path)
			"FloorMaterial": _row("Footstep", owner, "", "step", resource.get("FootstepCue"), "quiet", path)
			"CutsceneSequence":
				_music("Story", owner, "music", resource.get("Music"), path)
				for index in resource.get("Beats").size(): _gap("Story", owner, "slide %d" % (index + 1), "scene sound", path)


## Every cue field of the nodes in actor, prop and menu scenes. A scene is looked at when it uses a script with such a
## field itself or inherits a scene that does, and an inherited scene lists only what it changes. Fields for a capability the
## actor lacks, such as a guard cue without a guard, are left out.
func _scenes() -> void:
	var scripts := {}
	for path in _files("res://scenes", ".cs"):
		var text := FileAccess.get_file_as_string(path)
		if text.contains("[Export] public SoundCueProfile") and text.contains(": Node") or path.get_file() in \
				["Chest.cs", "Door.cs", "Fountain.cs", "PlayerAttackController.cs", "PlayerInventoryController.cs"]:
			scripts[path] = true
	var roots := {}
	var parents := {}
	var root_node := RegEx.create_from_string('\\[node name="[^"]*"(?![^\\]]*parent=)[^\\]]*instance=ExtResource\\("([^"]+)"\\)')
	var reference := RegEx.create_from_string('path="(res://[^"]+)"[^\\]]* id="([^"]+)"')
	for path in _files("res://scenes", ".tscn"):
		if path.begins_with("res://scenes/debug/"): continue
		var text := FileAccess.get_file_as_string(path)
		var base := root_node.search(text)
		for found in reference.search_all(text):
			if scripts.has(found.get_string(1)): roots[path] = true
			if base and found.get_string(2) == base.get_string(1): parents[path] = found.get_string(1)
	for path: String in parents:
		var base: String = path
		while parents.has(base) and not roots.has(path):
			base = parents[base]
			if roots.has(base): roots[path] = true
	var paths := roots.keys()
	paths.sort()
	for path: String in paths:
		var scene: PackedScene = _load(path)
		var top: Node = scene.instantiate()
		var base: Node = _load(parents[path]).instantiate() if roots.has(parents.get(path, "")) else null
		_nodes(path, top, top, base)
		top.free()
		if base: base.free()


func _nodes(path: String, top: Node, node: Node, base: Node) -> void:
	if node != top and node.scene_file_path != "": return
	var inherited := base.get_node_or_null(top.get_path_to(node)) if base else null
	for field in _cue_fields(node):
		if NEEDS.has(field) and node.get(NEEDS[field]) == null: continue
		if inherited and inherited.get(field) == node.get(field) \
				and (not NEEDS.has(field) or inherited.get(NEEDS[field]) != null): continue
		_row("Scene", path.trim_prefix("res://scenes/").get_basename(), str(top.get_path_to(node)), field, node.get(field), "missing", path)
	for child in node.get_children(): _nodes(path, top, child, base)


func _cue_fields(object: Object) -> Array[String]:
	var fields: Array[String] = []
	for property in object.get_property_list():
		if property.type == TYPE_OBJECT and property.hint_string == "SoundCueProfile": fields.append(property.name)
	return fields


## The beats of one attack or cast. [param fallback] is the acting weapon's cue, which its definition's own cue replaces.
func _attack(group: String, owner: String, action: String, definition: Resource, fallback: Resource, path: String) -> void:
	_row(group, owner, action, "wind-up", definition.get("WindUpCue") if definition else null, "quiet", path)
	var release: Resource = definition.get("ReleaseCue") if definition else null
	_row(group, owner, action, "release", release if release else fallback, "missing", path)


func _row(group: String, owner: String, action: String, beat: String, cue: Resource, unassigned: String, path: String) -> void:
	var status := unassigned
	var takes := 0
	if cue:
		var streams: Array = cue.get("Variants")
		takes = streams.size()
		status = _origin(streams)
	_add(group, owner, action, beat, status, cue.resource_path.get_file().get_basename() if cue else "", takes, path)


func _music(group: String, owner: String, beat: String, profile: Resource, path: String) -> void:
	_add(group, owner, "", beat, _origin([profile.get("Stream")]) if profile else "missing",
		profile.resource_path.get_file().get_basename() if profile else "", 1 if profile else 0, path)


func _gap(group: String, owner: String, action: String, beat: String, path: String) -> void:
	_add(group, owner, action, beat, "no hook", "", 0, path)


func _add(group: String, owner: String, action: String, beat: String, status: String, cue: String, takes: int, path: String) -> void:
	_rows.append({"group": group, "owner": owner, "action": action, "beat": beat, "status": status, "cue": cue, "takes": takes, "source": path})


func _origin(streams: Array) -> String:
	if streams.is_empty() or streams.has(null): return "invalid"
	for stream: Resource in streams:
		if not ORIGINAL_DIRS.any(func(dir: String) -> bool: return stream.resource_path.begins_with(dir)): return "provisional"
	return "original"


func _write(path: String) -> void:
	var file := FileAccess.open(path, FileAccess.WRITE)
	if file == null:
		push_error("Cannot write %s" % path)
		return
	file.store_csv_line(PackedStringArray(COLUMNS))
	var totals := {}
	var uses := {}
	for row in _rows:
		file.store_csv_line(PackedStringArray(COLUMNS.map(func(column: String) -> String: return str(row[column]))))
		totals.get_or_add(row.group, {})[row.status] = totals[row.group].get(row.status, 0) + 1
		if row.cue: uses.get_or_add(row.cue, {})["%s/%s" % [row.group, row.owner]] = true
	file.close()

	print("%-14s" % "" + "".join(STATUSES.map(func(status: String) -> String: return "%13s" % status)))
	for group: String in totals:
		print("%-14s" % group + "".join(STATUSES.map(func(status: String) -> String: return "%13d" % totals[group].get(status, 0))))
	print("\nOwners sharing each cue:")
	for cue_path in _files(PROFILES, ".tres"):
		var cue := cue_path.get_file().get_basename()
		print("  %-28s%d" % [cue, uses[cue].size()] if uses.has(cue) else "  %-28sunused in play" % cue)
	print("\n%d rows written to %s" % [_rows.size(), path])


func _load(path: String) -> Resource:
	var resource := load(path)
	_held.append(resource)
	return resource


func _files(dir: String, suffix: String) -> Array[String]:
	var found: Array[String] = []
	for file in DirAccess.get_files_at(dir):
		if file.ends_with(suffix): found.append(dir.path_join(file))
	for child in DirAccess.get_directories_at(dir): found.append_array(_files(dir.path_join(child), suffix))
	return found


func _type(object: Object) -> String:
	return object.get_script().resource_path.get_file().get_basename() if object and object.get_script() else ""


## The C# class a .tres declares, read from its header without loading it.
func _script_of(path: String) -> String:
	var file := FileAccess.open(path, FileAccess.READ)
	var found := RegEx.create_from_string('script_class="([^"]+)"').search(file.get_line())
	return found.get_string(1) if found else ""


## The name an exported enum property currently holds.
func _enum_name(object: Object, property: String) -> String:
	for info in object.get_property_list():
		if info.name != property: continue
		# Entries are "Name:value", or plain names counted up from zero.
		var value := 0
		for entry: String in info.hint_string.split(","):
			if entry.contains(":"): value = int(entry.get_slice(":", 1))
			if value == object.get(property): return entry.get_slice(":", 0)
			value += 1
	return ""

