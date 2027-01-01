#!/bin/bash
# same.sh <name> <build> <build> <orders…>: one steady run (native/Steady.cs) in each of two builds, one after the other, and what differs between them:
# pictures dot by dot, saved estates, sounds, the log. A build is "now" or a name given to keep.sh. What a run leaves is in /tmp/same/<name>/<build>.
# The same build twice tells whether the orders are steady at all.
cd /home/user/sim; n=$1 a=$2 b=$3; shift 3; W=/tmp/same/$n; export STEADY=1 DRAFT=${DRAFT:-.25} LEAN=${LEAN:-1} W=900
go(){ local out=/tmp/same/$n/$1; rm -rf $out; mkdir -p $out/pictures; KEPT=${2/#now/} LOOK=$out/pictures FMODLOG=$out/sounds.txt SAVEAS=$out/saves T=${T:-900} ./go.sh play "${@:3}" > $out/log.txt 2>&1; tail -1 $out/log.txt | cut -c1-160; }
[ "$a" = "$b" ] && B=$b-again || B=$b
[ -n "$ONLY" ] || go "$a" "$a" "$@"; go "$B" "$b" "$@"
python3 compare.py /tmp/same/$n/$a /tmp/same/$n/$B
