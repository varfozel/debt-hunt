# tents.sh: the cloth things once more, then pictures of all of them (about ten minutes on a busy machine)
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
. ${DH_WORK}/work/cabin/source/go.sh; date +%H:%M:%S; F=${DH_WORK}/work/finds_in
timeout 400 "$PY" view.py v_f4 520x340 columns=2 floor=needles day TWO:DH_TRAILER_V01:20 TWO:DH_TRAILER_V01@2.4:20 TWO:DH_TRAILER_V01:150 DH_TRAILER_V01:70:40 2>&1 | tail -5 | cut -c1-150; date +%H:%M:%S
"$PY" tarp.py DH_TARP_TENT DH_TARP_TENT_V02 DH_TARP_STACK DH_TARP_STACK_V02 2>&1 | grep "mean\|rror\|line" | cut -c1-260; date +%H:%M:%S
timeout 500 "$PY" view.py v_f5 520x340 columns=3 floor=needles day DH_TARP_TENT_V01:145 DH_TARP_TENT_V01@1.8:190 DH_TARP_TENT_V01:20:20 DH_TARP_TENT_V02:215 DH_TARP_STACK_V01@1.6:200 DH_TARP_STACK_V02:30 2>&1 | tail -7 | cut -c1-150; date +%H:%M:%S
timeout 300 "$PY" view.py v_f6 520x400 columns=3 floor=needles day $F/Boots/DH_LOOT_BOOTS_V01.fbx:215:20 $F/Violin/DH_LOOT_VIOLIN_V01.fbx:25:40 $F/Antlers/DH_LOOT_ANTLERS_V01.fbx:20:25 2>&1 | tail -4 | cut -c1-150; date +%H:%M:%S; echo tents done
