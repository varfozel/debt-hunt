# paints both sheets and puts them side by side: bash paint.sh [forest] [swamp]
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
source ${DH_WORK}/env.sh; export SPLIT=${DH_WORK}/work/split OPENBLAS_NUM_THREADS=2; cd ${DH_WORK}/work/mushroom; for k in ${@:-forest swamp}; do "$PY" -B parts/paint.py $k sheet_$k 2>&1 | tail -8 | cut -c1-300; done; date +%T
"$PY" -c '
from PIL import Image; im=Image.new("RGB",(2048,1024)); [im.paste(Image.open(f"sheet_{k}/sheet.jpg"),(i*1024,0)) for i,k in enumerate(("forest","swamp"))]; im.save("${DH_WORK}/look/near/mush_sheets.jpg",quality=90)'
