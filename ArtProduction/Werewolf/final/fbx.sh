#!/bin/bash
# Detail levels and the FBX, read back and compared at the end. fbx.sh [OUTDIR] [clips: all|none|Run,Walk] ; log ../look/fbx.log, end mark ../look/fbx.done
cd "$(dirname "${BASH_SOURCE[0]}")"; source ./env.sh; rm -f ../look/fbx.done; O=${1:-$HERE/out}; mkdir -p "$O"
{ "$PY" lods.py in && blend decim.py -- data/dec_body1.npz data/dec_body2.npz data/dec_body3.npz data/dec_coat1.npz data/dec_coat2.npz data/dec_coat3.npz && "$PY" lods.py out && blend fbxout.py -- "$O/DH_Werewolf.fbx" "${2:-all}" && blend fbxcheck.py -- "$O/DH_Werewolf.fbx"; } > ../look/fbx.log 2>&1 && echo ok > ../look/fbx.done || echo FAILED > ../look/fbx.done; cat ../look/fbx.done
