#!/bin/bash
# The fine sculpt that is baked into the textures, from nothing: C helpers, body, head, hands, feet, tongue, teeth and claws, short hair. make.sh
# make.sh mesh : a new game mesh instead. Only after a change of the big form: it gets a new texture layout, so everything after it has to run again. (lowB.npz: quad mesh from proxy.py and low.py, the best of several seeds)
cd "$(dirname "${BASH_SOURCE[0]}")"; source ../final/env.sh; set -e; export PYTHONPATH=.; P="$BLENDER_PY"; "$PY" build_msvc.py
if [ "$1" = mesh ]; then "$P" charts.py lowB.npz; blend unwrap.py -- charts.npz game0.npz 120; "$P" fit.py game0.npz game1.npz; blend tang.py; fi
"$P" wide.py; for p in body head hands feet; do "$P" hires.py $p; done; "$P" addk.py hi_body0.npz hi_head0.npz hi_hands0.npz hi_hands1.npz hi_feet0.npz hi_feet1.npz; "$P" tongue.py; "$P" hihard.py; "$P" fuzz.py hi_fuzz.npz hi_body0.npz hi_head0.npz hi_hands0.npz hi_hands1.npz hi_feet0.npz hi_feet1.npz
