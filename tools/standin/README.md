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
`offline/` does it (Ubuntu 24.04, about 25 minutes, most of it the copying). It also works where api.nuget.org cannot be reached: the libraries
are then built from their official sources and the suites run with a small runner of our own.
1. In the shell on the owner's PC run the steps `a` to `h` of `offline/pack_from_pc.sh`, one at a time, and stage the parts of each step
   here; `empty` clears them again. Stage the painted packs as they are (`*.000` …, `letters.bundle`, the loose folders).
2. `offline/setup.sh` puts everything in its place, builds it and checks it: Core 1,828 of 1,828, Ui 269 of 270 (one test needs Windows),
   107 patches that fit and 14 that Mono cannot check, and a picture of the Hamlet. Its steps can be run one by one.
3. The stand-in is built in `/home/user/sim` (the paths in the code are fixed). `offline/sync.sh in` copies changed sources there,
   `out` brings them back. DD2's shaders are translated when a page first asks for one (`art/native.py`, kept in `art/glsl`).

Compare a page with the owner's `scenery-check` pictures first. On 27 December 2026 the Hamlet, the gatehouse and the Sprawl's street came out like them.

`build.sh` builds the plugin and rejoins it; `wire.sh` alone is enough after a change in `run/`.

**Memory and speed.** The renderer works without a graphics card, so packed pictures are unpacked when they are loaded (`native/bc.c`); before
that a frame of the Hamlet took ten seconds, now under one. Unpacked they need four times the memory: `LEAN=1` (what `runs.sh` sets) leaves
out the finest size of pictures over 2048 a side, which keeps a place, a fight and the quest map within 6 GB. `LEAN=0` shows the paint as sharp
as the game does: for one place at a time on a machine with 8 GB.
To see whether the mod leaves something behind: the same thing many times (`peace film=1 live quit wait=.3 quit wait=.3 …`) with `memory=3 census=6` after
the third and after the last. The process itself may grow without that: Linux keeps what it was given back, unless told otherwise as in `go.sh`.
A run that draws nothing waits ten seconds of the game's time for each first sight of the road, because nobody has seen the party; `live` before the order avoids that.

## Running it
`. runs.sh` then `run <name> <orders…>`; the log goes to `/tmp/tour-<name>.txt`, pictures to `/home/user/look/sim/`.
Three runs at once fit four cores and 16 GB, one two cores and 8 GB. `DRAFT=.6` draws at 60 %. The settings in `cfg/` must say
what the owner's game says (`SceneryDetail = 2`): a lower one once hid a fight shrunk into the corner. `NOCOPY=1` makes
copies between pictures fail, `PACKS=folder` takes the painted packs from another folder. Orders, in the order given:

- set up: `zone=dd2_city[,length number[,seed]]`, `quest=type,goal`, `boss=<key>[,tier]` (the quest that leads to this boss of the region; `stand=boss` then puts the party before it), `plot=<id>` (one of DD1's story quests, `plot_darkest_dungeon_2`; the four are seasoned then), `party=` (rank 1 first), `light=`, `home[=town]`,
  `rich[=weeks[,experience of every region]]`, `event=<town event>` (`happens=` also does what the event does when the week begins: a quest, a recruit, a theft), `chronicle=<an estate's file>` (that estate's week and activity log), `vilhelm`, `go`
  (or `away`: the same without waiting for the road, to film the way there; or `opening[=picture]`: a new estate's Old Road, through its own pages; `opening=away` does not wait either)
- once it stands: `calm` (the Hamlet has no event), `peace`, `clear`, `done` (the quest's goal is met),
  `put=Content[,id[,scouted]]`, `furnish=[#hall,]crate,-,b:rubble,t:spikes*,room:id` (what stands on a hall's squares: `b:`
  blocks the way, `t:` a seen trap, `*` after use, `room:` the curio of the room at its end)
- move: `stand=<roomId>`, `rooms`, `cast`, `room=n`, `door=n`, `travel=n`, `to=n`, `tile=corridor,tile`, `hall=corridor,tile[,back]`, `hold=-1|0|1`, `leave`
- time and pictures: `wait=sec` (no cameras), `film=sec` (cameras run), `still` (cameras keep their last picture), `shot=name`,
  `flat=name`, `strip=name,count,gap[,cols]`, `ui=name,count,frames[,cols]`, `nofilm`
- portraits: `portrait=name,class,x,y,size[,turn[,pixels[,bone+bone…]]]` (a hero's model against nothing), `portraits=class` (the six the mod shows),
  `standing=name,class[,turn[,tilt[,pixels for a unit]]]` (a hero of the party from head to foot and nobody else: `tools/artkit/standing.py` makes the hero page's picture of it)
- creatures: `gallery=name,seconds,id[@turn][,id…]` (DD2's enemies side by side as they stand in a fight, 2.45 units each)
- Vilhelm's skills: `act=skill,seconds[,total[,x of each foe]]` poses him in the fight (`+seconds` lets it run); `ROOT=1` tells where his palm and fingers point
- skills: `describe=vilhelm` or `describe=<skill id>` (DD2's own classes read the rules and write what a skill does), `act=<skill>,<seconds>[,<total>[,x of each foe]]` in a fight (Sir Vilhelm at a moment of a skill; negative: before the blow, `+0`: runs on)
- a boss in his turn: `asold` before `fight` (DD1's own drawing or figure stands there, as when an altar calls), `foewinds=index,DD1's skill` (he winds up), `foelets=index` (DD2's camera leaves him)
- an altar of the past: `boss=necromancer zone=dd2_city go stand=boss camefrom foes=necromancer_A wait=9 use=hand film=6` (touched, opened, fought; `camefrom`: the
  party has a hall to run into), `flee`, `quit[=where]` (to the menu and back at once), `lut=name` (what DD2's colour table makes of every colour, for `tools/artkit/grade.py`).
  What waits for a camera's picture, as the altar does, needs `film` or `live`: with `wait` no camera runs
- quirks: `quirk=<place>,<quirk>[,<quirk>…]` gives them to a hero of the party, or in town to that place of the roster (`quirk=3,kleptomaniac`); `weak`: whoever a curio draws gives in every time; `why` says what would keep the
  camera from going to a hero at work
- a hero at work: `live[=0]` (the cameras run during clicks and steps, as in the game), `bag=holy_water:2,torch,trinket:dd3_dd1_speed_stone` (what the party carries besides),
  `hands=hand|<item>|clear|shovel|disarm` (the page's own way of doing it, with the close-up), `gesture=<animator state>` (everybody on the road)
- places: `look=<part of a room's or hall's file name>[,*]` (the party stands there now, `*` turned round), `nogate`, `raw=name` (the place's own picture,
  without party and pages), `loading[=0]` (the loading page over everything)
- the Shrieker: `nest=rare:6,very_rare:3` (so many trinkets of these rarities lie in its nest, and a new board is out), `letter=<part of a quest's plot id,
  type or region>` (the quest map with that letter open), `quest=perch,x` before `go` (the party sets out for its perch)
- packs: `readall=<file with lines pack/name.gltf>` (the mod's loader reads each place), `lightall` (reads and lights every object); both print times
- trinkets for the estate's store: `store=dd3_dd1_sb_5,dd3_dd1_flag_1` (DD1's with `dd3_dd1_` before their name, DD2's by their own ids)
- the Hamlet's pages: `page=<building>|hero[,<class or place in the roster>[,<skill>:<level>…]]` opens one with that hero on it, trained so far (`page=guild,vestal`)
- on the road: `sheet=<place in the party>` opens that hero's page. `SLOWUI=<ms>` before a run tells of every pass of a page that takes longer, `SLOWRUN=<ms>` of every call the game would make (`Driver.Update`, a coroutine's step) that does
- the stagecoach: `coach=<class>,…` before `page=stage_coach` (first a newcomer, then recruits of level 1, 2, 3 …, with the steel, skills and quirks the coach's upgrade gives them)
- pages: `click=x,y[,right][,shift][,ctrl]`, `hover=`, `wheel=x,y,notches`, `drag=x1,y1,x2,y2[,hold]`, `key=Escape`, `rich[=weeks]`, `gold=n`, `valley=name[,region or -[,ex,ey,ez,lx,ly,lz[,field of view]]]` (the quest map's valley alone, from any eye), `paths` (height of every path's text), `loot=n`, `results=complete|retreat|defeat`, `camp`, `meal=0-3`, `break`
  `press=w` presses a key as a player does: the input system has it for a picture (walking and DD1's W), and the pages hear of it in the same picture (`key=` is for the pages alone). DD1's help cards stay away unless `HELP=1` stands before the run.
- stress: `trait=index,id[,stress]`, `resolve=index,trait` (that hero's resolve is tested; take a `shot` at once, it starts the moment's clock)
- fights: `fight[=seconds]`, `fightend`; `battles` before `go`: what the mod itself asks DD2 for is fought, by the enemies it asks for;
  `foedo=index,DD1's skill or its number[,hero]`, `foehurt=index`, `foedies=index`: DD2 tells of a foe's deed, a blow it takes, its end (what `DrawnFoes` shows); heroes: `yaw=a[,b,c,d]`, `heads=n,gap`, `props=n,gap`, `scale=f`
- blows (`Dd2/Blows.cs`): `blow=skill,who strikes,who is struck,hit|crit|kill|miss|block[+burn][+blight][,share[,the striker's clip[,the struck one's clip]]]` on DD2's own
  bodies (who = `hero:0`, `foe:0`; the 3D figures hear it too, and a monster may strike a hero with the name of one of DD1's skills: `blow=club_smack,foe:0,hero:1,hit,.3`); `states=who`, `clips=who[,word]`, `move=who,<state or file.fbx#clip>[,from]` find and hold their movements; `marks`, `skin=who`, `scars`, `wall` tell
  what the mod knows of marks, bodies and walls. `practice` before `fight`: figures of our own instead (`practice.py` in the art kit), `play=fighter|brute,<stance>`, `hit=skill,how,share`, `hit=burn|blight` (from somebody else)
  After a blow the body is let go of after 1.02 s, as DD2 does (`hit_recovery`). `stiff` right after `blow=` shows the older way in one piece, `supple` the present one, `whole` lets everybody stand at ease again,
  `sizes` tells how much room every fighter takes (by the points of its skin, by Unity's boxes), `bones=who` lists a body's joints as `Stand` reads them, `joints=name,who,seconds,frames a second` writes their places into a table and draws nothing (38 bodies in ten minutes). Bodies with packed bones are opened as in the game (`PackedBones`)
- DD2's close-ups (`run/CloseUp.cs`): after `closeups=on` every `blow=`, `foedo=` and `foedies=` is filmed as the game does it, with DD2's own cameras, moves and light, its foreground camera and the second after which the dead are off the field;
  `closeups=off`: from the row's camera, as without the order. `zoom=basic|crit|death|dodge|aoe|buff,who,whom[+whom]` holds one still. `curtain=name` saves the page that stands behind a fight, `above=name` the picture of the place above it.
  **`bossfilm.sh <out folder> <zone> <foes> <index of the boss> [his skills,comma separated]`** films a boss in them: struck, struck hard, each strike of his own, a miss, his death, all on one sheet (a minute or two; two at once are as much as 16 GB hold)
- a window of another size: `WINDOW=1600x900` before a run (1920x1080 otherwise). `DRAFT` is how fine the places are drawn in it
- `seed=n` sets the dice anew (they fall the same way in every run)
- films: `cue=seconds:order` (what the next reel does at that time), `frames=name,count,frames a second[,columns[,left,top,right,bottom]]` (one sheet), `reel=name,seconds,frames a second[,every[,left,top,right,bottom[,w,h]]]` (an mp4)
- sound: `narrator`, `tell=occasion,tag`, `sound`, `say`; `FMODLOG=file` writes every sound and `mix.py` mixes the run

- a pretend player: `bot=weeks[,seed[,harm[,quit one in[,boss]]]]` plays whole weeks through the driver and pages (Hamlet,
  embarking, halls, curios, traps, fights, camps, results) and prints where it stops; with the fourth number it also leaves for
  the menu anywhere and compares the party after resuming. `monkey=n[,seed]` clicks, drags and presses keys anywhere on the
  pages (needs `home=town film=.1` first). `bot.sh <name> <orders…>` runs them without the noise. `STRAIGHT=1`
  sends it straight to the goal, `TRACE=1` prints its way. Ten seconds a week; no more
  than two at once (memory). Its estates are never the same twice: keep the log of a run that stopped.

- does every button get its click? `reach[=name]` (`run/Reach.cs`) tries five points of every button of the page that is open and says who else would take the press
  (`TELL=1`: lists them all). Slow with `live`; the quest map wants `live film=1.2 live=0` first.
- playing by hand, the short way: `hand.sh start <orders…>`, `hand.sh do <orders…>`, `hand.sh end`; `FROM=<folder with saved estates>` before the start takes up an earlier run
  (then `resume`), `sheet.py` puts its pictures side by side. In a hall one walks with `hold=1 … hold=0`, as with the mouse held down; `drag=` with a fifth number keeps the button down until the next `click=`.
- playing by hand: `listen=<file>` takes the next orders from that file, line by line as somebody writes them, until `end`: look at a picture,
  then decide, as a player does. `auto=fight|curio|trap|spoils|hunger|camp|room|complete|end` lets the pretend player lead on until then, `resume` opens the estate that
  lies in the save folder (`home` starts a new one), `harm=<x>` says how hard the pretended fights are. 3D things need `live` before a click and `live=0` after it.
- a sensible pretend player: `THRIFT=1` before `bot=` makes it choose rested heroes, fitting quests, provisions, houses, smith, Guild and trinkets; `LEDGER=1` prints one line
  a mission for a spreadsheet: week, region, type, length, difficulty, story, result, rooms, hall squares, battles there and fought, seconds walked, gold found, in gems and as reward,
  heirlooms found and as reward, trinkets, stress, deaths, gold before spending, spent, on what, gold after, trinkets stored, roster, mean and highest resolve, regions' experience, torches used and left, mean and lowest light, squares stepped on

`memory[=lines]` prints what the pictures would take on the graphics card, the largest first. `spot[=name]` names the pictures a page had to wait for since the last call, because nobody had read them ahead (`ScreenPictures`). `speed` prints the mod's speed report. `PROF=1` prints one line for each camera that drew, `MARK=1` the time of each order. After `stand=` or `tile=` let 1.2 s of film pass before a `shot=`.

## Whole fights by DD2's own rules
The pretend fight of the pages (`fight`) knows no rules. The bench (`run/Bench.cs`, `run/Captain.cs`) does: DD2's battle, libraries
and effects run as they are, with the mod's Harmony patches on them; DD1's monsters choose with their own minds, `Captain` plays
the heroes. After every build of the mod `./bench.sh` joins its libraries into `bench/`. With `fetchharmony/` built once (it needs
nuget.org) a HarmonyX for .NET 8 puts the patches on. Without it the mod's own does (`switches/`): `bench.sh` first runs the mod to
hear which methods it patches, then gives each of them a switch at its start. The first lines of a run say how many patch classes
hold: here all of them do, also those `patches.sh` cannot try.

- `./fights.sh cost <count> <seed> [regions] [levels]`: life, stress, rounds and deaths a fight costs (`NATIVES=1`: DD2's own groups).
  48 fights of one region and level take 90 s; three run at once.
- `./fights.sh tell <level> <seed> "<monsters>" ...`: these groups turn by turn (`tell 1 3 "maggot_A maggot_A cultist_witch_A"`).
- `SIMLIB=/home/user/sim/bench/ ./go.sh play bench=teach[,monster...]`: every DD1 monster is taught to DD2, with DD2's own complaints;
  `CAMPED=dd3_embers,sb_camping_prevent_mark:1` before a fight: what camping skills leave on a hero (DD1's buffs, with their strength), on all four; with `TELL=1` a round's line names what burns and bleeds beside the tokens.
  `bench=traits[,n]`: fights of heroes with each affliction and virtue; `bench=kits[,class…]`: a player clicks through every hero's skills; `bench=levels[,class…]`: every skill at each of the Guild's levels, and whether
  the town, the fight and DD2's own sums say the same; `bench=comfort`: what DD1's trinkets for stress healing make of ten points. `bench=dress`: life and speed of a hurt hero who changes trinkets on the road. `DRESS=<trinket>,<trinket>;<the next pair>` and `STRESS=<DD1's points>` before it: with these. `SKILLS=<1 to 5>` before `fights.sh` sends heroes with trained skills. `SKILLS=new`: with what they know when they are hired. `PARTY=abomination,crusader,duelist,vestal`: these four, from the front. `ONLY=pd_blinding_gas`: whoever knows this skill uses nothing else.
- `SIMLIB=/home/user/sim/bench/ ./go.sh play bench=mission,<region>,<level>,<fights>,<parties>,<seed>[,<camps>]`: whole missions. The same four heroes go from fight to fight with the
  life and stress they have left, a third of the fights against DD2's own groups; food, hunger, a camp's rest and three stress a fight in between. The last line says how many parties
  came back and how much life and stress they brought to each fight. `SKILLS=2 WEAR=dd3_dd1_snake_oil,dd3_dd1_warriors_bracer` before it: heroes a player would send at level 3 (4 and better trinkets
  at 5). `HEAL=.08`: so much life back after every fight won. Twelve parties of six fights take a minute; two run at once on 8 GB.
  `./missions.sh <name> <level> <skills> "<seeds>"` does it for all four regions (14 fights, 2 camps, 48 parties a seed, a minute each) and says how many of a hundred parties came back whole.
- In the pages' own fight `foes=<id>,<id>,...` (before `fight`) sets the enemies: DD1 monsters (`skeleton_common_A`) or DD2 classes, on
  their bodies and in their places. The first fight of a run is photographed before its bodies are there: end it and start another
  (`fight film=1.5 fightend film=.6 fight film=3 shot=name`).

## A change that must not change anything
`STEADY=1` before a run (`native/Steady.cs`) makes the same orders give the same run: the clock, the dice, new names and the order in which
background work is done do not depend on the machine any more. Two runs of one build then agree in every dot, every saved estate, every sound
and the log.
- `keep.sh <name> <folder with a built plugin>` joins that build to the stand-in and keeps it; `KEPT=<name>` before `go.sh`, `bot.sh` or `meter.sh` runs it.
- `same.sh <name> <build> <build> <orders…>` runs the orders in both (`now` is the present one) and says what differs.
- `rounds.sh keep <build>` records 33 tours through the whole mod (town, houses, sheets, quest map, roads, camps, curios, every kind of monster,
  bosses, an altar, results, the pretend player) in about an hour and a half; `rounds.sh check <build> now [tour…]` runs them again in the present
  build. Keep a build before a refactoring, check after every step. What is meant to look different is looked at, not waved through.
- `KNOWN="<pattern>"` leaves out the log's lines that were changed on purpose. Which take of a step or a blow sounds is chance in the mod, so
  only the kind of sound is compared. A fight takes up to 4.5 GB: `WIDE=3` for the town, 2 for fights on 16 GB. `estate_2.json.bak` can hold
  an earlier save in one of two runs: `SaveWriter` leaves out what a newer save has overtaken.
- `SHOTS=<n>` lets `monkey` take a picture at every n-th click. `LOOK=<folder>`, `SAVEAS=<folder>`: where pictures and the saved estate go.

## What a frame costs
`meter.sh <name> <orders…>` measures every method of the mod (7,000 of them): `meter` starts the count, `meter=<what>[,<lines>]` tells how much
memory each asked for and how long it took a frame since then, the engine's share apart, and then the six frames that kept the mod busy
longest, with what took them. `NEW=1` after a build. Counting costs time itself: what is called thousands of times looks far worse than
it is (time such a method alone, under Mono). `census[=<lines>]` lists what the mod holds in memory, by the static field it hangs on.

`prof.sh <name> <orders…>` records a run with `dotnet-trace` (its release for Linux goes in `tools/`), then
`dotnet prof/bin/Release/net8.0/prof.dll /tmp/<name>.nettrace alloc|cpu <from s> <to s> <frames>` lists what the mod's own
code used in each frame, by entry point, method and type. The engine's share is the stand-in's own and means nothing.

## Other tools here
- `patchcheck/`, `stubber/`, `patches.sh`: puts the mod's Harmony patches on the real libraries under Mono and lists the
  ones that do not fit (13 fail there only at the native step).
- `dec/`, `il/`, `sig/`, `uses/`: read a type, a method's IL, signatures and uses of a member in a library.
- `find/`: DD1 and DD2 texts, FMOD bank names and marks, recordings and their loudness. `look/`: a scene's lights, objects
  and UI rectangles from a bundle; `sheet.py` puts pictures side by side.
