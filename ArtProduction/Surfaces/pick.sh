# pick.sh : the library's models that stand on the shelves, small, as arrays (scene/pick.npz)
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
source ${DH_WORK}/env.sh; "$BLENDER" -b --factory-startup -t 2 -P ${DH_WORK}/work/lib/pick.py -- ${DH_WORK}/work/cabin/scene/pick.npz ceramic_pot 1100,260,80 wooden_bowl_01 700,180,60 can_rusted 700,200,70 yellow_onion 320,90,40 2>&1 | tail -2
