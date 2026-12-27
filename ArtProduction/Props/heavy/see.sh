# bash see.sh NAME NAME ..   -> look/near/heavy1/{t0,t1,t2}.jpg
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
source ${DH_WORK}/env.sh; mkdir -p ${DH_WORK}/look/near/heavy1; H=${DH_WORK}/work/heavy1_in/Assets/Campaign/Props/DH_HEAVY
A=(); B=()
for n in "$@"; do u=DH_LOOT_${n^^}; A+=("$H/$u.fbx@0,0,.36,0" "$H/${u}_BaseColor.png" "$n front:-.55,.85,-1.1,0,.36,0,38;$n back:.6,.75,1.05,0,.36,0,38;$n low:-.5,-.35,-.9,0,.36,0,40"); B+=("$H/$u.fbx@0,0,.36,0" "$H/${u}_BaseColor.png" "$n:-.55,.85,-1.1,0,.36,0,38"); done
cd ${DH_WORK}/work/nearlab; O=${OUT:-heavy1}
ONLY=_0_ "$PY" -B flat.py ${DH_WORK}/look/near/heavy1/$O.t0.jpg 420 3 "${A[@]}" | tail -1 &
ONLY=_1_ "$PY" -B flat.py ${DH_WORK}/look/near/heavy1/$O.t1.jpg 320 4 "${B[@]}" | tail -1 &
ONLY=_2_ "$PY" -B flat.py ${DH_WORK}/look/near/heavy1/$O.t2.jpg 320 4 "${B[@]}" | tail -1 & wait
