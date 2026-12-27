# sheet.sh OUT PREFAB,PREFAB... : up to ten finished props before and after, by day and in the lamp (needs the graphics card, 20 s for each run)
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
source ${DH_WORK}/env.sh; cd ${DH_WORK}/work/cabin/source; S=${DH_WORK}/work/cabin/source
"$BLENDER" -t 4 -b --factory-startup --python $S/bl_sheet.py -- "$2" 2>&1 | grep "^SHEET\|Error\|Traceback\|skipped"
N=$("$PY" -c "import json;print(','.join(json.load(open('../scene/sheet.json'))['cameras']))")
export SCENE=sheet
for t in sheet_old sheet_new; do bash shot.sh outday,outnight $N 24 640x480 - $t | grep -v "^Time\|^$" | tail -3; done
"$PY" sheet.py $1 512
