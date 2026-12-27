#!/bin/bash
# All movements -> clips/*.npz, then their check. clips.sh          One of them: "$PY" an_acts.py Howl
cd "$(dirname "${BASH_SOURCE[0]}")"; source ./env.sh; set -e
"$PY" an_gait.py Walk Prowl Run Retreat; "$PY" an_acts.py Idle Alert Howl AttackSwipe AttackLunge; "$PY" an_acts2.py Sleep WakeUp Death
"$PY" an_acts3.py IdleSniff Search HitReact StunnedLoop StunRecover DoorBash EatBait TurnLeft90 TurnRight90; "$PY" an_acts4.py Stare BackOff; "$PY" an_check.py
