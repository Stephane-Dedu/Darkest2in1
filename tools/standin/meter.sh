#!/bin/bash
# meter.sh <name> <orders…>: a run in which every method of the mod is measured (memory asked for, time), log in /tmp/tour-<name>.txt.
# In the orders, "meter" starts the count and "meter=<what>[,<lines>]" tells what was used since. NEW=1 after a build puts the meters in again. KEPT=<name>: of a kept build.
cd /home/user/sim; n=$1; shift; B=${KEPT:+kept/$KEPT/}; L=${KEPT:+kept/$KEPT/lib}; L=${L:-lib}; X=${KEPT:+kept/$KEPT/run}; X=${X:-run/bin/Release/net8.0}; M=meter/${KEPT:-now}
if [ -n "$NEW" ] || [ ! -d $M ]; then
  rm -rf $M; mkdir -p $M; cp -rP $L $M/lib; cp -r $X $M/run
  dotnet patch/bin/Release/net8.0/patch.dll meter $M/lib $M/names.txt $L/DarkestDungeon3.dll $L/DarkestDungeon3.Core.dll
  ENGINE=1 dotnet patch/bin/Release/net8.0/patch.dll meter $M/run $M/names.txt $X/SimNative.dll $X/SimGame.dll
fi
export KEPT= RUN=$M/run SIMLIB=/home/user/sim/$M/lib/ METER=/home/user/sim/$M/names.txt DRAFT=${DRAFT:-.15} LEAN=${LEAN:-1}
T=${T:-400} ./go.sh play "$@" > /tmp/tour-$n.txt 2>&1; tail -1 /tmp/tour-$n.txt | cut -c1-200
