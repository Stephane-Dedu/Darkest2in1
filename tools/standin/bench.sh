#!/bin/bash
# Join the libraries for whole fights by DD2's own rules (run/Bench.cs): the game's actors and the patching library stay what
# they are, and the patches are put on by a HarmonyX that runs here. Then: SIMLIB=/home/user/sim/bench/ ./go.sh play bench=dd2_city,1,5
set -e; mkdir -p /home/user/sim/bench; ln -sfn "$(readlink -f /home/user/sim/lib/data)" /home/user/sim/bench/data
cd /home/user/sim; R=/home/user/refs; P=${P:-/home/user/darkest2in1/src/DarkestDungeon3/bin/Release/net472}; H=fetchharmony/bin/Release/net8.0
mkdir -p harmony; cp $H/0Harmony.dll $H/MonoMod*.dll $H/Mono.Cecil*.dll harmony/
# BepInEx asks the older MonoMod.Utils which system it is on; it gets that one under another name.
dotnet patch/bin/Release/net8.0/patch.dll rename MonoMod.Utils MonoMod.Utils.Before harmony $R/bepinex/BepInEx.dll $R/bepinex/MonoMod.Utils.dll
KEEP=Assets_Code_Actor_ActorInstance,Assets_Code_Combat_CombatBhv,DarkestDungeon3_Dd2_Dd2Api::Actor,DarkestDungeon3_Dd2_SoulsHeroClasses,DarkestDungeon3_Dd2_HeroSkills,HarmonyLib_AccessTools,HarmonyLib_Harmony,HarmonyLib_PatchClassProcessor \
  dotnet patch/bin/Release/net8.0/patch.dll wire native/bin/Release/net8.0/SimNative.dll,game/bin/Release/net8.0/SimGame.dll bench $R/managed harmony/BepInEx.dll harmony/MonoMod.Utils.Before.dll extra $P/DarkestDungeon3.dll $P/DarkestDungeon3.Core.dll > /tmp/wire-bench.txt; head -1 /tmp/wire-bench.txt
cp $H/0Harmony.dll $H/MonoMod*.dll $H/Mono.Cecil*.dll bench/   # these run as they are
