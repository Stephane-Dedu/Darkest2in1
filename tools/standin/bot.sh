#!/bin/bash
# bot.sh <name> <orders…>: a pretend player's run, without the noise
export NAME=$1; . /home/user/sim/runs.sh; export DRAFT=${DRAFT:-.2}; n=$1; shift; (T=${T:-170} run $n "$@") 2>&1 | tail -1 | cut -c1-200
/usr/bin/grep -a -v "\[Info\]\|no stand-in\|scenery\] dd2\|archive\|bundle needed\|catalogue read\|plugin is awake\|quests: dd2" /tmp/tour-$n.txt | tail -${L:-40} | cut -c1-${C:-420}
