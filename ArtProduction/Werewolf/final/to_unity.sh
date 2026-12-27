#!/bin/bash
# Copies model, textures and shaders into the project; .meta files that are there stay. to_unity.sh PROJECT/Assets [values]
# values: also writes the starting values of mini.py into the materials, over everything that was tuned there by hand
[ -d "$1" ] || { echo "to_unity.sh PROJECT/Assets"; exit 1; }
A="$(cd "$1" && pwd -W)/Art/Werewolf"; cd "$(dirname "${BASH_SOURCE[0]}")" || exit 1; source ./env.sh; set -e; mkdir -p "$A/Textures" "$A/Shaders"
[ -f out/DH_Werewolf.fbx ] && cp out/DH_Werewolf.fbx "$A/" || echo "no out/DH_Werewolf.fbx: the model stays as it is"
for t in T_Body_Obsidian_BaseColor T_Body_Normal T_Body_MaskMap T_Coat_Strand T_Coat_Flow T_Coat_Lock T_Coat_Shade T_Eye_Amber; do cp tex/$t.png "$A/Textures/"; done
"$PY" mkshader.py "$A/Shaders"; if [ "$2" = values ] && [ -d "$A/Materials" ]; then "$PY" matset.py "$A/Materials" "$A/Shaders"; fi; echo "copied to $A"
