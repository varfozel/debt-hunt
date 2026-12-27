: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
source ${DH_WORK}/env.sh; cd ${DH_WORK}/work/cabin/source
"$PY" tex_kit.py > ../look/kit.log 2>&1
for n in DH_TRESTLE_TABLE DH_WOODEN_CABINET DH_WOODEN_CRATE DH_WOODEN_CRATE_V02 DH_SPINDLE_CHAIR DH_SPINDLE_CHAIR_V02 DH_REPAIR_BENCH DH_BUNK DH_SUPPLY_RACK DH_TOOL_BOARD DH_MAP_BOARD; do "$PY" rewood.py $n >> ../look/rewood.log 2>&1; done; echo ALLDONE >> ../look/rewood.log
