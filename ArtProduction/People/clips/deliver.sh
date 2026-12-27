# deliver.sh WHO...   (d1 d2 d3 d4 col arms1..arms4) export, read back, compare; then clips.json
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
source ${DH_WORK}/people/clips/env.sh
OUT=${DH_WORK}/deliver/people/clips; mkdir -p ${DH_WORK}/deliver/people/clips
low(){ cmd //c start //low //wait //b "" "$(cygpath -w "$BLENDER")" -b -t 1 --factory-startup "$@"; }
for w in "$@"; do
  case $w in d*) n=Debtor_${w#d};; col) n=Collector;; arms*) n=Arms_${w#arms};; esac
  case $w in d*) "$PY" fistrun.py $w;; esac      # closed fists in the run
  "$PY" expect.py $w
  low -P export.py -- $w $OUT > look/export_$w.log 2>&1; grep -E "^FBX|MISSING|Error|error" look/export_$w.log
  low -P verify.py -- $w $OUT/${n}_clips.fbx > look/verify_$w.log 2>&1; grep -E "^takes|^VERIFY|Error|error" look/verify_$w.log
done
"$PY" join.py $OUT
