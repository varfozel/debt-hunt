#!/bin/bash
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
# the relic from the first stroke to the files for Unity: relic.sh [2048]
source ${DH_WORK}/env.sh; export PATH="/c/Program Files/Git/usr/bin:$PATH" OMP_NUM_THREADS=3 OPENBLAS_NUM_THREADS=3; cd ${DH_WORK}/wolf-pc/finds; set -e; H=${DH_WORK}/wolf-pc/finds; date +%T
if [ "$1" != keep ]; then "$PY" relic.py ${1:-2048} face; "$PY" relic.py 1536 back side; fi
"$PY" relic_make.py sheets dense; "$BLENDER" -b --factory-startup -t 3 --python-exit-code 1 --python ../final/decim.py -- $(for l in 0 1 2; do echo $H/out/face$l.npz $H/out/back$l.npz; done) 2>&1 | grep -v "^Blender\|^$\|quit"
"$PY" relic_make.py mesh; "$BLENDER" -b --factory-startup -t 3 --python-exit-code 1 --python fbx_out.py -- DH_RELIC_V01 Relic 2>&1 | grep "^fbx\|rror"; date +%T
