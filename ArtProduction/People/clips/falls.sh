# falls.sh IDS N OFFSET TAG     (only on the PC) long search for falls
source /e/bratgame/people/clips/env.sh
"$PY" fall.py "$1" "$2" "$3" "$4" > look/falls.log 2>&1
echo done >> look/falls.log
