# source <work>/people/pre.sh : tools on the path in every kind of shell
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
source ${DH_WORK}/env.sh; export PATH="/usr/bin:/mingw64/bin:$PATH"; cd ${DH_WORK}/people; mkdir -p log
# priority and share of the processor: tools/fair.py looks after that for everybody (UNITY.md). At most four threads each.
export OMP_NUM_THREADS=4 OPENBLAS_NUM_THREADS=4 MKL_NUM_THREADS=4 NUMEXPR_NUM_THREADS=4
# the thread library must not pin its threads to cores: it stops with "OMP: Error #135" when another program (tools/fair.py) changes the cores at that moment
export KMP_AFFINITY=disabled
