# Handoff, 2 January 2027, evening

Start here, then read `CLAUDE.md`. The journal is `MODLOG.md` (read its last eight entries, search the rest), the checklist is `PARITY.md`, the project's words are in `GLOSSARY.md`, decisions in `docs/adr`. Older handoffs are
in `tools/handoff_history.md`.

## Now
His orders, newest first:
- **2 Jan, 15:23: "can you install the game and tell me what u did so i can test?"** Done at 15:27: `1.0.0+a0a67b68`. At 15:36 he fought the Necromancer on estate 2 (no error, 9.5 ms a frame). What he thinks of it is not known yet. **When he tells, that comes first.**
- **2 Jan, 13:53: "to fix : animation when bosses die or hit are off, too big, camera movement weird etc".** Mended for every boss (MODLOG, "The bosses in DD2's close-ups").
- **2 Jan, 09:45, interrupting ten minutes of play on his PC: "can you play in your own cloud like the other agent?"** So play in the stand-in (`tools/standin/README.md`). Do not take over his screen again unless he asks for it.
- 1 Jan, 23:27: "you can keep working on the whole refactor, when done, you can do end to end tests and play the game to catch bad or lacking features bugs etc, and relaunch yourself on every limit reset". This is the standing order.
- 1 Jan, 14:39: "a refactor of the exisitng code / most important : keeping all features, and not creating any bugs or loss of data while doing it / the goal : optimize the code, performance, find if there is smarter architectural ways to work / also, once done, make a new build
  that only allows to play the hamlet version of the game". Done; MODLOG "Refactor", ADR 0005 and 0006.

**Branch `claude/refactor`** has all of it; `main` is older.
1. **Installed in his game: `1.0.0+a0a67b68`** (full edition). Way back beside the files: `<file>.548475b-rollback`.
2. **Not installed yet**, everything after it: large bodies of DD2's own seen whole in the close-up, F10 that lets everybody fall, whole heroes on the hero page, what DD1's expansions made for the Flagellant, the Runaway, the Duelist and the Shieldbreaker (pictures, words, camping skills, trinkets), the Abomination with his other shape from the start;
   Escape and the settings in the Hamlet, an arrival without a stop, loading pages that darken, pages that never wait for a picture, whole stacks thrown away with Shift; a fight's start without its long frames, test bosses read before they come, the mod's code compiled ahead. Newest build: the highest `build-<commit>` in the
   project's files, `mod-recovery/` (`full`, `hamlet-only`, the way back, `SHA256SUMS`). **It needs his yes, and the game closed.** With it go the hero pictures, `figures/standing` → `game\PrivateHeroModels\standing` (private, made by `tools/artkit/standing.py`).
3. The Hamlet-only edition: `dotnet build -p:HamletOnly=true`. "Only allows to play the hamlet version" was read as: DD2's own campaigns leave the main menu, everything else stays. He has not said whether he means that.

## What to look at in the real game
Seen there on 2 January: it starts without errors, 128 patches, Hamlet, hero sheet, trinkets, log, quest map, one boss fight. Not yet: the mended close-ups with his own eyes, camps, a whole expedition, the town's attack, the Mountain's bosses, the Hamlet-only main menu.
In the log: `[patch] .. not applied`, `[hitch]`, `[cameras]`, `[art] .. was read on the spot`, `[actors]`, exceptions of ours.

## The owner's words that rule now
Newest wins; those of December are in full in `tools/handoff_history.md` and PARITY.
- **31 Dec, 13:04: "you can implement the dd2 design for every boss btw, this is the new source of truth everywhere".** The DD2 painting (`tools/figure3d/finish.py`) is how every boss looks.
- 31 Dec, 18:29: "animation, they look to goofy when monsters take hits, there is a lot of work on fluidifcations, more use of the mesh etc"; "the curios, we could remodel 2D from 3D like the bosses, to get accurate from the dd1 version". Nothing that is struck or missed stands still or slides as one piece.
- 31 Dec, 14:52: "when touching the altar, can you make a transition, into the original boss room reworked in 3D ?" Each of DD1's eight old bosses has a room of his own. Otherwise **no new rooms for now** (30 Dec, 19:16: "improve the new backgrounds you previously made not make new ones for now").
- 30 Dec: DD1's close-ups were far too long for him: they last less than half as long. 22:02: a region's own weather and hour come first ("too dark for this biome, feels like night and there is no fog").
- 28 Dec: of quirks, "we need to see what it does". 28 Dec, 06:53: no work on new regions of our own for now.
- 27 Dec: DD1's skills on DD2's bodies first; a model made from DD1's drawing only for doubtful monsters and after he has liked a picture; lettering "more darkest dungeon and readable"; the case study's nine gaps are the work list (PARITY, "What Darkest Dungeon 1 has and this mod lacks").
- 26 Dec: "an immersive end to end loop, from textures, models, characters animation, transitions, game sense"; no blur in fights, no death's door for monsters, gold, loot and difficulty of DD1. "for all textures fixing, add, 3D models etc you can make your own decisions". Questions only for directions that need a choice, all at once.
- 10 Oct: the main focus is how the game feels and performs. DLC classes of both games are in scope.
- Sir Vilhelm: a rebuild "in his exact design" is not done here, under any name; a knight of our own is not wanted either.
- Saves: estates 1 and 3 are his, never touch them; 2 is for tests; 9 and 10 are his own test estates.

## What comes next, in this order
1. **What the owner reports.** Always first.
2. **What playing shows**, by hand in the stand-in (`hand.sh`) and by its robot (`bot=`). Played by hand so far: the Old Road, a skirmish and a boss quest from the Hamlet to the altar and back; the robot has 52 quests behind it. `reach` has tried every page. Not played by hand: a Mountain quest, the town's attack, a Champion's quest.
3. **Single frames that stop.** Read his next log first: `[hitch]` names who takes the time, `[compiled ahead]` says whether Mono took the mod's code early. Known and not mended: .2 to .3 s when a skill's timeline begins (older logs), up to .5 s on the loading page (DD2's own tables and scenes, covered).
4. The Mountain's fifth quest borrows the first one's map, turned round. The Sluice lost its 3D places on 25 December.
5. Coarse paints that are left: the Foetor's lane, the Sprawl's street. The Prophet's pews would deserve benches.
6. Ideas: the Shieldbreaker's seven nightmares at camp, which bring her trinkets in DD1; at light 0 the last rank on the road is very dark; the quest map's roster has another look than the Hamlet's; an option to switch the curio signs off; DD1's keys Q/E (next hero on his page) and C.

**To tell him when he looks at it, each easily turned back:** DD1's skull stands behind a dying boss instead of over him; whoever an altar's boss calls wears DD2's body, and the cannon is DD2's own; DD2's large bodies get more room in the close-up than DD2 gives them; the town's attack is fought in the Sprawl's burning streets, and which three upgrades burn when nobody goes is our
reading; heroes may go above their level and pay with stress; Vvulf has a fifth more life than in DD1; gamblers can win gold; a click on a trinket in the pack puts it on the chosen hero; no Crimson Curse from the courtyard's curios; newcomers know three camping skills; the Flagellant has DD1's 0 % with traps; Kindle sets her companions' blows on fire for two battles instead of giving
Piles of Ash; Way of the Serpent is +30 % damage against Block; an Abomination comes with five skills and his other shape, where DD2 gives him two.

**His to decide:** the twenty rooms of 30 December (`tools/artkit/lairs.py`, `rooms.py`, `harsh.py`; shown, not installed); Sir Vilhelm's lighter file; double missions; the mod's own ending (`tools/overhaul_roadmap.md`); other DLC content than the classes; later ideas: Haunting Memories, Faded Memory, DD2's shop supplies on curios, inn items at camp, Hamlet buildings that change, Death as a visitor.

## Traps
- **The original checkout on the PC is old.** `C:\Users\Piral\DarkestDungeon3\mod` stands at `b453e9d` with local changes and private art. A build from there would overwrite the installed mod. Leave it, `dd3-codex` and `witch-motion` intact.
- **The PC's C: drive is nearly full**, E: has bad blocks, D: has 5 GB. Put nothing big on any of them.
- **Never install a build that lacks `WitchModel.cs`**, or the Cultist Witch is gone from the game. Never replace the nine button pictures of the installed plugin that differ from the repository's.
- The painted packs are not in Git: `D:\CodexArtifacts\DarkestDungeon3\painted-scenery-1` (config `PaintedSceneryFolder`). Neither are the private models and hero pictures (`game\PrivateHeroModels`) and the letters (`letters.bundle`, made by `tools/artkit/letters.py`).
- Never commit game files, extracted art, decompiled code, or scripts that redraw DD1's characters; the repository is public.
- Never patch `ResourceDatabaseAddressable<,>.GetResource` (it breaks the loading of heroes). `GetClampedStatValue` does not know `RESISTANCE`. What IMGUI draws first gets a click first: a page over others must take the events before them.
- DD2's buffs of a trinket are not in the hero's list of buffs: a condition that counts buffs by a word does not see them (`item_equipped_tag` counts worn things).
- `export` of a figure overwrites its finished paint: `finish` comes last (`tools/figure3d/README.md`).
- The stand-in's settings must say what the owner's game says (`SceneryDetail = 2`), and it owns the same add-ons.

## How to work
**In the cloud** (Linux, no game):
- Libraries in `/home/user/refs/{managed,bepinex,urp}`, DD1's data in `/home/user/dd1`, DD2's tables in `/home/user/dd2`; tests need `DD3_TEST_DD1` and `DD3_TEST_DD2`. Build with `-p:Deploy=false -p:GameManaged=/home/user/refs/managed`. A DLL says which commit it is: `strings -el <dll> | grep "^1\.0\.0"`.
- Pages, places, camps, fights, close-ups, whole campaigns and comparisons of two builds: `tools/standin/README.md`; boss fights on film: `tools/standin/bossfilm.sh`. Objects, floors, icons, portraits, letters, packs: `tools/artkit/README.md`. DD1's monsters as bodies: `tools/figure3d/README.md`.
- What a new machine needs and Git may not have lies in the project's files and on the PC (the stand-in's private parts, the packs, DD1's data from the game folder).

**Installing from the cloud:** the game is closed when `LogOutput.log` can be staged without `open_in_another_app`. Build from the pushed commit, copy the four plugin files on the PC to `<name>.<old build>-rollback`, send the new ones (and changed `data/*.json`, packs, pictures), compare sha256, keep a copy in the project's files as `build-<commit>/`.

**Every round:** one gap, smallest change that matches DD1; rules in Core with a test, the bridge and pages in the plugin; suites, hooks check (`tools/standin/patches.sh`) and a drawn picture; PARITY and MODLOG; commit and push; tell the owner in short plain English what changed, how it was checked and what they need to look at.
