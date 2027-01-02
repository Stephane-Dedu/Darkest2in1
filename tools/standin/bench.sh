#!/bin/bash
# Join the libraries for whole fights by DD2's own rules (run/Bench.cs): the game's actors and the patching library stay what
# they are, and the patches are really put on. Then: SIMLIB=/home/user/sim/bench/ ./go.sh play bench=dd2_city,1,5
# With fetchharmony built (it needs nuget.org) a HarmonyX for .NET 8 does that. Without it the mod's own does, through a switch
# at the start of every method it patches (switches/Switches.cs): the first run writes down which those are.
set -e; mkdir -p /home/user/sim/bench; ln -sfn "$(readlink -f /home/user/sim/lib/data)" /home/user/sim/bench/data
cd /home/user/sim; R=/home/user/refs; P=${P:-/home/user/darkest2in1/src/DarkestDungeon3/bin/Release/net472}; H=fetchharmony/bin/Release/net8.0
export KEEP=Assets_Code_Actor_ActorInstance,Assets_Code_Combat_CombatBhv,DarkestDungeon3_Dd2_Dd2Api::Actor,DarkestDungeon3_Dd2_Dd2Heroes::Dress,DarkestDungeon3_Dd2_SoulsHeroClasses,DarkestDungeon3_Dd2_HeroSkills,DarkestDungeon3_Dd2_Dd1FoeClasses,DarkestDungeon3_Dd2_Dd1Stress,HarmonyLib_Harmony,HarmonyLib_PatchClassProcessor
join(){ dotnet patch/bin/Release/net8.0/patch.dll wire native/bin/Release/net8.0/SimNative.dll,game/bin/Release/net8.0/SimGame.dll bench $R/managed "$@" extra $P/DarkestDungeon3.dll $P/DarkestDungeon3.Core.dll > /tmp/wire-bench.txt; head -1 /tmp/wire-bench.txt; }
if [ -f $H/0Harmony.dll ]; then
  export KEEP=$KEEP,HarmonyLib_AccessTools   # the mod's own looks for something at its start that .NET 8 has no more
  mkdir -p harmony; cp $H/0Harmony.dll $H/MonoMod*.dll $H/Mono.Cecil*.dll harmony/
  # BepInEx asks the older MonoMod.Utils which system it is on; it gets that one under another name.
  dotnet patch/bin/Release/net8.0/patch.dll rename MonoMod.Utils MonoMod.Utils.Before harmony $R/bepinex/BepInEx.dll $R/bepinex/MonoMod.Utils.dll
  join harmony/BepInEx.dll harmony/MonoMod.Utils.Before.dll; rm -f bench/SimSwitches.dll
  cp $H/0Harmony.dll $H/MonoMod*.dll $H/Mono.Cecil*.dll bench/   # these run as they are
else
  join $R/bepinex; cp switches/bin/Release/net8.0/SimSwitches.dll bench/; : > /tmp/switches.txt
  SIMLIB=/home/user/sim/bench/ SWITCHLIST=/tmp/switches.txt T=${T:-170} ./go.sh play bench=nothing > /tmp/switchlist.txt 2>&1 || true
  dotnet patch/bin/Release/net8.0/patch.dll switch /tmp/switches.txt bench
fi
