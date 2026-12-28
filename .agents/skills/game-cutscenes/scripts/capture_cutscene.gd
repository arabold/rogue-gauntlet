extends SceneTree

var _player: Node
var _frames := 0
var _started := false


func _process(_delta: float) -> bool:
	if not _started:
		_started = true
		var scene: PackedScene = load("res://scenes/cutscenes/cutscene_player.tscn")
		_player = scene.instantiate()
		root.add_child(_player)
		return false

	_frames += 1
	if _frames == 2:
		var args := OS.get_cmdline_user_args()
		var mode := args[0] if args.size() >= 1 else "opening"
		var class_id := args[1].to_lower() if args.size() >= 2 else ""

		var catalog: Resource = load("res://scenes/player/classes/character_catalog.tres")
		var character_class: Resource = catalog.get("DefaultClass")
		if class_id != "":
			var classes: Array = catalog.get("Classes")
			for candidate in classes:
				if str(candidate.get("Id")).to_lower() == class_id:
					character_class = candidate
					break

		var seq_path := (
			"res://scenes/cutscenes/sequences/opening_cutscene.tres"
			if mode == "opening"
			else "res://scenes/cutscenes/sequences/closing_dawn_cutscene.tres"
		)
		var seq: Resource = load(seq_path)
		_player.call("Start", seq, character_class, null)
	return false
