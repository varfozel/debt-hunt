# see.sh : the four again and their pictures before | after
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
source ${DH_WORK}/env.sh; cd ${DH_WORK}/wolf-pc/held; export OMP_NUM_THREADS=2 OPENBLAS_NUM_THREADS=2 SS=2; rm -f see.done; L="${@:-DH_LOOT_MILITARY_CASE DH_LOOT_OLD_TOOLS DH_FUEL_CANISTER DH_DEFIBRILLATOR}"; bash go.sh $L
T0=${DH_PROJECT}/Assets/Art/Production/Textures/ T1=${DH_WORK}/work/held_in/Assets/Art/Production/Textures/; for n in $L; do "$PY" ../final/low.py "$PY" look5.py $PWD/h_$n.jpg 760 $T0=before $T1=after only=$n; done > see.log 2>&1; echo done > see.done
