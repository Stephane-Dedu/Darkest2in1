#!/bin/bash
# puts the mod's patches on the real game libraries under Mono: which ones don't fit?  patches.sh [only this type]
cd /home/user/patchcheck/all && cp /home/user/darkest2in1/src/DarkestDungeon3/bin/Release/net472/DarkestDungeon3*.dll . && cp ../bin/Release/net472/patchcheck.exe .
timeout 110 mono patchcheck.exe /home/user/patchcheck/all/DarkestDungeon3.dll "$@" 2>&1 | /usr/bin/grep -vE "out of sync|If you see other|^When you|another|^you probably|^Do not report|^and you need|^the other|^\s*$|cant resolve internal call|broken mono|^Your mono|related" | cut -c1-230 | sort | uniq -c | sort -rn | head -40
