# falls.sh IDS N OFFSET TAG     (only on the PC) long search for falls
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
source ${DH_WORK}/people/clips/env.sh
"$PY" fall.py "$1" "$2" "$3" "$4" > look/falls.log 2>&1
echo done >> look/falls.log
