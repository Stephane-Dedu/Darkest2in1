#!/bin/bash
# Whole fights by DD2's own rules, played by the bench (run/Bench.cs). Join its libraries first with bench.sh.
#   fights.sh cost <count> <seed> [regions] [levels]   what a fight costs a party of the region's level, three regions at a time
#                                                      (NATIVES=1: DD2's own groups); each run stays in /tmp/fights-<region>-<level>.txt
#   fights.sh tell <level> <seed> "<monsters>" …       these groups turn by turn (ALL=1: every line, N lines, C letters)
cd /home/user/sim; export SIMLIB=/home/user/sim/bench/ W=900
what=$1; shift
if [ "$what" = cost ]; then
  count=$1; seed=$2; regions=${3:-dd2_city dd2_farm dd2_forest dd2_coast}; levels=${4:-1 3 5}
  for r in $regions; do for l in $levels; do echo "$r $l"; done; done \
    | T=${T:-170} DOTNET_JITMinOpts=0 xargs -P 3 -L 1 bash -c "./go.sh play bench=\$0,\$1,$count,$seed > /tmp/fights-\$0-\$1.txt 2>&1"
  for r in $regions; do for l in $levels; do
    f=/tmp/fights-$r-$l.txt
    echo "$r $l: $(/usr/bin/grep -E '^bench: [0-9]+ fights' $f | cut -c8-)"
    sed '1,/patches at/d' $f | /usr/bin/grep -E '^bench: (lost|broken|no end) |could not decide|VALIDATION.*dd3|Exception' | sort | uniq -c | sort -rn | cut -c1-200 | head -5
  done; done
elif [ "$what" = tell ]; then
  level=$1; seed=$2; shift 2
  for g in "$@"; do echo "$g"; done | T=${T:-100} DOTNET_JITMinOpts=1 xargs -P 3 -d '\n' -I{} \
    bash -c 'GROUP="$1" ./go.sh play bench=dd2_city,'$level',1,'$seed' > "/tmp/fights-${1// /-}.txt" 2>&1' _ {}
  for g in "$@"; do
    echo "##### $g"
    sed 's/^bench: //; s/dd3__[a-z_0-9]*__//g; s/  *[0-9.]* \[Info\]//' "/tmp/fights-${g// /-}.txt" \
      | { [ -n "$ALL" ] && cat || /usr/bin/grep -E '^--|^won|^lost|^  [a-z_]+_[ABCD] |slain|called|act\]'; } | cut -c1-${C:-260} | head -${N:-40}
  done
else sed -n 2,6p "$0"; exit 1; fi
