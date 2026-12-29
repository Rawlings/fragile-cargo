#!/bin/sh
# Blender LOD1-3 for the Amazon level's (and desert leftovers') heavy no-LOD own props (lod_chain.py; same slot order/UVs/materials). Consumed by AmazonLods.cs (LODGroup CrossFade on placed instances).
# Skipped on purpose: planks/kickers/decks/tarps/boulder physics (gameplay), AnchorTree/Barrel_Phys (<= 1.6k, saving < 1200). DeliveryPad LOD0 is decimated by lod_pad.py first.
cd "$(dirname "$0")/../.." || exit 1
BL=~/Applications/Blender.app/Contents/MacOS/Blender
LIST="Tools/blender/lod_amazon_props_list.txt"
split -l 8 "$LIST" /tmp/lod_amz_part_
for f in /tmp/lod_amz_part_??; do ( xargs "$BL" -b -P Tools/blender/lod_chain.py -- < "$f" > "$f.log" 2>&1 ) & done
wait
grep -h "Unity would reject\|Error\|Traceback" /tmp/lod_amz_part_*.log
rm -f /tmp/lod_amz_part_*
