#!/bin/bash
# Everything after a change of form, coat, weights or skin colour, then fbx.sh. rebuild.sh [layers per thickness class] [density of the guard hair]
cd "$(dirname "${BASH_SOURCE[0]}")"; source ./env.sh; set -e
"$PY" shape.py; "$PY" form.py; "$PY" litein.py in; blend lite.py -- 5600 12500; "$PY" litein.py out                  # form, light mesh that carries the coat
"$PY" shells.py; "$PY" flow.py 2048; "$PY" layers.py ${1:-4,5,8,11,14}; "$PY" locks.py ${2:-.8}                    # layers and guard hair
"$PY" weights.py; "$PY" carry.py; "$PY" shapes.py; "$PY" rigmesh.py                                                # skin weights, face shapes
"$PY" headmaps.py; "$PY" mouthmaps.py; [ -f clips/Alert.npz ] && "$PY" shade.py || echo "no clips yet: clips.sh, then shade.py"          # textures
