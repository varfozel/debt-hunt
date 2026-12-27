# develop.sh : turns the exposures of the last visit into pictures
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
source ${DH_WORK}/env.sh; cd ${DH_WORK}/work/cabin/source; "$PY" post.py $(grep "^SHOT" ../look/visit.log | sed 's#.*/##; s#\.exr##' | tr -d '\r') | wc -l
