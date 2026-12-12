#!/usr/bin/env bash
# Films shots with the shot recorder, one at a time, and tiles each take into a contact sheet.
#
#   record_shots.sh <workdir> <shot>...
#
# A shot is a name from scenes/debug/recording/shots/ (battle_open) or a path to a shot JSON. Each take lands in
# <workdir>/out/<name>.avi with its log (<name>.log, holding SHOT_START and SHOT_STEP) and sheet (<name>.png).
# RES=1280x1080 changes the resolution. Runs windowed: Movie Maker needs a real renderer, and it fixes the frame
# rate, so a take repeats exactly however slowly it renders. Never run two at once (see SKILL.md).
set -uo pipefail

here=$(cd "$(dirname "$0")" && pwd)
repo=$(cd "$here/../../../.." && pwd)
workdir=$1; shift
mkdir -p "$workdir/out"
# The project venv (Pillow, numpy) lives in the main checkout, also when this runs from a worktree.
python="$(git -C "$repo" rev-parse --path-format=absolute --git-common-dir)/../.venv/bin/python"

for shot in "$@"; do
	if [[ "$shot" == *.json ]]; then path=$(cd "$(dirname "$shot")" && pwd)/$(basename "$shot"); else path="$repo/scenes/debug/recording/shots/$shot.json"; fi
	name=$(basename "$path" .json)
	log="$workdir/out/$name.log"
	"$repo/.agents/skills/godot-mcp/scripts/godot.sh" --path "$repo" res://scenes/debug/recording/shot_recorder.tscn \
		--resolution "${RES:-1920x1080}" --fixed-fps 60 --write-movie "$workdir/out/$name.avi" -- --shot="$path" 2>&1 \
		| grep -E "SHOT_|ERROR|Exception|SCRIPT" | grep -v "never freed\|leaked" > "$log"
	if grep -q SHOT_START "$log"; then
		"$python" "$here/video.py" sheet "$workdir" "$name" > /dev/null
		echo "$name: $(grep -c ERROR "$log") errors"
	else
		echo "$name: no SHOT_START, see $log"
	fi
done
