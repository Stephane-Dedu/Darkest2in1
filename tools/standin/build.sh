#!/bin/bash
# builds the plugin and wires it into the stand-in
export UseSharedCompilation=false   # no compiler stays in memory
cd /home/user/darkest2in1 && dotnet build src/DarkestDungeon3 -c Release -v q -p:Deploy=false -p:GameManaged=/home/user/refs/managed 2>&1 | /usr/bin/grep -E "error|Warn|Elapsed" | sort -u | head -${1:-8} | cut -c1-260
cd /home/user/sim && FULL=1 ./wire.sh 2>&1 | tail -2 | cut -c1-200
