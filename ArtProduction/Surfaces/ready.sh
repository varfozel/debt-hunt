# ready.sh TAG SCENE INTERIOR : loads a preview scene, takes over new sheets, scales every picture to its import size and packs it; no graphics card
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
source ${DH_WORK}/env.sh; cd ${DH_WORK}/work/cabin/source; export DH_STAGE=prepare
"$BLENDER" -t 3 -b ${DH_WORK}/work/cabin/scene/$2.blend --python ${DH_WORK}/work/cabin/source/bl_shot.py -- day none 1 64x64 ${3:--} $1 2>&1 | tee ../look/ready_$1.log | grep "^READY\|^SCALED\|Error\|Traceback"
