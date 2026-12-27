#!/bin/bash
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
# one thing from code to sheets and files: go.sh NAME ID [options] ; log look/go_NAME.log   PXS=512 for a quick look
source ${DH_WORK}/env.sh; export PATH="/c/Program Files/Git/usr/bin:$PATH" OMP_NUM_THREADS=3 OPENBLAS_NUM_THREADS=3 PROPS_OUT=${DH_WORK}/wolf-pc/loot PROPS_PROJECT=${DH_PROJECT}; cd ${DH_WORK}/wolf-pc/loot/kit; N=$1; ID=$2; shift 2; L=../look/go_$N.log; mkdir -p ../look ../out ../png ../fbx ../bake ../masks; : > $L; date +%T >> $L
[ -f ${N}_sim.py ] && [ -z "$NOSIM" ] && "$PY" ${N}_sim.py >> $L 2>&1
[ -f ${N}_masks.py ] && "$PY" ${N}_masks.py >> $L 2>&1
"$PY" ../../final/low.py "$BLENDER" -b --factory-startup -t 4 --python-exit-code 1 --python $N.py -- px=${PXS:-1024} out=${PXS:-1024} do=${DO:-bake} threads=4 "$@" 2>&1 | grep -v "^Blender\|^$\|quit\|Fra:\|Time\|FBX\|export\|Saved\|Info" >> $L; date +%T >> $L; tail -${T:-18} $L
