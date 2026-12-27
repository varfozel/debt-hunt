# bash build.sh [forest] [swamp]   shapes and pictures into work/mushroom_in; PAINT=1 paints first
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
source ${DH_WORK}/env.sh; export SPLIT=${DH_WORK}/work/split OPENBLAS_NUM_THREADS=2; cd ${DH_WORK}/work/mushroom; [ -n "$PAINT" ] && bash paint.sh "$@"
for k in ${@:-forest swamp}; do "$PY" -B parts/mushroom.py ${DH_PROJECT} $k sheet_$k ${DH_WORK}/work/mushroom_in 2>&1 | tail -9 | cut -c1-260
  N=DH_$(echo $k | tr a-z A-Z)_MUSHROOM; A=${DH_WORK}/work/mushroom_in/Assets/Art/Production; "$PY" -B ${DH_WORK}/work/nearlab/flat.py ${DH_WORK}/look/near/mush_$k.jpg 800 3 $A/Atlas/$N/${N}_V01.fbx $A/Textures/$N/${N}_BaseColor.png "player:0,.75,-.65,0,.06,0,26;side:-.62,.30,.10,0,.06,0,30;low:.35,.12,-.42,0,.06,0,34;top:0,.9,-.05,0,0,0,26;back:.45,.45,.45,0,.05,0,30;near:.05,.32,-.28,.02,.07,0,40" | tail -1; done; date +%T
