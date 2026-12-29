#!/bin/sh
# Regenerates the Blender LOD1-3 of the desert's heavy own models (reuses lod_chain.py: per-material-slot collapse decimation that keeps the bounding box, UVs, vertex colours, slot order).
# Consumed by DesertLods.cs (LODGroup CrossFade for placed instances) and DesertScatter.Combine -> ScatterInstancer (per-instance distance LOD). List = every non-gameplay model >= 1400 tris + Desert_Boulder_01..06.
# Re-run after any props_desert*/props_canyon*/props_region*/props_reveal*/props_pyramid* script rebuilds one of these models. Skipped on purpose: Slap_*/Kicker_*/planks/decks/bridges (gameplay colliders), palms (props_veg.py LOD1).
cd "$(dirname "$0")/../.." || exit 1
BL=~/Applications/Blender.app/Contents/MacOS/Blender
LIST="Tools/blender/lod_desert_list.txt"
split -l 26 "$LIST" /tmp/lod_desert_part_
for f in /tmp/lod_desert_part_??; do ( xargs "$BL" -b -P Tools/blender/lod_chain.py -- < "$f" > "$f.log" 2>&1 ) & done
wait
grep -h "Unity would reject" /tmp/lod_desert_part_*.log
rm -f /tmp/lod_desert_part_*
