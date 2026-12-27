#!/bin/bash
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
# v.sh OUT COLUMNS "caption" ID "options" view:label ...   : views and the sheet in one go, on the processor
source ${DH_WORK}/env.sh; cd ${DH_WORK}/wolf-pc/finds; O=$1 C=$2 T=$3 ID=$4 OPT=$5; shift 5; V=(); L=(); for q in "$@"; do V+=("${q%%::*}"); n=${q%%@*}; L+=("${ID}_$n:${q##*::}"); done
"$PY" ../final/low.py "$BLENDER" -b --factory-startup --python-exit-code 1 --python look.py -- $ID $OPT "${V[@]}" 2>&1 | grep "view\|tier\|rror" ; "$PY" look_post.py look/$O.jpg $C "$T" "${L[@]}"
