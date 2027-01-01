#!/bin/bash
# rebuild the stand-ins, join them to the engine's own DLLs and to the mod
export UseSharedCompilation=false
set -e
cd /home/user/sim; R=/home/user/refs; P=${P:-/home/user/darkest2in1/src/DarkestDungeon3/bin/Release/net472}
[ -n "$FULL" ] && dotnet patch/bin/Release/net8.0/patch.dll open open $P/DarkestDungeon3.dll $P/DarkestDungeon3.Core.dll
E=$(cd run && dotnet build -c Release -v q 2>&1 | /usr/bin/grep -E "error [A-Z]+[0-9]+" | sort -u | sed 's/\[\/home.*//' | cut -c1-300 | head -40 || true); [ -z "$E" ] || { echo "$E"; exit 1; }   # no old program with a new mod
dotnet patch/bin/Release/net8.0/patch.dll wire native/bin/Release/net8.0/SimNative.dll,game/bin/Release/net8.0/SimGame.dll lib $R/managed $R/bepinex extra $P/DarkestDungeon3.dll $P/DarkestDungeon3.Core.dll > /tmp/wire.txt; head -1 /tmp/wire.txt; /usr/bin/grep -v -E "Rot\(|::Copy\(|::Fill\(|::S\(|::Make\(|::Find\(SGo|::Put\(|::Style\(|::Pad\(|::Info\(|::Of\(|::End\(" /tmp/wire.txt | /usr/bin/grep "no match" || true
