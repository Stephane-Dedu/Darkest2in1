#!/bin/bash
# run a scene in the stand-in: ./go.sh <scene> [args] ; each run has its own save folder and settings, so several can run at once
cd /home/user/sim; [ -n "$KEPT" ] && export RUN=kept/$KEPT/run SIMLIB=/home/user/sim/kept/$KEPT/lib/   # a build that keep.sh put aside
export MALLOC_MMAP_THRESHOLD_=1000000 MALLOC_ARENA_MAX=4   # pictures that are let go of give their memory back at once
export SAVE=$(mktemp -d /tmp/simsave.XXXXXX); mkdir -p $SAVE/DarkestDungeon3
export ROOT=$SAVE/root; cp -r root $ROOT; cp cfg/piral.darkestdungeon3.cfg $ROOT/BepInEx/config/
[ -n "$PACKS" ] && sed -i "s#^PaintedSceneryFolder = .*#PaintedSceneryFolder = $PACKS#" $ROOT/BepInEx/config/piral.darkestdungeon3.cfg   # other painted packs for a try
[ -n "$FROM" ] && cp -r "$FROM"/. $SAVE/DarkestDungeon3/   # the estates another run left (SAVEAS); resume opens them
[ -n "$FIGS" ] && sed -i "s#^HeroModelFolder = .*#HeroModelFolder = $FIGS#" $ROOT/BepInEx/config/piral.darkestdungeon3.cfg   # other private figures for a try
timeout ${T:-170} dotnet ${RUN:-run/bin/Release/net8.0}/run.dll "$@" 2>&1 | stdbuf -oL cut -c1-${W:-420}
[ -n "$SAVEAS" ] && mkdir -p "$SAVEAS" && cp -r $SAVE/DarkestDungeon3/. "$SAVEAS"/   # the estates it leaves
rm -rf "$SAVE"
