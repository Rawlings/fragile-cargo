#!/bin/sh
# Regenerates the hand-authored LODs of the REST of our own Amazon vegetation/props (rainforest giants, palms, fallback Canopy/Tree_* trees, shrubs, ferns, heliconia, grass, riverbank, verge, rocks, logs).
# Run after the props_*.py scripts rebuild those models. The 7 Br* trees: lod_all.sh. Previews: FC_PREVIEW=1 (Logs/blender/Lod/*.png).
cd "$(dirname "$0")/../.." || exit 1
B=~/Applications/Blender.app/Contents/MacOS/Blender
L=Tools/blender/lod_chain.py
$B -b -P $L -- Trees/Own_Env_RfGiant_01 Trees/Own_Env_RfGiant_02 Trees/Own_Env_RfGiant_03 Trees/Own_Env_RfPalm_01 Trees/Own_Env_RfPalm_02 Trees/Own_Env_RfUmbrella_01 \
  Trees/Own_Env_Canopy_01 Trees/Own_Env_Canopy_02 Trees/Own_Env_Canopy_03 Trees/Own_Env_Tree_01 Trees/Own_Env_Tree_02 Trees/Own_Env_Tree_03 \
  Trees/Own_Env_Tree_Pine_01 Trees/Own_Env_Tree_Pine_02 Trees/Own_Env_Tree_Pine_03 Trees/Own_Env_VineTree_01 Trees/Own_Env_VineTree_02 "$@"
$B -b -P $L -- Trees/Own_Env_BushDense_01 Trees/Own_Env_BushDense_02 Trees/Own_Env_BushDense_03 Plants/Own_Env_Bush_Large_01 Plants/Own_Env_Bush_Large_02 Plants/Own_Env_Bush_Part_01 Plants/Own_Env_Bush_Part_02 \
  Understory/Own_Env_CaneShrub_01 Understory/Own_Env_FernArch_01 Understory/Own_Env_Heliconia_01 Understory/Own_Env_Heliconia_02 Understory/Own_Env_PalmSapling_01 Understory/Own_Env_Rosette_01 \
  GroundCover/Own_Env_Fern_Broad_01 GroundCover/Own_Env_Fern_Broad_02 GroundCover/Own_Env_Shrub_Low_01 GroundCover/Own_Env_Reeds_01 GroundCover/Own_Env_Pebbles_01 \
  Plants/Own_Env_Flowers_01 Plants/Own_Env_Flowers_02 Plants/Own_Env_Grass_01 Plants/Own_Env_Grass_02 Plants/Own_Env_Grass_Tall_01 Plants/Own_Env_Grass_Tall_02 "$@"
$B -b -P $L -- Riverbank/Own_Env_BankLean_01 Riverbank/Own_Env_BankLean_02 Riverbank/Own_Env_BankRoots_01 Riverbank/Own_Env_Cattail_01 Riverbank/Own_Env_Cattail_02 Riverbank/Own_Env_Driftwood_01 Riverbank/Own_Env_Driftwood_02 \
  Riverbank/Own_Env_LilyPads_01 Riverbank/Own_Env_LilyPads_02 Riverbank/Own_Env_SunkLog_01 Riverbank/Own_Env_SunkLog_02 \
  Verge/Own_Env_Bromeliad_01 Verge/Own_Env_Bromeliad_02 Verge/Own_Env_FallenLog_01 Verge/Own_Env_FallenLog_02 Verge/Own_Env_Snag_01 Verge/Own_Env_Snag_02 Verge/Own_Env_Termite_01 Trees/Own_Env_Log_01 Trees/Own_Env_Log_02 "$@"
$B -b -P $L -- Rocks/Own_Env_Rock_01 Rocks/Own_Env_Rock_02 Rocks/Own_Env_Rock_03 Rocks/Own_Env_Rock_04 Rocks/Own_Env_Rock_05 Rocks/Own_Env_Rock_06 Rocks/Own_Env_Rock_07 Rocks/Own_Env_Rock_08 \
  Rocks/Own_Env_MossRock_01 Rocks/Own_Env_MossRock_02 Rocks/Own_Env_MossRock_03 Rocks/Own_Env_MossRock_04 Rocks/Own_Env_MossRock_05 Rocks/Own_Env_MossRock_06 "$@"
