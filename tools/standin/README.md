# The stand-in: the mod's own pages without the game

The owner's rule of 2026-12-26 is that the game is not launched. The stand-in runs the mod's real DLL on a Linux machine
without a graphics card, with the player's own data files, and writes pictures of what it draws. It holds no game file and
no decompiled code: Unity's and DD2's libraries, bundles and shaders come from the owner's PC and stay on the machine.

It shows layout, colours, movement and timing closely enough to find most faults (compare a page with the owner's
`scenery-check` pictures first). It does not prove anything about the running game: mark such work `[?]`.

## How it works
- `patch/` rewrites the real libraries (Unity, IronCrown, URP, the plugin) with Mono.Cecil: every native call goes to a
  method in `native/` (engine) or `game/` (DD2). A method is replaced by a public static method in a static class in
  namespace `N`, named after the full type with `_` for `.`; an instance method takes the instance first.
- `native/` is a small engine: objects, transforms, cameras, meshes, textures, IMGUI, skinning, drawn with Mesa's OSMesa.
  `game/` holds DD2's side: bundles, animation clips, actors, a pretend fight (`Fight.cs`), the narrator.
  DD2's own shaders are translated to GLSL by `art/native.py` into `art/glsl/` (never commit those).
- `run/` starts the mod and plays orders (`Play.cs`). Harmony patches are not applied and DD2's renderer features do not
  run; the colour pass (LUT) is drawn for the renderers that have it.

## Setting it up on a new machine
1. Copy this folder to `/home/user/sim` (the paths in the code are fixed), the mod's repository to `/home/user/darkest2in1`.
2. From the PC (read only): `BepInEx/core` and `Darkest Dungeon II_Data/Managed` libraries to `/home/user/refs/bepinex`,
   `/home/user/refs/managed` and `extra/`; the bundles named in `game/Depot.cs` to `art/bundles/` (12 heroes,
   characters_shared, fonts, shaders, monoscripts, biome_camp/common/basegame_data, node/sprite/item assets, ui assets,
   `globalgamemanagers.assets`, `resources.assets`); DD2's `StreamingAssets` (Excel, Localization, Audio) to
   `/home/user/dd2/Darkest Dungeon II_Data/`; DD1's data to `/home/user/dd1`; the painted packs to `/home/user/art/packs`
   and the private art folders to `/home/user/art/pc`.
3. `dotnet build` each folder with a project, `python3 -m venv venv` with UnityPy 1.25, numpy, Pillow, fsb5.
4. `art/native.py` for each shader the pages use (hero, unlit, particles, LUT), then `FULL=1 ./wire.sh`.

`build.sh` builds the plugin and rejoins it; `wire.sh` alone is enough after a change in `run/`.

## Running it
`. runs.sh` then `run <name> <orders…>`; the log goes to `/tmp/tour-<name>.txt`, pictures to `/home/user/look/sim/`.
Three runs at once fit four cores. `DRAFT=.6` draws at 60 %. The settings in `cfg/` must say
what the owner's game says (`SceneryDetail = 2`): a lower one once hid a fight shrunk into the corner. `NOCOPY=1` makes
copies between pictures fail, `PACKS=folder` takes the painted packs from another folder. Orders, in the order given:

- set up: `zone=dd2_city[,length number[,seed]]`, `quest=type,goal`, `party=` (rank 1 first), `light=`, `home[=town]`,
  `rich[=weeks]`, `event=<town event>`, `vilhelm`, `go`
  (or `opening[=picture]`: a new estate's Old Road, through its own pages)
- once it stands: `calm` (the Hamlet has no event), `peace`, `clear`, `done` (the quest's goal is met),
  `put=Content[,id[,scouted]]`, `furnish=[#hall,]crate,-,b:rubble,t:spikes*,room:id` (what stands on a hall's squares: `b:`
  blocks the way, `t:` a seen trap, `*` after use, `room:` the curio of the room at its end)
- move: `stand=<roomId>`, `rooms`, `cast`, `room=n`, `door=n`, `travel=n`, `to=n`, `tile=corridor,tile`, `hall=corridor,tile[,back]`, `hold=-1|0|1`, `leave`
- time and pictures: `wait=sec` (no cameras), `film=sec` (cameras run), `still` (cameras keep their last picture), `shot=name`,
  `flat=name`, `strip=name,count,gap[,cols]`, `ui=name,count,frames[,cols]`, `nofilm`
- portraits: `portrait=name,class,x,y,size[,turn[,pixels[,bone+bone…]]]` (a hero's model against nothing), `portraits=class` (the six the mod shows)
- creatures: `gallery=name,seconds,id[@turn][,id…]` (DD2's enemies side by side as they stand in a fight, 2.45 units each)
- Vilhelm's skills: `act=skill,seconds[,total[,x of each foe]]` poses him in the fight (`+seconds` lets it run); `ROOT=1` tells where his palm and fingers point
- skills: `describe=vilhelm` or `describe=<skill id>` (DD2's own classes read the rules and write what a skill does), `act=<skill>,<seconds>[,<total>[,x of each foe]]` in a fight (Sir Vilhelm at a moment of a skill; negative: before the blow, `+0`: runs on)
- pages: `click=x,y`, `hover=`, `wheel=x,y,notches`, `drag=x1,y1,x2,y2[,hold]`, `key=Escape`, `rich[=weeks]`, `gold=n`, `valley=name[,region or -[,ex,ey,ez,lx,ly,lz[,field of view]]]` (the quest map's valley alone, from any eye), `paths` (height of every path's text), `loot=n`, `results=complete|retreat|defeat`, `camp`, `meal=0-3`, `break`
- stress: `trait=index,id[,stress]`, `resolve=index,trait` (that hero's resolve is tested; take a `shot` at once, it starts the moment's clock)
- fights: `fight[=seconds]`, `fightend`; heroes: `yaw=a[,b,c,d]`, `heads=n,gap`, `props=n,gap`, `scale=f`
- sound: `narrator`, `tell=occasion,tag`, `sound`, `say`; `FMODLOG=file` writes every sound and `mix.py` mixes the run

- a pretend player: `bot=weeks[,seed[,harm[,quit one in[,boss]]]]` plays whole weeks through the driver and pages (Hamlet,
  embarking, halls, curios, traps, fights, camps, results) and prints where it stops; with the fourth number it also leaves for
  the menu anywhere and compares the party after resuming. `monkey=n[,seed]` clicks, drags and presses keys anywhere on the
  pages (needs `home=town film=.1` first). `bot.sh <name> <orders…>` runs them without the noise. Ten seconds a week; no more
  than two at once (memory). Its estates are never the same twice: keep the log of a run that stopped.

`speed` prints the mod's speed report. `PROF=1` prints one line for each camera that drew, `MARK=1` the time of each order. After `stand=` or `tile=` let 1.2 s of film pass before a `shot=`.

## Whole fights by DD2's own rules
The pretend fight of the pages (`fight`) knows no rules. The bench (`run/Bench.cs`, `run/Captain.cs`) does: DD2's battle, libraries
and effects run as they are, with the mod's Harmony patches on them; DD1's monsters choose with their own minds, `Captain` plays
the heroes. Build `fetchharmony/` once, then after every build of the mod `./bench.sh` joins its libraries into `bench/`.

- `./fights.sh cost <count> <seed> [regions] [levels]`: life, stress, rounds and deaths a fight costs (`NATIVES=1`: DD2's own groups).
  48 fights of one region and level take 90 s; three run at once.
- `./fights.sh tell <level> <seed> "<monsters>" ...`: these groups turn by turn (`tell 1 3 "maggot_A maggot_A cultist_witch_A"`).
- `SIMLIB=/home/user/sim/bench/ ./go.sh play bench=teach[,monster...]`: every DD1 monster is taught to DD2, with DD2's own complaints;
  `bench=traits[,n]`: fights of heroes with each affliction and virtue.
- In the pages' own fight `foes=<id>,<id>,...` (before `fight`) sets the enemies: DD1 monsters (`skeleton_common_A`) or DD2 classes, on
  their bodies and in their places. The first fight of a run is photographed before its bodies are there: end it and start another.

## What a frame costs
`prof.sh <name> <orders…>` records a run with `dotnet-trace` (its release for Linux goes in `tools/`), then
`dotnet prof/bin/Release/net8.0/prof.dll /tmp/<name>.nettrace alloc|cpu <from s> <to s> <frames>` lists what the mod's own
code used in each frame, by entry point, method and type. The engine's share is the stand-in's own and means nothing.

## Other tools here
- `patchcheck/`, `stubber/`, `patches.sh`: puts the mod's Harmony patches on the real libraries under Mono and lists the
  ones that do not fit (13 fail there only at the native step).
- `dec/`, `il/`, `sig/`, `uses/`: read a type, a method's IL, signatures and uses of a member in a library.
- `find/`: DD1 and DD2 texts, FMOD bank names and marks, recordings and their loudness. `look/`: a scene's lights, objects
  and UI rectangles from a bundle; `sheet.py` puts pictures side by side.
