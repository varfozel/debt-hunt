# Tools of the wolf scripts. If yours lie somewhere else, change these three lines. Every .sh starts with this file.
export PY="${PY:-/c/Python312/python.exe}"                                               # Python 3.12 with numpy scipy opencv-python Pillow
export BLENDER="${BLENDER:-/c/Program Files/Blender Foundation/Blender 5.2/blender.exe}"                       # Blender 5.2
export BLENDER_PY="${BLENDER_PY:-/c/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe}"   # Blender's own Python, it brings openvdb
export PATH="/c/Program Files/Git/usr/bin:$PATH" PYTHONUNBUFFERED=1 T="${T:-4}"                   # T = threads
export OMP_NUM_THREADS=$T OPENBLAS_NUM_THREADS=$T MKL_NUM_THREADS=$T NUMEXPR_NUM_THREADS=$T; HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd -W)"; mkdir -p "$HERE/../look" "$HERE/data" "$HERE/tex" "$HERE/bake" "$HERE/clips" "$HERE/rig" "$HERE/out"
blend(){ "$BLENDER" -b --factory-startup --python-use-system-env --python-exit-code 1 --python "$@" 2>&1 | grep -v "^Blender\|^$\|^Read prefs\|^Info: \|quit"; return ${PIPESTATUS[0]}; }
