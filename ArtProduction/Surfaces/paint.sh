# paint.sh "WOOD NAMES" "METAL NAMES" : paints finished props and lays the flat sheets on top of each other in look/m_all.jpg
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
source ${DH_WORK}/env.sh; export OMP_NUM_THREADS=4 OPENBLAS_NUM_THREADS=4
cd ${DH_WORK}/work/cabin/source; T=$(date +%s)
[ -n "$1" ] && "$PY" rewood.py $1 2>&1 | cut -c1-240
[ -n "$2" ] && "$PY" remetal.py $2 2>&1 | cut -c1-240
"$PY" - $2 <<'PY'
import sys
from PIL import Image
n = sys.argv[1:]
if n:
    a = [Image.open("${DH_WORK}/work/cabin/look/m_%s.jpg" % x).convert("RGB") for x in n]; W = Image.new("RGB", (2048, 860 * len(a)))
    for i, x in enumerate(a): W.paste(x.crop((0, 164, 2048, 1024)), (0, 860 * i))
    W.save("${DH_WORK}/work/cabin/look/m_all.jpg", quality=86)
PY
echo "PAINTED in $(( $(date +%s) - T )) s"
