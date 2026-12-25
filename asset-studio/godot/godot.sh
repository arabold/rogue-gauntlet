#!/usr/bin/env bash
# The Studio's entry to the project's Godot launcher; see scripts/godot.sh.
exec "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/../../scripts/godot.sh" "$@"
