# gaits.sh CLIPS IDS     (only on the PC) rebuilds gaits with sheets at low priority, log look/gaits.log
source /e/bratgame/people/clips/env.sh
PROCS=${PROCS:-2} nice -n 10 "$PY" make.py "$1" "$2" look > look/gaits.log 2>&1
echo done >> look/gaits.log
