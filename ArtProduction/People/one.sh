# one.sh CMD... : only one Blender of the people job runs at a time (memory on the PC is short)
L=/e/bratgame/people/.one; export PATH="/usr/bin:/mingw64/bin:$PATH"
until mkdir $L 2>/dev/null; do sleep 2; a=$(stat -c %Y $L 2>/dev/null); [ -n "$a" ] && [ $(( $(date +%s) - a )) -gt 600 ] && rmdir $L 2>/dev/null; done
trap 'rmdir $L 2>/dev/null' EXIT; "$@"
