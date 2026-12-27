#!/bin/bash
# lay_out.sh WORK [PROJECT] [LIBRARY]   copies the sources to the places in a work folder where they expect each other.
#   bash ArtProduction/lay_out.sh D:/dh D:/debt-hunt D:/library
# WORK becomes several gigabytes large when you bake; it does not belong into git. Files that are newer there stay.
# Cabin, Werewolf, Sounds, Wildlife and the ten props of Props/make.py do not need this, they run where they lie.
set -e
[ -n "$1" ] || { sed -n 2,5p "$0"; exit 1; }
A=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd); W=${1%/}; P=${2:-$(cd "$A/.." && (pwd -W 2>/dev/null || pwd))}; L=${3:-D:/library}
put(){ mkdir -p "$W/$2"; cp -ru "$A/$1/." "$W/$2/"; }                     # folder to folder
up(){ for f in "$W/work/$1/parts/"*.sh "$W/work/$1/parts/"{pick,food,rocks}.npz; do [ -e "$f" ] && mv -f "$f" "$W/work/$1/"; done; :; }  # these stand one level above their parts
put People people
put Surfaces work/cabin/source; mkdir -p "$W"/work/cabin/{scene,look,tex,pack}
for t in mushroom boots ring rations lamp bench spots scrap; do put Props/$t work/$t/parts; up $t; done
for t in heavy lib split stump logs axe fence handcart; do put Props/$t work/$t; done
cp -u "$A/Props/spots/montage.py" "$W/work/spots/"; cp -u "$A/Props/fbxids.py" "$W/work/split/"; put Props/look work/nearlab; put Ground/ferns work/fern; put Ground/sky work/forest_lab; put Ground/stone work/picture_lab/rock
put Werewolf/final wolf-pc/final; put Werewolf/apex wolf-pc/apex; put Shared tools; cp -u "$A/Shared/low.py" "$W/wolf-pc/final/low.py"
put Surfaces wolf-pc/held/src; cp -r "$A/Held/src/." "$W/wolf-pc/held/src/"; for f in "$A"/Held/*.*; do cp -u "$f" "$W/wolf-pc/held/"; done
for t in Finds Loot; do mkdir -p "$W/wolf-pc/${t,,}/kit"; cp -u "$A"/Props/{fbxids,masks,pictures,place,unity,propkit}.py "$W/wolf-pc/${t,,}/kit/"; cp -r "$A/$t/." "$W/wolf-pc/${t,,}/"; done
mkdir -p "$W"/look/{near,fonts,picture} "$W"/{log,cc,deliver} "$W"/work/finds_in "$W"/wolf-pc/held/{tex,look} "$W"/wolf-pc/final/{bake,out,tex,unity} "$W"/wolf-pc/apex/{bake,tex} "$W"/wolf-pc/{finds,loot}/{masks,png,look}; cp -u "$A"/Fonts/* "$W/look/fonts/"
[ -f "$W/env.sh" ] || cp "$A/env.sh.example" "$W/env.sh"
grep -q "^export DH_WORK=" "$W/env.sh" || { printf 'export DH_WORK="%s" DH_PROJECT="%s" DH_LIBRARY="%s"\n' "$W" "$P" "$L"; cat "$W/env.sh"; } > "$W/env.new" && [ -s "$W/env.new" ] && mv "$W/env.new" "$W/env.sh"; rm -f "$W/env.new"
echo "ready: $W   now put your paths into $W/env.sh and run: source $W/env.sh"
[ -n "$PY" ] && DH_WORK=$W DH_PROJECT=$P "$PY" "$W/tools/prefab.py" --guids || echo "then once: \"\$PY\" $W/tools/prefab.py --guids"
