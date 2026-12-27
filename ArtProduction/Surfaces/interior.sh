# interior.sh [exterior] : builds all tiers, writes FBX, materials, prefab and checks them
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
source ${DH_WORK}/env.sh; cd ${DH_WORK}/work/cabin/source; S=${DH_WORK}/work/cabin/source; K=${1:-interior}; N=../look/build_$K.log; O=$([ $K = exterior ] && echo outside)
"$BLENDER" -t 4 -b --factory-startup --python $S/bl_build.py -- all $O > $N 2>&1; grep -n "Traceback\|Error" $N | head -5; grep "TOTAL" $N
"$BLENDER" -t 4 -b ${DH_WORK}/work/cabin/scene/$K.blend --python $S/bl_export.py >> $N 2>&1; grep -n "Traceback\|Error" $N | tail -5; grep "^FBX" $N
"$PY" export.py png $1 2>&1 | tail -6; "$PY" check.py $1 2>&1 | grep -v "^ok" | tail -25
