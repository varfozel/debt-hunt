#!/bin/bash
: "${DH_WORK:=D:/dh}"; : "${DH_PROJECT:=$DH_WORK/debt-hunt}"; : "${DH_LIBRARY:=D:/library}"; export DH_WORK DH_PROJECT DH_LIBRARY  # folders: change here or in the environment
# before and after, day and lamp, one sheet: pair.sh ID SHORT VIEW(eye@aim@fov@tier@pose) [pose of the old one]
cd ${DH_WORK}/wolf-pc/loot; source ${DH_WORK}/env.sh; ID=$1 S=$2 V=$3; N=${ID%_V*}; A=${DH_PROJECT}/Assets/Art/Production; rm -f look/pair_$S.done
if [ ! -f fbx/OLD_$S.fbx ]; then for t in "" _LOD1 _LOD2; do cp $A/Atlas/$N/${ID}$t.fbx fbx/OLD_$S$t.fbx; done; for k in BaseColor MetallicSmoothness Normal Occlusion; do cp $A/Textures/$N/${N}_$k.png png/OLD_${S}_$k.png; done; fi
IFS=@ read e a f t p <<< "$V"; o=${4:-$p}
[ -f look/raw/OLD_${S}_b.exr ] && [ -z "$AGAIN" ] || W=1000 bash v.sh ${S}_old 2 x OLD_$S "spp=24" "a@day@$e@$a@$f@$t@$o::before" "b@lamp@$e@$a@$f@$t@$o::before"
W=1000 bash v.sh ${S}_new 2 x $ID "spp=32" "a@day@$e@$a@$f@$t@$p::after" "b@lamp@$e@$a@$f@$t@$p::after"
W=1000 "$PY" look_post.py look/loot_$S.jpg 2 "$ID at 0.5 m, before and after. Drawn in Blender, not in the game" "OLD_${S}_a:before, day" "OLD_${S}_b:before, lamp" "${ID}_a:after, day" "${ID}_b:after, lamp"; cp look/loot_$S.jpg ${DH_WORK}/look/near/loot_$S.jpg; echo ended > look/pair_$S.done
