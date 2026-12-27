"""Runs a command below normal priority, so that the PC stays usable: python low.py COMMAND ARGS..."""
import subprocess, sys
sys.exit(subprocess.run(sys.argv[1:], creationflags=getattr(subprocess, "BELOW_NORMAL_PRIORITY_CLASS", 0)).returncode)
