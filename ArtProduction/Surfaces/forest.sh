# forest.sh: wood of the things that stand at arm's length in the forest, one after the other (about ten minutes)
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
. ${DH_WORK}/work/cabin/source/go.sh
for n in DH_WAYPOST DH_WAYPOST_V02 DH_WAYPOST_V03; do rm -rf ../base/$n; "$PY" rewood.py $n 2>&1 | tail -1 | cut -c1-200; "$PY" outdoor.py $n 2>&1 | grep "mean\|Error\|line" | cut -c1-200; done
rm -rf ../base/DH_PALLET_V02; "$PY" rewood.py DH_PALLET_V02 2>&1 | tail -1 | cut -c1-200; "$PY" outdoor.py DH_PALLET_V02 2>&1 | grep "mean\|Error\|line" | cut -c1-200
for n in DH_SPLIT_FENCE DH_SPLIT_FENCE_V02 DH_SPLIT_FENCE_V03 DH_WELL; do rm -rf ../base/$n; "$PY" rewood.py $n 2>&1 | tail -1 | cut -c1-200; "$PY" remetal.py $n 2>&1 | tail -1 | cut -c1-200; "$PY" outdoor.py $n 2>&1 | grep "mean\|Error\|line" | cut -c1-200; done
date +%H:%M:%S; echo forest done
