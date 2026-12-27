extends SceneTree
## Builds the clips two gatekeepers need for their entrances and no KayKit clip shows: the Warden rising from his seat
## and the Minotaur tearing at his chains. Run headless from the project root:
##   scripts/godot.sh --headless --path "$PWD" --script asset-studio/godot/build_entrance_clips.gd
##
## A clip is a list of key poses over the first frame of the monster's Idle_A. Directions are in the skeleton's space
## (+X its left, +Y up, +Z ahead). `aim` points a bone's length somewhere, `turn` rotates it by degrees about the three
## axes after its parent has moved; bones a key leaves out stand as in the idle pose. `hips` moves the body in metres of
## the skeleton. `shakes` adds quick turns on top. `feet` plants both feet, so the body moves over them instead of dragging
## them along: keys of how far each stands from its idle spot, lifted between two of them to take a step. The clips go into
## a library per monster, which its attack animation profile installs as `entrance/<clip>`.

const FPS := 30.0

const SIT_LEGS := {
	"upperleg.l": {"aim": Vector3(.22, -.62, .76)}, "upperleg.r": {"aim": Vector3(-.22, -.62, .76)},
	"lowerleg.l": {"aim": Vector3(.04, -1, -.12)}, "lowerleg.r": {"aim": Vector3(-.04, -1, -.12)},
	"foot.l": {"aim": Vector3(.1, -.45, .9)}, "foot.r": {"aim": Vector3(-.1, -.45, .9)},
}
const SIT_ARMS := {
	"upperarm.l": {"aim": Vector3(.5, -.8, .3)}, "lowerarm.l": {"aim": Vector3(-.05, -.5, .86)},
	"upperarm.r": {"aim": Vector3(-.5, -.8, .3)}, "lowerarm.r": {"aim": Vector3(-.05, -.42, .9)},
	"handslot.r": {"aim": Vector3(-.12, -.86, .5)},
}
const CROUCH_LEGS := {
	"upperleg.l": {"aim": Vector3(.2, -.72, .66)}, "upperleg.r": {"aim": Vector3(-.2, -.72, .66)},
	"lowerleg.l": {"aim": Vector3(.02, -.9, -.44)}, "lowerleg.r": {"aim": Vector3(-.02, -.9, -.44)},
	"foot.l": {"aim": Vector3(.1, -.45, .9)}, "foot.r": {"aim": Vector3(-.1, -.45, .9)},
}


func _initialize() -> void:
	_build("res://assets/custom-monsters/forsaken_warden/forsaken_warden.glb",
		"res://scenes/enemies/forsaken_warden/entrance_clips.res", {"Rise": _rise()})
	_build("res://assets/custom-monsters/minotaur/minotaur.glb",
		"res://scenes/enemies/minotaur/entrance_clips.res", {"Struggle": _struggle()})
	quit()


func _rise() -> Dictionary:
	var slumped := {"spine": {"turn": Vector3(12, 0, 0)}, "chest": {"turn": Vector3(8, 0, 0)}, "head": {"turn": Vector3(26, 0, 6)}}
	var awake := {"spine": {"turn": Vector3(-4, 0, 0)}, "chest": {"turn": Vector3(-4, 0, 0)}, "head": {"turn": Vector3(-6, 0, 0)}}
	var lean := {"spine": {"turn": Vector3(24, 0, 0)}, "chest": {"turn": Vector3(12, 0, 0)}, "head": {"turn": Vector3(-22, 0, 0)}}
	var bow := {"spine": {"turn": Vector3(16, 0, 0)}, "chest": {"turn": Vector3(12, 0, 0)}, "head": {"turn": Vector3(14, 0, 0)}}
	return {
		"keys": [
			[0.0, Vector3(0, .12, -.95), [slumped, SIT_LEGS, SIT_ARMS]],
			[.45, Vector3(0, .12, -.95), [slumped, SIT_LEGS, SIT_ARMS]],
			[.95, Vector3(0, .12, -.95), [awake, SIT_LEGS, SIT_ARMS]],
			[1.2, Vector3(0, .12, -.95), [awake, SIT_LEGS, SIT_ARMS]],
			[1.6, Vector3(0, .02, -.6), [lean, CROUCH_LEGS, SIT_ARMS]],
			[1.95, Vector3(0, -.14, -.12), [lean, CROUCH_LEGS]],
			[2.3, Vector3.ZERO, [bow]],
			[2.9, Vector3.ZERO, [bow]],
			[3.3, Vector3.ZERO, []],
		],
		"shakes": [
			{"from": 2.3, "to": 3.1, "turns": 4.0, "bones": {"chest": Vector3(0, 13, 4), "head": Vector3(0, 20, 8),
				"upperarm.l": Vector3(6, 0, 7), "upperarm.r": Vector3(6, 0, 7)}},
		],
	}


func _struggle() -> Dictionary:
	# The rings hang above and behind him, so his arms are held up and back.
	var bound := {
		"upperarm.l": {"aim": Vector3(.8, .3, -.5)}, "lowerarm.l": {"aim": Vector3(.5, .62, -.6)},
		"upperarm.r": {"aim": Vector3(-.8, .3, -.5)}, "lowerarm.r": {"aim": Vector3(-.5, .62, -.6)},
	}
	var left_bound := {"upperarm.l": bound["upperarm.l"], "lowerarm.l": bound["lowerarm.l"],
		"upperarm.r": {"aim": Vector3(-.5, -.35, .8)}, "lowerarm.r": {"aim": Vector3(.1, -.1, 1)}}
	var hanging := {"spine": {"turn": Vector3(24, 0, 0)}, "chest": {"turn": Vector3(12, 0, 0)}, "head": {"turn": Vector3(24, 0, 0)}}
	var pulling := {"spine": {"turn": Vector3(32, 0, 0)}, "chest": {"turn": Vector3(18, 0, 0)}, "head": {"turn": Vector3(-34, 0, 0)}}
	var easing := {"spine": {"turn": Vector3(10, 0, 0)}, "chest": {"turn": Vector3(4, 0, 0)}, "head": {"turn": Vector3(8, 0, 0)}}
	var twisting := {"spine": {"turn": Vector3(26, 22, 0)}, "chest": {"turn": Vector3(14, 16, 0)}, "head": {"turn": Vector3(-28, -20, 0)}}
	var roaring := {"spine": {"turn": Vector3(-8, 0, 0)}, "chest": {"turn": Vector3(-14, 0, 0)}, "head": {"turn": Vector3(-26, 0, 0)},
		"upperarm.l": {"aim": Vector3(.86, -.35, .3)}, "lowerarm.l": {"aim": Vector3(.35, .1, .9)},
		"upperarm.r": {"aim": Vector3(-.86, -.35, .3)}, "lowerarm.r": {"aim": Vector3(-.35, .1, .9)}}
	return {
		"keys": [
			[0.0, Vector3(0, -.1, 0), [hanging, bound]],
			[.35, Vector3(0, -.06, -.12), [easing, bound]],
			[.6, Vector3(0, -.08, .3), [pulling, bound, CROUCH_LEGS]],
			[.85, Vector3(0, -.08, .26), [pulling, bound, CROUCH_LEGS]],
			[1.15, Vector3(0, -.02, -.2), [easing, bound]],
			[1.4, Vector3(0, -.1, .4), [pulling, bound, CROUCH_LEGS]],
			[1.7, Vector3(0, -.1, .42), [pulling, bound, CROUCH_LEGS]],
			[1.9, Vector3(0, -.08, .3), [twisting, left_bound]],
			[2.2, Vector3(0, -.08, .36), [twisting, left_bound, CROUCH_LEGS]],
			[2.4, Vector3(0, .02, .2), [roaring]],
			[3.1, Vector3(0, .02, .1), [roaring]],
			[3.6, Vector3.ZERO, []],
		],
		# Braced with the right foot back; free, he steps forward, stamps and squares up.
		"feet": [
			[0.0, Vector3(.1, 0, .12), Vector3(-.1, 0, -.2)],
			[1.8, Vector3(.1, 0, .12), Vector3(-.1, 0, -.2)],
			[1.98, Vector3(.1, 0, .12), Vector3(-.1, .2, 0)],
			[2.15, Vector3(.1, 0, .12), Vector3(-.1, 0, .22)],
			[2.32, Vector3(.1, 0, .12), Vector3(-.1, 0, .22)],
			[2.5, Vector3(.14, .34, .16), Vector3(-.1, 0, .22)],
			[2.62, Vector3(.14, 0, .2), Vector3(-.1, 0, .22)],
			[3.1, Vector3(.14, 0, .2), Vector3(-.1, 0, .22)],
			[3.22, Vector3(.07, .12, .1), Vector3(-.1, 0, .22)],
			[3.34, Vector3.ZERO, Vector3(-.1, 0, .22)],
			[3.46, Vector3.ZERO, Vector3(-.05, .12, .11)],
			[3.58, Vector3.ZERO, Vector3.ZERO],
		],
		"shakes": [
			{"from": .6, "to": .95, "turns": 3.0, "bones": {"chest": Vector3(0, 5, 0), "head": Vector3(0, 9, 4)}},
			{"from": 1.4, "to": 1.75, "turns": 4.0, "bones": {"chest": Vector3(0, 7, 0), "head": Vector3(0, 12, 5)}},
			{"from": 2.45, "to": 3.15, "turns": 6.0, "bones": {"head": Vector3(0, 6, 5), "upperarm.l": Vector3(3, 0, 3), "upperarm.r": Vector3(3, 0, 3)}},
		],
	}


func _build(model_path: String, out: String, clips: Dictionary) -> void:
	var model: Node3D = load(model_path).instantiate()
	var player: AnimationPlayer = model.find_children("*", "AnimationPlayer", true, false)[0]
	var skeleton: Skeleton3D = model.find_children("*", "Skeleton3D", true, false)[0]
	var idle := _first_frame(player.get_animation("Idle_A"), skeleton)
	var library := AnimationLibrary.new()
	for clip in clips:
		library.add_animation(clip, _bake(skeleton, idle, clips[clip]))
	var error := ResourceSaver.save(library, out)
	print("%s: %s" % [out, error_string(error)])
	model.free()


## Every bone's local rotation and position on the clip's first frame.
func _first_frame(clip: Animation, skeleton: Skeleton3D) -> Array:
	var pose := []
	for bone in skeleton.get_bone_count():
		var rest := skeleton.get_bone_rest(bone)
		pose.append([rest.basis.get_rotation_quaternion(), rest.origin])
	for track in clip.get_track_count():
		var bone := skeleton.find_bone(clip.track_get_path(track).get_concatenated_subnames())
		if bone < 0:
			continue
		if clip.track_get_type(track) == Animation.TYPE_ROTATION_3D:
			pose[bone][0] = clip.rotation_track_interpolate(track, 0)
		elif clip.track_get_type(track) == Animation.TYPE_POSITION_3D:
			pose[bone][1] = clip.position_track_interpolate(track, 0)
	return pose


## The local pose after a key's edits, parents before children.
func _pose(skeleton: Skeleton3D, idle: Array, hips: Vector3, edits: Array) -> Array:
	var wanted := {}
	for group in edits:
		wanted.merge(group, true)
	var turned := []
	var result := []
	for bone in skeleton.get_bone_count():
		var parent := skeleton.get_bone_parent(bone)
		var above: Quaternion = turned[parent] if parent >= 0 else Quaternion.IDENTITY
		var facing: Quaternion = above * idle[bone][0]
		var edit: Dictionary = wanted.get(skeleton.get_bone_name(bone), {})
		if edit.has("aim"):
			facing = Quaternion(facing * Vector3.UP, edit["aim"].normalized()) * facing
		if edit.has("turn"):
			facing = Quaternion.from_euler(edit["turn"] * PI / 180) * facing
		turned.append(facing)
		var at: Vector3 = idle[bone][1]
		if skeleton.get_bone_name(bone) == "hips":
			at += hips
		result.append([(above.inverse() * facing).normalized(), at])
	return result


func _bake(skeleton: Skeleton3D, idle: Array, spec: Dictionary) -> Animation:
	var keys: Array = spec["keys"]
	var poses := keys.map(func(key): return _pose(skeleton, idle, key[1], key[2]))
	var clip := Animation.new()
	clip.length = keys[-1][0]
	clip.step = 1 / FPS
	var tracks := []
	for bone in skeleton.get_bone_count():
		var path := NodePath("Skeleton3D:" + skeleton.get_bone_name(bone))
		tracks.append([clip.add_track(Animation.TYPE_ROTATION_3D), clip.add_track(Animation.TYPE_POSITION_3D)])
		clip.track_set_path(tracks[bone][0], path)
		clip.track_set_path(tracks[bone][1], path)
	for frame in roundi(clip.length * FPS) + 1:
		var time := minf(frame / FPS, clip.length)
		var pose := _pose_at(skeleton, spec, poses, time)
		if spec.has("feet"):
			_plant(skeleton, idle, pose, spec["feet"], time)
		for bone in skeleton.get_bone_count():
			clip.rotation_track_insert_key(tracks[bone][0], time, pose[bone][0].normalized())
			if frame == 0 or skeleton.get_bone_name(bone) == "hips":
				clip.position_track_insert_key(tracks[bone][1], time, pose[bone][1])
	return clip


## The two keys around a moment, and how far it is between them.
func _between(keys: Array, time: float) -> Array:
	var next := 1
	while next < keys.size() - 1 and time > keys[next][0]:
		next += 1
	return [next - 1, next, smoothstep(keys[next - 1][0], keys[next][0], time)]


func _pose_at(skeleton: Skeleton3D, spec: Dictionary, poses: Array, time: float) -> Array:
	var at := _between(spec["keys"], time)
	var result := []
	for bone in skeleton.get_bone_count():
		var name := skeleton.get_bone_name(bone)
		var turn: Quaternion = poses[at[0]][bone][0].slerp(poses[at[1]][bone][0], at[2])
		for shake in spec["shakes"]:
			if shake["bones"].has(name) and time > shake["from"] and time < shake["to"]:
				var along: float = (time - shake["from"]) / (shake["to"] - shake["from"])
				var swing := sin(along * shake["turns"] * TAU) * sin(along * PI)
				turn = turn * Quaternion.from_euler(shake["bones"][name] * swing * PI / 180)
		result.append([turn, poses[at[0]][bone][1].lerp(poses[at[1]][bone][1], at[2])])
	return result


## Bends both legs so the feet stand where the keys want them, soles as level as in the idle pose.
func _plant(skeleton: Skeleton3D, idle: Array, pose: Array, keys: Array, time: float) -> void:
	var at := _between(keys, time)
	for side in 2:
		var suffix: String = [".l", ".r"][side]
		var thigh := skeleton.find_bone("upperleg" + suffix)
		var shin := skeleton.find_bone("lowerleg" + suffix)
		var foot := skeleton.find_bone("foot" + suffix)
		var stood := _in_skeleton(skeleton, idle, foot)
		var target: Vector3 = stood.origin + keys[at[0]][side + 1].lerp(keys[at[1]][side + 1], at[2])
		var hip := _in_skeleton(skeleton, pose, thigh)
		var above := hip.basis.get_rotation_quaternion() * (pose[thigh][0] as Quaternion).inverse()
		var upper: float = pose[shin][1].length()
		var lower: float = pose[foot][1].length()
		var way := target - hip.origin
		var reach := clampf(way.length(), absf(upper - lower) + .001, upper + lower - .001)
		way = way.normalized()
		var ahead := Vector3([.25, -.25][side], 0, 1)
		ahead = (ahead - way * ahead.dot(way)).normalized()
		var along := (upper * upper + reach * reach - lower * lower) / (2 * reach)
		var knee := way * along + ahead * sqrt(maxf(0, upper * upper - along * along))
		var turned := hip.basis.get_rotation_quaternion()
		turned = Quaternion(turned * Vector3.UP, knee.normalized()) * turned
		var bent: Quaternion = turned * pose[shin][0]
		bent = Quaternion(bent * Vector3.UP, (way * reach - knee).normalized()) * bent
		pose[thigh][0] = above.inverse() * turned
		pose[shin][0] = turned.inverse() * bent
		pose[foot][0] = bent.inverse() * stood.basis.get_rotation_quaternion()


func _in_skeleton(skeleton: Skeleton3D, pose: Array, bone: int) -> Transform3D:
	var result := Transform3D.IDENTITY
	while bone >= 0:
		result = Transform3D(Basis(pose[bone][0]), pose[bone][1]) * result
		bone = skeleton.get_bone_parent(bone)
	return result
