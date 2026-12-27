# visit.sh "TAG MODES SHOTS SPP WxH" ... : renders prepared scenes in one go, only this needs the card; develop.sh does the rest afterwards
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
source ${DH_WORK}/env.sh; cd ${DH_WORK}/work/cabin/source; L=../look/visit.log
"$BLENDER" -t ${DH_THREADS:-3} -b --factory-startup --python ${DH_WORK}/work/cabin/source/bl_run.py -- "$@" > $L 2>&1
grep "Traceback\|Error\|^CPU\|out of memory\|^VISIT\|^LATE" $L | head -40
