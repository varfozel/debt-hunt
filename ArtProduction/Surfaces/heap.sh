# heap.sh: saw waste, the trailer once more, the drum, pictures
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
. ${DH_WORK}/work/cabin/source/go.sh; date +%H:%M:%S
"$PY" drum.py 2>&1 | grep -v Warning | tail -8 | cut -c1-300; date +%H:%M:%S
timeout 300 "$PY" view.py v_d1 640x480 columns=3 floor=needles day Assets/Art/ProceduralProps/RustyBarrel.prefab:20:16 Assets/Art/ProceduralProps/RustyBarrel.prefab:150:16 Assets/Art/ProceduralProps/RustyBarrel.prefab:270:40 Assets/Art/ProceduralProps/RustyBarrel.prefab@1.3:60 Assets/Art/ProceduralProps/RustyBarrel.prefab@1.3:300 Assets/Art/ProceduralProps/RustyBarrel.prefab@8:60 2>&1 | tail -7 | cut -c1-200; date +%H:%M:%S
rm -rf ../base/DH_SAW_WASTE_V02 ../base/DH_SAW_WASTE_V03; "$PY" outdoor.py DH_SAW_WASTE_V02 DH_SAW_WASTE_V03 2>&1 | grep "mean\|rror\|line" | cut -c1-200; "$PY" tarp.py DH_TRAILER 2>&1 | grep "mean\|rror\|line" | cut -c1-200; date +%H:%M:%S
timeout 300 "$PY" view.py v_f9 520x340 columns=2 floor=needles day DH_SAW_WASTE_V02 DH_SAW_WASTE_V03:200:30 DH_SAW_WASTE_V03@1.7:40 TWO:DH_TRAILER_V01@2.4:20 2>&1 | tail -5 | cut -c1-150; date +%H:%M:%S; echo heap done
