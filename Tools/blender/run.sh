#!/bin/bash
# Usage: Tools/blender/run.sh [render|export|all]  -> renders Logs/blender/sheet.png and/or exports the FBX
B="${BLENDER:-$HOME/Applications/Blender.app/Contents/MacOS/Blender}"; D="$(cd "$(dirname "$0")/../.." && pwd)"; mkdir -p "$D/Logs/blender"
args=()
case "${1:-all}" in render|all) args+=(--render "$D/Logs/blender/sheet.png");; esac
case "${1:-all}" in export|all) args+=(--export "$D/Logs/blender/BusShell.fbx");; esac
"$B" -b -P "$(dirname "$0")/make_bus.py" -- "${args[@]}" 2>&1 | grep -E "INSPECT|Error|Traceback|File \"|^\w*Error" 
