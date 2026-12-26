#!/bin/bash
# prof.sh <name> <orders…>: a traced run (allocations and processor samples), trace in /tmp/<name>.nettrace
cd /home/user/sim; n=$1; shift; export DRAFT=${DRAFT:-.15} DOTNET_TieredPGO=0
export SAVE=$(mktemp -d /tmp/simsave.XXXXXX); mkdir -p $SAVE/DarkestDungeon3; export ROOT=$SAVE/root; cp -r root $ROOT; cp cfg/piral.darkestdungeon3.cfg $ROOT/BepInEx/config/
timeout ${T:-110} tools/dotnet-trace collect --show-child-io --providers "Microsoft-Windows-DotNETRuntime:0x8019:5,Microsoft-DotNETCore-SampleProfiler:0:4" -o /tmp/$n.nettrace -- dotnet run/bin/Release/net8.0/run.dll play "$@" > /tmp/tour-$n.txt 2>&1
rm -rf "$SAVE"; ls -la /tmp/$n.nettrace | cut -c20-; grep -aE "done|film|failure" /tmp/tour-$n.txt | tail -5 | cut -c1-200
