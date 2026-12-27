: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
cd "$(dirname "${BASH_SOURCE[0]}")"; source ${DH_WORK}/env.sh; export OMP_NUM_THREADS=2 OPENBLAS_NUM_THREADS=2; for n in "$@"; do "$PY" -u held.py $n > log_$n.txt 2>&1; echo finished >> log_$n.txt; done
