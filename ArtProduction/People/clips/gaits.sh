# gaits.sh CLIPS IDS     (only on the PC) rebuilds gaits with sheets at low priority, log look/gaits.log
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
source ${DH_WORK}/people/clips/env.sh
PROCS=${PROCS:-2} nice -n 10 "$PY" make.py "$1" "$2" look > look/gaits.log 2>&1
echo done >> look/gaits.log
