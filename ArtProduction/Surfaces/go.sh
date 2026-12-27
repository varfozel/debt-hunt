# first line of every remote call: search path (the msys /usr mount is missing at times), tools, folder
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
export PATH="/bin:/c/Program Files/Git/usr/bin:$PATH"; source ${DH_WORK}/env.sh; cd ${DH_WORK}/work/cabin/source
# four threads at most; priority and processors are given out by tools/fair.py
export OMP_NUM_THREADS=4 OPENBLAS_NUM_THREADS=4 MKL_NUM_THREADS=4 OPENCV_FOR_THREADS_NUM=4
