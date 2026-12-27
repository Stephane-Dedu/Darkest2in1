#!/bin/bash
# run a scene in the stand-in: ./go.sh <scene> [args] ; each run has its own save folder and settings, so several can run at once
cd /home/user/sim; export SAVE=$(mktemp -d /tmp/simsave.XXXXXX); mkdir -p $SAVE/DarkestDungeon3
export ROOT=$SAVE/root; cp -r root $ROOT; cp cfg/piral.darkestdungeon3.cfg $ROOT/BepInEx/config/
[ -n "$PACKS" ] && sed -i "s#^PaintedSceneryFolder = .*#PaintedSceneryFolder = $PACKS#" $ROOT/BepInEx/config/piral.darkestdungeon3.cfg   # other painted packs for a try
timeout ${T:-170} dotnet run/bin/Release/net8.0/run.dll "$@" 2>&1 | cut -c1-${W:-420}
rm -rf "$SAVE"
