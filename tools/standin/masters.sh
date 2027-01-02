#!/bin/bash
# What a boss or visitor of DD2's costs a party, in whole fights. Join the bench's libraries first with bench.sh.
#   masters.sh <fights> <seed> <level 1|3|5> <battle>[=<health>,<damage>][@<whom first,whom then>] …
# Without numbers a battle is as strong as data/zones.json makes it for a party of the quest's resolve (RESOLVE=6).
# SKILLS and WEAR as in Bench.cs. Two at a time; each run stays in /tmp/master-<n>.txt.
cd /home/user/sim; export SIMLIB=/home/user/sim/bench/ W=900 NATIVES=1 DOTNET_JITMinOpts=0 T=${T:-110}
count=$1; seed=$2; level=$3; shift 3
export SKILLS=${SKILLS:-$level}; resolve=${RESOLVE:-$([ $level = 5 ] && echo 6 || echo $level)}
n=0
for b in "$@"; do
  n=$((n+1)); first=; [[ $b = *@* ]] && first=${b#*@}; b=${b%@*}; strength=own,$resolve; [[ $b = *=* ]] && strength=${b#*=}
  echo "$n ${b%=*} $strength ${first:--}"
done | xargs -P ${AT:-2} -L 1 bash -c 'NATIVE=$1 STRENGTH=$2; export NATIVE STRENGTH; [ "$3" = - ] || export FIRST=$3; ./go.sh play bench=dd2_city,'$level,$count,$seed' > /tmp/master-$0.txt 2>&1'
n=0
for b in "$@"; do
  n=$((n+1)); f=/tmp/master-$n.txt
  echo "${b%@*}: $(/usr/bin/grep -E '^bench: [0-9]+ fights' $f | cut -c8-)"
  sed '1,/patches at/d' $f | /usr/bin/grep -E '^bench: (broken|no end|the fight)|could not decide|VALIDATION.*dd3|Exception' | /usr/bin/grep -v 'Runner coroutine' | sort | uniq -c | sort -rn | cut -c1-220 | head -4
done
