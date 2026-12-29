#!/bin/bash
# Dumps the runtime minibus mesh to Logs/blender/bus_src.obj via a headless Unity run (needs the project closed in the Editor).
D="$(cd "$(dirname "$0")/../.." && pwd)"; U="/Applications/Unity/Hub/Editor/$(awk '/m_EditorVersion:/{print $2}' "$D/ProjectSettings/ProjectVersion.txt")/Unity.app/Contents/MacOS/Unity"
FC_NO_ENHANCED=1 "$U" -batchmode -nographics -quit -projectPath "$D" -executeMethod FragileCargo.EditorTools.BusMeshExport.Run -logFile "$D/Logs/bus_export.log"; echo "exit $?"; grep -E "BusMeshExport|error CS" "$D/Logs/bus_export.log" | head
