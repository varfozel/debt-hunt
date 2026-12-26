# deliver.sh WHO...   (d1 d2 d3 d4 col arms1..arms4) export, read back, compare; then clips.json
source /e/bratgame/people/clips/env.sh
OUT=E:/bratgame/deliver/people/clips; mkdir -p /e/bratgame/deliver/people/clips
low(){ cmd //c start //low //wait //b "" "$(cygpath -w "$BLENDER")" -b -t 1 --factory-startup "$@"; }
for w in "$@"; do
  case $w in d*) n=Debtor_${w#d};; col) n=Collector;; arms*) n=Arms_${w#arms};; esac
  "$PY" expect.py $w
  low -P export.py -- $w $OUT > look/export_$w.log 2>&1; grep -E "^FBX|MISSING|Error|error" look/export_$w.log
  low -P verify.py -- $w $OUT/${n}_clips.fbx > look/verify_$w.log 2>&1; grep -E "^takes|^VERIFY|Error|error" look/verify_$w.log
done
"$PY" join.py $OUT
