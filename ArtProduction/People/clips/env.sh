# source this for every job of the clips: one thread per numpy call, idle priority, at most 4 threads (the PC is shared)
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
source ${DH_WORK}/env.sh
export OPENBLAS_NUM_THREADS=1 OMP_NUM_THREADS=1 MKL_NUM_THREADS=1 PYTHONDONTWRITEBYTECODE=1 PRIO=0x40 PROCS=4 THREADS=1
export PATH="/c/Program Files/Git/usr/bin:/c/Program Files/Git/mingw64/bin:$PATH"      # does not depend on where / is mounted
cd ${DH_WORK}/people/clips
