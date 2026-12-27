#!/bin/bash
# Once, after ../apex/make.sh: own C++ helpers, game mesh with eyelids, bake of the sculpt, skeleton, strand and eye textures, second sculpt of the head, first body textures.
cd "$(dirname "${BASH_SOURCE[0]}")"; source ./env.sh; set -e
"$PY" cc.py furc mini; "$PY" mesh2.py; ( cd ../apex; mkdir -p bake; "$PY" doocc.py 2048 16 b ); "$PY" bake2.py 4096 2; "$PY" rigdef.py; "$PY" furtile.py 2048; "$PY" eyetex.py
"$BLENDER_PY" hmesh.py 1.0 head2.npz; "$PY" -c "import bodymaps; bodymaps.main()"
