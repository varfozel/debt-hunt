# bash build.sh [paint] [shape] [look FOLDER]      the scrap metal: sheet, shapes, prefab made in the lab, pictures
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
source ${DH_WORK}/env.sh; export SPLIT=${DH_WORK}/work/split OPENBLAS_NUM_THREADS=2; cd ${DH_WORK}/work/scrap; date +%T; S="Assets/Campaign/Props/Finds/ScrapMetal"
[[ " $* " == *" paint "* ]] && "$PY" -B parts/paint.py sheet1 DH_SCRAP_V01 2>&1 | tail -3 | cut -c1-300
[[ " $* " == *" shape "* ]] && { "$BLENDER" -b --factory-startup --python-exit-code 1 -t 2 --python parts/scrap.py -- ${DH_PROJECT} ${DH_WORK}/work/scrap/sheet1 ${DH_WORK}/work/scrap_in 2>&1 | grep -vE "^Blender|^$|quit|Read prefs" | tail -8 | cut -c1-300; }
for a; do :; done; [[ " $* " == *" look "* ]] || exit; date +%T
MAKE=FindsImport FETCH="scrap_in Assets/Prefabs/Loot/Loot_ScrapMetal.prefab $S/DH_SCRAP_V01.mat $S/DH_SCRAP_V01.fbx $S/DH_SCRAP_V01_LOD1.fbx $S/DH_SCRAP_V01_LOD2.fbx $S/DH_SCRAP_V01_BaseColor.png $S/DH_SCRAP_V01_Normal.png $S/DH_SCRAP_V01_MetallicSmoothness.png $S/DH_SCRAP_V01_Occlusion.png Assets/Campaign/Props/Finds/ScrapMetal.meta" bash ${DH_WORK}/work/nearlab/near.sh scrap.txt near/$a 854 scrap_in scraplab | grep -E "Scrap|scrap|Exception|error|fault|fetched|free|exit"
cd ${DH_WORK}/look/near; "$PY" -B ${DH_WORK}/work/spots/montage.py $a $a.jpg 640 3 $(cd $a; ls | sed 's/.png//' | tr '\n' ' ')
