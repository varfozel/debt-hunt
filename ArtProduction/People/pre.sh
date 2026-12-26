# source /e/bratgame/people/pre.sh : tools on the path in every kind of shell
source /e/bratgame/env.sh; export PATH="/usr/bin:/mingw64/bin:$PATH"; cd /e/bratgame/people; mkdir -p log
# priority and share of the processor: tools/fair.py looks after that for everybody (UNITY.md). At most four threads each.
export OMP_NUM_THREADS=4 OPENBLAS_NUM_THREADS=4 MKL_NUM_THREADS=4 NUMEXPR_NUM_THREADS=4
