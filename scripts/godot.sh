#!/usr/bin/env bash
# Locate the Godot 4 (mono/C#) binary, or use GODOT_BIN, and run it with the given arguments.
#
# On macOS a windowed run stays in the background: it renders on the GPU as usual, but its window is invisible and
# never takes focus, the mouse or the keyboard (see background_window.m), so captures neither interrupt other work nor
# pick up its keystrokes. It is also silent, as headless runs already are; movies still record their sound. The editor
# always opens normally; set GODOT_FOREGROUND=1 to see, hear or play any other run, or pass --audio-driver CoreAudio to
# only hear it.
#
# Usage:
#   scripts/godot.sh --headless --path "$PWD" --import
#   GODOT_FOREGROUND=1 scripts/godot.sh --path "$PWD" res://scenes/main/main.tscn
set -euo pipefail

binary=""
for candidate in "${GODOT_BIN:-}" /Applications/Godot_mono.app/Contents/MacOS/Godot godot godot4 \
	/Applications/Godot.app/Contents/MacOS/Godot; do
	if [[ -n "$candidate" ]] && binary=$(command -v "$candidate"); then break; fi
done
if [[ -z "$binary" ]]; then
	echo "godot.sh: no Godot binary found; set GODOT_BIN to an installed one." >&2
	exit 1
fi

background=true
[[ $(uname) == Darwin && -z "${GODOT_FOREGROUND:-}" ]] || background=false
for argument in "$@"; do
	case "$argument" in
		--) break ;;
		--headless | --editor | -e) background=false ;;
	esac
done

if $background; then
	# First, so that an --audio-driver among the arguments wins.
	set -- --audio-driver Dummy "$@"

	# Built on first use and again whenever its source changes; the move keeps parallel launches from loading half a file.
	# Godot runs whatever this file holds, so it lives in the user's own cache folder, never in a shared temp folder.
	source="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/background_window.m"
	cache="$HOME/Library/Caches/rogue-gauntlet"
	library="$cache/background_window_$(shasum "$source" | cut -c1-12).dylib"
	if [[ ! -f "$library" ]]; then
		build=""
		if mkdir -p -m 700 "$cache" && build=$(mktemp "$library.XXXXXX") \
			&& clang -arch arm64 -arch x86_64 -dynamiclib -fobjc-arc -framework AppKit "$source" -o "$build" >&2; then
			mv -f "$build" "$library"
		else
			if [[ -n "$build" ]]; then rm -f "$build"; fi
			echo "godot.sh: could not build background_window.m; this run will take focus." >&2
		fi
	fi
	if [[ -f "$library" ]]; then export DYLD_INSERT_LIBRARIES="$library"; fi
fi

exec "$binary" "$@"
