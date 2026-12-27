# bash build.sh KIND[,KIND] [paint]      new shapes, sheet and layout into work/spots_in; at most three kinds at a time, one thread each; plain Python, no Blender
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
source ${DH_WORK}/env.sh; cd ${DH_WORK}/work/spots; O=${DH_WORK}/work/spots_in; P=${DH_PROJECT}; export SPLIT=${DH_WORK}/work/split OPENBLAS_NUM_THREADS=1 OMP_NUM_THREADS=1
[ "$2" = paint ] && { OPENBLAS_NUM_THREADS=3 "$PY" -B parts/paint.py sheet1 2>&1 | tail -2; }
echo ${1//,/ } | tr ' ' '\n' | xargs -P 3 -I{} bash -c '"$0" -B parts/spots.py ${DH_PROJECT} '$O' {} > log_{}.txt 2>&1; cut -c1-700 log_{}.txt' "$PY"
"$PY" -B parts/finish.py $P ${DH_WORK}/work/spots/sheet1 $O 2>&1 | tail -20
