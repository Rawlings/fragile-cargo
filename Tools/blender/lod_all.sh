#!/bin/sh
# Regenerates the hand-authored vegetation LODs (see lod_chain.py). Run after props_trees4.py rebuilds the Br* models.
cd "$(dirname "$0")/../.." || exit 1
~/Applications/Blender.app/Contents/MacOS/Blender -b -P Tools/blender/lod_chain.py -- \
  Trees/Own_Env_BrEmergent_01 Trees/Own_Env_BrEmergent_02 Trees/Own_Env_BrMid_01 Trees/Own_Env_BrMid_02 \
  Trees/Own_Env_BrVine_01 Trees/Own_Env_BrSapling_01 Trees/Own_Env_BrUmbrella_01 "$@"
