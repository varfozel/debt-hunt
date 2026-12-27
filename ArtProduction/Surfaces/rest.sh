# rest.sh: the last sheets of the forest things, then pictures (about ten minutes on a busy machine)
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
. ${DH_WORK}/work/cabin/source/go.sh; date +%H:%M:%S
"$PY" tarp.py DH_TRAILER DH_TARP_TENT DH_TARP_TENT_V02 DH_TARP_STACK DH_TARP_STACK_V02 2>&1 | grep "mean\|rror\|line\|chipped" | cut -c1-200; date +%H:%M:%S
for n in DH_AXE DH_FIRE_BUCKET DH_FIRE_BUCKET_V02 DH_SAW_WASTE_V02 DH_SAW_WASTE_V03; do "$PY" rewood.py $n 2>&1 | tail -1 | cut -c1-160; "$PY" remetal.py $n 2>&1 | tail -1 | cut -c1-200; done; date +%H:%M:%S
timeout 600 "$PY" view.py v_f7 520x340 columns=3 floor=needles day TWO:DH_TRAILER_V01:20 TWO:DH_TRAILER_V01@2.4:20 DH_TARP_STACK_V01@1.6:200 DH_AXE_V01 DH_FIRE_BUCKET_V01 DH_FIRE_BUCKET_V02 DH_SAW_WASTE_V02 DH_SAW_WASTE_V03 DH_RADIO_RECEIVER_V01 2>&1 | tail -10 | cut -c1-150; date +%H:%M:%S
timeout 600 "$PY" view.py v_f8 520x340 columns=3 floor=needles day DH_CHIMNEY_CAP_V01 DH_TRESTLE_TABLE_V02@1.6 DH_WOODEN_CABINET_V02@2 DH_WOODEN_CRATE_V01@1.6 DH_WELL_V01@2 DH_WAYPOST_V01@2 2>&1 | tail -7 | cut -c1-150; date +%H:%M:%S; echo rest done
