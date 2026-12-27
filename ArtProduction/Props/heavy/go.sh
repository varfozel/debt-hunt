# bash go.sh NAME,NAME.. NAME,NAME..   bakes both lists at the same time with two threads each, then writes the sheets (RAW=1: no dirt)
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
source ${DH_WORK}/env.sh; cd ${DH_WORK}/work/heavy
for l in "$@"; do ( [ -n "$SKIP" ] || "$BLENDER" -b --factory-startup -t 2 -P heavy.py -- out $l 2>&1 | grep -v -E "INFO|^Fra|^$|Info: Bak|Deprec|^  [mlr]" ; "$PY" -B sheet.py out ${TO:-../finds_in} $l 2>&1 | tail -12 ) & done; wait
