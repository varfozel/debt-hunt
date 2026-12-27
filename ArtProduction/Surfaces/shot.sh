# shot.sh MODES SHOTS SPP SIZE INTERIOR TAG : render and develop, prints errors only
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
source ${DH_WORK}/env.sh
cd ${DH_WORK}/work/cabin/source
S=${DH_WORK}/work/cabin/source
L=../look/shot_$6.log
"$BLENDER" -t 4 -b ${DH_WORK}/work/cabin/scene/${SCENE:-base}.blend --python $S/bl_shot.py -- "$1" "$2" "$3" "$4" "$5" "$6" > $L 2>&1
grep -n "Traceback\|Error\|CPU\|out of memory" $L | head; grep "Time:" $L | tail -20 | sed 's/.*Time/Time/'
N=$(grep "^SHOT" $L | sed 's#.*/##; s#\.exr##'); "$PY" post.py $N
