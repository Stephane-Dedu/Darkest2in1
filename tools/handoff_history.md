# Older handoffs

Kept for its facts. The current handoff is `tools/handoff_prompt.md`; where the two differ, that one is right.

## Handoff of 2 January 2027, when the refactor was finished

Start here, then read `CLAUDE.md`. The journal is `MODLOG.md` (read its last ten entries, search the rest), the checklist is `PARITY.md`, the project's words are in `GLOSSARY.md`, decisions in `docs/adr`. Older handoffs are
in `tools/handoff_history.md`.

### Now
His orders of 1 January, newest first:
- **23:27: "you can keep working on the whole refactor, when done, you can do end to end tests and play the game to catch bad or lacking features bugs etc, and relaunch yourself on every limit reset".** So an agent may start and play DD2 again for this, on estate 2
  (9 and 10 are test estates too, 1 and 3 never). It lifts "don't launch the game from now on" of 26 December. Installing needs the game closed, a way back beside the files, and his yes.
- 21:09: "once its done you can continue the work of the refactor". 14:39: "a refactor of the exisitng code / most important : keeping all features, and not creating any bugs or loss of data while doing it / the goal : optimize the code, performance, find if there is smarter
  architectural ways to work / also, once done, make a new build that only allows to play the hamlet version of the game".

**Branch `claude/refactor`** (on `claude/bosses-3d`, `828df3b`) has all of it; `main` is older.
1. **The refactor is done** as far as it pays (MODLOG "Refactor, first half" and "second half", ADR 0005). `Driver` stays one class on purpose.
2. **The Hamlet-only build** is written: `dotnet build -p:HamletOnly=true` (ADR 0006). It can only be seen in the real game's main menu. "Only allows to play the hamlet version" was read as: DD2's own campaigns leave the main menu, everything else stays. He has not said whether he means that.
3. **Installed in his game: `1.0.0+00ce3af`**, the refactor's first half. Everything after it waits in the project's files, `mod-recovery/build-da95f4be/` (`full`, `hamlet-only`, `way-back-00ce3af`, `SHA256SUMS`): four plugin files, `data/foes.json`, `data/zones.json`.
   The bosses' lighter figures and the Drowned Crew lie beside it (`mod-recovery/figures/`, with their way back and the sources of the Crew and the cannon); they go into `game\PrivateHeroModels\<family>\figure`.
4. He started `00ce3af` once (1 January, 21:16): the log ends after 17 seconds without an error. Asked whether he closed it or it froze; no answer yet. If it froze, that comes first.
5. **Next: play it** on estate 2, by `PLAYTEST_RUNBOOK.md` (`python tools/qa/run.py status`), then mend what shows.

### What to look at in the game first
Nothing since 31 December has been seen in the running game. In this order:
1. The main menu: does DD2 stand up, is "The Hamlet" there. In the Hamlet-only build: is it the only campaign, do the other buttons stand well without the three, does the gamepad go to it.
2. The log: `[patch] .. not applied`, `[hitch]`, `[cameras]`, `[assets]`, `[resolve]`, `[art] .. was read on the spot`, exceptions of ours. `scenery-check\speed.txt` beside the estates: frame times against those of 31 December (coast fight 13.5 ms, city fight 11.0, road 8.5, Hamlet 8.4), the memory kept, and
   **"camera pictures made anew": a handful in a fight, not thousands.** That was the cause of the freezes of .15 to .58 s (`Dd2/CameraSets.cs`).
3. Hits: the Cultist Brawler's own bones, heroes under a monster's blow, whoever is missed. Curios as bodies in the halls. Sir Vilhelm, who is one body now.
4. An altar's boss with DD2's design all round him. The Mountain's confession bosses (Ctrl+Alt+1 to 5), and whether the last one lets the player name who faces their failure.
5. Trinkets' rarity borders and pictures. The coach's experienced recruits. The caretaker's log after a week. Newcomers' stress at the first quest's gate.
6. The brigands' attack: Shift+F4, then Ctrl+Shift+F4 on estate 2; its place on the quest map, the burning streets, Vvulf and his keg.

### Where things stand
- Darkest Dungeon 1's game loop runs inside Darkest Dungeon II. The owner plays it and sends what they find.
- `[?]` in PARITY means built and checked on drawn pictures or on the bench, not yet confirmed in the game. Most of December and all of January is `[?]`.
- Done since the last handoff, each with its entry in MODLOG: DD1's trinkets for food, hunger and comfort; trinkets that came home empty; altar fights in DD2's design (the Brigand Pounder is DD2's own model, `"itself"` in `foes.json`); the Drowned Crew in 3D; the Mountain's five bosses measured in whole fights; the town's attack with Brigand Vvulf;
  DD1's stress for heroes sent above their level; the caretaker's log in DD1's sentences.
- **On the PC** the source is the `dd3-codex` worktree. The old `mod` checkout and its local changes stay as they are.
- **In the cloud** the mod runs without Unity in the stand-in (`tools/standin/README.md`): pictures, whole campaigns by a robot, whole fights by DD2's rules, comparisons of two builds.

### The owner's words that rule now
Newest wins.
- **31 Dec, 18:29:** "animation, they look to goofy when monsters take hits, there is a lot of work on fluidifcations, more use of the mesh etc"; "the curios, we could remodel 2D from 3D like the bosses, to get accurate from
  the dd1 version". So things of DD1 that stand in the world are made from DD1's own drawing, as bodies, with the DD2 painting, and nothing that is struck or missed stands still or slides as one piece.
- **31 Dec, 14:52: "when touching the altar, can you make a transition, into the original boss room reworked in 3D ?"** Each of DD1's eight old bosses has a room of his own, made of one of DD1's paintings
  (pack `past`, `ExpeditionViewStage.Beyond.cs`). This lifts "no new rooms for now" for these eight only. A place made of DD1's paint is baked with `true = True` (`tools/artkit/grade.py`), or DD2's colour table turns its colours.
- **31 Dec, 13:04: "you can implement the dd2 design for every boss btw, this is the new source of truth everywhere".** The DD2 painting (`tools/figure3d/finish.py`) is how every boss looks, in every fight. New and reworked figures get it as their last step.
- 31 Dec, 13:00, an idea, not an order: "maybe some missions would be double missions, like in the foetor, there would be a path that leads into warrens of some sort". It would need new places, which "no new rooms for now" forbids until he says so.
- 30 Dec, 22:02: "too dark for this biome, feels like night and there is no fog, i meant darkest dungeon 1 for most thing, but darkest dungeon 2 is as well as good as a reference". A region's own weather and hour come first.
- 30 Dec, 19:16: "improve the new backgrounds you previously made not make new ones for now".
- 29 Dec: "colors border for trinkets rarity" (built on 2 January).
- 26 Dec, 00:10: the goal is "an immersive end to end loop, from textures, models, characters animation, transitions, game sense". "for all
  textures fixing, add, 3D models etc you can make your own decisions". Questions only for directions that need a choice, all at once.
- 26 Dec, 22:00: a long list after playing, word by word with its state in PARITY, "The owner's list of 26 December 2026". Decided
  there: no blur in fights, no death's door for monsters, stuns that need no combo, the expedition page, gold, loot and difficulty of DD1.
- 27 Dec, 08:08 to 08:35: the quest map always clear; blurry walls "rebuilt like the ground"; no mask on the results page without a
  change; upgrades in DD1's order; trinkets bottom right; lettering "more darkest dungeon and readable" (replaces October's DD2 fonts).
- 27 Dec, 08:54: "you can use the case study to improve our game" (https://claude.ai/artifact/Cc8Vq2967HEKqWvuxuGrH8). Its nine gaps are
  the work list: PARITY, "What Darkest Dungeon 1 has and this mod lacks".
- 27 Dec, 09:25 and 09:29: new rooms and corridors are built from DD2's scenery like the present ones. Monsters: "DD1 skills on DD2 bodies
  first". A model made from DD1's drawing only for doubtful ones (gargoyle, Fungal Scratcher, Drowned Thrall, sea snail), and only after
  the owner has liked a test picture.
- 27 Dec, 21:07 and 21:24: "this is still too low quality", "you can also iterate so each little detail is high quality, in every regions". Show pictures at the game's real
  sharpness (`DRAFT=1 LEAN=0`).
- 28 Dec, 06:24: skills in the Guild are chosen by a click, as in DD1. 28 Dec, 06:53: no work on new regions of our own for now.
- 28 Dec, 07:06 and 07:09: "dynamic combat". 28 Dec, 11:02: "will need to see that ingame; for the dodge, maybe sideway would look better than matrix dodge" (built).
- Sir Vilhelm: the owner asked for a rebuild in his exact design. That is not done here, under any name: his file in the owner's game stays what it is and may be made lighter; a knight of our
  own is not wanted ("nevermind lets no do that"). Figures in films are practice figures of our own, and the owner is told so.
- Saves: estates 1 and 3 are the owner's; 2 is for tests; 9 and 10 are his own test estates.

### What comes next, in this order
1. **What the owner reports.** Always first.
2. **What playing shows.**
3. **Brigand Vvulf and his keg in 3D**, the last of DD1's bosses without a figure of his own ("then you can do the other bosses too till all is done"). Until then he wears the body of DD2's pillager and the keg that of a barricade. The way is that of the others (`tools/figure3d`), with the DD2 painting (`finish.py`) from the start. Look among DD2's own models first.
4. **The stops that are left**: single frames of .2 to .3 s when a skill's timeline begins (`ActorBhv.PlayTimelineAssetAndYield`), .14 to .33 s when a fight begins, up to .54 s on the loading page. `[hitch]` names who takes the time.
5. **The Mountain's fifth quest** borrows the first one's map, turned round.
6. **The Sluice**: the swine's sewer lost its 3D places on 25 December.
7. Coarse paints that are left: the Foetor's lane, the Sprawl's street (figures in PARITY). Then more halls. The Prophet's pews would deserve benches.

**To tell him when he looks at it, each easily turned back:** whoever an altar's boss calls wears DD2's body now; the town's attack is fought in the Sprawl's burning streets, and which three upgrades burn when nobody goes is our reading; newcomers of resolve 0 set out on apprentice quests with 20 stress, as in his copy of DD1; Vvulf has a fifth more life than DD1 gives him.

**His to decide** (told him on 1 January): the twenty rooms of 30 December (`tools/artkit/lairs.py`, `rooms.py`, `harsh.py`; shown, not installed); Sir Vilhelm's lighter file (`sir_vilhelm_light.gltf` and `.bin`); DD2's close-up cuts off tall bosses' heads; double missions; the mod's own ending (`tools/overhaul_roadmap.md`, "The last thing to face");
later ideas: Haunting Memories, Faded Memory, DD2's shop supplies on curios, inn items at camp, Hamlet buildings that change, Death as a visitor for a party with the Flagellant, Vilhelm in DD2's style.

Small open points: "Laden Lantern", "Minor Anchoring Charm" and "Minor Sacrificial Host" show their name instead of a picture on the stand-in (look in the game); the lit beacon's flame stands still; black shapes in front hide heroes at rest in some halls; the Guild describes "Consecration of Fortitude" only by its own name.

### Traps
- **The original checkout on the PC is old.** `C:\Users\Piral\DarkestDungeon3\mod` stands at `b453e9d` with local changes and private art. A build from there would overwrite the installed mod. Leave it, `dd3-codex` and `witch-motion` intact.
- **The PC's C: drive is nearly full**, E: has bad blocks, D: has 5 GB. Put nothing big on any of them.
- **Never install a build that lacks `WitchModel.cs`**, or the Cultist Witch is gone from the game. Never replace the nine button pictures of the installed plugin that differ from the repository's.
- The painted packs are not in Git: `D:\CodexArtifacts\DarkestDungeon3\painted-scenery-1` (config `PaintedSceneryFolder`). Neither are
  Sir Vilhelm's model (`game\PrivateHeroModels`) and the letters (`letters.bundle`, made by `tools/artkit/letters.py`).
- Never commit game files, extracted art or decompiled code; the repository is public.
- Never patch `ResourceDatabaseAddressable<,>.GetResource` (it breaks the loading of heroes). `GetClampedStatValue` does not know
  `RESISTANCE`. What IMGUI draws first gets a click first: a page over others must take the events before them.
- The stand-in's settings must say what the owner's game says (`SceneryDetail = 2`).

### How to work
**On the PC:** `dd3-codex` defaults to offline builds through local props. Use `-p:Deploy=false` for checks. Only deploy with the game closed.

**In the cloud** (Linux, no game):
- Libraries in `/home/user/refs/{managed,bepinex,urp}`, DD1's data in `/home/user/dd1`, DD2's tables in `/home/user/dd2`; tests need
  `DD3_TEST_DD1` and `DD3_TEST_DD2`. Build with `-p:Deploy=false -p:GameManaged=/home/user/refs/managed`.
- Pages, places, camps, fights, whole campaigns and comparisons of two builds: `tools/standin/README.md`. Objects, floors, icons, portraits, letters, packs: `tools/artkit/README.md`.
- What a new machine needs and Git may not have lies in the project's files and on the PC (`refactor handoff` zip: the stand-in's private parts, the packs, DD1's data come from the game folder).

**Installing from the cloud:** the game is closed when `LogOutput.log` can be staged without `open_in_another_app`. Build from the pushed
commit, copy the four plugin files on the PC to `<name>.<old build>-rollback`, send the new ones (and changed `data/*.json`, packs), compare
sha256, keep a copy in the project's files as `build-<commit>/`.

**Every round:** one gap, smallest change that matches DD1; rules in Core with a test, the bridge and pages in the plugin; suites, hooks check
(`tools/standin/patches.sh`) and a drawn picture; PARITY and MODLOG; commit and push; tell the owner in short plain English what changed,
how it was checked and what they need to look at.

## Handoff of 2 January 2027, the night before the playtest

Start here, then read `CLAUDE.md`. The journal is `MODLOG.md` (read its last ten entries, search the rest), the checklist is `PARITY.md`, the project's words are in `GLOSSARY.md`, decisions in `docs/adr`. Older handoffs are
in `tools/handoff_history.md`.

### Now
His orders of 1 January, newest first:
- **23:27: "you can keep working on the whole refactor, when done, you can do end to end tests and play the game to catch bad or lacking features bugs etc, and relaunch yourself on every limit reset".** So an agent may start and play DD2 again for this, on estate 2
  (9 and 10 are test estates too, 1 and 3 never). It lifts "don't launch the game from now on" of 26 December. Installing needs the game closed, a way back beside the files, and his yes.
- 21:09: "once its done you can continue the work of the refactor". 14:39: "a refactor of the exisitng code / most important : keeping all features, and not creating any bugs or loss of data while doing it / the goal : optimize the code, performance, find if there is smarter
  architectural ways to work / also, once done, make a new build that only allows to play the hamlet version of the game".

**Branch `claude/refactor`** (on `claude/bosses-3d`, `828df3b`) has all of it; `main` is older.
1. **The refactor is done** as far as it pays: MODLOG, "Refactor, first half" and "second half", ADR 0005. Every step was compared with the build before it on 33 recorded tours (pictures dot for dot, saves, sounds, log). `Driver` stays one class on purpose.
2. **The Hamlet-only build** is written: `dotnet build -p:HamletOnly=true` (ADR 0006). It can only be seen in the real game's main menu. What he means by "only allows to play the hamlet version" was read as: DD2's own campaigns leave the main menu, everything else stays.
3. **Installed in his game: `1.0.0+00ce3af`**, the refactor's first half; way back `<file>.343199c-rollback`. The DLL's ProductVersion says whether anything newer is there. He started it once (1 January, 21:16, 17 seconds, no error in the log; asked whether it froze, no answer).
4. **Next: play it**, the branch's build, on estate 2, by `PLAYTEST_RUNBOOK.md` (`python tools/qa/run.py status`); then what is missing.

### What to look at in the game first
Nothing of the work list of 31 December nor of the refactor has been seen in the running game.
1. The main menu: does DD2 stand up, is "The Hamlet" there (in the Hamlet-only build: is it the only campaign, do the other buttons stand well without the three, does the gamepad go to it).
2. The log: `[patch] .. not applied`, `[hitch]`, `[assets]`, exceptions of ours. `scenery-check\speed.txt` beside the estates: frame times against MODLOG's of 14:40 (coast fight 13.5 ms, city fight 11.0, road 8.5, Hamlet 8.4) and the memory after each fight (100 MB more each time then; not explained).
3. Hits: the Cultist Brawler's own bones, heroes under a monster's blow, whoever is missed. Curios as bodies in the halls. Sir Vilhelm, who is one body now.
4. An altar's boss: does it stand in its place, is it as hard as it should be. The Mountain's confession bosses (`[confession]`).
5. Trinkets' rarity borders on a hero's page, in the inventory, on the wagon. The coach's experienced recruits: gear and skills above the first level.

### Where things stand
- Darkest Dungeon 1's game loop runs inside Darkest Dungeon II. The owner plays it and sends what they find.
- `[?]` in PARITY means built and checked on drawn pictures or on the bench, not yet confirmed in the game. Most of December is `[?]`.
- **On the PC** the source is the `dd3-codex` worktree. The old `mod` checkout and its local changes stay as they are.
- **In the cloud** the mod runs without Unity in the stand-in (`tools/standin/README.md`): pictures, whole campaigns by a robot, comparisons of two builds.

### The owner's words that rule now
Newest wins.
- **31 Dec, 18:29:** "animation, they look to goofy when monsters take hits, there is a lot of work on fluidifcations, more use of the mesh etc"; "the curios, we could remodel 2D from 3D like the bosses, to get accurate from
  the dd1 version". So things of DD1 that stand in the world are made from DD1's own drawing, as bodies, with the DD2 painting, and nothing that is struck or missed stands still or slides as one piece.
- **31 Dec, 14:52: "when touching the altar, can you make a transition, into the original boss room reworked in 3D ?"** Each of DD1's eight old bosses has a room of his own, made of one of DD1's paintings
  (pack `past`, `ExpeditionViewStage.Beyond.cs`). This lifts "no new rooms for now" for these eight only. A place made of DD1's paint is baked with `true = True` (`tools/artkit/grade.py`), or DD2's colour table turns its colours.
- **31 Dec, 13:04: "you can implement the dd2 design for every boss btw, this is the new source of truth everywhere".** The DD2 painting (`tools/figure3d/finish.py`) is how every boss looks, in every fight. New and reworked figures get it as their last step.
- 31 Dec, 13:00, an idea, not an order: "maybe some missions would be double missions, like in the foetor, there would be a path that leads into warrens of some sort". It would need new places, which "no new rooms for now" forbids until he says so.
- 30 Dec, 22:02: "too dark for this biome, feels like night and there is no fog, i meant darkest dungeon 1 for most thing, but darkest dungeon 2 is as well as good as a reference". A region's own weather and hour come first.
- 30 Dec, 19:16: "improve the new backgrounds you previously made not make new ones for now".
- 29 Dec: "colors border for trinkets rarity" (built on 2 January for the three pages that lacked it).
- 26 Dec, 00:10: the goal is "an immersive end to end loop, from textures, models, characters animation, transitions, game sense". "for all
  textures fixing, add, 3D models etc you can make your own decisions". Questions only for directions that need a choice, all at once.
- 26 Dec, 22:00: a long list after playing, word by word with its state in PARITY, "The owner's list of 26 December 2026". Decided
  there: no blur in fights, no death's door for monsters, stuns that need no combo, the expedition page, gold, loot and difficulty of DD1.
- 27 Dec, 08:08 to 08:35: the quest map always clear; blurry walls "rebuilt like the ground"; no mask on the results page without a
  change; upgrades in DD1's order; trinkets bottom right; lettering "more darkest dungeon and readable" (replaces October's DD2 fonts).
- 27 Dec, 08:54: "you can use the case study to improve our game" (https://claude.ai/artifact/Cc8Vq2967HEKqWvuxuGrH8). Its nine gaps are
  the work list: PARITY, "What Darkest Dungeon 1 has and this mod lacks".
- 27 Dec, 09:25 and 09:29: new rooms and corridors are built from DD2's scenery like the present ones. Monsters: "DD1 skills on DD2 bodies
  first". A model made from DD1's drawing only for doubtful ones (gargoyle, Fungal Scratcher, Drowned Thrall, sea snail), and only after
  the owner has liked a test picture.
- 27 Dec, 21:07 and 21:24: "this is still too low quality", "you can also iterate so each little detail is high quality, in every regions". Show pictures at the game's real
  sharpness (`DRAFT=1 LEAN=0`).
- 28 Dec, 06:24: skills in the Guild are chosen by a click, as in DD1. 28 Dec, 06:53: no work on new regions of our own for now.
- 28 Dec, 07:06 and 07:09: "dynamic combat". 28 Dec, 11:02: "will need to see that ingame; for the dodge, maybe sideway would look better than matrix dodge" (built).
- Sir Vilhelm: the owner asked for a rebuild in his exact design. That is not done here, under any name: his file in the owner's game stays what it is and may be made lighter; a knight of our
  own is not wanted ("nevermind lets no do that"). Figures in films are practice figures of our own, and the owner is told so.
- Saves: estates 1 and 3 are the owner's; 2 is for tests; 9 and 10 are his own test estates.

### What comes next, in this order
1. **What the owner reports.** Always first.
2. **What playing shows**, on the real game and in the robot's long campaigns.
3. **The last two of DD1's bosses in 3D**: the Brigand Pounder and the Drowned Crew, still DD1's flat drawings at their altars ("then you can do the other bosses too till all is done"). The way is that of the others
   (`tools/figure3d`, `tools/dd3studio`), with the DD2 painting (`finish.py`) from the start.
4. **Freezes in a fight.** His log of 31 December: five of 175 to 292 ms in one short quest, up to 442 ms on the loading page. `[hitch]` names who takes the time.
5. **The brigands' attack on the town** (`plot_town_invasion_0`; DD1's map is read already, `town` has no zone in the mod, so the event never comes).
6. **DD1's rules still missing**: trinkets for food or stress healing (`Core/Dd1/Dd1TrinketEffect.cs`; how DD1 rounds a hero's share of a meal is in the code map, not in the data).
7. **The Mountain's fifth quest** borrows the first one's map, turned round. Its confession bosses were never measured in whole fights.
8. **The Sluice**: the swine's sewer lost its 3D places on 25 December.
9. Coarse paints that are left: the Foetor's lane, the Sprawl's street (figures in PARITY). Then more halls.

**His to decide** (told him on 1 January): DD2's bodies for whom an altar's boss calls (Wilbur, the Necromancer's skeletons; "I'd give them DD2's bodies unless you object"); the twenty rooms of 30 December (`tools/artkit/lairs.py`,
`rooms.py`, `harsh.py`; shown, not installed); Sir Vilhelm's lighter file (`sir_vilhelm_light.gltf` and `.bin`); DD2's close-up cuts off tall bosses' heads; double missions; the mod's own ending (`tools/overhaul_roadmap.md`, "The last thing to face"); later ideas: Haunting
Memories, Faded Memory, DD2's shop supplies on curios, inn items at camp, Hamlet buildings that change, Death as a visitor for a party with the Flagellant, Vilhelm in DD2's style.

Small open points: "Laden Lantern", "Minor Anchoring Charm" and "Minor Sacrificial Host" show their name instead of a picture; plot quests' "trinket of rarity" rewards show "?"; the lit beacon's flame
stands still; black shapes in front hide heroes at rest in some halls; `academy.town_button.png` is read on the spot (16 ms, once).

### Traps
- **The original checkout on the PC is old.** `C:\Users\Piral\DarkestDungeon3\mod` stands at `b453e9d` with local changes and private art. A build from there would overwrite the installed mod. Leave it, `dd3-codex` and `witch-motion` intact.
- **The PC's C: drive is nearly full**, E: has bad blocks, D: has 5 GB. Put nothing big on any of them.
- **Never install a build that lacks `WitchModel.cs`**, or the Cultist Witch is gone from the game. Never replace the nine button pictures of the installed plugin that differ from the repository's.
- The painted packs are not in Git: `D:\CodexArtifacts\DarkestDungeon3\painted-scenery-1` (config `PaintedSceneryFolder`). Neither are
  Sir Vilhelm's model (`game\PrivateHeroModels`) and the letters (`letters.bundle`, made by `tools/artkit/letters.py`).
- Never commit game files, extracted art or decompiled code; the repository is public.
- Never patch `ResourceDatabaseAddressable<,>.GetResource` (it breaks the loading of heroes). `GetClampedStatValue` does not know
  `RESISTANCE`. What IMGUI draws first gets a click first: a page over others must take the events before them.
- The stand-in's settings must say what the owner's game says (`SceneryDetail = 2`).

### How to work
**On the PC:** `dd3-codex` defaults to offline builds through local props. Use `-p:Deploy=false` for checks. Only deploy with the game closed.

**In the cloud** (Linux, no game):
- Libraries in `/home/user/refs/{managed,bepinex,urp}`, DD1's data in `/home/user/dd1`, DD2's tables in `/home/user/dd2`; tests need
  `DD3_TEST_DD1` and `DD3_TEST_DD2`. Build with `-p:Deploy=false -p:GameManaged=/home/user/refs/managed`.
- Pages, places, camps, fights, whole campaigns and comparisons of two builds: `tools/standin/README.md`. Objects, floors, icons, portraits, letters, packs: `tools/artkit/README.md`.
- What a new machine needs and Git may not have lies in the project's files and on the PC (`refactor handoff` zip: the stand-in's private parts, the packs, DD1's data come from the game folder).

**Installing from the cloud:** the game is closed when `LogOutput.log` can be staged without `open_in_another_app`. Build from the pushed
commit, copy the four plugin files on the PC to `<name>.<old build>-rollback`, send the new ones (and changed `data/*.json`, packs), compare
sha256, keep a copy in the project's files as `build-<commit>/`.

**Every round:** one gap, smallest change that matches DD1; rules in Core with a test, the bridge and pages in the plugin; suites, hooks check
(`tools/standin/patches.sh`) and a drawn picture; PARITY and MODLOG; commit and push; tell the owner in short plain English what changed,
how it was checked and what they need to look at.

## Handoff of 1 January 2027

Start here, then read `CLAUDE.md`. The journal is `MODLOG.md` (read its last ten entries, search the rest), the checklist is `PARITY.md`, the project's words are in `GLOSSARY.md`. Older handoffs are
in `tools/handoff_history.md`.

### First: a refactor stands half done (1 January, 19:35)
Branch **`claude/refactor`**, commits on `claude/bosses-3d` (`828df3b`). His order of 14:39: keep every feature, no bugs, no loss of data; faster and better built; then a build in which only the Hamlet can be played.
**Its first half is installed since 1 January, 21:00: `1.0.0+00ce3af`** ("can you push and install evertyhing"); way back `<file>.343199c-rollback`. All 33 tours ran without a failure and the long campaign saves the same byte for byte
(MODLOG, last entry, also on how to compare builds that load for different times). He has not played it yet. Go on in this order:
1. His next log: frame times against MODLOG's numbers of 14:40, `[hitch]`, `[patch] .. not applied`.
2. The rest of the refactor, only where it pays: `EstateStage` and `HamletStage.Painted` share about 150 lines; large classes; fewer allocations on the results page (147 KB a frame) and the map.
3. The Hamlet-only build, as a switch of the build (`Ui/CampaignMenu.cs` adds "The Hamlet" to DD2's main menu). Not started.
4. MODLOG, PARITY, an ADR; ask him before installing.

### Now (1 January)
Carry on without asking, commit and push often, install only while the game is closed and after his yes.
1. **Branch `claude/bosses-3d`** is ahead of main: DD3 Studio, the 3D bosses with skeleton and DD2 paint, eight rooms beyond the altars, the Mountain's five confessions, and since 1 January the whole work list below.
   Read the last ten entries of `MODLOG.md`. The cloud cannot push: he has `bosses-3d.bundle` and `Push bosses-3d to GitHub.cmd` on the PC.
   **Installed since 1 January, 14:34: `1.0.0+343199c`** (his yes: "ok you can install it"), with the 132 curio objects and `props.json` loose in the pack folder `props`, the ten painted figures (`PrivateHeroModels/<family>/figure`)
   and the pack `past`. Way back: `<file>.6e2f222-rollback` beside the four plugin files, and `painted-scenery-1\rollback-6e2f222\props` (it has a READ-ME). Whether anything newer is there, the installed DLL's ProductVersion says.
   The twenty later rooms are not on the PC.
2. **The work list of 31 December** (1 January, 02:41: "you can fix all this") is built, tested, seen in the stand-in and installed. He has not seen it in the game yet. His last question, 14:30: "what is left to work on?";
   the answer is the order under "What comes next".
3. **He played last** on 31 December, until 18:33, with `6e2f222`: a short quest in the Sprawl, six fights, no exception of ours. What he saw there made him write "they look to goofy when monsters take hits". He met no altar.
4. **Asked for and built, waits for the game**: the Mountain ends each of its five quests with one of DD2's confession bosses. Look for `[confession]` in the log. Ctrl+Alt+1 to 5 calls them in a region.
5. **Waits for the owner's yes:** Sir Vilhelm's lighter file (`sir_vilhelm_light.gltf` and `.bin`; the picture was sent on 28 December). A second knight of our own was drawn and then not wanted ("nevermind lets no do that").
   Never install a build that lacks `WitchModel.cs`, or the Cultist Witch is gone from the game.
6. **His to decide:** DD2's bodies instead of DD1's flat drawings for whom an altar's boss calls (Wilbur, the Necromancer's skeletons; asked on 31 December, no answer); the mod's own ending (`tools/overhaul_roadmap.md`, "The last thing to face");
   DD2's close-up cuts off tall bosses' heads (offered, no answer); double missions, an altar quest that leads on into the old dungeon.
7. **Next**, unless he reports something: what he says after playing; then the list below.

### Where things stand
- Darkest Dungeon 1's game loop runs inside Darkest Dungeon II. The owner plays it and sends what they find.
- **Source** on the PC is the `dd3-codex` worktree on `codex/expedition-continuation`. Push and fast-forward GitHub main after verification. Leave the old `mod` checkout and its local changes intact.
- Last checks on Windows passed all 2,094 Core and 270 Ui tests. The previews use the exported meshes and compiled motion sampler. No game launch. The cloud Mono patch checker needs its separate Linux workspace.
- `[?]` in PARITY means built and checked on drawn pictures or on the bench, not yet confirmed by the owner. Most of December is `[?]`.

### The owner's words that rule now
Newest wins.
- **1 Jan, 02:41: "you can fix all this"**, the ranked work list open: every point of it, also the two that had waited for his word (the Guild's ranks, the low light).
- **31 Dec, 18:29:** "animation, they look to goofy when monsters take hits, there is a lot of work on fluidifcations, more use of the mesh etc"; "the curios, we could remodel 2D from 3D like the bosses, to get accurate from
  the dd1 version". So things of DD1 that stand in the world are made from DD1's own drawing, as bodies, with the DD2 painting, and nothing that is struck or missed stands still or slides as one piece.
- **31 Dec, 14:52: "when touching the altar, can you make a transition, into the original boss room reworked in 3D ?"** Each of DD1's eight old bosses has a room of his own now, made of one of DD1's paintings
  (pack `past`, `ExpeditionViewStage.Beyond.cs`); the altar's place burns away before it and comes back when he is dead. This lifts "no new rooms for now" for these eight only. A place made of DD1's paint is
  baked with `true = True` (`tools/artkit/grade.py`), or DD2's colour table turns its colours.
- **31 Dec, 13:04: "you can implement the dd2 design for every boss btw, this is the new source of truth everywhere".** The DD2 painting (`tools/figure3d/finish.py`; the look he approved on the Necromancer
  at 11:57) is how every boss looks, in every fight and not only when an altar calls. A boss with a finished figure stands everywhere (`BossFigure.Stands`). New and reworked figures get it as their last step.
- 31 Dec, 13:00, an idea, not yet an order: "maybe some missions would be double missions, like in the foetor, there would be a path that leads into warrens of some sort". Answered: yes, for the altar quests, one
  region first (Foetor and Warrens, the Swine Prince). It would need new places, which "no new rooms for now" forbids until he says so.
- 30 Dec, 22:02, on the Shroud's hall in DD1's hard light: "too dark for this biome, feels like night and there is no fog, i meant darkest dungeon 1 for most thing, but darkest dungeon 2 is as well as good as a reference". A region's own weather and hour come first.
- 30 Dec, 19:16: "improve the new backgrounds you previously made not make new ones for now".
- 26 Dec, 08:37: "don't launch the game from now on". The owner launches it. Claude tests with the suites, the stand-in and the
  bench, and reads the owner's log afterwards.
- 26 Dec, 00:10: the goal is "an immersive end to end loop, from textures, models, characters animation, transitions, game sense". "for all
  textures fixing, add, 3D models etc you can make your own decisions". Questions only for directions that need a choice, all at once.
- 26 Dec, 22:00: a long list after playing. It stands word by word with its state in PARITY, "The owner's list of 26 December 2026". Decided
  there: no blur in fights, no death's door for monsters, stuns that need no combo, the expedition page, gold, loot and difficulty of DD1.
- 27 Dec, 08:08 to 08:35: the quest map always clear; blurry walls "rebuilt like the ground"; no mask on the results page without a
  change; upgrades in DD1's order; trinkets bottom right; lettering "more darkest dungeon and readable" (replaces October's DD2 fonts).
- 27 Dec, 08:54: "you can use the case study to improve our game" (https://claude.ai/artifact/Cc8Vq2967HEKqWvuxuGrH8). Its nine gaps are
  the work list: PARITY, "What Darkest Dungeon 1 has and this mod lacks".
- 27 Dec, 09:25 and 09:29: new rooms and corridors are built from DD2's scenery like the present ones. Monsters: "DD1 skills on DD2 bodies
  first". A model made from DD1's drawing only for doubtful ones (gargoyle, Fungal Scratcher, Drowned Thrall, sea snail), and only after
  the owner has liked a test picture.
- 27 Dec, 21:07 and 21:24: "this is still too low quality", "you can also iterate so each little detail is high quality, in every regions". Show pictures at the game's real
  sharpness (`DRAFT=1 LEAN=0`).
- 28 Dec, 06:24: skills in the Guild are chosen by a click, as in DD1. 28 Dec, 06:53: no work on new regions of our own for now.
- 28 Dec, 07:06 and 07:09: "dynamic combat". The Highwayman is the pilot: a breath at the touch and the body thrown, a ball seen in flight, marks that stay, sparks on a shield, a chip out of
  the wall. Order set then: the pilot, small fixes, a second boss in each region, the Darkest Dungeon's own quests.
- 28 Dec, 11:02: "will need to see that ingame; for the dodge, maybe sideway would look better than matrix dodge" (built).
- Sir Vilhelm: the owner asked for a rebuild in his exact design. That is not done here, under any name: his file in the owner's game stays what it is and may be made lighter; a knight of our
  own ("Osric Vane, the Snuffer") is an idea only. Figures in films are practice figures of our own, and the owner is told so.
- Saves: estates 1 and 3 are the owner's, and so are slots 9 and 10 (their own test estates). Estate 2 is for tests.

### After the owner's next test
Read `BepInEx\LogOutput.log` and `scenery-check\speed.txt` with its pictures (beside the estates). Look for:
1. **The long frames of a fight** (145 to 576 ms inside "DD3 expedition fight camera"; cause unknown). The report splits them now: `of it: seeing / its passes / handed over / listeners`, the card's
   memory, pictures made anew, and how many frames took over 16 ms and why.
2. "the campaign saved", "DD1's words read", and any click of ours over 20 ms: named in the same report.
3. A boss: does it stand in its place, does the fight begin at once, is it as hard as it should be (MODLOG, the tables of 28 December).
4. No `stuck death` lines, no `[letters]` warning.

### The work list of 31 December (the owner's points and those of a played-through campaign, ranked; he has it as a doc with pictures)
All built on 1 January, none of it seen by him in the game yet. What to look at, and where it is:
1. **Hits** (his): `Reeling`, `Stand.Reel`, `PackedBones`; the 3D figures `BossBend.Gives`, `Twists`; whoever is missed `Sidestepping`; a hero under a monster's blow `Blows.Suffer`. In the log: `[blows] mdl_fanatics_flayer: .. bones unpacked`.
2. **Halls** as long as DD1's: `MapGenerator.DoorSquares`. Light and torches for a whole quest were measured again.
3. **Curios** (his) as DD1 drew them, in 3D: `tools/curios/remake.md`, `solid.py`, `varnish.py`. The recipes and the objects are private (his D: drive, never in Git).
4. **The Old Road** is no finished quest. 9. Its bandits pay for themselves.
5. **A curio within reach** has its name and DD1's key over it, in front of everybody: `CrawlUi.Reach.cs`.
6. **The Guild's second level** goes two thirds of the way to DD2's mastery: `SkillFacts.Might`. Rank 2 brings 49 of 100 veterans' parties home whole (26 before), rank 3 87.
7. **DD1's help cards**: `HelpCards`, `HelpPage`; off under Options.
8. A curio's result is written once. 10. Quest marks show their reward. 11. No camera buttons in the sky. 12. Low light darkens the place before the figures (`TorchDark`). 13. Blinding Gas stuns (`OpenStuns`).

### What comes next, in this order
(So he was told on 1 January, 14:30.)
1. **What the owner reports.** Always first. Some 500 points of PARITY are built and not confirmed by him in the game.
2. **The last two of DD1's bosses in 3D**: the Brigand Pounder and the Drowned Crew, still DD1's flat drawings at their altars ("then you can do the other bosses too till all is done"). The way is that of the others
   (`tools/figure3d`, `tools/dd3studio`), with the DD2 painting (`finish.py`) from the start.
3. **Freezes in a fight.** His log of 31 December: five of 175 to 292 ms in one short quest, up to 442 ms on the loading page. `[hitch]` names who takes the time.
4. **The brigands' attack on the town** (`plot_town_invasion_0`; DD1's map is read already, `town` has no zone in the mod, so the event never comes).
5. **DD1's rules still missing**: experienced recruits with trained skills and steel; trinkets for food or stress healing (`Core/Dd1/Dd1TrinketEffect.cs`).
6. **The Mountain's fifth quest** borrows the first one's map, turned round. Its confession bosses were never measured in whole fights.
7. **The Sluice**: the swine's sewer lost its 3D places on 25 December.
8. Coarse paints that are left: the Foetor's lane, the Sprawl's street (figures in PARITY). Then more halls.

**His to decide** (told him the same day): DD2's bodies for whom an altar's boss calls (Wilbur, the Necromancer's skeletons; "I'd give them DD2's bodies unless you object"); the twenty rooms of 30 December (`tools/artkit/lairs.py`,
`rooms.py`, `harsh.py`; shown, not installed; the new packs need a DLL that knows "lair", which the installed one does); double missions; the ending; later ideas: Haunting Memories, Faded Memory, DD2's shop supplies on curios,
inn items at camp, Hamlet buildings that change, Death as a visitor for a party with the Flagellant, Vilhelm in DD2's style.

Small open points: "Laden Lantern", "Minor Anchoring Charm" and "Minor Sacrificial Host" show their name instead of a picture; plot quests' "trinket of rarity" rewards show "?"; the lit beacon's flame
stands still; black shapes in front hide heroes at rest in some halls.

### Traps
- **The original checkout on the PC is old.** `C:\Users\Piral\DarkestDungeon3\mod` stands at `b453e9d`
  with local changes and private art. A build from there would overwrite the installed mod. Use the separate
  `dd3-codex` worktree. Leave the owner's original checkout intact.
- **The PC's C: drive is nearly full** (6.1 GB free on 1 January, 1.3 on 28 December). Put nothing big there. D: has 5.1 GB.
- The painted packs are not in Git: `D:\CodexArtifacts\DarkestDungeon3\painted-scenery-1` (config `PaintedSceneryFolder`). Neither are
  Sir Vilhelm's model (`game\PrivateHeroModels`) and the letters (`letters.bundle`, made by `tools/artkit/letters.py`).
- Never commit game files, extracted art or decompiled code; the repository is public.
- Never patch `ResourceDatabaseAddressable<,>.GetResource` (it breaks the loading of heroes). `GetClampedStatValue` does not know
  `RESISTANCE`. What IMGUI draws first gets a click first: a page over others must take the events before them.
- The stand-in's settings must say what the owner's game says (`SceneryDetail = 2`).

### How to work
**On the PC:** `dd3-codex` defaults to offline builds through local props. Use `-p:Deploy=false` for checks.
Only deploy with the game closed. `dotnet test
tests/DarkestDungeon3.Core.Tests` and `tests/DarkestDungeon3.Ui.Tests`.

**In the cloud** (Linux, no game):
- Libraries in `/home/user/refs/{managed,bepinex,urp}`, DD1's data in `/home/user/dd1`, DD2's tables in `/home/user/dd2`; tests need
  `DD3_TEST_DD1` and `DD3_TEST_DD2`. Build with `-p:Deploy=false -p:GameManaged=/home/user/refs/managed`.
- Pages, places, camps and fights as pictures: `tools/standin/README.md`. Whole fights by DD2's rules: the same file, "Whole fights".
  Objects, floors, icons, portraits, letters, packs: `tools/artkit/README.md`.
- The project's files hold what a new machine needs and Git may not have, in `handoff/`: `toolbox-2026-12-27.tgz` (helper scripts:
  `build.sh`, `both.sh`, `one.sh`, `runs.sh`, `commit.sh` and the analysis scripts), `standin-private-2026-12-27.tgz` (libraries and
  translated shaders of the stand-in), `art-sources-2026-12-27.tar` (letters, objects, floors, Vilhelm). DD2's bundles and DD1's data come
  from the PC's game folder.

**Installing from the cloud:** the game is closed when `LogOutput.log` can be staged without `open_in_another_app`. Build from the pushed
commit, copy the four plugin files on the PC to `<name>.<old build>-rollback`, send the new ones (and changed `data/*.json`, packs), compare
sha256, keep a copy in the project's files as `build-<commit>/`.

**Every round:** one gap, smallest change that matches DD1; rules in Core with a test, the bridge and pages in the plugin; suites, hooks check
(`tools/standin/patches.sh`) and a drawn picture; PARITY and MODLOG; commit and push; tell the owner in short plain English what changed,
how it was checked and what they need to look at.

## Up to November 2026

LATEST: SCENERY CLEANUP V23 INSTALLED; OFFLINE QA ONLY (NOVEMBER 2)
24 corridors now have smoother receding texture spacing and quieter stretches between native ground details. Near-lane UV size/world spacing and all ground geometry/alpha remain fixed; colour changes supersede v22's exact RGB-strip claim. Shroud water has calmer distant detail; the duplicate whole-tile shoreline row is removed, leaving retained props inside the pier. All 18 land layouts and all other coastal placements are exact.

49 art/manifest files installed while DD2 was stopped; 114 raw passes, 48 back/middle companions and all 32 rooms preserved. Nine camera/composition cases pass. All other installed plugin/data/config files are hash-exact. Private local-art/scenery-clean-v23 holds rollback, recipes, comparisons and validation. No launch, save access or runtime deployment. Live acceptance remains pending under the no-launch hold. Earlier v21/v22 installers restore older scenery. Existing curio/Core state below remains valid.

LATEST: SCENERY GROUND V22 INSTALLED; OFFLINE QA ONLY (NOVEMBER 1)
24 corridors now break up the receding floor with native charred earth, path, root debris and wet sand patches, plus sparse low Foetor/Tangle foliage. Ground-only rebuild: 49 files installed after DD2 closed independently. All 24 actor-contact strips and ground alpha remain pixel-identical; 120 other raw passes and 48 back/middle companions are unchanged. All 340 other installed files, including 32 rooms and plugin/data/config, match their prior hashes. Nine camera/composition cases pass; live walking/curio/battle acceptance remains pending under the no-launch hold. This task did not close or launch DD2 or access saves.

Private local-art/scenery-ground-v22 contains exact rollback, recipes, passes, validation and installation hashes. The initial attempt while DD2 ran changed no files; the later stopped installation succeeded. V21 backups/installers restore older corridor art. Existing curio/Core state below remains valid.

LATEST440: NATIVE SCENERY V21 INSTALLED; OFFLINE QA ONLY
24 calmer DD2 corridors plus2 Shroud sand-room corrections are installed with exact rollback in local-art/scenery-immersion-v21. Removed decorative Sprawl containers, replaced repeating lane floors, kept coherent Shroud planks, thinned near scenery and grounded floating Foetor distant tiles.100 art/manifest files changed; all other plugin/data/config/scenery files hash-preserved. Runtime/camera/stride and saves unchanged.9 Python camera/composition cases and private artifact checks pass; all24 variants reviewed at ends/centre with short/long zoom coverage. Native walking/curio/battle-cover acceptance remains pending. Owner requires DD2 stay closed until permission; this round did not launch it. Old v09/v10 installers can overwrite this art: use v21 evidence/backup instead. Existing curio/Core deployment state below remains valid.

LATEST439: MILDRED DEPARTURE DESIGN ACCEPTED
Round439 accepts com_millerwife_curio as Mildred's wandering spirit Farmstead DLC DESIGN. Coverage is87of97 identities:58base,8quest,21DLC designs,72distinct pairs144PNGs PRIVATE. Ten required identities remain:2base,2quest,6DLC. Live gameplay art stays67identities56pairs112PNGs.

One complete missing spectral elderly WOMAN is generated,ONCE,as raster art:hood,aged face,wickerbasket,ragged grey-blue gown,worn feet and teal-violet fractured edge. This is not native geometry or an architectural cottage. Limited retained environment-model role queries find no named equivalent;they do not prove global source absence. Original1024x1536RGBA/alpha0..254 remains intact. Both public preparations preserve its closed PNG bytes exactly;used is a fully transparent canvas,not an AI redraw or invented remnant. Proper originalCore367 investigated-source pose is fully departed,with pinned reference hash. Fit588x934foot294/918,width251.8201,height400 uses reviewed rawfoot512/1504/bodytop69;alpha128ground1504 andalpha2001503. Closed and departed-used share canvas,scale and virtual ground anchor.

The fitting policy allows departed_after_investigation only for exact cc_shrew_hooded,cc_shrew_elder,com_millerwife_curio and matching *_design art IDs,with pinned proper terminal-reference PNG hashes and alpha0..0 proof. Closed art must remain visible;ordinary empty used states still reject. A departed used state must be fully alpha0 with the same source canvas and virtual ground landmarks. Pixel/display/registration/hash/mask limits remain. catalog_quality now explicitly rejects empty closed/ordinary used art instead of relying only on minAlpha0. FadedMemory and unknown IDs cannot use the exception. Seven new meaningful policy tests plus24existing artifact tests pass;actual three source proofs validate unmocked and all142old accepted PNG states remain visible/hash-exact. Native transparent-used validation is completed for Mildred ONLY;the two Shrews remain unaccepted.

Canonical com_millerwife_curio has NO item interactions and ordinary Loot MILDRED_KEY_1. No key or generic supply drop is invented. Six exact C#edits add its title,Farmstead/NoItem/allowlist membership,Mildred-only extra post-reload revisit capture and an honest departure caption;reversing them reproduces HEAD. All19old cases,PreviewSupply,Input/Verify/snapshot tail,ownership,no-Persist and no-Resolution guards retain. The private fixture changes only visual used state,with unchanged inventory,party,RNG,quest and map. Canonical loot,DLC runtime activation,natural encounters and persistent gameplay remain pending.

Fresh frozen current HEAD plus one owned QA delta passes host-only Release0errors/3existing warnings.470tracked inputs are Git-blob verified;469non-QA inputs match accepted436/419. Unchanged419 Core output is a compiler reference only,BuildProjectReferences=false/Deploy=false,never installed.297UI tests rerun on the exact419 assembly after source/test/data equivalence;31artifact tests pass. No new Core/UI-test compile claim. Actual installedCore367 parses87IDs72pairs and retains all old86entries71records142PNGs,effective presentations,messages,fallbacks and protected owner.

Only host439DLL/PDB are installed while closed;Core367,live67art,data andconfig stay exact. New Mildred passes THREE actual Farmstead/four-hero frames:closed,fully departed used,and EXTRA post-cache-reload revisit with no fallback figure. Opaque picking,padding,no-item activation,inactive former body region and snapshots pass. Accepted party-stress mound passes TWO repeat Farmstead/four-hero frames as the ordinary NONEMPTY-used control. Normal design-flag-ABSENT ward quest GUI passes TWO repeat frames,wrong ordinary supply rejection,proper quest lantern progress1/3/noRNG. All seven images are reviewed. Exact owned PIDs25896/8744/43228 close only AFTER retained matching fullPASS/review. Three new and four repeat frames count ONEidentity/ONEpainting. Default Wine5PASS remains prior436 evidence,not a new439 claim;the nonempty-used control targets this new transparent-state boundary.

Proper Mildred421source references fully parse307470bytes and are reused without another CPU render. Original source anatomy is an elderly ghost woman,not a cottage. Shrew434proper terminal references remain fully departed too;their artwork and real estate-blood input/context QA are still pending. ActualCore367pureCPU437proof keeps canonical the_blood#estate distinct from inventory key the_blood;real estate icon/definition are retained. ElderShrew needs canonical Ruins background/context,not silent Courtyard reuse. Source393-399Corefeatures remain undeployed,production stays base-only and the existing opt-in API is not reimplemented. No genericNothing/Summon,spawns,IDs,probabilities,globalCCoverrides or protected-owner factory widening.

LATEST436: FARMSTEAD CRYSTALLINE SPLIT BARREL ACCEPTED
Round436 accepts com_treasure as the Crystalline split barrel Farmstead DLC DESIGN. Coverage is86of97 identities:58base,8quest,20DLC designs,71distinct pairs142PNGs PRIVATE. Eleven required identities remain:2base,2quest,7DLC. Live gameplay art stays67identities56pairs112PNGs.

The barrel body AND crystal growth are GENERATED raster components from one retained original sheet. Actual original-source poses show a horizontal split barrel with two end hoops and ragged staves;the used pose keeps the empty shell and teal residue. Two complete native military barrels were inspected and exported once with their full2048paint,602v577tri and396v380tri. Both are upright,sealed and attached to rubble,so remain unselected;the7v6tri pickup is an icon. No native caps/faces are removed. The missing horizontal split hull and distinct prismatic crystal mass are generated ONCE as isolated components. Original1774x887RGBA/alpha0..255 stays intact. Full1200..1299column gap is alpha<=8;bodycrop0/0/1200/887 andgrowthcrop1300/150/1774/870 retain ALL alpha>8. Bodyoffset0/220 stays fixed. Growth has nominal uniformscale1.1,rounded521x792,RGB-onlyx0.75 andoffset440/180. Initial higher placement is rejected;only the card lowers60pixels. Both public runs reproduce RGBA and PNG bytes exactly. Used clears only crystals;hull,hoops,staves,residue and feet remain registered.241112pixels change448/180/930/955 within440/180/961/972;outsideRGBA/rows972+exact. Fit1542x1134foot771/1118,width360,height264.7471 uses solid bodyground1057 shared by alpha128/200. This is a flat raster assembly,not native geometry or reconstructed3D depth.

Canonical com_treasure has NO item interactions and ordinary Loot COM_TREASURE_1. The opt-in fixture adds only its exact title,Farmstead/no-item/allowlist membership;reversing these four edits reproduces HEAD. All18old cases,PreviewSupply,KeyRewardChest,Input/Verify/snapshot tail,ownership,no-Persist and no-Resolution guards retain. Actual opaque click,padding,inactive used/reload and unchanged inventory,party,RNG,quest and map pass beside four native heroes. No loot resolver,supply consumption,persistence,live DLC activation or natural encounter is claimed.

Fresh frozen current HEAD plus one owned QA delta passes host-only Release0errors/3existing warnings.470tracked inputs are Git-blob verified;469non-QA inputs match accepted435/419. Unchanged419 Core output is a compiler reference only,BuildProjectReferences=false/Deploy=false,never installed.297UI tests rerun on the exact419 assembly after source/test/data equivalence;24artifact tests pass. No new Core/UI-test compile claim. Actual installedCore367 parses86IDs71pairs and retains all old85entries70records140PNGs,effective presentations,messages,fallbacks and protected owner.

Only host436DLL/PDB are installed while closed;Core367,live67art,data andconfig remain exact. New crystal-barrel design passes two Farmstead/four-hero closed/used frames with full no-item/padding/inactive/reload assertions. Default NO-ID Wine Crate passes five repeat Courtyard/antivenom DropDISPATCH frames. Ordinary design-flag-ABSENT ward quest GUI passes two repeat frames,wrong ordinary supply rejection,proper quest lantern progress1/3/noRNG. All nine images are reviewed. Exact owned PIDs42668/43632/41472 close only AFTER retained matching fullPASS/review. Installer and three stages consumed,no armed restore. Two new and seven repeat frames count ONEidentity/ONEpainting.

ActualCore367 fully parses31847bytes of the original Treasure skeleton. Idle reference succeeded before the first helper rejected missing investigated;that helper is consumed. The actual zero-duration used animation is investigate,rendered separately once. Both proper references are retained and reviewed;no setup-pose anatomy assumption or original-source regeneration. Related storage maintenance replaces46byte-identical completed67-85host/Corebin/objDLL/PDB paths with verified hardlinks,retaining every path/byte and freeing about20.9MB. No source,art,export,game,save or journal is touched. Shrew/Mildred departed-state and estate-blood input dependencies remain honest;no empty-art guard is weakened. Source393-399Core features remain undeployed and production remains base-only.

LATEST435: FARMSTEAD SPADE-MARKED MOUND ACCEPTED
Round435 accepts com_party_stress_heal as the Spade-marked glimmering mound Farmstead DLC DESIGN. Coverage is85of97 identities:58base,8quest,19DLC designs,70distinct pairs140PNGs PRIVATE. Twelve required identities remain:2base,2quest,8DLC. Live gameplay art stays67identities56pairs112PNGs.

The complete retained forest_dungeon_interior_rocks_01 FBX keeps all249vertices206triangles249UVs,full2048paint and originalRGB0.475tint. This larger rooted grey heap is a new composition,not the accepted hero-stress painting. Only the missing physical spade is generated this round,ONCE:original1024x1536RGBA/alpha0..254 remains intact. Two full-bitmap instances of the original434teal-nodule component are reused without generation. All three cards use workingRGBx0.55 at native depth. Used removes only the two nodule cards;the native heap,roots and spade stay fixed. This adapted spent cue does not reproduce the original burst or spade movement.13254pixels change within250/744/848/830,inside the union of projected domains168/698/498/865 and602/698/932/865. OutsideRGBA and rows865 onward are exact. The1294x934fit uses solid ground edge880,foot647/918,width360,height259.8454. Cull2/clip0.5 is modeled,not full Unity lighting. No native export or source repaint was repeated.

Canonical com_party_stress_heal has NO item interactions and ordinary Effect StressHealParty COM. The spade is part of the prop,not an invented shovel requirement. The opt-in fixture adds only its exact title,Farmstead/no-item/allowlist membership;reversing these four edits reproduces HEAD. All17old cases,PreviewSupply,KeyRewardChest,Input/Verify/snapshot tail,ownership,no-Persist and no-Resolution guards retain. Actual opaque click,padding,inactive used/reload and unchanged inventory,party,RNG,quest and map pass beside four native heroes. No stress healing,resolver,loot,persistence,live DLC activation or natural encounter is claimed.

Fresh frozen current HEAD plus one owned QA delta passes host-only Release0errors/3existing warnings.470tracked inputs are Git-blob verified;469non-QA inputs match accepted434/419. Unchanged419 Core output is a compiler reference only,BuildProjectReferences=false/Deploy=false,never installed.297UI tests rerun on the exact419 assembly after source/test/data equivalence;24artifact tests pass. No new Core/UI-test compile claim. Actual installedCore367 parses85IDs70pairs and retains all old84entries69records138PNGs,effective presentations,messages,fallbacks and protected owner.

Only host435DLL/PDB are installed while closed;Core367,live67art,data andconfig remain exact. New party-stress design passes two Farmstead/four-hero closed/used frames with full no-item/padding/inactive/reload assertions. Default NO-ID Wine Crate passes five repeat Courtyard/antivenom DropDISPATCH frames. Ordinary design-flag-ABSENT ward quest GUI passes two repeat frames,wrong ordinary supply rejection,proper quest lantern progress1/3/noRNG. All nine images are reviewed. Exact owned PIDs37696/42748/41148 close only AFTER retained matching fullPASS/review. Installer and three stages consumed,no armed restore. Two new and seven repeat frames count ONEidentity/ONEpainting.

Original-source433party-stress anatomy and434whole-root exports/views are reused. The original434nodules are components in two paintings,not two newly generated designs. Forest stone_arch_01 remains an unsuitable wall/header for the circular Standing Stone gate. Shrew/Mildred departed-state and actual estate-blood input dependencies remain explicit;no empty-art guard is weakened. Existing source393-399Core features remain undeployed and production remains base-only. No fabricated spawns,IDs,probabilities,genericNothing or Summon results are introduced.

LATEST434: FARMSTEAD GLIMMERING STONE MOUND ACCEPTED
Round434 accepts com_hero_stress_heal as the Glimmering stone mound Farmstead DLC DESIGN. Coverage is84of97 identities:58base,8quest,18DLC designs,69distinct pairs138PNGs PRIVATE. Thirteen required identities remain:2base,2quest,9DLC. Live gameplay art stays67identities56pairs112PNGs.

The COMPLETE native forest_dungeon_interior_rocks_03 FBX retains144vertices111triangles144UVs,full2048paint and originalRGB0.475tint in both states. Exact existing full native paint is reused;geometry exported once from the complete root rather than one of77static-batched cache instances. This is an adapted low grey pitted stone heap,not a literal organic copy of the original mound. Only the missing three teal nodules/root collars are generated,ONCE. Original1774x887RGBA/alpha0..255 remains intact on one four-vertex card at native depth,workingRGBx0.55. Used hides only this local growth,not the stone body;the canonical bursting animation is not claimed.29292pixels change within354/535/670/740,inside projected domain196/458/828/776. OutsideRGBA and rows780 onward remain exact. Fit1326x833foot663/817,width280,height175.8974 uses solid native ground edge821,shared by alpha128/200. Cull2/clip0.5 is modeled,not the full Unity lighting shader.

Canonical com_hero_stress_heal has NO item interactions and ordinary Effect StressHealSelf COM. The opt-in fixture adds only its exact title,Farmstead/no-item/allowlist membership;reversing these four edits reproduces HEAD exactly. All16old cases,PreviewSupply,KeyRewardChest,Input/Verify/snapshot tail,ownership,no-Persist and no-Resolution guards retain. Opaque click,padding,inactive used/reload and unchanged inventory/party/RNG/quest/map pass beside four native heroes. No stress healing,resolver,loot,persistence,live DLC activation or natural encounter is claimed.

Fresh frozen current HEAD plus one owned QA delta passes host-only Release0errors/3existing warnings.470tracked inputs are Git-blob verified;469non-QA inputs match accepted433/419. Unchanged419 Core output is a compiler reference only,BuildProjectReferences=false/Deploy=false,never installed.297UI tests rerun on the exact419 assembly after linked source/test/data equivalence;24artifact tests pass. No new Core/UI-test compile claim. Actual installedCore367 parses84IDs69pairs and retains all old83entries68records136PNGs,effective presentations,messages,fallbacks and protected owner.

Only host434DLL/PDB are installed while closed;Core367,live67art,data andconfig remain exact. New mound passes two Farmstead/four-hero closed/used frames with full no-item/padding/inactive/reload assertions. Default NO-ID Wine Crate passes five repeat Courtyard/antivenom DropDISPATCH frames. Ordinary design-flag-ABSENT ward quest GUI passes two repeat frames,wrong ordinary supply rejection,proper quest lantern progress1/3/noRNG. All nine images are reviewed. Exact owned38604/38328/36380 close only AFTER retained matching fullPASS/review. Installer and three stages consumed,no armed restore. Two new and seven repeat frames count ONEidentity/ONEpainting.

All four complete forest stone roots and eight native reference views are retained. Other two heaps remain unselected;stone_arch_01 is a masonry wall/header fragment,not a freestanding circular gate,so it is not selected for com_standingstone. New original-source CPU Shrew references fully parse100157/92575bytes:hooded kneeling burgundy humanoid and distinct green-coated,wigged,beaked elder. Proper investigated terminal poses are fully transparent for BOTH figures;investigate-t0 is not the used state. These are source references only,no new Shrew painting or native gameplay. Both canonical item rows use the_blood#estate with distinct Tweights2/3;future normalization,input and legitimate departed-figure art support need deliberate review,not generic blood/no-item assumptions or weakened empty-art guards.

LATEST433: FARMSTEAD HARVEST SIGN DESIGN ACCEPTED
Round433 accepts com_party_health_heal as the Harvest sign and produce tub Farmstead DLC DESIGN. Coverage is83of97 identities:58base,8quest,17DLC designs. The PRIVATE catalog has68distinct pairs136PNGs. Fourteen required identities remain:2base,2quest,10DLC. Live gameplay art stays67identities56pairs112PNGs.

The new composition preserves the audited1275-vertex/1404-triangle native tub/full2048paint and a COMPLETE563-vertex/562-triangle native wooden sign/full1024paint. All native UVs,paint,tint and rigid body geometry retain. Existing391tub and432sign exports/audits/views are reused without native export. The sign rises from the rear of the vessel as an adapted harvest marker. Only the distinct red tomato,kale,leek,beet and wheat stock is generated,ONCE. Original1681x936RGBA/alpha0..255 stays intact;one four-vertex card uses its entire bitmap with workingRGBx0.65 at real native depth. Native front planks supply occlusion. Used hides only this produce;all1838native vertices/1966triangles,tub,hoops,sign and feet remain fixed. This is not the original post-collapse animation.78022pixels change within204/431/837/724,inside projected domain170/413/854/796. OutsideRGBA and rows800 onward stay exact. The686x932fit uses solid native front-foot edge964,shared foot343/916,width294.4206,height400;alpha128/200 share the same source ground edge.

Actual canonical com_party_health_heal has NO item interactions and ordinary Effect HealParty COM. The exact opt-in case adds its title and explicit Farmstead/no-item/allowlist membership only. Reversing these four edits reproduces current HEAD exactly. All15old cases,PreviewSupply,KeyRewardChest,Input/Verify/snapshot tail,ownership,no-Persist and no-Resolution guards retain. Actual opaque click,padding rejection,inactive used and reload pass beside four native heroes with unchanged inventory,party,RNG,quest and map. No healing,resolver,loot,persistence,live DLC integration or natural encounter is claimed.

Fresh frozen current HEAD plus one owned C#delta passes host-only Release0errors/3existing warnings.470tracked inputs are Git-blob verified;469non-QA inputs match accepted432/419. Core compiler references are unchanged419 output,BuildProjectReferences=false/Deploy=false,never installed.297UI tests rerun on the exact prior419 assembly after linked source/test/data equivalence proof;24artifact tests pass. No new Core or UI-test compile claim. Actual installedCore367 parses the full83-ID68-pair catalog and retains all old82entries67records134PNGs,effective names/messages,fallbacks and protected owner. No source-owner aliases are inherited.

Only host433DLL/PDB are installed while closed;Core367,live67art,data andconfig remain exact. New party-health design passes two Farmstead/four-hero closed/used frames and full no-item/padding/inactive/reload assertions. Default NO-ID Wine Crate passes five repeat Courtyard/antivenom DropDISPATCH frames. Normal design-flag-ABSENT ward quest GUI passes two repeat frames,wrong ordinary supply rejection,proper quest lantern drag/drop,progress1/3/no interactionRNG. All nine images are reviewed. Exact owned40840/18636/38364 close only AFTER retained matching fullPASS/review. All three stages and installer are consumed,no armed restore. Two new and seven repeat frames count ONEidentity and ONEpainting.

New actualCore367 CPU idle/investigate references fully parse original hero-stress1597bytes and party-stress1825bytes. They show grey punctured/rooted mounds with teal nodules and a larger mound with a spade;investigation ruptures them with teal flow. They are not generic crystal obelisks or native-gameplay acceptance. References and limited retained metadata queries are complete;no stress body,pair or binding is selected. ActualCoM context remains farm. All previous native/art/classic/owner fallbacks retain.

LATEST432: FARMSTEAD FRESH PRODUCE DESIGN ACCEPTED
Round432 accepts com_hero_health_heal as the Fresh produce tub Farmstead DLC DESIGN. Coverage is82of97 identities:58base,8quest,16DLC designs. The PRIVATE catalog has67distinct pairs134PNGs. Fifteen required identities remain:2base,2quest,11DLC. Live gameplay art stays67identities56pairs112PNGs.

The tub reuses the audited native1275-vertex/1404-triangle body, five complete wood/hoop groups from the2121-vertex/2603-triangle chirurgeon bucket source. All seven original flesh groups stay excluded. Native positions,UVs,full2048paint,tint and Cull2 remain;the accepted Shroud brine painting and its water are not relabelled or changed. Only the missing blue-green cabbage/carrot/wheat component is generated,ONCE. Its original1774x887RGBA and alpha0..255 remain intact,with full prompt/reference hashes. One four-vertex alpha card uses the entire bitmap at real native depth and explicit workingRGBx0.65. Native front planks determine occlusion. The first placement was too high and rejected;only the component center lowered0.35native units. Final v02 changes97073pixels inside156/129/942/507,within projected domain75/98/949/538. OutsideRGBA and rows540 onward remain exact. Used removes only the produce and is RGBA-exact to the retained native empty-body reference. The1172x834fit keeps foot586/818,width300,height213.4812 and the prior solid native ground/body landmarks.

Actual canonical com_hero_health_heal has NO item interactions and ordinary Effect HealSelf COM. The exact opt-in design case adds its title and explicit Farmstead/no-item/allowlist membership only. All14old cases,PreviewSupply,KeyRewardChest,Input/Verify/snapshot tail,ownership,no-Persist and no-Resolution guards retain. The private fixture proves opaque click,padding rejection,inactive used state and reload beside four native heroes with unchanged inventory,party,RNG,quest and map. It does not call healing,resolver,loot or persistence. This is design acceptance,not live DLC integration,natural availability or canonical HealSelf gameplay.

Fresh frozen current HEAD plus one owned C#delta passes host-only Release0errors/3existing warnings. All470tracked inputs are Git-blob verified;469non-QA inputs match accepted431/419. Core compiler references remain unchanged419 output with BuildProjectReferences=false/Deploy=false and are never installed.297UI tests rerun on the exact prior419 assembly after linked source/test/data equivalence proof;24artifact tests pass. There is no new Core or UI-test compile claim. Actual installedCore367 parses the full82-ID67-pair catalog and retains all old81entries66records132PNGs,effective names/messages,fallbacks and protected owner. No source-owner result alias is inherited.

Only host432DLL/PDB are installed while closed;Core367,live67art,data andconfig remain exact. New hero-health design passes two native Farmstead/four-hero closed/used frames and full no-item/padding/inactive/reload assertions. Default NO-ID Wine Crate passes five repeat Courtyard/antivenom DropDISPATCH frames. Normal design-flag-ABSENT ward quest GUI passes two repeat frames,wrong ordinary supply rejection,proper quest eldritch-lantern drag/drop,progress1/3 and no interactionRNG. All nine images are reviewed. Exact owned33796/37496/39556 close only after retained matching fullPASS/review. All three stages and installer are consumed,no armed restore. Two new and seven repeat frames count ONEidentity and ONEpainting.

New proper actualCore367 CPU source-animation references fully parse hero-health1597bytes and party-health41872bytes. They are original-source CPU references,not new paintings or native gameplay. Party-health shows a GROUNDED produce basket with a tall sign/banner post behind it;the basket is NOT suspended. Investigate empties it and collapses the sign to the right. Earlier atlas-only suspended-basket shorthand was wrong. New limited produce/support queries reuse retained common372/farm502/city490 inventories. Two complete native destroyed-produce models527v488tri/238v270tri are dark broken brown/yellow heaps,unselected for intact healing cabbages. The complete563v562tri native signpost/full1024paint is a possible future party support,not selected. Six full-source views and exports are retained;do not repeat them or infer global source absence.

LATEST431: BOTH FARMSTEAD PROVISION DESIGNS ACCEPTED
Round431 accepts com_provisionbox_1 and com_provisionbox_2 as Farmstead DLC designs after five native visual and input frames per identity. Coverage is 81 of 97 identities: 58 base, 8 quest and 15 DLC designs. The private catalog has 66 distinct pairs and 132 PNGs. Sixteen required identities remain: 2 base, 2 quest and 12 DLC. The two new identities share ONE painting, as their original whole PNGs do. Live gameplay art remains 67 identities, 56 pairs and 112 PNGs.

The workbench body and provisions are generated raster art, with native painted wood used only as a reference. The single original component sheet was generated430 and remains unchanged, including alpha0..254. No generation, cropping or source study is repeated431. The new public recipe reads the existing body and provisions crops and reproduces the private430 closed/used pair RGBA-exact. The body stays at0/220; the stock scales uniformly by0.7 and sits at300/64 on the bare tabletop. Used removes only the topwares. Both cupboard doors, shelf, wood and feet stay fixed. The73596 changed pixels remain inside300/64/801/340; outside that card and all rows400 onward stay RGBA-exact. This is an adapted searched state, not a literal animation of the original cupboard doors. The new934x932 fit uses the fixed body span29..1129 and reviewed solid front-foot edge960, not faint alpha specks. Its foot is467/916, width320.6867 and full height320.

Both canonical IDs have real skeleton_key item sections, with Tweight1/Pweight4, and distinct ordinary COM_PROVISION_1/2 loot pools and messages. All source data is preserved. Their complete original PNGs are byte-identical; the private catalog explicitly binds both IDs to one new art object without changing aliases, validators or old owners. Each identity receives its own native session and five-frame review. The fixture adds only these two exact IDs, their titles, Supply.Key and the existing farm context/CoM CSV/windmill background. NoItemDesign and the four key-reward chest predicate remain exact. All twelve old cases, ownership, no-Persist, no-Resolution and gameplay snapshot guards retain. Actual skeleton_key DropDISPATCH is tested with unchanged inventory, party, RNG, quest and map. No key consumption, hidden-panel outcome, loot, natural availability or live DLC integration is claimed.

A fresh frozen current HEAD plus one owned C#delta passes host-only Release with0errors and3existing warnings. All470 tracked inputs are Git-blob verified;469 non-QA inputs match accepted429/419. Core compiler references remain unchanged419 output, BuildProjectReferences=false and Deploy=false; no Core DLL is installed. All297 UI tests rerun on the exact prior419 assembly after source/test/data equivalence proof;24 artifact tests pass. There is no new Core or UI-test compile claim. Actual installed Core367 parses the full81-ID/66-pair catalog and proves all old79 entries,65records,130PNGs, effective names/messages, fallbacks and protected owner exact. Both provision IDs resolve to the same art object, and their original whole-art source equality is checked independently.

Only host431 DLL/PDB are installed while the game is closed. Core367, live67 art, data and configuration remain exact. Each provision identity passes five Farmstead/four-hero frames covering closed, picked, actual key drop dispatch, inactive used and reload. The NO-ID default Wine Crate passes five repeat Courtyard/antivenom frames. Normal design-flag-ABSENT ward quest GUI passes two repeat frames, wrong ordinary supply rejection, proper quest eldritch-lantern drag/drop, progress1/3 and no interaction RNG. All seventeen frames are reviewed. Each exact owned PID closes only after retained matching fullPASS. All four stages and the installer are consumed, with no armed restore. Canonical DLC loot, key consumption and natural routes remain pending.

LATEST429: CRYSTALLINE FARMSTEAD HEARTH DESIGN ACCEPTED
Round429 accepts com_fireplace as a Farmstead DLC DESIGN after two native visual/input/state frames and full no-item/reload assertions. Coverage is 79 of 97 identities: 58 base, 8 quest and 13 DLC designs, with 65 distinct pairs/130 PNGs in the private catalog. Eighteen required designs remain: 2 base, 2 quest and 14 DLC. Live gameplay art remains 67 identities/56 pairs/112 PNGs.

The complete native stone hearth is1122 vertices/933 triangles with full2048 paint,UVs and white FBX tint. Its separately authored1562-vertex/2224-triangle meat renderer stays hidden in both states. Used hides ten WHOLE upper-chimney connected groups(579 vertices/512 triangles);543 lower-body vertices/421 triangles,ledge,arch and feet stay fixed. Source vertices,UVs and paint are never welded,cut or deformed. Only the missing teal crystal component was generated,ONCE,with actual canonical hearth and native-body references. Original1024x1536RGBA and alpha0..254 remain intact;the full bitmap is used on one uniformly scaled card at native depth,with working RGBx0.65. Native stone determines occlusion. Closed changes24385 component pixels within458/182/611/532;outside projected card404/120/680/612 is RGBA-exact to the native body reference. Used is RGBA-exact to the spent native-body reference. Complete state changes243757 pixels within300/66/826/605;rows625 onward remain exact. Public final recipe reproduces all four private references RGBA-exact. New736x1163 fit uses fixed lower-body geometry,foot368/1147,width253.1384,height400. No native paint re-export;the existing cache matches actual installed full2048RGBA.

The exact canonical identity com_fireplace belongs to the actual CoM farm context. Its ordinary Effect is use_item_firewood and it has NO item-interaction row. The explicit private fixture uses the real CoM CSV and windmill background,empty inventory,opaque click/padding and private used/inactive/reload only;no invented firewood drop or supply is used. NoItemDesign adds only this exact ID while preserving the four KeyRewardChest predicate and eleven previous case properties. Default Wine Crate stays Courtyard;cc_food_cart stays paired Foetor. Ownership,no-Persist,no-Resolution,inventory,party,RNG,quest and map guards retain. This is one visual/design identity,not natural availability,live DLC integration,firewood consumption,camping or canonical effect acceptance.

Fresh frozen current HEAD plus one owned C#delta passes host-only Release with0errors/3existing warnings.470 tracked inputs are Git-blob verified;469 non-QA inputs are identical prior428/419 inputs. Core compiler references remain unchanged419 output,BuildProjectReferences=false/Deploy=false,never installed.297 UI tests rerun on the exact prior419 assembly after source/test/data equivalence proof;24 artifact tests pass. No new Core or UI-test compile claim. Actual installed Core367 parses the full79-design/65-pair catalog;all old78 entries/64records/128PNGs,effective presentation,messages,fallbacks and protected owner remain exact. All original/native/generation/fit hashes retain.

Only host429 DLL/PDB are installed while the game is closed;Core367,live67 art,data andconfiguration remain exact. New com_fireplace passes two Farmstead/four-hero closed/used frames and full opaque picking,padding,no-item,inactive/reload/snapshot assertions. A fresh NO-ID default Wine Crate stage passes five repeat Courtyard/four-hero/antivenom DropDISPATCH frames. Normal design-flag-ABSENT ward quest GUI passes two repeat frames,wrong ordinary supply rejection,proper quest eldritch-lantern drag/drop,progress1/3 and no interaction RNG. All nine frames are reviewed;each exact owned PID closes only after retained matching fullPASS. Three stages and installer are consumed,no armed restore. Canonical firewood/DLC gameplay remains pending.

LATEST428: NATIVE SERVING STALL DLC DESIGN ACCEPTED
Round428 accepts cc_food_cart as a paired Warrens/Foetor DLC DESIGN after five native visual/input/state frames. Coverage is 78 of 97 identities: 58 base, 8 quest and 12 DLC designs, with 64 distinct pairs/128 PNGs in the private catalog. Nineteen required designs remain: 2 base, 2 quest and 15 DLC. Live gameplay art remains 67 identities/56 pairs/112 PNGs.

Tainted serving stall uses the COMPLETE native farm_foodcart_02 FBX: 1773 vertices/1455 triangles/1773 UVs, full native 1024 paint and white FBX tint. Existing full paint is reused from the exact cache after actual installed RGBA proof; geometry was exported once with zero skipped renderers. Both states retain every source vertex, UV and pose. Used hides only three whole food-stock groups (411 vertices/437 triangles); the fixed visible stall retains 1362 vertices/1018 triangles, including canopy, posts, body, barrels and feet. Components are exact-position-connected source groups, not arbitrary face masks or welded geometry. No generated art, repaint, body grade or DinnerCart reuse. Public guarded v02 reproduces v01 RGBA exactly; 32611 changed pixels stay within 450/430/862/579, and rows625 onward remain exact. Registered geometric floor stays 512.000008/906.721535. Fitted834x832 pair has foot417/816, width360.8654 and full height360. Native review confirms legible food, grounded barrel/crate feet, coherent muted native wood/plum canopy and a stable empty counter beside four heroes.

The canonical CC food cart belongs to Warrens. This private regional-only dd2_farm binding uses its existing paired Foetor context and explicit adapted name; classic/default/other-region bindings remain unchanged. The new unsaved fixture selects this exact canonical ID, its existing dd2_farm map key and the installed Foetor background, with Supply.Herbs. The ten prior Courtyard cases and default Wine Crate retain their prior context. No general region override, global guard, KeyRewardChest no-item predicate, owner/save/CheckUnchanged guard or canonical resolver is changed. Actual DrawProp alpha picking, padding rejection, medicinal-herbs DropDISPATCH, inactive used state and reload pass; inventory, party, RNG, quest and map remain unchanged. Canonical herbs P2/CS1 and ordinary loot/effect/Curse source rows are preserved. No supply consumption, loot, effect, natural encounter, live DLC integration or saved/controller/long-session acceptance is claimed.

Fresh frozen current HEAD plus one owned C# delta passes host-only Release with 0 errors and 3 existing warnings. All470 tracked inputs are Git-blob verified; 469 non-QA inputs are exact immutable prior inputs. Core compiler references remain unchanged419 output, with BuildProjectReferences=false and Deploy=false; no Core DLL is installed. All297 UI tests rerun on the exact prior419 compiled assembly after source/test/data equivalence proof; no fresh Core or UI-test compile claim. All24 artifact tests pass. Actual installed Core367 parses the full78-design/64-pair catalog; all old77 entries/63 records/126 PNGs, effective names/texts, fallbacks and protected owner remain exact. The recipient binds only dd2_farm. Native source/cache/art/fit hashes are pinned.

Only host428 DLL/PDB are installed with the game closed; Core367, live67 art, data and configuration remain exact. New food-cart design34600 passes five Foetor/four-hero frames. A fresh NO-ID default Wine Crate stage passes five repeat Courtyard/four-hero/antivenom DropDISPATCH frames, proving the old default context remains intact. A normal design-flag-ABSENT ward quest GUI stage passes two repeat frames, wrong ordinary supply rejection, proper quest eldritch-lantern drag/drop, progress1/3 and no interaction RNG. All twelve images are reviewed and each exact owned PID closes only after retained matching fullPASS. Three stages and the installer are consumed, with no armed restore. Source393-399 Core features remain undeployed.

LATEST427: TREASURE CHEST DLC DESIGN ACCEPTED
Round427 accepts cc_treasure_chest as a Courtyard DLC DESIGN after five native visual/input/state frames. Coverage is77of97 identities:58base,8quest and11DLC designs,with63 distinct pairs/126PNGs in the private catalog.20 required designs remain:2base,2quest,16DLC. Live gameplay art remains67identities/56pairs/112PNGs.

The existing complete368-vertex/256-triangle native coffer keeps its full2048 paint and the accepted Courtyard key-coffer material grade. Only its missing bronze heart/spade lid crest is generated,once,using the actual heirloom_chest atlas,native body and Courtyard references. The original1312x1199RGBA component and all alpha0..255 remain intact;UVwindow25/23/1234/1173 retains every nonzero alpha pixel. A66-vertex/32-strip applique follows the whole190-vertex/144-triangle lid hinge;178lower-body vertices stay fixed. Curved surface arc0.247311828 matches source aspect at native width0.26,theta span1.125797775. Component working RGBx0.65 is explicit. Closed changes17972 pixels inside58750pixels/5.6038% domain300/390/550/625;outsideRGBA,alpha and rows625 onward stay exact. Both native body references match the accepted key coffer exactly;used is RGBA-exact to its open body,with the crest naturally facing away. New986x840 fit reuses fixed body landmarks,foot493/824,width300,height255.5781;its used PNG is byte-exact to the accepted key-coffer used image.

This is one distinct crest painting for the canonical cc_treasure_chest,whose sprite is heirloom_chest,not the plain key-reward chest or red trinket medallion. The unsaved fixture adds only its title,Supply.Key and explicit ID allowlist. All nine previous cases,the four KeyRewardChest no-item predicate and ownership/save/region/resolution guards retain. Actual alpha picking,padding rejection,skeleton_key DropDISPATCH,inactive used and reload pass beside four native heroes;inventory,party,RNG,quest and map remain unchanged. Canonical skeleton_key H2/A1 and ordinary A/T/G source data are preserved,with no percentage-column reinterpretation. No key consumption,loot,resolver,natural encounter,live DLC activation,saved/controller/long-session acceptance is claimed.

Fresh frozen current HEAD plus one owned C#delta passes host-only Release0errors/3existing warnings.470 tracked inputs are Git-blob verified;469 non-QA inputs are exact426 immutable hardlinks. Core compiler references are unchanged419 output,BuildProjectReferences=false/Deploy=false,never installed.297 UI tests rerun successfully on the exact prior419 compiled assembly after proving all linked source/tests/data unchanged;no fresh Core/UI-test compile claim.24 artifact tests pass. Actual installed Core367 parses all77designs/63pairs,retaining old76entries/62records/124PNGs,effective presentation,texts,context fallbacks and protected owner. Canonical source/native cache/original generated component hashes retain;no native export repeated.

Only hostDLL/PDB427 are installed while the game is closed;Core367,live67art,data andconfig remain exact. Native treasure17184 passes five Courtyard/four-hero frames. Normal design-flag-ABSENT ward quest GUI24284 passes two repeat frames,wrong ordinary supply rejection,proper quest eldritch-lantern drag/drop,progress1/3 and no interaction RNG. All seven images are reviewed;both exact owned PIDs close only after retained matching fullPASS. Both native stages and installer are consumed,no armed restore. No new gameplay IDs,spawns,probabilities,global region guards,classic/live bindings or protected owner factory changed. Source393-399Core features remain undeployed.

LATEST426: TRINKET CHEST DLC DESIGN ACCEPTED
Round426 accepts trinket_chest as a Courtyard DLC DESIGN after five native visual/input/state frames. Coverage is 76 of 97 identities:58 base,8 quest and10 DLC designs,with62 distinct pairs/124 PNGs in the private accepted catalog.21 required designs remain:2 base,2 quest and17 DLC. Live gameplay art remains67 identities/56 pairs/112 PNGs.

The complete368-vertex/256-triangle native camp coffer retains its painted wood and iron. All190 lid vertices/144 triangles hinge together;178 lower-body vertices stay fixed. Six underside faces reuse native plank UVs. Only the missing gold radial crest and crimson drop were generated420,once. Its66-vertex/32-strip applique follows the same lid and turns away naturally when opened;used is RGBA-exact to the native body reference. The original1536x1024 RGBA component,including alpha0..254,is retained unchanged. Public rendering424 reproduces all four420 references exactly:24485 crest pixels change inside the63800-pixel/6.0844% bounded domain;outside RGBA and rows620 onward remain exact. Existing986x840 fit,foot493/824,width300,height255.5781 is reused without refitting. Native review confirms readable crest,grounded feet,fixed lower planks/latch and a stable open chest beside four heroes.

The opt-in unsaved design fixture adds only the canonical trinket_chest title,Supply.Key and explicit ID allowlist. The eight prior cases and four key-reward chests' no-item predicate remain unchanged. Actual DrawProp alpha picking,padding rejection,skeleton_key DropDISPATCH,used inactivity and reload pass across five frames. Inventory,party,RNG,quest and map snapshots retain;the fixture never consumes the key or resolves loot. Canonical trinket and treasure skeleton_key rows Hweight2/Aweight1 remain distinct from ordinary trinket T_CC. Canonical DLC mechanics,live integration,natural encounters,saved/controller/long-session QA are pending. No global region guard,spawn,probability,classic/live binding or protected FadedMemory factory changed.

A fresh frozen current HEAD plus one owned C# delta passes host-only Release with0errors/3 existing warnings. All470 tracked inputs are Git-blob verified;469 non-QA inputs match419 and are immutable hardlinks. Unchanged private419 Core output is a compiler reference only:BuildProjectReferences=false,Deploy=false;it is never installed.297 UI tests rerun successfully on the exactly restored prior419 compiled assembly,with all linked source/tests/data proven unchanged;this is not a new UI-test compile.24 artifact tests pass:18 pipeline plus three2-test component suites.1350 Core tests remain the prior unchanged-source proof,no fresh Core build/test claim. Actual installed Core367 parses76 designs/62 pairs and retains all old75 entries/61 records/122 PNGs,effective presentations,context fallbacks and protected owner. An initial null-string probe assertion was corrected to reflection invocation because PowerShell coerces null string arguments;no product check was weakened. The initial empty test-name filter claimed no tests;the correct component suites subsequently pass.

Closed installation changes only hostDLL/PDB to426;Core367,live67 art,data and config remain exact. Native trinket24468 passes5 Courtyard/four-hero frames;design flag absent,ward quest GUI31388 passes2 repeat frames,wrong ordinary supply rejection,proper quest eldritch-lantern drag/drop,progress1/3 and no interaction RNG. Both exact owned PIDs close only after matching retained fullPASS and image review. Installer and both native stages are consumed,no armed restore. Fresh verification preserves44 foreign raw files/journals and all installed/private/canonical/native/art inputs. No generation,extraction,render or refit426. Source393-399 Core APIs remain committed/tested but undeployed.

Related storage work retains every path and byte.115 old completed host/Core bin/obj paths beforev67 are recoverable in a verified3.80MB ZIP with per-file hashes;current419 output and417 backup stay loose.163 byte-identical completed private PNG paths,including frozen build data and art references,are replaced by verified hardlinks;native-export and game-fixture targets are excluded. This new scope frees about241MB beyond the prior pack-only dedup. Source code,game files,saves,exports and journals are untouched. Do not rebuild immutable linked trees or treat archived old loose outputs as lost evidence.

LATEST423: FOUR COURTYARD KEY-REWARD CHEST DESIGNS ACCEPTED
Round423 accepts four canonical Courtyard key-reward chest identities as DLC DESIGNS after separate native visual/input reviews. Coverage is75of97:58base,8quest and9DLC designs,with61distinct pairs122PNGs in the private catalog.22required designs remain2base,2quest,18DLC. Live gameplay art remains67IDs56pairs112PNGs.

One complete native camp coffer painting is shared by redkey_heirloom_chest,bluekey_heirloom_chest,greenkey_heirloom_chest andyellowkey_heirloom_chest,matching their canonical shared unlocked_strongbox sprite. The complete368vertex256triangle body,UVs and full2048paint retain. All190lid vertices/144triangles rotate together;178lower-body vertices stay fixed. Six underside faces reuse native plank UVs. Courtyard yaw195 and RGB0.30/0.50/0.55 suit the red-green stone setting. Public renderer reproduces the reviewed raw pair exactly;fit986x840,foot493/824,width300,height255.5781. Native review confirms grounded feet,readable dark wood/iron,a complete opening lid and fixed lower planks/latch. No generation,extraction,render or refit was repeated423;four identities add one painting.

These four curios AWARD canonical KEY_1red/KEY_4blue/KEY_3green/KEY_2yellow and have NO item interactions. Separate two-frame cases pass actual DrawProp opaque click,padding rejection,private used/inactive state and reload beside four native heroes,without an invented required key or supply drop. Design sessions never resolve curios,award loot or consume items;inventory,party,RNG,quest and map snapshots retain. Canonical DLC mechanics,runtime activation,natural encounters,saved/controller/long-session QA remain separate and pending. No global region guard,probability,spawn,classic/live binding or protected owner changes.

The retained red case passed before the28October launch limit and was already exited at guarded closure;no process was killed there. After20:30UTC,blue/green/yellow separately passed and their exact owned PIDs closed only after retained fullPASS and both image reviews. The design-flag-ABSENT ward quest-lantern GUI regression passes two repeat frames,wrong ordinary supply rejection,actual quest item drag/drop,progress1/3 and no interaction RNG. Eight design frames cover four identities;two normal regression frames add no coverage. This round reused exact candidate host419 with no build or deployment. Prior419 Release0errors/3existing warnings,297fresh UI/24artifact tests and1350Core tests rerun on the unchanged prior417 assembly retain;this is not a fresh423 compile. Prior actual Core367 full75catalog and old71 entries60pairs120PNG/effective presentations/fallbacks/owner comparisons retain. Fresh current hashes verify127installedtargets,122prioracceptedprivate and124newprivate targets,39sourceinputs,canonical/native/art/draft inputs and44foreign raw files. Source393-399Core features remain undeployed.

The corrected future trinket draft remains private and unexecuted. BOTHtrinket_chest andcc_treasure_chest have real skeleton_key rows Hweight2/Aweight1;older no-item trinket drafts are rejected. Use only v72 CurioDesignPreview.trinket-key-PRIVATE-DRAFT-v02.cs after fresh currentHEAD review. The420native coffer plus one generated missing crest is unaccepted;reuse retained original/source/fit without regeneration. Future trinket needs public exact reproduction,deliberate full76candidate62pair catalog,proper build/checks,real key DropDISPATCH five native frames and normal regression. No private DLL copying or weakened ownership/region guards.

LATEST418: VAMPIRE BONE PILE DLC DESIGN ACCEPTED
Round418 accepts cc_bone_pile as a DLC DESIGN after five actual native Courtyard/four-hero frames. Visual/catalog coverage is71of97:58base-runtime,8quest-runtime,5DLC-design;26required designs remain2base,2quest,22DLC. The private accepted catalog has60pairs120PNGs. Live gameplay art remains accepted41167IDs56pairs112PNGs;DLC designs remain private visual bindings.

The complete native dry bone pile retains122vertices142triangles/122UVs/full1024paint through the existing768bitmap from411. All four prior native source views were inspected as repeats;no new extraction or body render. Its human skulls lack the canonical upper vampire/insect mandible cue,so ONLY that upper skull/short spine was generated once with actual source/CCatlas/Courtyard references. The public assembler places that component BEHIND the complete native pile. All opaque native pixels remain exact;used is whole-native-body RGBA EXACT. Componentcrop115/150/1215/1188,240x226at270/90;RGBx0.75 applies only to generated component for matching bone material. Ungradedv01 was unselected;0.60too dull. Same768canvas,28177domainpixels/23845changes270/90/510/300;outsideRGBA and rows316+exact. Fit1378x985foot689/969,width300/fullheight214.4412. Native frames show a grounded grey bone mound,readable upper vampire skull/crimson mandibles and a stable searched pile.

This is DESIGN acceptance only. Actual DrawProp alpha click/padding rejection,bandage Drop DISPATCH,inactive used state and reload pass beside four native heroes. No canonical resolver,supply consumption,loot,Bleed,Curse,Summon or natural encounter is claimed. The canonical the_blood#estate->egg_cluster_1 Summon route remains unimplemented. Exact IDs/weights/messages remain unchanged. The opt-in unsaved fixture adds only explicit cc_bone_pile to Wine/Hive/Bloodflower cases,with Wine default. Ownership,no-Persist/no-resolution/private-root and unchanged gameplay snapshots retain. No global region guard,spawn,gameplayID,probability,classic/live binding or protected FadedMemory factory changed.

This round reuses the exact installed candidate host417, with no rebuild, deployment, generation, extraction or refit. Prior417 frozen CURRENT HEAD plus one owned C# delta passed Release with zero errors and three existing warnings, 1350 Core tests, 297 UI tests and 24 artifact tests. All 470 inputs were Git-blob verified, including 469 identical hardlinks; no foreign C# was built. Current fresh baseline verifies 127 installed targets, 120 accepted private targets, 122 candidate private targets, all source/native/art inputs and 44 foreign files. Prior actual Core367 full71-ID catalog comparison retains all old70 entries,59records118PNGs,effective presentation,messages,fallbacks and protected owner. Fresh isolated replay now passes five design frames. Design flag absent, the canonical ward quest-lantern GUI rejection/progress1/3/noRNG regression passes two repeat frames. Exact owned processes close after retained matching fullPASS and visual review. The original1912 exited before any design frame; cause remains unestablished and no agent killed it. No pending forced-close approval is needed for that exited process. Source393-399 Core features remain undeployed.

Original417 startup remains INCOMPLETE with preserved logs and zero captures; acceptance uses fresh418 isolated evidence only. The separate four-key-chest source plan proves actual shared unlocked_strongbox sprites and ordinary KEY_1red/KEY_4blue/KEY_3green/KEY_2yellow rewards,with NO item interactions. These chests award keys;do not invent colored locks or required-key supplies. No chest design accepted. Pickup_chest is a4v2tri UI-icons card;academic_cache is a complete4179v3154complex hanging assembly,still unselected. Related new accepted65/66 cold-build dedup436files retains allpaths/bytes and frees30629888bytes;no game/save/sourceexport/journal/unrelated path touched.

LATEST416: BLOODFLOWER DLC DESIGN ACCEPTED
Round416 accepts cc_bloodflower as a DLC DESIGN after five actual native Courtyard/four-hero frames. Visual/catalog coverage is70of97:58base-runtime,8quest-runtime,4DLC-design;27required designs remain2base,2quest,23DLC. The private accepted catalog has59pairs118PNGs. Live gameplay art remains accepted41167IDs56pairs112PNGs;DLC designs remain private visual bindings.

The complete active forest_bush01 native leaf body retains520vertices528triangles520UVs/full1024paint and actual FBX0.85000002384tint. Actual installed source arrays and decoded fullpaint match the existing cache exactly;no geometry/paint export repeated. Twelve Courtier plant views showed unsuitable bare thorn/cattail cards;three complete forest bush views identified the broad leaf body. Arena-white initial studies were not selected:the base FBX0.85tint is explicit. Only the three missing crimson drooping flowers and thorn stems were generated,one built-in call with actual source/atlas/Courtyard references. One alpha card sits inside complete native leaves,so real depth buries stems. Used hides only that sprig and is RGBA EXACT to the complete native leaf study. Raw1024pair49721changes within194274domainpixels18.5274%,bounds267/246/757/565;alloutsideRGBA and rows750+exact. Fit1100x860foot550/844,width300/fullheight234.5455. Native frames show readable crimson flowers and a grounded native leaf clump;used retains all leaves and footprint.

This is DESIGN acceptance only. Actual DrawProp alpha click/padding rejection,shovel Drop DISPATCH,inactive used state and reload pass beside four native heroes. No canonical resolver,supply consumption,loot,stress,Disease,Curse or natural encounter is claimed. The exact canonical CSV regioncellRuins remains unchanged;Courtyard is an explicit owning-DLC art review context,not an invented route. The unsaved fixture adds only reviewed cc_bloodflower to Wine/Hive cases,with Wine still default. Ownership,no-Persist/no-resolution/private-root and gameplay snapshot guards retain. No global region guard,spawn,gameplayID,weight,probability,classic/live binding or protected FadedMemory factory changed.

Fresh frozen CURRENT HEAD plus one explicit owned C# delta passed Release0errors/3priorwarnings,FULL1350Core297UI and24artifact checks.470frozen inputs Gitblob verified;469identical hardlinks,no shared44foreign C# built. Actual installed Core367 parses70private designs59pairs with allold69entries58records116PNGs/effective presentation/messages/fallbacks exact. Closed installation changed only hostDLL/PDB to416;Core367/data/config/live67pack exact. Design flag absent,ward canonical quest-lantern GUI/rejection/progress1/3/noRNG regression passes2repeatframes. Exact owned32156/32856 close only after retained matching fullPASS and visual review. Source393-399Core features remain undeployed;44foreign/rawjournal prefixes preserved.

LATEST415: HIVE DLC DESIGN ACCEPTED
Round415 accepts cc_hive as a DLC DESIGN after five actual native Courtyard/four-hero frames. Visual/catalog coverage is69of97:58base-runtime,8quest-runtime,3DLC-design;28required designs remain2base,2quest,24DLC. The private accepted catalog has58pairs116PNGs. Live gameplay art remains accepted41167IDs56pairs112PNGs;Hive and Wine Crate designs are private visual bindings only.

The grounded perforated papery Hive body was genuinely missing from the inspected native sources. Two complete cached native background egg cards were reviewed and rejected as shallow red-egg silhouettes,not a physical hive shell;the farm hive VFX has no static body. No accepted egg extraction/generation was repeated or relabeled. Two built-in imagegen calls produced an original body and a burned-cap donor with actual Hive/Courtier paint/Courtyard references. Original canvases1383x1137 remain retained. A guarded local cap composition changes135931pixels inside298809pixels/19.00% domain;all RGBA outside and raw rows440+ remain exact,including lower mouths,sap,fibers and ground. Public recipe reproduces the reviewed pair exactly. Fit934x932,foot467/916,width300/fullheight299.3576. Native frames show a legible compact grounded mound and locally charred open cap with fixed lower anatomy.

This is DESIGN acceptance only. Actual DrawProp alpha click/padding rejection,torch Drop DISPATCH,inactive used state and reload pass beside four native heroes. No canonical resolver,supply consumption,loot,Bleed,torch outcome,Curse or natural encounter is claimed. The opt-in unsaved fixture now permits only explicit canonical cc_hive/cc_wine_crate Courtyard cases;Wine remains the default. It retains session ownership,no-Persist/no-resolution guards,private art roots and unchanged gameplay snapshots. No global region guard,spawn,ID,weight,probability,classic/live binding or protected FadedMemory factory changed.

Fresh frozen CURRENT HEAD plus one explicit owned C# delta passed Release0errors/3priorwarnings,FULL1350Core297UI and24artifact checks.470frozen inputs are Git-blob verified;469identical inputs hardlinked,no shared foreign C# built. Actual installed Core367 parses69private designs/58pairs with all old68entries57records114PNGs/effective names/messages/fallbacks exact. Closed installation changed only hostDLL/PDB to415;Core367/data/config/live67pack remain exact. Design flag absent,ward quest-lantern GUI/rejection/progress1/3/noRNG regression passes2repeatframes. Owned30892/10756 closed only after retained matching fullPASS and visual review. Source393-399Core features remain undeployed.44foreign raw bytes are preserved;related immutable cold-build dependency dedup retained1435replaced paths/bytes and freed102686720bytes.

LATEST413: WINE CRATE DLC DESIGN ACCEPTED
Round413 accepts cc_wine_crate as a DLC DESIGN after actual Courtyard visual/input QA beside four native heroes. Visual/catalog coverage is68of97:58base-runtime,8quest-runtime,2DLC-design;29required designs remain2base,2quest,25DLC. Installed gameplay catalog remains67IDs/56pairs112PNGs. The accepted Wine Crate design stays in a private68-design/57-pair114-PNG catalog,not the live game pack.

The complete native open crate keeps1040vertices,724triangles,1040UVs,full2048paint and original0.454tint. Only the three-bottle alpha card was generated412;no generation/export/render/refit repeated413. Native depth places bottles behind front slats;used hides only the generated card. Public raw pair reproduces exactly,104237local pixel changes/9.94%,outside projected card and rows820+exact. Fit1152x1008,foot576/992,width300/fullheight262.5 retained. Five real native frames show legible bottles,grounded native crate,alpha picking/padding rejection,actual Drag.Source/Drop dispatch,inactive used state and reload.

This is DESIGN acceptance only. No canonical resolver result,supply consumption,loot,effect,Curse or natural encounter is claimed. The explicit opt-in transient fixture uses existing cc_wine_crate and canonical Courtyard background,reads only a private full art catalog and starts the existing native host for four heroes. It blocks persistence and resolution only for its own unsaved session. It changes neither gameplay state nor original classic/default/regional presentation. No new spawn,gameplayID,regionmapping,probability or protected-owner factory change.

Fresh frozen CURRENT HEAD plus one explicit owned QA source passed Release0errors/3priorwarnings,FULL1350Core and297UI.469frozen inputs checked against Git blobs;461archive CRLF conversions only. Initial one missing nativecatalog fixture was corrected with an exact installed fixture hardlink;no checks weakened.44foreign WIP was not built. Deliberate closed installation changed only hostDLL/PDB to413. Core367,data,config,live67-IDpack and112PNGs remain exact. Design flag absent,accepted protective_ward canonical quest-lantern GUI input/rejection regression passed2repeatframes;those do not add designs. Both owned processes closed after retained matchingPASS and image review. Source393-399Core features remain undeployed;DLC mechanics/context dependencies remain.44foreign raw journal bytes preserved.

LATEST411: INFECTED TREATMENT SLAB ACCEPTED
Round411 accepts infected_corpse in the Tangle as Infected treatment slab. Coverage is 67 accepted identities: 58 base-runtime, 8 quest-runtime and 1 DLC design, with 56 distinct pairs and 112 PNGs. Thirty required identities remain: 2 base, 2 quest and 26 DLC designs.

The complete native corpse and stone treatment slab retain the audited 4822-vertex/6859-triangle body, UVs and full 1024/2048 paints. The existing native373 used-body bitmap is reused without resampling during assembly. Its original sack-removal pair remains unchanged and is not the new quest state. One built-in image generation call supplies only a small olive vapour component. The closed state overlays that cue above the abdominal wound; the used state is RGBA-exact to the native body. Source anatomy, organs, limbs, slab and ground stay fixed. The reviewed component crop retains all alpha above 8, scales uniformly to 200x87 and sits at 400/263 on the unchanged 1024 canvas. The overlay domain is 8113 pixels, with 7718 changed pixels within 400/263/600/350; every RGBA pixel outside the overlay and all rows350+ are exact. The public assembler reproduces both raw states exactly. This is native body art with a generated contamination cue, not a generated corpse or a full Unity shader reconstruction. The new dry-bone source inspection showed a skeleton heap and was rejected for this fleshy infected-corpse role; it is not a global source-absence claim.

Canonical inventory_activate_infected_corpse uses quest_item+antivenom x3. Actual DrawProp picking and padding rejection pass. Native GUI rejects an ordinary wrong supply unchanged, then Drag.Source/Drop consumes the proper quest antivenom with progress1/3 and no interaction RNG. A separate four-native-hero stage rejects missing and wrong items, consumes three quest antivenoms, reaches1/3,2/3,3/3/completion and retains the cleared-vapour used state on revisit without duplicated progress or inventory. Interaction RNG is2->2,5->5,6->6. Eleven captures (2PNG and9actors) were reviewed for Tangle party scale, slab ground contact, contrast, contamination cue and stable treated body. The new shared fit is1576x871, foot788/855, width360 and fullheight198.9594.

Actual installed Core367 passes the full67-ID/56-pair catalog with all old66 entries,55artifact records,110PNGs, effective names/messages, classic/other-region fallbacks and protected owner exact. Only two new PNGs and three full-pack metadata files were installed while closed; host406/Core367/config/data remain unchanged. No C#build411:1350Core/297UI are prior406 and24artifact tests prior405. Both fresh native QA stages and installer411 are consumed; matching fullPASS evidence was retained before closing exact owned processes. No source-owner mechanic changed or new source-owner native regression claimed. No natural-spawn, saved, controller, long-session or every-region claim. Source393-399Core features remain undeployed. All44foreign files and raw journal bytes are preserved.

LATEST410: COASTAL RUNIC WARD ACCEPTED
Round410 accepts protective_ward in the Shroud as Coastal runic ward. Coverage is66 accepted identities:58 base-runtime,7 quest-runtime and1 DLC design,with55 distinct pairs/110 PNGs.31 required identities remain:2 base,3 quest and26 DLC designs.

The complete native coastal runic disc and skull/rope/wood frame retain3129 vertices,2435 triangles,3129 UVs and full2048 paint. Existing cache geometry/UV/triangles/decoded RGBA were verified exact against installed source409;no native export,generation,render or refit was repeated410. Both states keep every source vertex and face. Closed state explicitly grades whole inner-glyph/backing-disc groups0+59 by working-RGBx0.3;used state is the original active native paint. These69 geometric groups are face-connectivity components,not authored objects,and no source vertices were welded. The two graded components contain413 vertices/340 triangles. Frame,posts,skulls,ropes,pose,alpha,camera and feet remain fixed. Cull2/clip0.5 modeled,not full Unity fog/lighting/dither/brightness reconstruction.

Canonical inventory_activate_wards consumes quest_item+eldritch_lantern x3 to ACTIVATE the wards. Actual native GUI rejects ordinary holy water unchanged,then Drag.Source/Drop consumes one proper quest lantern with progress1/3 and no interaction RNG. A separate four-native-hero stage rejects missing/wrong items,consumes three quest lanterns,shows progress1/3,2/3,3/3/completion,keeps the activated used state and revisits without duplicated inventory/progress. Interaction RNG2->2,5->5,6->6. Actual Shroud party scale,ground contact,contrast and dormant-to-active readability were reviewed in11 captures:2PNG and9native-party frames,one identity. The existing772x839 fit,foot386/823,width276.0429/fullheight300 remains unchanged.

Actual installedCore367 passes full66-ID/55-pair catalog checks with allold65 entries,54artifact records,108PNGs,names/messages/classic/other-region fallbacks and protected owner exact. Only two new PNGs and three full-pack metadata files were installed while closed;host406/Core367/config/data unchanged. No C#build410:1350Core297UI are prior406;24artifact tests prior405. The public guarded renderer is committed with its original409 hash;its raw pair reproduced exactly before fitting. Installer410/bothQA stages consumed,all owned processes closed after retained matching fullPASS,no armed restore. No natural-spawn/saved/controller/long-session/every-region claim. Source393-399Core features remain undeployed.44foreign files/raw journal bytes preserved.

LATEST408: SPRAWL RELIC URN ACCEPTED
Round408 accepts reliquary in the Sprawl as Relic urn. Coverage is 65 accepted identities:58 base-runtime,6 quest-runtime and1 DLC design,with54 distinct pairs/108 PNGs.32 required identities remain:2 base,4 quest and26 DLC designs.

The new quest recipient directly shares the exact accepted decorative_urn painting in the same Sprawl context. Its weathered funerary stone and carved handles suit a relic vessel. This painting is generated raster art,not native geometry/UV/paint. The original static intact body remains identical in closed and used states;spent interaction/highlight state changes. No opening,contents or new pixels were invented. The existing842x733 fit,foot421/717,width220 and height191.5202 remain exact. Source owner now has one explicit same-art Sprawl binding with its canonical visible name Decorative Urn;all old effective art,names,messages and fallbacks remain exact. No alias chain or protected owner is involved.

Canonical gather_holy_relic collects quest_item+holy_relic three times without a supply. Native four-hero QA passes progress1/3,2/3,3/3,completion,no duplicate item/progress on spent-node revisit,and interaction RNG2->2,5->5,6->6. Actual Sprawl party scale,ground contact,contrast,closed/used and revisits were reviewed. Separate original decorative_urn/holy_water native-party outcome/RNG/used/revisit passes with its canonical cleansing/search result;the actual GUI source holy-water drag/drop,padding rejection and both identities' paintings also pass.15 captures cover one new identity:9 recipient frames and6 source repeats.

All54 artifact records/108 PNGs are byte exact;all old63 non-owner entries are exact and the owner's added metadata preserves effective presentation. Actual installedCore367 passes full65-ID catalog/shared-object/classic/other-region/result-text/owner checks. Only three full-pack metadata files were deliberately installed while the game was closed. Host406,Core367,config,data and all PNGs are unchanged. No C# build or new generation/extraction/render/refit occurred.1350 Core/297 UI tests are prior406;24 artifact tests are prior405. Installer408 and all three QA stages are consumed,all owned processes closed after retained matching full PASS,no armed restore. Natural encounter availability,saved/controller/long-session/every-region QA remain separate.44 foreign files and raw journal bytes are preserved.

LATEST407: CORRUPTED OFFERING ALTAR ACCEPTED
Round407 accepts corrupted_altar/Sprawl as Corrupted offering altar. It is the first accepted binding of the existing392 grounded ritual bowl/native stone painting,not a Shambler acceptance. Coverage64accepted identities=58base+5quest+1DLCdesign,54distinct pairs108PNGs;33required remain2base5quest26DLC.

Canonical inventory_activate_corrupted_altar uses quest_item+holy_water x3. Actual native GUI Drag.Source/Drop rejects ordinary holy_water unchanged,then consumes the proper quest item with progress1/3 and no interactionRNG. Separate four-native-hero QA rejects missing/wrong items,consumes three quest items,progress1/3,2/3,3/3/completion,spent/revisit without duplication. InteractionRNG2->2,5->5,6->6. UI Quest objective / Used Holy Water.11native captures cover one identity:2PNG and9native-party frames. Bowl eye closes while stone,bowlbody,silhouette,feet and ground remain fixed; reviewed at actual Sprawl party scale,contact and contrast.

The complete native stone support is76vertices46triangles/full2048paint,with its original bitmap/geometry/UV retained. Only the missing bowl is generated raster from two392calls;the full drifting used edit is rejected. The reviewed local eye mask47677pixels/43861changes keeps outsideRGBA exact. Grounded assemblyv02 changes5116pixels only449/278/573/361;native rawrows430+exact. Existing1634x1166fit/foot817/1150/width340 reused byte-for-byte,no new generation/extraction/render/repaint/refit. Original source and full prompts/hashes remainv42;public assembler is committed with unchanged hash. This is an adapted ritual presentation,not a shipped encounter or full native shader.

All old63entries53records106PNGs,names/messages/classic/other-region fallbacks and protected owner stay exact;new full64ID54pair catalog checks pass actualinstalledCore367. Only two newPNG files and three full-packmetadata files deployed while closed;host406/Core367/config/data unchanged. No C#build407:1350Core297UI are prior406 and24artifacttests prior405. Installer407/bothQA stages consumed,owned8980/5952 closed only after retained matching fullPASS,no armedrestore. Shambler remains unaccepted with missing canonicalSummon handler;its historical fullpack is not current. No natural-spawn/saved/controller/long-session/everyregion claim.44foreign/currentrawjournalbytes preserved.

LATEST406: BONE CULT SHRINE AND CANONICAL QUEST-ITEM INPUT ACCEPTED
Round406 accepts animalistic_shrine/Foetor as Bone cult shrine through direct same-region reuse of the accepted skull_altar painting. Actual native quest-item drag/drop, wrong-item rejection and the four-hero canonical pickaxe quest pass, including three uses, completion, unchanged interaction RNG and spent-state revisit. Coverage is63accepted identities:58base,4quest and1DLCdesign, with53distinct state pairs/106PNGs.34required identities remain:2base,6quest and26DLCdesigns.

The closed bone/hide stake and disrupted upper offering bundle are the exact accepted376 native pair. No generation, extraction, rendering, repainting, deformation or refitting was repeated; no new painting or PNG was added. The existing inventory_activate_animalistic_shrine goal consumes quest_item+pickaxe, not an ordinary shovel. The GUI fixture rejects an ordinary holy-water drop without inventory/progress/RNG change, then actual Drag.Source/Drop consumes one quest pickaxe and reports progress1/3. The separate native-party fixture rejects missing and wrong items, consumes three canonical quest pickaxes, shows Quest objective1/3,2/3,3/3 and Used Pickaxe, completes, and revisits the first spent node without duplication. Interaction RNG is2->2,5->5,6->6. Original skull_altar no-item fervour/result/RNG2->4/spent/revisit also passes. Existing gather_grain completes with the new host and its original gather-only flags; this compatibility run retains logs only and adds no new visual claim.

A fresh frozen currentHEAD405 plus exactly two owned opt-in QA inputs passes Release with0errors/3existing warnings,1350Core and297UI tests.469tracked source/data/test inputs were checked against HEAD, including459archive CRLF-only conversions; shared dirty C# was not built. Native verification retains17captures:11recipient views and6source repeats. Three fixture nodes remain one quest identity. Current installedCore367 parses the full63-ID/53-pair catalog with allold62entries, names/messages/fallbacks and the protected owner exact; no source Adrenaline aliases reach the quest recipient. Only hostDLL/PDB and three full-pack metadata files were deliberately deployed while closed. Core367, data, config and all106PNGs remain exact. Source393-399Corefeatures remain undeployed. The installer and all four QA stages are consumed, with all owned processes closed after retained matchingPASS and no armed restore. The native source is adapted to Foetor cult context; it is not a shipped encounter or proof of natural availability. Saved-campaign, controller, long-session and every-region QA remain separate.

LATEST405: TWO REGIONAL QUEST CONTAINERS ACCEPTED
Round405 accepts foodstuff_crate/Foetor as Grain supply crate and shipment_crates/Shroud as Stranded shipment chest after completing the deferred native QA. The first directly reuses the reviewed native crate in the same Foetor region; the second shares the accepted native barnacled Shroud cabinet painting. No new painting, PNG, generation, extraction or fitting was needed. Accepted coverage is62 identities:58base,3quest and1DLCdesign, with53distinct state pairs/106PNGs. 35required identities remain:2base,7quest and26DLCdesigns.

Both existing canonical gather goals collect their three quest items without a supply or interaction RNG draw. The retained Foetor run completes gather_grain; the fresh isolated Shroud run completes gather_shipments at1/3,2/3 and3/3, with used-state revisit and no duplicate item/progress. Separate ordinary source-owner regressions preserve the Foetor crate's treasure result and the Shroud cabinet's skeleton-key result, exact outcome/loot RNG, spent state and revisit. The valid30captures comprise18recipient views and12source repeats; three fixture nodes remain one identity per quest curio. The old orange Shroud crate was visually rejected and remains superseded. The earlier mixed run's exit cause remains unestablished; its partial Shroud frames do not count.

The current24artifact tests and actual installedCore367 full62-ID/53-pair catalog, shared-object, effective-name/message, fallback and owner checks pass. All53artifact records/106PNGs retain exact bytes; all previous60effective presentations retain. Only the source crate's explicit same-Foetor art/name metadata differs structurally. The public alias guard now permits reviewed default paintings through the same direct same-region owner contract, with negative ownership/region/pixel tests and original sprite-alias compatibility retained. No C#build or deployment405:host400/Core367 and all121installed targets/config remain exact;1350Core/297UI are prior400 results. Source393-399Core features remain undeployed. The three new owned processes were closed only after retained matching PASS. A private helper timestamp comparison was corrected from string equality to exact UTC ticks after JSON parsed the recorded date; PID/path/command/start-time identity remained enforced. Natural encounter availability, saved campaigns, controllers and long-session QA remain separate claims.

LATEST400: FIRST QUEST CURIO ACCEPTED, CANONICAL THREE-MEDICINE NATIVE QA PASSES
Round400 accepts chirurgeons_satchel/dd2_forest as Field medicine sack. It directly reuses accepted388 native traveller-sack art in the same region, with no new painting or pixels. Native canonical gather_medicines collected1/3,2/3,3/3 and completed;revisit did not duplicate an item,each quest resolution spent no RNG. Old source ordinary outcome/RNG/used/revisit also passes. Full accepted pack has60IDs=58base+1quest+1DLCdesign,53pairs106PNGs. Host400 contains only an opt-in unsaved quest QA addition;Core367 remains installed. Release/1350Core/297UI/21artifact/fullCore367catalog checks pass400.37required designs remain2base9quest26DLC.

The Tangle version of the existing Chirurgeon’s Satchel now uses the accepted stitched native canvas bag and its searched mouth state. Its regional name is Field medicine sack. This is explicit same-region reuse from incursion_knapsack, not another painting. All59previous entries,53artifact records and106PNGs remain exact. Classic and other-region presentation retains the original fallback. No result aliases or gameplay changes were added.

The installed canonical gather_medicines goal requires three medicines and no supply. A separate opt-in unsaved native fixture uses that exact goal and ordinary Driver/Crawl calls. The four native heroes collected one medicine from each of three goal nodes. The first node remained spent on revisit,held item count and progress did not duplicate,and the third collection completed the quest. Result panels showed Quest objective1/3,2/3 and3/3 with the medicines icon. RNG was2->2,5->5 and6->6 during the three interactions. The synthetic fixture does not establish natural random encounters or saved-campaign/controller/long-session behavior.

Native opaque/padding checks passed for the recipient and its original source in one shared-cache PNG session. The PNG fixture's decorative_urn/holy_water health probe is separate from this quest and is not a medicine-sack interaction. A separate ordinary source actor case retained its valuables wording,loot,RNG2->4,used state and revisit.15captures include9recipient views and6old-source repeats,not15identities or new paintings. Native Tangle materials,party scale,ground contact,closed/searched states and all quest result panels were reviewed.

A fresh frozen currentHEAD399 plus one owned QA source change passes Release with0errors/3priorwarnings,1350Core tests,297UI tests and21artifact tests. Actual installedCore367 parses the full60-ID/53-pair pack with shared painting identity,all-old bindings/names/messages,classic/other-region fallbacks and the protected owner exact. Only the new hostDLL/PDB and three deliberate pack metadata files were deployed while DD2 was closed. Core367,data and config remain installed exactly. Source393-399DLC features remain undeployed. The installer copied its intended targets then hit a checkpoint list-shape error;the checkpoint was repaired separately after all hashes verified,without rerunning the consumed installer or rewriting targets. All three owned game processes were closed after retained stage-matching PASS.

LATEST399: SCOPED DLC HEALING SOURCE TESTED, NOT DEPLOYED
Round399 adds canonical percentage healing and living-party healing targets only for opt-in DLC curio resolution. Base curios and the public effect/trap path retain their previous behavior. Seven new cases and full1350Core tests pass. Actual canonical four COM healing definitions verify amounts/targets/report/RNG with a synthetic party;424base samples remain exact against installedCore367. SOURCE ONLY, NOTdeployed. Accepted391 remains59ID53pairs106PNG/121targets/host387Core367.38primary designs remain.

Opt-in DLC curio healing now reads heal_percent as a fraction of maximum HP. Performer effects apply to the selected hero; performer_group effects apply once to each living hero. Each recipient retains the existing resolve-permission check. The result report names the effect once, and targeting adds no random draws. The change is limited to explicitly owned DLC curio healing. Base resolution, the public ApplyEffect API and trap callers retain their previous behavior.

Seven new cases cover full self healing,70%party healing,100/60DD1-unit self/party stress relief,dead-hero exclusion,recipient resolve permissions,single effect reporting,unchanged random draws and the base/public-API compatibility boundary. All1,350Core tests pass on the first complete run from a fresh clean frozen currentHEAD plus exactly two owned C# inputs,Deploy=false and cached NuGet packages.424ordinary samples across60base IDs/46supply interactions/four seeds remain exact against actualCore367 in both default and opt-in mode. Actual installed COM definitions and effect data confirm all four canonical heal cases in a synthetic party. FakeParty deliberately does not clamp negative stress;native adapters still own clamping. This is source behavior proof,not native gameplay QA.

No runtime deployment,launch,new art or acceptance occurs. Production Session/PlotMap still use base-only APIs. Other canonical gaps remain:combat buffs,endless/firewood routing,CrimsonCurse/disease behavior and four Summon routes. Proper context activation and native QA remain required. No spawn,weight,probability,save,classic fallback or protected FadedMemory behavior changes. The392Shambler art candidate remains uninstalled/unaccepted.1343Core was the prior398result;297UI/hostRelease remain prior387 and21artifact prior391.

LATEST398: OWNER-SCOPED CURIO RESOLVER SOURCE TESTED, NOT DEPLOYED
Round398 connects explicit curio ownership to independent loot views. The original resolver constructor and default CrawlContent.Load remain base-only; an opt-in overload preloads each required scope before interactions. Full1343Core tests pass.424samples across all60base IDs and46supply rows match actualCore367 reports,state,party and next RNG in both default/opt-in content.184samples across27DLC IDs match independently selected canonical source views. SOURCE ONLY, NOT deployed. Accepted391art remains59IDs/53pairs/106PNGs,host387/Core367/121targets exact. No new art acceptance;38primary designs remain.

The opt-in resolver selects loot using CurioLibrary.ContentSourceOf. It never infers ownership from a curio's ID, sprite or region. Required loot registrations are copied and validated at construction, before an interaction can spend supplies or use RNG. Standalone parsed definitions without ownership metadata are rejected by this explicit path. The original three-argument constructor retains its previous behavior. CrawlContent.Load(dd1,true) constructs the expanded library and its separate loot views; CrawlContent.Loot remains the original base library for other callers. Session and PlotMap still call the default APIs.

Five new test cases alternate base, Crimson Court, Color of Madness and base again in the same resolver/party. They check nested draws, full reports, supply counts, state, equal next random values, registration-map isolation, missing/null scope rejection and unannotated definitions. All1,343Core tests pass from clean frozen current HEAD plus exactly three owned C# inputs, with Deploy=false and cached NuGet packages. An initial missing System import was corrected. Three initial assertions incorrectly expected separate loot-result rows to merge; the final tests preserve both result rows and compare complete reports to the original resolver. No runtime behavior was changed to satisfy those assertions.

Separate processes compare the actual installedCore367 to the private new Core. All424ordinary samples across60base IDs,46supply interactions and four seeds match complete reports,state,party and next RNG in both default and opt-in content. All184DLC samples across27IDs match an independent source-selected resolver. These use a synthetic party, not native gameplay acceptance. Initial PowerShell probe attempts had assembly-reference/serialization and list-indexer issues; only the final warning-free complete-object samples count as evidence. No game data is added to Git.

No runtime was deployed. Percentage healing, party effect targets, buffs, firewood/endless routing and canonical Summon handlers remain separate work. This opt-in data route does not create encounters, change maps, probabilities, classic art, saves or FadedMemory. The Shambler art candidate remains uninstalled/unaccepted. Prior297UI/hostRelease results are from387;21artifact tests are prior391 results.

LATEST396: SCOPED DLC LOOT SOURCE TESTED, NOT DEPLOYED
Source396 adds independent canonical DLC loot views through LoadForContent; default base tables/weights/order equal actualCore367. Nested positive-weight dependencies resolve in both scopes, CC A/S overrides stay local, districts excluded. Three fixtures and full1338Coretests pass from frozen currentHEAD+2ownedinputs. SOURCE ONLY, NOTdeployed. Source395 opt-in87definitions/ownership remains;productionresolver/context/Summon/nativegameplayQA pending. Installedaccepted39159ID53pair106PNG/host387Core367/121targets unchanged.44foreign/rawjournals andownedUNCOMMITTED392assembler preserved.38primarydesigns remain2base10quest26DLC. Readv46CONTINUE and v44audit.

Source396 adds LootTables.LoadForContent(dd1, source) for two explicit canonical DLC sources. Each call creates an independent base-backed library, then applies only that content's loot files. Crimson Court uses features/crimson_court/loot with overrides last; Color of Madness uses its root loot directory. Districts are excluded. Nested draws stay in the same content view. The original Load(dd1) API, base file ordering and Roll implementation remain unchanged. No production caller opts in.

Three synthetic fixtures cover nested overrides, base isolation, equal random steps, content separation and explicit failure for unknown or incomplete content. All 1,338 Core tests pass from a fresh frozen current HEAD plus exactly two owned C# inputs, with Deploy=false and cached NuGet packages. Private comparisons against the actual installed Core367 prove the complete default table data, weights and order remain exact, including after constructing both scopes. The two scoped libraries match independent canonical overlays exactly: 89 active table variants for Crimson Court and 76 for Color of Madness. All direct curio loot references and positive-weight nested references resolve. A canonical zero-weight J link is retained unchanged and cannot be selected; it also exists in base data. No game CSV or loot data is added to Git.

This is source readiness only. Installed host387/Core367, accepted391 pack and all 121 targets remain exact. No runtime deployment, game launch, new artwork or new acceptance occurs. Source395's explicit 87-definition loader and ownership metadata remain available, but production definition/prop activation, source-aware resolver wiring, proper context and ordinary gameplay QA still need work. Canonical Summon handlers for Shambler and three DLC egg routes remain absent; effects being named does not establish behavior. Do not infer natural encounters or accept a generic Nothing result as DLC gameplay. The protected Faded Memory factory remains untouched.

LATEST395: OPT-IN DLC DATA LOADER SOURCE TESTED, NOT DEPLOYED
Source395 adds explicit opt-in CurioLibrary.Load(dd1,true)/LoadPropSprites(dd1,true) and ContentSourceOf ownership metadata. Default one-argument APIs remain base-only/binary-compatible;no production caller opts in. Fresh frozen currentHEAD+2owned inputs passes1335Coretests;default60base definitions/basealiases equal actualCore367,expanded87=60base+27DLC exact with27correct ownership/spritealiases. Stable precedence andarena exclusion verified. NOTdeployed;scopedloot/importactivation/Summon/context/gameplayQA pending. Installedaccepted39159ID53pair106PNG/host387Core367/121targets unchanged.44foreign/rawjournals andownedUNCOMMITTED392assembler preserved;Shamblerart-onlycandidateuninstalled/unaccepted.38primarydesigns remain2base10quest26DLC. Readv45CONTINUE/priorv44audit.

Source395 adds an explicit opt-in canonical DLC curio data loader. Existing one-argument Load and LoadPropSprites entry points retain base-only behavior and binary signatures. The new two-argument overloads include campaign DLC definitions and prop sprite aliases only when requested. ContentSourceOf records base or the canonical DLC folder name; standalone Parse data has unknown ownership. This metadata gives a later scoped loot resolver an owner without adding fields to curio definitions or saved campaigns. Base definitions and aliases retain precedence; DLC folders/files have stable order, earlier DLC ownership survives collisions, and the existing arena exclusion remains.

Two synthetic fixture tests cover opt-in isolation, base/earlier-DLC precedence, ownership, aliases and arena exclusion. All1335Core tests pass from a fresh clean frozen currentHEAD archive plus exactly two owned C#inputs, with Deploy=false and a local NuGet cache. Actual installedCore367 goldens prove that the default60definitions and all base sprite aliases remain exact. The private opt-in library contains87definitions:all60base definitions remain exact,all27DLC definitions match the independent canonical source contract,all27ownership tags are correct,and all27DLC prop aliases match installed CSVs. No game data is shipped in tests or Git.

This is source readiness,not live DLC integration. No production caller opts in; installedhost387/Core367 and accepted391pack remain exact. LootTables.Load still reads base files, canonical Summon handlers and proper DLC/quest routes remain pending. The394audit locates all14missing direct loot references and shows CCfeature A/S overrides would overwrite existing base pools if imported globally;district BLUEPRINT is unrelated. Future loot integration needs source-scoped canonical dependencies and ordinary gameplay checks. No global pool,spawn,probability,RNG,supply,classical fallback or FadedMemory owner behavior changes here. No new art identity is accepted,and the392Shambler art-only candidate remains uninstalled/unaccepted.

LATEST393: DLC PARSER SOURCE FIX TESTED, NOT DEPLOYED
Source393 fixes canonical DLC spreadsheet parsing ONLY;not deployed. Clean frozen currentHEAD+2owned C#inputs,3regression tests and full1333Corepass;all60base definitions deep-equal actualCore367 golden,all27DLCdefinitions deep-match independent canonical source blocks. Unnumbered headers and blank-Nothing ID rows retain;WineCrate has2items instead of68misparsedrows;ordinarySummon data preserved,not executed. Load/loot import/props/context/Summon gameplay integration remain pending. No new host/UI/native/build claims or art acceptance. Installed391full59ID53pair106PNG pack-brine-CANDIDATE-v01,host387/Core367/config/121targets unchanged.44foreign/rawjournals and392owned UNCOMMITTED assemble_ritual_bowl.py preserved. Shambler60ID ART-ONLY v02 staysuninstalled/unaccepted.38primary designs remain2base10quest26DLC;legacy/owner separate. Read v43/CONTINUE and v42draft.

The standalone parser previously recognized only18 of27 canonical DLC definitions. Seven Crimson Court headers and the standing stone omit the numeric tracker; the Miller Wife ID row has no Nothing outcome. The missed boundaries also attached later rows to Wine Crate as68item interactions instead of its actual antivenom/shovel pair. Parse now recognizes the structural header followed by ID STRING, reads the explicit identifier independently of outcome type and retains ordinary Summon data. Three synthetic regression tests contain no game CSV. A new private frozen Core/test build passes all1333Core tests. The complete60base-definition output matches a golden captured from the actual installedCore367, and all27DLC definitions match independently framed canonical source blocks, including IDs,regions,tags,weights,texts and item outcomes. The initial full run lacked tracked test data; exact frozenHEAD fixtures fix that environment issue without weakened checks.

This is source readiness only. CurioLibrary.Load and LootTables.Load still read base files. EffectLibrary already supports DLC additions. No new runtime is deployed, no encounter or effect handler is fabricated, and no generic Nothing is counted as DLC gameplay acceptance. Canonical imports,props,loot dependencies,proper quest/context routing and ordinary native gameplay QA remain separate work. The protected FadedMemory owner encounter and all current art/aliases/classic defaults remain unchanged.

LATEST391: NATIVE SHROUD BRINE TUB ACCEPTED
Accepted391 brackish_tidepool/Shroud is Stagnant brine tub. Full pack-brine-CANDIDATE-v01,host387/Core367 exact.59accepted IDs58base+1DLC-design,53pairs106PNGs;all old58entries52records104PNGs exact. Native timber/iron body1275v1404tri/full2048paint retains;whole846v1199flesh payload excluded. New64face water disc uses full native foam mask/static palette adaptation,not full shader;used surface lowers. No generation/repaint. Public render_brine_tub.py,21artifact/fullCore36759ID53pair/fallback checks pass. Native antivenom PNG and ordinary party antivenom/no-item/RNG/used/revisit pass14captures including4old luggage repeats;observed Stress5to0,not HP-heal branch.121targets/config18source44foreign/raw journals/2CSV exact,3owned processes closed,installer/all3QA consumed,no restore.38primary designs remain2base10quest26DLC;legacy/owner separate. Read v41/CONTINUE.

The existing brackish_tidepool identity gains Stagnant brine tub only in the Shroud. A natural rock tidepool would sit awkwardly on these dock routes. A portable weathered timber basin carries the same brackish-water interaction without changing its canonical Cove rules or claiming a shipped native encounter. The regional-only entry omits default art, so original classic and other-region art, names and result wording retain.

The actual installed common/coast source audit proves the complete chirurgeon_node_bucket renderer has 2,121 vertices and 2,603 triangles, original UVs, full 2,048px paint, tint1 and texture scale/offset intact. Connectivity analysis joins coincident source positions only to identify geometric groups across UV/normal seams. It does not weld or deform the source and does not identify authored GameObjects. The complete five-group timber/iron tub body retains 1,275 vertices and 1,404 triangles. The whole original seven-group flesh payload, 846 vertices and 1,199 triangles, is excluded rather than presented as contaminated water. Both hoops, all three plank panels and their original paint remain. The closed coast barrel remains an unsuitable water-container reference, not a selected open basin.

The new water surface is a 65-vertex, 64-triangle disc. Its unchanged 512px native ocean foam mask is mapped through an explicit static material adaptation: UV scale1.8, thresholds0.6/0.9, ocean ColorA multiplied by0.12 and FoamColor by0.6. The native cloud mask was inspected but is not used. The missing mask dependency was resolved from the existing metadata-only bundle index to characters_shared_assets_all.bundle; no broad dependency search was repeated. No generation, bitmap repaint, enlargement of native paint or full animated-water-shader reconstruction is claimed. Native Cull2 and opaque body surfaces are modeled; lighting, fog, wind, dithering and outlines are not reconstructed.

Only the water changes after interaction: level0.88/radius0.93 lowers to0.56/radius0.82, exposing the native inner wall as a spent cue. The narrower lower disc avoids the initial study's visible water line through the front wall. A common render-only floor at nativeY0.13 buries the source's broad black ground skirt. Every selected native body face remains, including buried geometry. Earlier unburied v01 and placeholder material studies are not selected. Final public render_brine_tub.py produces native-brine-pair-v02. The 98,254 changed pixels lie within135/238/893/434. Both states from row434 onward are exact; both match the empty native-body reference from row445 onward. Upper water occlusion changes naturally. Source foot512/778 and fixed body landmark167 give a shared1172x834 fit, foot586/818. Width340/fullheight241.9454 is the midpoint of reviewed320/360 native corridor/room comparisons.

Only regional art/name and five exact effect-display aliases change. The actual canonical antivenom interaction still selects HealSelf3 or Heal Stress3 with its original weights. Ordinary resilience/disease outcomes, supplies, exact RNG streams, used flags, picking, grounding, saves and spawn probabilities retain. Aliases make raw effect names readable; original canonical reports remain data. All old58 entries,52artifact records and104PNGs remain exact in the full59-ID/53-pair/106-PNG candidate. Current21 artifact tests and actual installedCore367 full-catalog/old-entry/classic/other-region/owner/name/alias checks pass. Host387/Core367/config remain exact, with no C#build391. Release/1330Core/297UI are prior387 results. Native acceptance details are recorded separately; forced fixture views do not prove natural encounter availability, saved campaigns, controller or long-session behavior.

Native acceptance391: antivenom PNG actual opaque click, padding rejection and Drag.Source/Drop pass. A mixed ordinary four-native-hero session first investigates old lost_luggage with no item. Its canonical Blight1 and normal travel yield HP30/35 and Stress5 before the water case. The actual antivenom branch is Heal Stress3: the native panel reads The brine steadies the hero. / Used Antivenom. / Stress eased., and Stress5 falls to0 while HP stays30/35. This proves visible stress relief, not health healing or blight cure. The independent no-item case observes the resilience effect and reads Resilience strengthened. Neither the antivenom HP-healing split nor ordinary disease branch is separately forced. Exact normal RNG before2/after4, single supply consumption, used state and revisit pass. The14captures include4old luggage repeats and10new target views, not14identities. Actual native party contrast, dock material fit, feet and lowered-water states are reviewed; all3owned processes close after full retained matching PASS.

LATEST390: WOODLAND BEAST CARCASS ACCEPTED
Accepted390 beast_carcass/Tangle is Fallen woodland boar. Current deliberate full pack-beast-CANDIDATE-v02,host387/Core367 exact.58accepted IDs57base+1DLC-design,52pairs104PNGs;old57entries51records102PNGs exact. Existing389generated outputs reused,no new generation/extraction390. Public local component adapter/strict20%guard protects body and reviewed ivory/outline pixels;orphan-strand trials rejected. Native herbs input and ordinary herbs/no-item party/outcome/RNG/used/revisit pass10captures.21artifact/fullCore36758ID52pair/fallback checks pass;Release1330Core297UI prior387,no build390.119targets/config17source44foreign/raw journals/2CSV verified,3owned processes closed,both installers/allQA consumed,no restore.39primary designs remain3base10quest26DLC;legacy/owner separate. Read v40/CONTINUE.

The existing beast_carcass identity gains Fallen woodland boar only in the Tangle. Its low bristled body, folded hooves, grounded snout and exposed flank fit an outdoor woodland encounter. The body is generated raster art referenced against native DD2 flesh paint and actual Tangle scenery, not native geometry, UVs, paint or shader reconstruction. The prior native searches did not find a directly named complete woodland-animal prop; that is not a global absence claim. The complete native farm meat cart is an upright butchered monster/cart assembly and was retained as a paint reference. Human treatment remains and arbitrary cart fragments were not substituted for a whole wild quadruped.

Both original imagegen outputs from round389 are reused. No generation or extraction occurs in390. The closed1672x940 image stays fixed. The full used edit is1673x940 and drifts body/ribs, so it remains rejected as a whole-body state. The new public compose_local_component.py copies only an explicitly reviewed360x380 surface crop from870/340/1230/720 to870/340 on a copy of the closed canvas. It never resizes or registers the whole edit. The existing same-canvas/20% compositor remains unchanged. Two new tests preserve wrong-canvas rejection, verify an explicit local crop leaves the body exact, and reject a domain that overwrites protected source paint.

The selected wound-v04 domain has67,069pixels and63,587changes within882/352/1183/709. All original RGBA outside that wound remain exact, including the head, tusk, feet, contact and outer body. A reviewed11,353-pixel rib/outline guard and2,637ivory source seeds stay exact. Foreground meat contours that originally cross a rib may change to expose the bone beneath; those contours are not fixed bone outlines. The failed earlier guard selected pale flesh as bone and left detached strands. Those389v01/390v02/v03states are rejected. The corrected used state is visually reviewed for complete meat removal, coherent exposed ribs and stable anatomy. The guard is evidence of exact selected pixels, not an automatic anatomical judgment.24,515alpha pixels change inside the wound; no global alpha or interior-silhouette equality is claimed. Source rows710 onward remain exact.

The public adapter reproduces both reviewed raw states exactly. Final shared fit1940x832,foot970/816,sourcefoot861/807 and stable top160 retain common ground and scale. Runtime width380/full height162.9691 is preferred over340 against actual Tangle corridor/room backgrounds before native party review. Native picking, transparent padding, actual medicinal-herb drag/drop and separate ordinary four-native-hero herbs/no-item outcomes, RNG, used states and revisits are checked. The herb party case yields12food;the separate PNG fixture yields8food. The ordinary no-item case gains Zoophobic;disease,nothing and no-item food branches are not separately forced. No new encounter, source geometry or native shader is claimed.

Only the regional art/name and one exact Disease presentation alias change. The existing full medicinal-herb result already describes treating the carcass and stays unchanged; it does not claim the hero's diseases were cured. The deliberate full v02 removes an unused raw-loot alias while all52records/104PNGs remain exact. Native PNG art/input captures from v01 remain valid; native party and result acceptance use v02. Canonical Weald/medicinal_herbs/P2loot, ordinary P1loot/zoophobia/disease/nothing, supplies, RNG, used flags, picking, ground contact, saves and probabilities remain unchanged. Omitted default ArtId retains original classic and other-region presentation and Faded Memory. All old57entries,51artifact records and102PNGs stay exact. Current21artifact tests and actual installedCore367 full58-ID/52-pair/all-old/fallback/name/message checks pass. Host387/Core367/config remain exact; no C#build390. Release/1330Core/297UI are prior387 results.

Accepted visual/catalog coverage is58of97primary identities:57base-runtime and1DLC-design,52distinct state pairs104PNGs. Remaining39 comprise3base-runtime,10quest-runtime and26DLC designs. The accepted DLC design is cc_egg_cluster; dinner_cart is base-runtime. The one design-only DLC acceptance is not a claim of imported canonical rules or live encounter availability. Six legacy-only designs and the protected Faded Memory exception remain separately scoped. Saved campaigns, controller, long-session and natural-spawn checks are separate from these unsaved art fixtures.

LATEST388: NATIVE TRAVELLER SACK ACCEPTED
Accepted388 incursion_knapsack uses the complete native sack in all4DD2 regions;only missing opened-mouth/collar state paint generated. Current pack-sack-CANDIDATE-v01,host387/Core367 exact.57accepted IDs56base+1DLC,51pairs102PNGs;old56entries50records100PNGs exact. Public native/state RGBA reproduction,19artifact and actualCore367 full57ID51pair/fallback checks pass. Native four-region PNG/party/loot/RNG/used/revisit pass24captures for ONEidentity/pair.117targets/config/source/CSV44foreign raw journals verified,owned processes closed,installer/QA consumed,no restore.40primary designs remain4base10quest26DLC;legacy/owner separate. Read v38/CONTINUE.

The existing incursion_knapsack identity gains Abandoned traveller's sack in all four DD2 regions. The closed body is the complete native inn_embark_sack renderer: 475 vertices, 640 triangles, original UVs, full 2048px paint, native tint and source pose. The installed-source audit from round373 is reused, and its exact source hashes are verified. Four facing studies use the existing complete export; no extraction is repeated. The source has one connected geometric group, so an arbitrary mesh deletion cannot create an opened bag. The public renderer reproduces the reviewed native RGBA exactly; PNG container metadata bytes differ without pixel differences. Native Cull2 and opaque paint are modeled, not full Unity lighting, fog, dithering or outlines.

Only the missing opened mouth/collar paint is generated, in one built-in imagegen call referenced to the native sack. The resulting 1254x1254 whole-body edit is rejected as a native replacement. An explicitly cropped local mouth is uniformly fitted from 300/120/850/530 to 330x246 at186/65. A 42-row alpha transition joins it to the fixed native shoulders. The first hard horizontal join is rejected. The selected second adaptation uses the unchanged same-canvas/20% composer guard: an 85,470-pixel domain contains 48,646 changes within189/52/516/310. All RGBA outside the domain and native rows311 onward remain exact. The complete lower bag, stitching, body volume and foot contact stay fixed. This is a local raster state adaptation, not native open-mouth geometry. Original output, private copy, full prompt and hashes remain private.

Final fit1116x1340 has common foot558/1324, source foot385/707 and a stable body landmark311 beneath the changing mouth. Runtime width183.2239/full height220 is compared against180 in actual four-region backgrounds before native review. The public native renderer and local assembler reproduce both selected raw states exactly. No new C# build, runtime, config or schema change is needed; host387/Core367 remain exact. Current19 artifact tests and actual installedCore367 checks cover the full57-ID/51-pair catalog, all old56 entries and classic/owner/name/message fallbacks. Release/1330Core/297UI are prior387 results.

Only regional presentation changes. Canonical ALL/no-supply/T_INCURSIONSACK one draw plus CH three draws, loot, RNG, used state, picking, grounding, saves and spawn probabilities remain. The original incursion_knapsack-to-ancestors_knapsack sprite relationship still applies outside the regional catalog. A generic loot alias describes forgotten valuables without implying supplies were used. No natural encounter, saved route, controller or long-session claim is made. The ordinary four-native-hero sessions and PNG views cover all four regions, 24 captures for one identity and one pair. The PNG fixture's default old urn/holy-water probe is separate, not a sack supply interaction. All old56entries/50artifact records/100PNGs remain exact.

Accepted coverage is57 of97 required primary identities:56base-runtime plus1DLC design,51distinct pairs102PNGs. Remaining40 comprise4base-runtime,10quest-runtime and26DLC designs. Six legacy-only designs and the protected Faded Memory exception remain separately scoped. Same-region shared art and multiple regions/states/captures never inflate identity or painting counts.

LATEST387: VIOLATED FIELD GRAVE ACCEPTED
Accepted387 open_grave/dd2_forest is Violated field grave. Current full pack-open-grave-CANDIDATE-v01,host387/Core367.56accepted IDs55base+1DLC,50pairs100PNGs;all old55entries49records98PNGs exact. Native marker fixed,only missing pit generated/local cloth state patch. Native input/party/stress100 resolve/RNG/used/revisit pass. Ten final valid captures include4old glyph repeats;one initial failed frame superseded. Fresh frozen QA-only host fix retains exact +2 normal/+3 observed resolve-break counters,not gameplay changes. Release0errors3priorwarnings/1330Core/297UI/19artifact/fullCorecatalog pass.115targets/config/source/CSV44foreign/raw journals verified,all3owned processes closed,install/runtime/replay consumed,no restore.41primary designs remain5base10quest26DLC;legacy/owner separate. Read v37/CONTINUE.

The existing open_grave identity gains Violated field grave in the Tangle. Its fixed wooden marker is the complete native field_hospital_grave_single_03 render: original 640 vertices/416 triangles, UVs and full 2048px paint were verified in round362. That native bitmap is placed by integer offset without resampling in the raw assembly. Only the missing excavated pit is generated. The first whole-grave edit is rejected as a native-body source; a separate isolated pit supplies the new earth, cavity and lining. Three built-in generation calls, original files, prompts, private copies and hashes are retained privately. No generated native-marker or three-dimensional pit-geometry claim is made.

The used state removes the small pale burial cloth. The full generated used edit changes 279,626 RGBA pixels and is never used as a whole body. The unchanged composer applies only a reviewed 33,070-pixel cloth domain, changing 28,391 component pixels. Every original component pixel outside that mask remains exact. After uniform component fitting and native-marker assembly, 13,288 raw pixels change within 617/735/757/893. All native marker state pixels remain exact. The soil naturally occludes 1,284 fixed marker-foot pixels in both states. Only generated alpha speckles at 8/255 or less are excluded by the explicit component crop; all alpha within the crop is retained. The clipped first layout is rejected, and the public assembler guards against that observed failure and state paint bleeding into the native marker.

The final fit is 714x833, common foot 357/817, runtime width 308.5714 and full height 360. Actual Tangle corridor/room comparisons at 340/380 and native burial references guide the scale and material choice. The pit is raster artwork, not a native mesh or a reconstruction of Unity lighting, fog or outlines. Native PNG input and four-native-hero ordinary no-item effect/RNG/used/revisit checks validate actual party contrast, grounding and the spent cue. The PNG fixture's default old urn/holy-water probe is separate, not a grave supply interaction.

Only open_grave/dd2_forest is added. Omitted default ArtId preserves classic and other-region art/name/text; Faded Memory retains. Canonical ALL/no-supply/guaranteed Stress 5, original outcomes, RNG, used flags, picking, saves and spawn probabilities retain. Two Tangle display aliases describe dread and readable stress feedback without changing mechanics. All old 55 entries, 49 artifact records and 98 PNGs stay exact. Current 19 artifact tests include two new clipping/native-paint integrity guards; actual installed Core367 checks cover the full 56-ID/50-pair catalog and old bindings/fallbacks. The original actor fixture failed because canonical Stress 5 triggers a resolve test at 100 DD1 stress and consumes one additional random stream. Host runtime387 is built from clean frozen current HEAD plus only an opt-in QA correction: it retains an exact counter assertion, adding one stream per observed newly gained resolve trait. A mixed native replay checks both ordinary +2 and resolve-break +3 streams. No gameplay, seed, probability, Core367, config or art data is changed by that fixture correction. Fresh Release has zero errors/three prior warnings; all 1330 Core and 297 UI tests pass. The initial Core run lacked the native catalog fixture; an exact installed copy resolves that environment failure without changing checks. PNG/native-party grounding, effect wording, used cue and revisit are reviewed before acceptance. Ten final valid captures include four old-glyph repeats and six target views; the first failed actor frame is superseded.

Accepted coverage is 56 of 97 primary identities: 55 base-runtime plus one DLC design, with 50 distinct state pairs/100 PNGs. Remaining 41 comprise five base-runtime, ten quest-runtime and 26 DLC designs. Six legacy-only designs and the protected Faded Memory exception remain separate. Unsaved art QA does not claim natural encounter availability, saved campaign, controller or long-session coverage.

LATEST386: SECRET STASH REGIONAL PRESENTATION ACCEPTED
Accepted386 secret_stash uses the four direct reviewed same-region locked_display_cabinet paintings. Current pack-secret-CANDIDATE-v01/runtime367.55accepted IDs54base+1DLC,still49pairs98PNGs;zero new art. All old54entries/49records/98PNGs exact. Native four-region PNG/key-party,independent old-owner state,no-item/RNG/used/revisit checks pass32captures including4old repeats. Current actualCore367 full55ID49pair/direct-object/fallback checks pass;no build.113targets/config44foreign/raw journals/source/CSV verified,DD2closed,all385/386helpers consumed,no restore.42primary designs remain6base10quest26DLC;legacy/owner separate. Read v36/CONTINUE.

The existing secret_stash identity now uses the four reviewed cabinet paintings through explicit direct regional art aliases. Sprawl gets Concealed street cache, Tangle gets Hidden field stores, Foetor gets Concealed farm coffer and Shroud gets Hidden dock cargo. Each recipient binds exactly the painting already owned and reviewed by locked_display_cabinet in that same region. This adds one accepted identity and zero paintings, artifact records or PNGs. No chains, cross-region borrowing or implicit aliases are introduced.

Canonical installed definitions place secret_stash under secret_room_treasures and give it no-item B loot with three draws and skeleton_key COLLECTOR loot with three draws. Those rules, RNG, supplies, used flags, picking, grounding, saves and probabilities retain. The region-only catalog entry omits default ArtId, preserving original classic presentation and Faded Memory. The four names and generic Loot alias describe the cache without falsely claiming a key was used on the no-item branch. Synthetic hallway QA is not a natural hallway-spawn or saved secret-room-route claim.

All old 54 entries, 49 artifact records and 98 PNGs remain exact. Actual installed Core367 checks cover the full 55-ID/49-pair catalog, direct shared painting-object identity in all four regions, existing aliases, classic fallbacks and the owner exception. Native PNG tests review closed/used presentation and actual opaque/padding input in all four regions; actual key drag/drop is the Sprawl probe. Four-region ordinary four-native-hero key cases, a separate no-item case and a mixed old-owner case check outcomes, exact RNG steps, used state and revisit. The old cabinet's four captures are repeat coverage and verify its closed/used state remains independent after the recipient has been searched.

There are 32 native captures for one new identity: 28 recipient views and four old-owner repeats. No generation, extraction, repaint, refitting, C# build, schema change or runtime/config replacement was needed. Prior 17 artifact tests are round381 results; Release/1330 Core/297 UI are round367 results. Current accepted coverage is 55 primary identities: 54 base-runtime plus one DLC design, still 49 distinct pairs/98 PNGs. Remaining 42 comprise six base-runtime, ten quest-runtime and 26 DLC designs. Six legacy-only designs and Faded Memory remain separate. Actual campaign secret-room availability, saved/controller/long-session QA and art integration are separate claims.

LATEST385: NATIVE CONDEMNED SCRIPTURES ACCEPTED
Accepted round385: pile_of_scrolls/dd2_farm is Condemned scriptures. Current full pack-books-CANDIDATE-v02, runtime367 unchanged.54accepted identities53base+1DLC,49pairs98PNGs;old53entries48records96PNGs exact. Native torch input, real negative-quirk purge, final no-item stress wording, RNG, used state and revisit pass.18total captures/14final valid include4old glyph repeats.113targets/config44foreign/raw journals/source/CSV verified. DD2closed,both installers/all4QA stages consumed,no restore.43primary designs remain7base10quest26DLC;legacy/owner separate. Read v35/CONTINUE.

The Foetor now presents the existing pile_of_scrolls identity as Condemned scriptures. The complete native five-book stack keeps its original 242 vertices, 136 triangles, UVs, tint and full 1024px paint. After use, only the complete top-book component disappears: 56 vertices and 30 triangles. The remaining 186 vertices and 106 triangles stay fixed. These are geometric components identified through face connectivity and coincident UV/normal seams, not authored GameObjects. No geometry was welded, deformed or repainted, and no images were generated.

The source's black ground skirt remains in the model and is buried by a common render-only ground holdout at the lowest actual book. This corrects the raised-looking first study without deleting arbitrary source geometry. The renderer models native Cull2 and alpha clip 0.5; it does not reconstruct Unity lighting, fog, dithering or near-darkening. The public render_condemned_books.py reproduces both reviewed raw states exactly. Removing the top book changes 28,406 source pixels within 193/47/533/153; source rows 155 onward remain identical. Final fit is 686x833, common foot 343/817, runtime width 181.1765 and full height 220. Actual native scenery, party scale, ground contact and both states were reviewed.

The fresh complete pack retains all old 53 entries, 48 artifact records and 96 PNGs exactly. Only pile_of_scrolls/dd2_farm gains regional art, a name and six contextual result aliases. Omitted default ArtId preserves original classic and other-region presentation. Canonical Warrens/torch interactions, negative-quirk purge, journal/quirk/stress/nothing outcomes, RNG, supplies, used flags, picking, grounding, saves and spawn probabilities retain. No new gameplay identity or natural encounter is claimed.

Native PNG input checks cover opaque clicks, transparent padding and actual torch drag/drop. A two-case ordinary four-native-hero session first gains Shattered Will through occult_scrawlings, then uses a torch on the scriptures and visibly removes that same negative quirk. The result reads The condemned pages burn. / Used Torch. / Rid of Shattered Will. The old glyph's four captures are repeated coverage, not another accepted identity. The final books/no-item replay checks its ordinary stress outcome, exact RNG steps, used state and revisit. Its panel reads The writings have a startling effect on the hero. / Stress increased. The internal Stress 2 token is not presented as two points of stress; the ordinary case applied 15. Initial four no-item captures with old scroll wording are superseded. Of 18 total captures, 14 are final valid coverage, including four old-identity repeats. All four owned QA processes are closed after retained stage-matching PASS.

The final full pack is pack-books-CANDIDATE-v02. Its wording revision retains all 49 artifact records and 98 PNGs byte-for-byte and passes actual installed Core367 checks for all six aliases, old bindings and fallbacks. Prior 17 artifact tests are round381 results, and Release/1330 Core/297 UI are round367 results; none is presented as a new build or test run. No C# build or runtime/config replacement was needed. Accepted coverage is now 54 of the 97 primary identities: 53 base-runtime and one DLC design, with 49 distinct pairs/98 PNGs. Remaining 43 comprise seven base-runtime, ten quest-runtime and 26 DLC designs. Six legacy-only designs and the Faded Memory owner exception remain separate. Saved-campaign, controller and long-session checks are separate from unsaved art QA.

LATEST382: FORBIDDEN RITUAL MARK ACCEPTED
Accepted382 after native PNG holy_water input and two four-hero holy_water/no-item ordinary outcome/RNG/used/revisit cases,10captures for ONEidentity.53accepted IDs52base+1DLC,48pairs96PNGs,all old52entries47records94PNGs exact. Runtime367 unchanged;111targets/config44foreign/raw journals/public source/canonical CSV verified. DD2closed,installer382/all3QA stages consumed,no restore. Remaining44primary designs8base10quest26DLC,legacy/owner separately scoped. Checkpointv32.

The existing occult_scrawlings identity gains Forbidden ritual mark only in the Foetor. A complete native Coven glyph sits inside the complete native deadwood frame already audited for the supported web. Only the glyph disappears after use; the frame remains pixel-identical. Classic and other-region art/name/text retain. Original Warrens holy_water, curse, quirk, stress, RNG and used-state rules retain; no encounter or gameplay identity is added.

The glyph preserves all4vertices/2triangles, UVs and full2048native paint, verified against the installed common bundle. The two complete frame members retain2809vertices/2554triangles/UVs/full2048paint and the existing accepted frame-reference RGBA. New render_ritual_glyph.py models Cull2 and smooth alpha because the actual glyph material is transparent with cutout disabled. Generic clip studies are superseded. Source _Brightness=-0.7 is recorded; the selected rendered RGB multiplier0.3 is an explicit muted-cyan adaptation, not a reconstructed Unity brightness function. Original texture files are unchanged. Complete glyph layout uses a uniform210px height at342/332 on the immutable1024frame plate; no source-geometry deformation or bitmap generation. Full lighting/fog/dither/depth/distortion shader is not reconstructed.

Public compose_state_patch.py retains its same-canvas and20%domain guards. The glyph domain has9805pixels,9389changes,bounds342/332/479/542. All outside RGBA and raw rows542onward are exact; used RGBA equals the native frame reference exactly. Final fitted888x933,commonfoot444/917,width361.672/fullheight380. Offline300/380 and full/0.3glyph comparisons prefer380/mutedcyan. The bright ungraded study is not selected. Complete native books/papers/brazier and rounded-glyph studies remain unselected references; source names do not establish encounters.

Native PNG holy_water click/padding/actual drag-drop and separate four-native-hero holy_water/no-item ordinary outcome/RNG/used/revisit checks pass382 before acceptance. Actual Core367 full53ID48pair/all-old52/classic/other-region/owner/name/result checks pass; prior38117artifact and prior367Release1330Core297UI results remain prior. No C#build382. Candidate53IDs48pairs96PNGs retains all old52entries47records94PNGs exactly. Protected estates/mod saves/abandoned checkout are never used. Saved-campaign/controller/long-session and natural encounters remain separate claims.

LATEST381: OUTDOOR TORCH ACCEPTED IN FOUR DD2 REGIONS
Round381 accepts sconce as Roadside spare torch in all four DD2 outdoor regions.
Read local-art/ui-overhaul/curio-regional-coherence-v31/CONTINUE.md first.
Runtime367 unchanged; full pack-torch-CANDIDATE-v01 installed.52accepted IDs
51base-runtime+1DLC,47distinct pairs94PNGs. Four contexts are one identity/pair.
Old51entries46records92PNGs exact. Canonical ALL/no-supply/TORCHONLY one draw
and original An unburned torch is found. text unchanged; actual every region
awards1torch. Classic original sconce art/name/text and FadedMemory retained.
No gameplay/spawn/save change or natural-encounter claim.

Complete native common_prop_lamppost551v485tri/UV/full2048paint/tint1 retained,
one renderer verified against actual installed source. Used raw RGBA exactly
equals native reference. Only missing unused portable torch/rope is generated.
Two calls: wrong-canvas/redrawn whole-post edit rejected; isolated component
explicitly cropped608/78/827/1159,uniformscale.42,offset612/108 on immutable
1024nativeplate. No native-body registration/repaint or native torch-geometry
claim. Domain41768pixels/20774changes,bounds615/112/701/559,source563+fixed.
Public renderer reproduces native plate pixels; public assembler keeps exact
native body.17artifact tests pass,including2new immutability/crop/domain tests.
Existing20%domain/registration/foot guards retained. Initialfoot899 rejected;
measured947selected. Fit472x832foot236/816width198.5577height350,350preferred
over300 in actual four-region offline comparisons. Cull2/opaque unlit native
paint modeled,not full Unity lighting/fog/dither/outline shader.

Native PNG click/padding and four-native-hero ordinary none-item Torch1,
outcome/RNG/used/revisit pass all four regions. Actual scenery/materials/party/
ground/torch disappearance/results reviewed.24captures8PNG16actors for ONEid.
Default old urn/holy_water PNG health probe is NOT a sconce supply interaction.
Both owned QA processes closed after retained PASS;109targets/config44foreign/
raw journals/prior7source+3ownedPython/2CSV verified. Installer381/both QA
stages consumed,no restore. ActualCore367 full52ID47pair/all-old/fourregion/
classic/owner checks pass381. No C#build;1330Core297UI remain prior367.

Whole assist-torch prefabs are merchant/crowd/wagon/road scenes,not selected
torch bodies; final hierarchy93/103/106nodes resolved without missing parts.
Old get_obj traversal failed and was superseded by correct UnityPy.deref.
Do not repeat those studies or infer absence from old errors. Existing full
native wagon/crowd sprites inspected,not forced into a compact pickup.
45primary designs remain9base10quest26DLC;6legacy/owner separate. Next inspect
appropriate complete native book/paper/glyph sources for Foetor writings.
Preserve all accepted art; no repeated extraction/generation/consumed helpers.
Keep art readiness/runtime integration/encounter availability/gameplay QA
separate. Same job continues to real full completion,usage gate8%,checkpoint
before7-8%reserve/context limit. Never deploy while DD2runs. Protected estates
1/3,all saves and abandoned Documents checkout forbidden. Preserve concurrent
raw bytes; no dirty shared C#build/stale runtime/config/pack restores. HeavyD:
limited space,no unrelated deletion. Hamlet354QA365/expedition340 parked.

LATEST379: NATIVE TANGLE TUTORIAL COFFER ACCEPTED
Round379 accepts bandits_trapped_chest/dd2_forest as Trapped field coffer.
Read local-art/ui-overhaul/curio-regional-coherence-v29/CONTINUE.md first.
Runtime367 unchanged; deliberate pack-trapped-CANDIDATE-v02 installed.
51accepted IDs50base-runtime+1DLC,STILL46distinct pairs92PNGs. No new painting,
generation,extraction,repaint,refit or PNG. Explicit direct same-region native
coffer reuse from accepted356/365 cabinet/Tangle; all old50entries46records
92PNGs exact. Canonical Weald TUTORIAL/key/T2loot/guaranteed no-itemBlight1
unchanged. No shovel interaction or ordinary-spawn/encounter claim. Classic/
other-region art/name/text and FadedMemory retain. Three presentation aliases
replace generic Loot/Effect and effect code with readable key/poison wording.

Native key PNG actual click/padding/drop, mixed four-hero recipient/key then
original owner/key cache/outcome/RNG/states/revisit, and final key/no-item
wording replays pass. Actual Tangle materials/party/ground/result reviewed.
22total captures:8generic recipient frames superseded;14final valid include
4old-source repeats,one new accepted identity. Final panels read The key reveals
valuables hidden inside. / The coffer's trap poisons the hero. / Blight applied.
Canonical raw reports/outcomes unchanged. ActualCore367 full51ID46pair/shared-
art-object/all-old/classic/other-region/owner checks pass379.15artifact tests
prior378,1330Core297UI prior367; no C#build379.107targets/config44foreign/raw
journals/source/CSV preserved,DD2closed. Both379installers/all five QA stages
consumed,backups evidence only,no pending installer/armed restore.

46primary designs remain10base/10quest/26DLC,6legacy and FadedMemory separately.
Continue same job until true full completion. Separate art readiness/runtime
integration/natural availability/gameplay QA;never invent spawns/probabilities.
Check ordinary usage first,no work at<=8%,save before7-8%reserve/context limit.
Repeated unsaved QA authorised after expired26October21:30Paris limit unless
newer human instruction. Protected estates1/3,all mod saves and abandoned
Documents checkout forbidden. Preserve concurrent/raw journal bytes; no shared
dirty C#build,stale runtime/config/individual-pack restores or consumed helpers.
All accepted365-378art retains. Bookshelf342stays,Hope glyph floats. No349
duplicate/347global/helper/generated DinnerCart used variant. Sconce pending,
not native bone votive. Full Shambler building unsuitable compact altar.
Hamlet354QA365/expedition340 parked. HeavyD:,limited space,no redundant exports
or unrelated deletion. No saved/controller/long-session/natural-spawn claim.

LATEST378: SPRAWL STONE SARCOPHAGUS ACCEPTED
Round378 accepts Sprawl-only Locked stone sarcophagus for locked_sarcophagus.
Read local-art/ui-overhaul/curio-regional-coherence-v28/CONTINUE.md first.
Runtime367 unchanged; current deliberate pack-sarcophagus-CANDIDATE-v01 has
50accepted IDs49base-runtime+1DLC,46distinct pairs92PNGs. Old49entries45records
90PNGs exact. Canonical Ruins/key/shovel/Blight1-Bleed1 trap rules unchanged;
classic/other-region original art/name/text and FadedMemory preserve.

Generated closed377 body reused, one local used-lock edit378. Native City
memorial/slab/corridor references, no native geometry/UV/paint/shader claim.
Full drifting used image rejected as a whole body. Reviewed released-lock
domain25828pixels/22357changes,bounds715/471/868/654,all outside RGBA exact.
Lid/effigy/panels/feet fixed; raw before469/from656 exact. Fit2242x833,
foot1121/817,width360/fullheight133.7556.360preferred offline320/360.
Native key/shovel PNG actual click/padding/drop and three four-native-hero
ordinary key/shovel/no-item outcomes,RNG,used/revisit pass,16captures for one
identity. Actual scenery/materials/party/ground/states/result panels reviewed.
15artifact/two actual negative compositor guards/Core367 full50ID46pair and
all-old/classic/other-region/owner checks pass. No C#build;1330Core297UI prior367.
All five owned QA processes closed;107targets/config44foreign/raw journals/
source/CSV hashes verified. Installer378/all QA stages consumed,no restore.
No natural-spawn/saved/controller/long-session or gameplay-change claim.

Remaining primary47 identities11base/10quest/26DLC;6legacy and FadedMemory
separate. Continue same job to genuine completion; usage gate8%,checkpoint
before7-8%reserve. Human21:30Paris26October launch limit expired, repeated
unsaved QA authorised unless newer human limits. Never deploy while DD2runs;
protected estates1/3,all mod saves and abandoned Documents checkout forbidden.
Preserve concurrent/raw journal bytes, no dirty shared C#build/stale runtime/
config/pack restores. HeavyD:,limited space. Hamlet354QA365/expedition340 parked.
LATEST376: NATIVE FOETOR BONE VOTIVE ACCEPTED
Round376 accepts Foetor-only Bone offering stake for skull_altar after
deferred native-party QA. Read local-art/ui-overhaul/curio-regional-coherence-
v26/CONTINUE.md and acceptance.json first. Runtime367 and exact375 deliberate
pack-votive-CANDIDATE-v01 unchanged; no generation/extraction/refit/build/pack
rewrite/deploy376.49accepted identities48base+1DLC,45distinct pairs90PNGs.
All old48entries44records88PNGs exact. Canonical Warrens/no supply/Skull Altar
Adrenaline retain,3farm-only aliases and classic/other-region fallback retain.

The owner's21:30Paris/20:30UTC restriction elapsed before this launch. Earlier
repeated unsaved-QA permission resumes unless superseded by newer human limits.
Native four-hero ordinary no-item outcome, exact RNG steps, effect/result UI,
used state and revisit pass. Actual panel reads The bone offering fills the
hero with fervour. / Battle fervour applied. Original canonical report remains
unchanged. Four actor frames plus two375PNGframes =6captures for one identity.
Actual materials/scenery/party/ground/lower-body stability reviewed. Owned
actor PID39048 closed after retained PASS. DD2CLOSED. No saved/controller/
long-session or natural-spawn claim.

Source/render/fitting evidence remains in v25. Complete native caves renderer259
887v992tri/UV/full2048paint/tint1 retains. Public render_bone_votive.py hides
11whole upper-bundle geometric groups362v416tri, leaving525v576tri fixed;
analysis joins source position seams only, no geometry welding/deformation.
Closed native reference matches;40462source pixels change in330/79/653/315,
source319+/fitted299+ exact. No generation/repaint. NativeCull2/opaque surfaces
modeled, not full lighting/fog/dither shader. Fit470x1021foot235/1005height380.
Sconce stays pending; this native stake is not an unburned-torch pickup.

Actual installedCore367 full49ID45pair/all-old48/classic/other-region/owner/
name/result checks pass376.15artifact tests are prior375results;367Release/
1330Core297UI are prior.105targets/config44foreign/journal/public source/CSV
hashes verified. No pending installer/armed restore. Installer375 and both
qa375 stages consumed; never rerun stale helpers or older pack/runtime/config.
No protected estates1/3,mod saves or abandoned checkout access. Preserve all
concurrent/journal bytes; frozen clean currentHEAD+owned inputs only if needed.
Never deploy while game runs or build shared dirty C#.

Keep iterating using the same job until the97identity DD1-comparable visual set
is finished and verified.49accepted leaves48unfinished:12base/10quest/26DLC.
Six legacy and FadedMemory owner exception separate in104ledger; no inflated
counts or invented spawns. Keep art readiness/runtime integration/natural
availability/gameplay QA separate. Ordinary usage first,no work at<=8%,save
checkpoint before7-8%reserve/context exhaustion; resume after reset. Delete
job only after real completion, not temporary waits or one finished identity.
Next source lead:v25/locked-sarcophagus-source-audit-v01.json already scans
common/city metadata; no directly named coffin/sarcophagus/casket/reliquary
body. Markers/hero shrine are non-body references, burning/turn false matches.
Not global absence proof; no body/pair selected. Ruins/key/shovel/trap mechanics
verified; don't repeat query or force whole architecture. Prefer native full
geometry/UV/paint, generate only gaps, native comparison/QA before acceptance.
Keep all previous accepted art, no347global/helper/generated DinnerCart used
variant or349duplicate. Bookshelf342 stays,Hope glyph floats,full Shambler
building unsuitable compact altar. Tutorial bandits chest unselected.
Hamlet354QA365/expedition340 parked. HeavyD:limited space,no redundant exports
or unrelated deletion. Quiet routine progress; notify meaningful milestones,
failures, completion or actual required user action.

LATEST375: NO LAUNCH BEFORE21:30PARIS; NATIVE VOTIVE CANDIDATE
OWNER LIMIT: no DD2 launch/input before2026-10-26 21:30Europe/Paris,
20:30UTC. Earlier repeated unsaved-QA permission resumes after that deadline.
DD2CLOSED. qa375.ps1 has a hard UTC launch guard. Work offline until then.

Round375 prepares a native Foetor Bone offering stake for skull_altar.
Read local-art/ui-overhaul/curio-regional-coherence-v25/CONTINUE.md first.
Runtime367 unchanged. Accepted baseline remains374:48IDs47base+1DLC,
44pairs88PNGs. Current pack-votive-CANDIDATE-v01 was installed for QA BEFORE
the new human limit:49candidate IDs45pairs90PNGs, NOT ACCEPTED. Native party/
ordinary effect/result/used/revisit QA has never launched and remains pending.
All old48entries44records88PNGs exact. Canonical Warrens/no supply interactions/
Skull Altar Adrenaline verified. Regional-only farm binding and3text aliases
retain original classic/other-region art/name/text and all rules/data hashes.

Complete native caves_skull_torch_01 renderer259, mesh5/first3/count1, keeps
887vertices992triangles/UV/full2048paint/tint1 exact against actual installed
caves_cultist/common/cave bundles. It is unsuitable as an unburned-torch pickup;
sconce remains pending. As an outdoor bone votive it fits Foetor unholy context.
Adapted context/state, no shipped encounter/spawn claim. Public
render_bone_votive.py groups17 disconnected geometry assemblies by source
position seam analysis only, without welding/deforming geometry. Used hides
11whole upper-bundle groups0,3,5,7,8,9,11,12,13,14,15:362v416tri. Remaining
525v576tri lower stake/skull/hide/bindings fixed. Groups are not authored
GameObjects. Closed pixels match native reference;40462source pixels change
inside330/79/653/315. Source rows319+ and fitted rows299+ exact. No generation/
repaint. NativeCull2/cutout-disabled modeled, not full lighting/fog/dither/
neardark shader. Eight old background dependency skips outside selection,
none on selected renderer. Initial pre-output guard caught mistaken hand-added
totals; source-derived362/416 verified before first pair. Final
native-votive-pair-v01/fitted-v01:470x1021/foot235,1005,width174.9265,height380.
380preferred over340 in actual farm corridor/room comparisons.

15artifact and actualCore367 full49ID45pair/all-old/classic/other-region/owner/
alias checks pass. No C#build375;367Release1330Core297UI remain prior. Native
PNG opaque DrawProp clicks/padding/context/ground/states pass,2frames. Default
old decorative_urn/holy_water probe is separate, not a skull-altar supply.
PNG process already exited after PASS; retained log, no process killed.
No launch-actors.json exists. After20:30UTC verify fresh usage/current105target/
source hashes/game closed, then launch the unused qa375 actors stage. Inspect
actual effect label, party contrast, ground, used state and revisit; retain
PASS and close exact validated owned PID. Do not accept/promote counts before
that native check. If wording needs revision, deliberately rebuild preserving
all old art/entries and deploy only while DD2closed, never stale helpers.

105current installed targets/config44foreign/journal/public source/CSV hashes
verified. Installer375 consumed,before375 evidence only,no pending installer/
armed restore. Do not overwrite this QA candidate with an older pack or stale
runtime/config.104-ID ledger retains48accepted counts and skull-altar candidate
separately; pending13base/10quest/26DLC/6legacy/owner exception remain. Preserve
canonical IDs/outcomes/RNG/supplies/states/picking/ground/saves/spawn/classic/
FadedMemory. No protected estates1/3,mod saves or abandoned checkout access.
Preserve concurrent/journal bytes; frozen clean currentHEAD+owned inputs only
if C#build needed. Keep prior accepted art; old347global/helper/generated
DinnerCart used variant and349duplicate forbidden. Bookshelf342 stays,Hope
glyph floats,full Shambler building unsuitable compact altar. Tutorial bandits
chest unselected. Hamlet354QA365/expedition340 parked. HeavyD:limited space,
avoid redundant exports/unrelated deletion. Ordinary usage first,no work at
<=8%,full checkpoint before7-8%reserve/context exhaustion.

LATEST374: TANGLE FIELD COFFIN ACCEPTED
Round374 accepts Tangle-only Weathered field coffin for ancient_coffin.
Read local-art/ui-overhaul/curio-regional-coherence-v24/CONTINUE.md and
acceptance.json first. Runtime367 unchanged; deliberate pack-coffin-CANDIDATE-
v01 installed.48design IDs47base-runtime+1DLC,44pairs88PNGs. Old47entries/
43records86PNGs exact. Canonical Weald/no supply interactions verified from
installed CSV, hashes unchanged. Regional-only omitted default keeps original
classic/other-region art/name/text. Existing outcome wording also retains.

Existing362 common/forest/cave container index has no coffin body. Native grave
markers/earth and whole Guardian/Shambler architecture are unsuitable coffins.
Four built-in image_gen calls reference native Tangle coffer, field grave and
actual corridor. Generated raster art, no native geometry/UV/paint/shader claim.
Original closed and restrained ajar edit selected. Cutout trial rejected as
unnecessary transparent-RGB halo cleanup plus repaint; fully raised lid draft
rejected body/rim drift/broad change. All prompts/originals/hashes privateD:.
Full ajar edit1429628RGBA pixel drift includes transparent RGB;326307lower
visible pixels also change. It is never used as whole body. Existing public
compose_state_patch.py applies reviewed lid/cavity domain only:290129mask/
288277changed,bounds110/420/1501/652. Outside original RGBA and raw rows652+
exact; fitted lower body rows747+ exact. Lower front wall, handles, moss and
ground fixed. Existing20%mask/registration guards retain; two actual wrong-
canvas/excessive-domain probes reject. Final raw-pair-v01/fitted-v01,1534x1032,
foot767/1016,width360/fullheight242.1904 including transparent upper space.

Native paint comparison and actual Tangle corridor/room320/360 review prefer
360. Native PNG coffin DrawProp clicks/padding pass; its default old decorative
urn/holy-water probe is separate, not a coffin supply. Real-four-hero ordinary
no-item outcome/RNG/used/revisit pass,6captures. Loot observed; nothing/quirk
branches not forced. No natural-spawn/saved/controller/long-session claim.15artifact/two
negative guards/actualCore367 full48ID44pair/all-old/classic/other-region/owner
checks pass. No C#build374;367Release1330Core297UI remain prior. Both owned QA
processes closed.103targets/config44foreign/journal/public source/CSV hashes
verified. Installer374 consumed,before374 evidence only,no pending restore.

Continue refreshed104-ID ledger:v24/context-audit-104.json. Pending13base/
10quest/26DLC/6legacy plus FadedMemory owner exception separate scopes. Counts
do not establish encounters or every-region review. Native suitable complete
geometry/UV/full paint first, generated only for demonstrated gaps, require
native comparison/acceptance. Do not redo accepted art or infer spawns. Keep
prior365-373 pairs, all cabinet regions/travel case/slab/barnacle chest. Old347
global pack/helper/generated DinnerCart used variant and349duplicate forbidden.
Bookshelf342 stays,Hope glyph floats,full Shambler building unsuitable compact
altar. Tutorial bandits chest remains unselected,Weald/key/no-item guaranteed
Blight1, not normal random chest or shovel target. Hamlet354QA365/expedition340
parked. Repeated unsaved QA permission active; never deploy while game runs.
Protected estates1/3,mod saves and abandoned checkout forbidden. Preserve
concurrent/journal bytes; frozen clean currentHEAD plus owned inputs only if
C#build needed. No stale runtime/config restores or consumed helpers. HeavyD:
limited space,avoid redundant exports/unrelated deletion. Ordinary usage first,
no work at<=8%,full checkpoint before7-8%reserve/context exhaustion.

LATEST373: NATIVE TANGLE TREATMENT REMAINS ACCEPTED
Round373 accepts the Tangle-only Abandoned treatment slab for canonical
mummified_remains. Read local-art/ui-overhaul/curio-regional-coherence-v23/
CONTINUE.md and acceptance.json first. Runtime367 unchanged; deliberate
pack-remains-CANDIDATE-v01 installed.47 design IDs,46 base-runtime plus1 DLC,
43 distinct pairs/86 PNGs. All old46entries42records84PNGs exact. Canonical
Weald/bandage verified; original classic/other-region art/name/text retain
through regional_only omitted default. Four regional result aliases only.

Public render_field_remains.py keeps complete native forest Chirurgeon table
76v46tri and corpse4746v6813tri in their original relative pose. Geometry/UV/
full2048 table paint/full1024 corpse paint/tints match actual installed source.
Complete native sack475v640tri/full2048paint is uniformly .9scaled and placed
beside slab, depth aligned to common foot. Used hides only whole sack. Native
table/body fixed,5297v7499tri closed/4822v6859tri used. Adapted regional scene
and searched cue, not a shipped encounter. No generation/repaint/deformation.
Cull2/cutout-disabled modeled, not full native outline/lighting/fog shader.
Used pixels match untouched fixed reference exactly;14691source pixels change
inside sack bounds41/575/181/744. Final native-remains-pair-v02/fitted-v01,
1680x834,foot840/818,width360/fullheight178.7143. v01 rejected stale-camera
projection landmarks; final public recipe updates dependency graph first.

Actual native scenery/party/ground/states/result reviewed. Bandage PNG actual
click/padding/drop and two four-hero bandage/no-item ordinary outcome/RNG/used/
revisit cases pass,10 final valid captures. First bandage party4frames are
superseded after process exit/native IMainInstaller teardown error before full
log retention; final bandage-final-actors replay passes.14total frames, no
inflated identity count. No natural encounter, saved campaign/controller/
long-session claim; no-item loot observed, other branches not forced.15artifact and
actualCore367 full47ID43pair/all-old/classic/other-region/owner checks pass.
No C#build373;367Release1330Core297UI remain prior. All four owned processes
closed.101installed targets/config44foreign/journal/public-source/CSV hashes
verified. Installer373 consumed,before373 evidence only,no armed restore.

Continue refreshed104-ID ledger:v23/context-audit-104.json. Pending14base/
10quest/26DLC/6legacy plus FadedMemory owner exception remain separate. Counts
do not prove natural encounters or every-region review. Inspect actual current
binding/canonical region/supply before choosing suitable complete native art.
Generate only demonstrated gaps and require native acceptance at corridor
scale. Keep accepted four cabinet paintings, travel case and all prior pairs.
Old347global pack/helper/generated DinnerCart used variant and349duplicate
forbidden. Bookshelf342 stays,Hope glyph floats,full Shambler building/woodland
unsuitable compact altar. Hamlet354QA365 and expedition340 parked. Repeated
unsaved QA permission active,never deploy while game runs. Protected estates
1/3,mod saves and abandoned Documents checkout forbidden. Preserve concurrent
and journal bytes; only frozen currentHEAD plus owned inputs if C#build needed.
No stale runtime/config restores or consumed helpers. HeavyD:limited space,
avoid redundant exports/unrelated deletion. Ordinary usage first,no work at
<=8%;full checkpoint before7-8%reserve/context exhaustion.

LATEST372: NATIVE SHROUD CHEST REUSED EXPLICITLY
Round372: Barnacled sea chest accepted for barnacle_crusted_chest/dd2_coast.
Read local-art/ui-overhaul/curio-regional-coherence-v22/CONTINUE.md first.
Runtime367 unchanged; deliberate pack-barnacle-CANDIDATE-v01 installed.
46design IDs45base-runtime+1DLC, still42distinct paintings/84PNGs. Zero new
painting/generation/extraction/PNG. Explicitly reuses accepted358/365 complete
native Shroud chest from cabinet/coast. All old45entries42records84PNGs exact.
Canonical Cove/shovel verified; original classic/other-region art/name/text
retain through regional_only omitted default. Four coastal result aliases only.

New selection regional_aliases maps recipient to direct painting owner. Source
must own and bind the SAME reviewed painting in the SAME region. Explicit,
one-hop, unprotected/reviewed sharing only. Implicit/chained/protected/unknown/
different-region/unused aliases and changed pair pixels rejected. Global
original-sprite alias rules retain. No duplicate artifact count.15artifact tests
pass including three new ownership/integrity/dedup tests. Prior371 manifest/
84PNG rebuild byte-identical. ActualCore367 full46ID42pair/shared-object and
old/classic/other-region/owner checks pass. No C#build372;367Core1330/UI297 prior.
Native shovel PNG clicks/padding/drop, mixed four-hero recipient/shovel then
source/key shared-cache closed/used/outcome/RNG/revisit and separate no-item
case pass.14captures include4source repeats, not14identities. Native context,
ground, states and result panels reviewed. No-item observed loot branch; bleed/
nothing not separately forced. All three owned processes closed.99targets/
config44foreign/journal/source/CSV hashes verified; installer consumed,no restore.

Continue refreshed104-ID ledger:v22/context-audit-104.json. Pending15base-runtime/
10quest/26DLC/6legacy plus FadedMemory owner exception remain distinct scopes.
No new IDs/encounters/rules/RNG/supplies/states/saves/spawn/classic/owner changes.
Counts do not prove natural encounters or every-region review. Prefer complete
native geometry/UV/full paint; generate only demonstrated gaps and verify at
actual corridor scale. Keep four cabinet paintings,371travel case and prior
accepted art. Old347global pack/helper/generated DinnerCart used variant and
349duplicate forbidden. Bookshelf342 stays,Hope glyph floats,full Shambler node
unsuitable compact altar. Hamlet354QA365/expedition340 parked. Repeated unsaved
QA permission active,never deploy while game runs. No protected estates1/3,
mod saves or abandoned checkout. Preserve concurrent/journal bytes; frozen
clean HEAD+owned inputs only for C#builds. No stale runtime/config/helper runs.
HeavyD:limited space,avoid redundant exports/unrelated deletion. Ordinary usage
first,no work at<=8%,full checkpoint before7-8%reserve/context exhaustion.
Saved/controller/long-session QA remains separate.

LATEST371: TANGLE TRAVEL CASE ACCEPTED
Round371 adds Tangle-only lost_luggage/dd2_forest, Abandoned travel case.
Read local-art/ui-overhaul/curio-regional-coherence-v21/CONTINUE.md and acceptance.
Current deliberate pack-luggage-CANDIDATE-v02 is accepted and installed;
runtime367 unchanged.45design IDs:44base-runtime+1DLC,42pairs/84PNGs. All old
44entries41records82PNGs retain. Regional-only omitted default preserves classic
and other regions' original art/name/text. No gameplay identity or spawn added.

Canonical installed CSV confirms Weald/key/antivenom. Native gaunt luggage is
already open and cannot satisfy that key affordance; it remains an unselected
reference, not forced into service. Two built-in image_gen calls fill the closed
portable canvas/leather case gap using native luggage/coffer/Tangle references.
Generated raster art, no native geometry/UV/paint/shader claim. Full used edit
repaints635409pixels and is not used as whole body. Public local-state composer
applies reviewed lock-domain-v01:all RGBA outside exact,42532changed pixels,
bounds718/593/949/840,raw rows above580/below850 exact. Lid/straps/handle fixed,
released padlock searched cue. Final raw-pair-v01/fitted-v01,1880x933foot940/917,
width320/fullheight158.8085. Native references, actual forest corridor/room/party,
ground/state and three result panels reviewed. Four regional text aliases only;
the no-item case exposed internal Blight1, now Blight applied.

Actual key/antivenom clicks/padding/drag-drop and three real-four-hero key,
antivenom/no-item ordinary outcome/RNG/used/revisit cases pass,16captures.
12artifact and actualCore367 full45ID42pair/all-old-entry/classic/other-region/
owner fallback checks pass. No C#build371;367Release1330Core297UI remain prior.
99targets/config,44foreign/journal bytes,source/canonical CSV hashes verified.
All six owned QA processes closed, both installers consumed, no pending restore.
Initial no-item4frames superseded by final label recheck;20total/16final valid.

Continue refreshed104-ID context ledger:v21/context-audit-104.json.
Pending16base-runtime,10quest-runtime,26DLC,6legacy and FadedMemory owner exception
are distinct scopes. Counts do not prove natural encounters or every-region QA.
Keep all four regional cabinet paintings and prior accepted art. Do not repeat
accepted generation/extraction, force unsuitable bodies or infer spawns from
names/fixtures. Prefer suitable complete native geometry/UV/full paint; generate
only demonstrated gaps and require actual-scale native acceptance. Canonical
IDs/outcomes/RNG/supplies/states/picking/ground/saves/spawns/classic/owner retain.
Bookshelf342 stays,349duplicate rejected,Hope glyph floats;old347global pack/
helper and generated DinnerCart used variant forbidden. Full Shambler node
unsuitable compact altar. Hamlet354QA365 and expedition340 parked. Repeated
unsaved QA permission active, never deploy while game runs. No protected
estates1/3/mod saves/abandoned checkout. Preserve concurrent edits/journal bytes;
only frozen clean HEAD+owned inputs for builds. No stale runtime/config restore
or consumed helper runs. Heavy outputsD:,limited space; avoid redundant exports
and unrelated deletion. Ordinary usage first,stop at<=8%;full checkpoint before
7-8%reserve/context exhaustion. Saved/controller/long-session QA remains separate.

LATEST370: FOUR DISTINCT REGIONAL CABINET FITTINGS ACCEPTED
Read local-art/ui-overhaul/curio-regional-coherence-v20/CONTINUE.md first.
Round370 adds only locked_display_cabinet/dd2_farm art, Locked farm coffer.
Current deliberate pack-foetor-CANDIDATE-v01 is accepted and installed with
44 design IDs:43 base-runtime plus1 DLC,41 pairs/82 PNGs. Runtime367 unchanged.
The farm fitting has a flat plank lid, vertical boards, diagonal timber brace,
dull iron and short skids. Two built-in image_gen calls fill the demonstrated
native source gap using native coffer/cart/region references. This is generated
raster art, not native geometry/UV/paint or shader work. Final raw-pair-v01,
lock-domain-v01 and fitted-v01 keep every original RGBA outside the reviewed
local released-padlock domain exact. Full used edit is not a valid whole-body
replacement. Lid stays closed after search. Fit1862x933,foot931/917,width340,
fullheight170.3652, reviewed against native art and actual farm party/scenery.
Actual key/shovel PNG clicks/padding/drag-drop and two full four-native-hero
outcome/RNG/used/revisit cases pass,12 captures.12 artifact tests and actual
Core367 full44ID41pair/all-entry/classic/other-region/name/message/owner checks
pass. No C# build370;367 Release/1330Core/297UI remain prior. All old40records/
80PNGs, other3cabinet regions, classic, four names/twelve messages exact.
97 installed targets/config,44 foreign WIP/journal bytes and prior367/public
helper source hashes verified. DD2 closed, installer consumed, no armed restore.

All four cabinet regions now have distinct accepted paintings. Continue the
remaining104-ID context ledger, refreshed in v20/context-audit-104.json.
Accepted43 of60base-runtime and1of27DLC; pending17base-runtime,10quest-runtime,
26DLC,6legacy and the FadedMemory owner exception are distinct scopes. Counts
do not prove natural encounters or every-region acceptance. Inspect complete
native sources and actual canonical region/interaction first. Earlier whole
gaunt luggage/open spill was unsuitable as a locked cabinet; it is only a
possible study for an appropriate existing luggage identity, not selected art.
Keep all prior accepted pairs. Old347global pack/helper and generated Dinner
Cart used variant remain forbidden; bookshelves342 stay,349duplicate rejected,
Hope glyph floats; full Shambler building/woodland node is not a compact altar.
Preserve IDs/outcomes/RNG/supplies/states/picking/grounding/saves/spawns/classic/
FadedMemory. Repeated unsaved launch/QA permission remains active; never deploy
while DD2 runs. Protected estates1/3,mod saves and abandoned Documents checkout
forbidden. Never restore stale runtime/config or run consumed installers.
Build only clean frozen currentHEAD plus owned inputs if needed, never shared
dirty C#. Hamlet354 QA passed365 and stays parked for owner notes; expedition340
parked. Saved/controller/long-session QA not newly done. Heavy outputs D:,about
1.3GiB free; avoid redundant exports/unrelated deletion. Ordinary usage first,
no project work at<=8%remaining; checkpoint before7-8%reserve/context exhaustion.

LATEST369 DISTINCT SPRAWL CACHE ACCEPTED; RUNTIME367 UNCHANGED:
Read local-art/ui-overhaul/curio-regional-coherence-v19/CONTINUE.md first.
Final deliberate pack-sprawl-CANDIDATE-v01 changes only cabinet/dd2_city art,
same Locked street cache name/wording. Generated missing coffer body uses
native Tangle/Shroud and Sprawl references; no native geometry/UV/shader claim.
Public compose_state_patch.py applies only reviewed released-padlock paint;
all original RGBA outside private mask exact. Lid stays closed after search.
Three built-in imagegen calls; full-open draft wrong canvas/body drift and
first incomplete shackle mask rejected. Selected raw-pair-v04/maskv02/fitted-v01,
1488x934 foot744/918 width340 height213.414. Native comparisons and actual City
scenery/party/ground/state/released-lock readability reviewed. Actual key/shovel
drag/drop, clicks/padding and two full four-hero outcome/RNG/used/revisit cases
pass,12captures.12artifact tests, two actual negative composition guards and
actualCore367 full44ID40pair/otherregion/classic/name/message/owner checks pass.
No C#build369;367Release1330Core297UI remain prior. Accepted44design IDs=
43base-runtime+1DLC stay44, now40pairs/80PNGs. All old39records78PNGs, other
three cabinet regions, classic, four names and twelve messages exact.95targets/
config/44foreign/journal bytes/prior367source and new recipe hashes verified.
All owned QA processes closed, installer consumed, no armed restore. Prompts,
native refs/masks/coordinates and generated copies privateD:, originals retained.
Next suitable distinct Foetor cabinet fitting remains open: current farm body
is interim locked_strongbox. Continue fresh104-ID context baseline; do not redo
accepted art or force prior icons/open luggage/indoor cabinet/depot studies.
368cask/rack,367stump,366nativecart and365batch accepted; old347global pack/helper
and generated DinnerCart used variant stay forbidden. Bookshelf342 stays, Hope
glyph floats; full Shambler node unsuitable compact altar. Canonical IDs/rules/
RNG/supplies/states/picking/ground/saves/spawns/classic/FadedMemory retain.
Human repeated unsaved launch permission active; never deploy while running.
Protected estates1/3/mod saves/abandoned checkout forbidden. Hamlet354 finishes
passed QA365 and stay parked; expedition340 parked. Saved/controller/long-session
QA not newly done. HeavyD: about1.3GiB free; preserve concurrent bytes, build only
frozen currentHEAD+owned inputs if needed. Ordinary usage first, stop at<=8%,
complete checkpoint before7-8%reserve or context exhaustion. No stale restores.

LATEST368 FOETOR CASK/RACK ACCEPTED; RUNTIME367 UNCHANGED:
Read local-art/ui-overhaul/curio-regional-coherence-v18/CONTINUE.md first.
Final deliberate pack-farm-CANDIDATE-v02 adds only moonshine_barrel/dd2_farm
Fermenting farm cask and knife_rack/dd2_farm Abandoned butcher's rack. Existing
347generated PNG pairs exact, not native geometry; no new generation/repaint/
refit. Caskwidth340/height328.6152; rack displaywidth350/height383.871 instead
of382.9412/420, same canvas/foot. Actual farm corridor/room/native-party art,
state and grounding reviewed. PNG clicks/padding plus actual bandage/herbs
drag/drop pass; two full four-hero outcomes/RNG/used/revisit cases and one final
cask wording case pass.18captures include repeats; initial cask text superseded.
Two exact Foetor-only aliases fix canonical herbs result incorrectly naming
antivenom and show Damage increased. instead of internal effect ID. Canonical
CSV/reports/effects/supplies/RNG/states/saves/spawns/classic/FadedMemory retain.
Accepted44design IDs=43base-runtime+1DLC,39pairs/78PNGs; old42entries37records
74PNGs exact.12artifact and actualCore367 full44ID39pair/fallback/wording checks
pass368. No C#build368;367Release1330Core297UI remain prior.93installed targets/
config/44foreign/journal bytes verified. All owned QA processes closed, helpers
consumed, no pending installer or armed restore. No347draft identity remains
pending that batch, but old global pack/helper and rejected generated Dinner
Cart used image must never install; native366cart and stump367 stay accepted.
Continue fresh baseline with remaining104-ID ledger and suitable distinct
Sprawl/Foetor cabinet fittings. Prior icons/open luggage/indoor cabinet/depot
studies remain unselected; do not repeat or infer encounters from source names.
Prefer complete native geometry/UV/full paint; generate only demonstrated gaps.
Bookshelf342 stays, Hope glyph floats, full Shambler node unsuitable compact
altar. Repeated unsaved launch/QA permission active; never deploy while running.
Protected estates1/3/mod saves/abandoned checkout forbidden. Hamlet354 finishes
passed QA365 and stay parked; expedition340 parked. Saved/controller/long-session
QA not newly performed. HeavyD: about1.4GiB free; preserve foreign/concurrent
bytes, use frozen currentHEAD+owned inputs only for builds. Ordinary usage first;
stop at<=8%, full checkpoint before7-8%reserve or context exhaustion.

LATEST367 TANGLE STUMP ACCEPTED; CURRENT RUNTIME367:
Read local-art/ui-overhaul/curio-regional-coherence-v17/CONTINUE.md first.
Only old_tree/dd2_forest adds Rotting stump using existing347generated pair;
no new generation/repaint/refit, no native-geometry claim. Original PNG pixels
retain. Actual Tangle corridor/room/native-hero context, opaque click/padding,
antivenom drag/drop, ordinary outcome/used/revisit pass.6valid captures indexed.
First PNG fixture rejected valid antivenom at QA whitelist before captures;
only two opt-in QA allowlists now include it. Gameplay unchanged. Fresh frozen
HEAD81186bf plus CurioPreview.cs/CrawlSceneryCheck.cs inputs only, runtime367;
never restore stale365/354/355 binaries or config. Release0errors3oldwarnings,
1330Core/297UI/12artifact tests and actualCore367 full-pack/fallback checks pass.
Accepted42design IDs=41base-runtime+1DLC,37pairs/74PNGs, not42natural spawns.
Current deliberate pack-tree-CANDIDATE-v01 retains all old41entries36records
72PNGs and classic/other-region/FadedMemory fallback. No rules/RNG/supplies/
states/save/spawn changes.89targets/config/44foreign/journal bytes verified;
all owned QA processes closed, installers consumed, no armed restore.
New common/city/farm/camp/inn/story container search yields monochrome pickup
icons, open luggage spill and indoor cabinet, not selected outdoor locked
coffers. Academic depot stays unselected complete reference. Do not repeat
those studies or infer encounters from names. Continue fresh baseline with
suitable distinct Sprawl/Foetor caches/remaining104-ID ledger. Moonshine and
KnifeRack347drafts unaccepted; old347global pack/helper must not run. Accepted
native366cart stays, oldgenerated cart used image stays rejected. Bookshelf342
stays, Hope glyph floats, Shambler whole node unsuitable compact altar.
Repeated unsaved launch/QA permission active; never deploy while running.
Protected estates1/3/abandoned checkout forbidden. Hamlet354 nativeQA passed365
and stays parked; expedition340 parked. Heavy D:, monitor limited space. Build
only frozen currentHEAD+owned inputs; preserve foreign changes and journal
bytes. Ordinary usage first; stop at<=8%, checkpoint before7-8%reserve/context.

LATEST366 NATIVE FOETOR MEAT CART ACCEPTED AND INSTALLED:
Read local-art/ui-overhaul/curio-regional-coherence-v16/CONTINUE.md first.
Current runtime365 is unchanged. Final rebuilt pack-cart-CANDIDATE-v02 adds
only dinner_cart/dd2_farm, Abandoned meat cart, and one contextual Loot result
alias. Accepted41 design IDs:40base-runtime plus1DLC;36pairs/72PNGs. All old
40entries/35records/70PNGs retain. No gameplay/spawn/classic/FadedMemory changes.
Complete native cart5748v/7232tri/UVs/full1024paint/tint verified against actual
installed bundles. Used hides four whole draped offal strips with their reverse
surfaces,1172v/1832tri; carcass/timber/fittings fixed. No generation or repaint.
Public render_meat_cart.py reproduces prototype/reference pixels exactly.
NativeCull2/cutout disabled; full outline/lighting/fog shader not reconstructed.
Native PNG/input/padding/herb-drop case passes; two real-four-hero runs pass
ordinary outcome, used state, final result wording and revisit.10valid captures
include repeats, not10identities.12artifact tests and actual installedCore365
full41ID/36pair/fallback checks pass. No C#build366;365Core1330/UI297 remain prior.
87installed targets/config and44foreign files verified. All owned QA processes
closed. Install/wording helpers consumed, backups are evidence not armed restores.
No protected estates or mod saves accessed. Latest timed human launch permission
is active; repeated QA permitted, never deploy while game runs. No need to ask
again. Old347full generated cart used image/global pack stay rejected; three
other347drafts unaccepted. Continue fresh baseline with suitable Sprawl/Foetor
cabinet fittings and remaining104-ID ledger. Do not redo accepted art or infer
encounter locations from forced fixtures. Hamlet354 visualQA passed365 and stays
parked for owner notes; expedition340 parked. Saved campaign/controller/long-
session QA not newly tested. Heavy D:, preserve concurrent/journal bytes, no
shared dirty C# builds/stale runtimes/config restores. Ordinary usage first,
stop at8%remaining and checkpoint before7-8%reserve/context exhaustion.

LATEST365 NATIVE REGIONAL CURIOS ACCEPTED AND INSTALLED:
Read local-art/ui-overhaul/curio-regional-coherence-v15/CONTINUE.md first.
Nine regional pairs from350/355/356/358/359/360/361/362/364 are now accepted
and installed through a deliberately rebuilt combined packv03. Current runtime
is fresh365, not354 or stale355. Accepted40design IDs/35pairs/70PNGs:39base-runtime
IDs plus1DLC design. Do not claim40of70runtime. Six newly painted identities,
nine new regional pairs; eight canonical IDs. All old26records/52PNGs retain.
Twelve native PNG/input cases pass,24captures. Nine four-native-hero cases pass,
36captures; actual ordinary supplies/outcomes, used state and revisit. Four final
report cases pass,16captures; final offering-label case passes,4captures. The80
valid captures are indexed; art boards and result views reviewed. Fixturev01
step timing andv02end-of-frame screenshots were rejected; usev03art/v04reports.
New report text clears its scroll border. Region effect aliases show Stress
relieved./Torchlight increased./Stress increased. instead of technical IDs. Canonical reports,
outcomes, RNG, saves, supplies, classic/other-region fallbacks and spawns retain.
Release0errors3oldwarnings,1330Core/297UI/12artifact tests pass. Core first needed
its exact native catalog fixture in the frozen private test directory.
Fresh HEAD2103d25 plus4explicit owned C#inputs only; no shared dirty build.
One-shot deployment andruntime refreshes are consumed. Current hashes in final-
checks.json/acceptance.json; do not restore old354/config or run old installers.
All44foreign files/config/Hamlet assets retain. No protected estates1/3 or mod
saves accessed. Native QA uses synthetic unsaved maps, not proof of natural
spawns; saved campaign reload/controller/long-session QA remains separate.
Sprawl/Foetor cabinet bodies remain interim. Four347drafts still unaccepted;
bookshelf342 stays,349duplicate rejected, Hope glyph intentionally floats.
Hamlet354 Mountain/ground/Guild finishes now pass native overview/zoom and full
10-service/input/camera/cache/resize QA. No Hamlet art changes365. All owned QA
processes closed. Expedition340 remains parked.
Preserve104design/70runtime/27DLC/6legacy/FadedMemory scopes and foreign journal
bytes. Heavy D:, ordinary usage first,7-8%reserve. New human launch permission
below is ACTIVE after the elapsed deadline; older no-launch/status lines below
are historical. Never deploy while game runs.

NEW HUMAN PERMISSION 2026-10-26:
Launch and repeated game QA authorised after 20 minutes from the05:56:52UTC
clock read, so not before06:16:52UTC /07:16:52CET Paris. Until then work
offline. Never deploy while the game runs. Protected estates1/3 remain forbidden.
See v14/launch-permission.json. This supersedes the older no-launch lines below
only after that deadline. Prepare fresh frozen current-HEAD QA binaries; never
deploy stale355 binaries or build shared dirty C#. No game launch/input yet.

LATEST364 SUPPORTED TANGLE WEB OFFLINE CANDIDATE:
Read local-art/ui-overhaul/curio-regional-coherence-v14/CONTINUE.md first.
Keep DD2 closed; no launch/input until explicit newer human permission.
Public render_supported_web.py keeps complete native Coven frame2809v/2554faces,
both cords/wood members/all fittings/UVs/native2048paint/tint/pose. Complete
native111v/92face web keeps faces/UVs/native1024bitmap, but positions retargeted
through four painted attachments. Do not claim unchanged native web geometry.
Painted barycentric anchors avoid transparent geometry tips; max error1.01e-7,
0.025depth embed, no face folds. Shared UV support-domain mask hides unsupported
outer fragments; used-only UV mask opens centre. Frame fixed, no bitmap edits
or generation. Render-only ground holdout at nativeY1.0 buries skirts without
deleting geometry. Web tint adapted from nativeblack to mutedbone[.38,.46,.40],
compared with native-tint reference. Correct cutoff0.247web/0.5frame; full
lighting/wind/dither not recreated. Final native-web-pair-v01/fitted-v01, fit
888x933, foot444/917, width361.672/fullheight380 preferred over330 in actual
Tangle corridor/room composites. Frame/native-tint refs match prototype pixels;
no opaque frame pixels lost. State delta275/546/387/645; above300/below700 exact.
Separate pack-web-CANDIDATE-v01 adds only regional-only cosmic_spiderweb/
dd2_forest, Webbed deadwood. Original web text/bandages/loot/quirks/RNG/states/
saves/spawns/classic/other regions retain. Frozen clean Core355 full35ID/27pair
checks and12artifact tests pass364. No C# build/install/launch/input/host/estate/
save/deploy. UNINSTALLED/UNACCEPTED; current354 cannot parse omitted defaults.
No installer/restore armed. Native context/actors/shader/hover/bandage/return
QA awaits permission. Runtime354/Hamlet/config/67targets/44foreign files/
accepted34IDs26pairs52PNGs retain. Prior candidates350/355/356/358/359/360/361/362
stay separate; do not redo/combine blindly. Initial prototypes rejected for
geometric-tip anchors, floating strips or exposed skirts; do not promote them.
Preserve all canonical rules and104/70/27/6/FadedMemory scopes. Hamlet QA only,
expedition340 parked. Heavy D:, protected estates1/3, no abandoned checkout,
shared dirty build or stale restores. Ordinary usage first;7-8%reserve.

LATEST363 NATIVE WEB ALPHA SOURCE AUDIT, NO NEW CANDIDATE:
Read local-art/ui-overhaul/curio-regional-coherence-v13/CONTINUE.md first.
Keep DD2 closed; no launch/input until explicit newer human permission.
Public inspect_native_material.py resolves actual shader properties using the
private UnityFS index. Native cobweb material uses Red Hook/Lit/Environment,
shader dependency in shaders_assets_all.bundle. Declared Cutoff is
_AlphaClip_Override=0.24699999 and _____ISALPHACUTOUT_ON is enabled. Saved
_Cutoff=0 is absent from shader property list. Earlier native-cutoff0 advice
is corrected; do NOT use that zero. Property-list absence alone is not proof
about every compiled uniform/branch. Opaque grave-marker comparison has
declared0.5 but cutout keyword disabled. Original web geometry/UV/full1024paint
match actual source:93v/92faces and111v/92faces. Six diagnostic renders compare
0.4/0.247/0.0 with unchanged native inputs and black tint. Declared-property
study has29401/31660nonzero-alpha pixels vs26212/28172generic and40072/42863zero.
These are isolated alpha studies, not full lighting/wind/dither/compiled-shader
recreation or native QA. No new pair/frame/used state/fit/pack/C# build/tests/
installation363. Prior362twelve artifact tests/355Core tests remain prior.
Runtime354/Hamlet/config/67targets/44foreign files/accepted34IDs26pairs52PNGs
retain. No installer/restore armed; no game launch/input/host/estate/save/deploy.
Completed362Tangle grave and earlier candidates remain separate/uninstalled/
unaccepted; do not redo them or combine manifests blindly. Current354 cannot
parse regional-only omitted defaults; never copy those packs into354 or deploy
stale355 binaries. Next evaluate a supported native web structure and used
state at actual Tangle scale with corrected alpha evidence; do not promote a
floating unsupported web or force unrelated architecture. Preserve all game
rules and104/70/27/6/FadedMemory scopes. Hamlet visual QA only; expedition340
parked. Heavy D:, protected estates1/3, no abandoned checkout/shared dirty build
or stale restores. Ordinary usage first; checkpoint before7-8% reserve/context.

LATEST362 TANGLE FIELD GRAVE OFFLINE CANDIDATE:
Read local-art/ui-overhaul/curio-regional-coherence-v12/CONTINUE.md first.
Keep DD2 closed; no launch/input until explicit newer human permission.
Public render_field_grave.py assembles complete native hospital marker03 and
Tangle earth/remains02/03. Marker640v/416faces and low layer134v/162faces fixed;
whole upper mound283v/414faces hides after use.1057v/992faces closed,774v/578faces
used. Original geometry/UV/paint/tint retain, no generation/repaint/upscale/grade.
Marker2048paint and earth1024paint are full native originals. Marker yaw180 is
selected for readable bracing, not changed geometry. Final native-grave-pair-
v02/fitted-v02. Used pixels match untouched placed fixed reference exactly;
both states above source row400 match. Upper mound occlusion changes naturally.
Fit834x832, foot417/816, width340/fullcanvasheight339.1847 preferred over300width
in actual Tangle corridor/skull-field room composites. Separate pack-grave-
CANDIDATE-v02 adds only regional-only shallow_grave/dd2_forest, Shallow field
grave. No new result mappings: original grave messages retain. Shovel/loot/
blight/disease/RNG/states/saves/spawns/classic/other regions retain. Frozen clean
Core355 parses35IDs/27paintings;12artifact tests pass362. Current354 cannot parse
omitted defaults. UNINSTALLED/UNACCEPTED, no installer/restore armed; native
context/actors/shader/hover/shovel/return QA awaits permission. No C# build,
launch/input/host/estate/save/deploy362. Runtime354/Hamlet/config/67targets/
44foreign files/accepted34IDs26pairs52PNGs remain exact. Earlier355/356/358/359/
360/361 and350memorial candidates remain separate; do not redo/combine blindly.
This is an adapted battlefield burial, not a shipped native encounter or actual
dug-hole model. Grave markers alone remain incomplete. Other dirt pile/marker
studies unselected. Native common_cobweb01/02 are thin black webs without frame
or used state; not complete Cosmic Spiderweb art. Shambler dependency resolved
in farm bundle361, but full source is building/woodland, reference only.
Preserve all canonical gameplay,104/70/27/6/FadedMemory scope separation and
foreign/journal bytes. Hamlet visual QA only; expedition340 parked. Heavy D:,
protected estates1/3, no abandoned checkout/shared dirty build/stale restores.
Check ordinary usage first; checkpoint before7-8% reserve/context exhaustion.

LATEST361 FOETOR OFFERING STONE OFFLINE CANDIDATE:
Read local-art/ui-overhaul/curio-regional-coherence-v11/CONTINUE.md first.
Keep DD2 closed: no launch/input until explicit newer human permission.
Public render_offering_stone.py assembles complete native Chirurgeon table
76verts/46faces and whole native Beastmen offering1098verts/1549faces. Large
architectural stairs excluded deliberately. All selected geometry/UV/paint/
tint retain; only heap visibility changes after use. Final native-offering-
pair-v02/fitted-v02 restores original4096offering atlas, not the2048export
thumbnail used in v01. Native stone paint2048exact. No generation/repaint or
upscale. Used pixels match untouched stone reference; both states below source
y500 match. Fit836x832, foot418/816, width340/fullheight338.3732 preferred over
300width in actual Foetor background composites. Separate pack-offering-
CANDIDATE-v02 adds only regional-only sacrificial_stone/dd2_farm, Bloodied
offering stone and2exact contextual messages. Food/quirks/stress/purge/RNG/
states/saves/spawns retain; classic/other regions keep original presentation.
Frozen clean Core355 parses full35IDs/27paintings;12artifact tests pass361.
Current354 cannot parse omitted-default entries. UNINSTALLED/UNACCEPTED; no
installer/restore armed. Native context/actor/shader/hover/food/return QA awaits
permission. No C# build/install/game launch/input/host/estate/save361. Runtime354/
Hamlet/config/67targets/44foreign files/accepted34IDs26pairs52PNGs retain.
All completed355/356/358/359/360 and350memorial candidates stay separate; do not
redo them or blindly merge packs. Four347drafts remain unaccepted; bookshelf342
keep,349duplicate rejected, Hope glyph intentionally floats. Hamlet visual QA
only; expedition340 parked. Continue suitable regional/outdoor curios.
Shambler dependency NOW RESOLVED: metadata-only index finds missingCAB-c977...
in biome_farm_assets_all.bundle. Fresh common/forest/farm export0skipped. Full
source is Academic Study-style building plus woodland, NOT a compact altar
curio. Reference only, no pair/fit/pack. Grave markers likewise not dug graves.
Heavy D:, preserve concurrent/journal bytes, protected estates1/3, no abandoned
checkout/shared dirty build/stale restore. Ordinary usage first and7-8%reserve.

LATEST360 TANGLE WARNING OFFLINE CANDIDATE:
Read local-art/ui-overhaul/curio-regional-coherence-v10/CONTINUE.md first.
Native Foetor skull warning is adapted as a plausible existing Tangle Troubling
Effigy. Source origin stays explicit; no new/shipped Tangle spawn inferred.
Actual source proves 1,827 vertices/2,518 faces/UVs/512x1024 paint exact. The
whole three-part crown, cloth and crossbar,1,763 vertices/2,440 faces, tilt twelve
degrees together; the complete64-vertex/78-face post stays fixed. No generation,
repaint or geometry loss. Public render_bound_effigy.py produces native-effigy-
pair-v01/fitted-v01. Closed pixels match untouched native reference exactly;
both states below source row650 match.400px height preferred over360px in
actual Tangle background composites. Fit534x933, width228.9389/fullheight400.
Separate pack-effigy-CANDIDATE-v01 adds only regional-only troubling_effigy/
dd2_forest, Skull-bound warning and four exact contextual messages. Classic/
other regions keep original art; holy water/outcomes/quirks/RNG/states/spawns
retain. Frozen clean Core355 parses35IDs/27paintings;12artifact tests pass360.
Current354 cannot parse omitted-default entries: UNINSTALLED/UNACCEPTED, no
installer/restore armed. Runtime354/Hamlet/config/67targets/44foreign files/
accepted34IDs26pairs52PNGs retain. No C# build, launch, input, host, estate,
save or deployment360. Native context/actor/shader/hover/holy-water/return QA
still needs explicit newer human permission. Keep DD2 closed. Complete355/
356/358/359 and350memorial candidates remain separate; do not redo them.
Shambler export is INCOMPLETE: missing main/VFX CAB-c977de7328e2096d177c47584f364a82.
Forest-scenes/shared-Shambler bundle checks did not locate it. Do not use its
remaining MPB as an altar body. Hospital grave sources are marker boards, no
dug mound/pair/pack. Continue suitable native regional curios from provenance,
not forced source names. Heavy D:, preserve foreign/journal bytes, protected
estates1/3, no abandoned checkout/shared dirty build/stale restore. Ordinary
usage first; checkpoint before7-8% reserve/context exhaustion.

LATEST359 FOETOR FOOD-CURIO OFFLINE CANDIDATE:
Read local-art/ui-overhaul/curio-regional-coherence-v09/CONTINUE.md first.
The owner renewed the no-launch limit. No game launch/input until explicit
newer human permission. Native meat_trough fits makeshift_dining_table in
dd2_farm: complete689-vertex/466-face timber and1285-vertex/1473-face meat match
actual installed geometry/UVs/transforms/1024paint exactly. Used hides only the
separate meat assembly; original timber/residual flesh stay fixed. No generation.
Public render_farm_trough.py -> native-trough-pair-v02/fitted-v01. Opposite-facing
v01 failed foot fitting and was rejected. Final source facing grounds both states
without geometry edits or weaker guards. Closed pixels match the untouched
native study exactly; both states below source row810 match.360px width preferred
over300px in offline farm corridor/room composites. Fit836x832, fullheight358.2775.
Pack-trough-CANDIDATE-v01 adds only a regional-only makeshift_dining_table entry,
Fouled feeding trough name and one exact feeding-scraps result message. Gameplay,
herbs/diseases/RNG/states/spawns retain; classic/other regions keep original art.
Frozen clean Core355 parses full35IDs/27paintings;12artifact tests pass359.
UNINSTALLED/UNACCEPTED, requires355regional-only support; never copy into354.
No C# build359. Runtime354/Hamlet/config/67targets/44foreign WIP/accepted34IDs,
26pairs,52PNGs remain exact. No installer, restore, game input, host or save access.
Complete355apothecary/356Tangle/358Shroud/350memorial candidates stay separate.
Do not redo them. Academic-cache four-facing study is an unselected multi-container
depot; no isolated coffer/used pair. barn_box_03 is a building, road_meat_boxes a
mixed food study. Sprawl/Foetor cabinet fittings remain open; do not force source
names or invent spawns. Continue regional/outdoor curio quality offline from
actual provenance. Heavy D:, preserve foreign work/journal bytes/protected estates,
no shared dirty C# builds or stale restores. Ordinary usage first; checkpoint
before7-8% reserve/context exhaustion. Native QA still needs new permission.

LATEST358 SHROUD DOCK-CACHE OFFLINE CANDIDATE:
Read local-art/ui-overhaul/curio-regional-coherence-v08/CONTINUE.md first.
Complete native coast_chest now has a closed/searched regional pair. Actual
installed source matches 484 vertices, 282 triangles, UVs and 2048 paint exactly.
Nine shared rim vertices split, giving 493 partition vertices. All 169 lid faces,
ironwork and attached shells hinge together; 113 body faces stay fixed. The used
state adds two underside faces using original plank paint. No generated art.
Final public render_shroud_coffer.py -> native-pair-v04/fitted-v01. Closed pixels
match the untouched reference exactly; both states below source row650 match.
Corridor/room composites reviewed at 320px canvas width, 298.24px full height.
Actual installed Core354 parses full 34-ID/27-painting candidate; 12 artifact
tests pass. Only cabinet/dd2_coast art changes. Sealed dock cargo name, all
regional wording, other three regions, classic defaults and 52 accepted PNGs
retain. Pack-shroud-CANDIDATE-v01 is UNINSTALLED/UNACCEPTED, no installer armed.
Keep separate from completed356 Tangle/355 apothecary/350 memorial candidates.
Current354/Hamlet/config/67 installed targets/44 foreign WIP remain exact.
No C# build, deployment, launch, input, host, estate or save access358. DD2 must
stay closed until explicit newer human permission; process observations grant
none. No old restores or consumed installers. Heavy evidence on D:. Native
shader/actor/hover/key-shovel/regional QA remains pending. Next offline work is
distinct Sprawl/Foetor cabinet fittings after provenance review. Native357
military pile is reference only; do not infer Foetor spawns. Ordinary usage
first, no work if either window <=8%; checkpoint before reserve/context end.

LATEST357 OFFLINE SOURCE STUDY, NO NEW CANDIDATE:
Round357 recovered a complete native swine-cache body after the cached supply-depot export omitted three renderers. Adding farm bundles did NOT resolve cab-532a166fba3ea6051de280e3ff4c28ee; adding biome_cave assets/models did. The fresh actual-game export now retains swine_cache 1, swine_cache_front and swine_cache_plank, 4525 triangles with original UV/paint/transforms. The remaining missing fire renderers are outside this three-part body. All three source renderers are inactive in the generic prefab; no active encounter/default state or Foetor spawn is inferred. Source-study-v01 renders both facings; body-0 was inspected. It reads as a military trophy/loot pile with weapons, skulls and scattered supplies, not an ordinary farm coffer. It is source/reference only, not a selected cabinet replacement. No used state, fitting, pack or acceptance357. Do not regenerate this discovery or promote it based only on the filename. Next inspect actual corridor scale and choose a suitable existing identity/context, or seek a better cabinet body. Complete356Tangle and355apothecary candidates remain separate/uninstalled. Current354/Hamlet/config/accepted34IDs26pairs52PNGs/67installed targets/44foreign files remain exact. No C# build/tests/deploy/launch/input/host/estate/save/restore357. Protected estates1/3 and abandoned Documents checkout remain forbidden. No subagents. Heavy outputs D:, ordinary usage first and7-8%reserve. Latest checkpoint local-art/ui-overhaul/curio-regional-coherence-v07/CONTINUE.md.

LATEST356 TANGLE FIELD STORES OFFLINE CANDIDATE:
local-art/ui-overhaul/curio-regional-coherence-v06/CONTINUE.md. Distinct cabinet
fitting uses complete native camp_chest, verified against actual install:
368verts/256tri/UVs and2048paint exact. Whole190vertex/144tri lid assembly hinges
100degrees,178body vertices fixed. Six underside triangles reuse native plank
UVs; shared damp-wood/grey-iron tint. No generation or raster repaint. Final
native-pair-v03/fitted-v01; corridor/room composites reviewed at320canvas width.
Upper rim occlusion changes naturally; lower body below sourcey700 exact.
render_field_coffer.py reproduces it with common camera/feet/body scale.
Pack-tangle-CANDIDATE-v01 changes only locked_display_cabinet/dd2_forest; names,
12result bindings/classic/other regions retain. Actual INSTALLED Core354 parser
accepts full34ID/27painting candidate;12artifact tests pass356. No C# build356;
355Release1330Core297UI results are prior. Current354/runtime/Hamlet/config/
accepted34ID26pair52PNG pack/44foreign files unchanged. No game launch/input/
estate/save/deploy/restore356. Candidate UNINSTALLED/UNACCEPTED with QA marker.
Native contrast/actor/picking/key-shovel/region acceptance awaits new explicit
permission. Keep DD2 CLOSED. Do not regenerate Tangle or completed355trolley.
Other3cabinet regions still share interim ornate chest; continue their native
regional fittings offline after provenance review.355apothecary remains a
separate candidate requiring355runtime; never blindly combine/copy packs.
Memorial350/four347drafts uninstalled, bookshelf342 keep, Hamlet354visualQAonly,
expedition340parked. Heavy D:, preserve foreign/journal bytes/protected estates,
no stale installer/shared dirty C# build, save before7-8%reserve.

LATEST355 REGIONAL CURIO OFFLINE CANDIDATE:
local-art/ui-overhaul/curio-regional-coherence-v05/CONTINUE.md. Native Sprawl
alchemy trolley now has a fitted closed/used pair with stable body/camera/feet.
Only large specimen-jar UV pieces bind generated empty/open glass paint; frame,
wheels, cloth, rack, foreground jar and supplies retain original native paint.
Both states share6card pieces/12tri; lower bodies pixel-identical. Original
2tri source unchanged;141raster-edge differences against unsplit reference
recorded. Canonical public renderer reproduces reviewed prototype pixels.
Selected final native-card-pair-v02/fitted-v02, 786x939/width261.1629/height312.
Offline Sprawl corridor/room comparison reviewed at300px body; native QA pending.
Source now supports explicit regional_only IDs/schema3 omitted defaultArtId;
unknown/classic/other regions return original art/name. No global alchemy pair.
Release0errors/3old warnings,1330Core/297UI/12artifact checks pass. Actual Core
parses both full packs; old manifest/52paintings rebuild exact. Candidate35IDs
=34default+1regional-only,27pairs. Installed accepted34IDs/26pairs/52PNGs retain.
Runtime355 and pack-apothecary-CANDIDATE-v01 UNINSTALLED/UNACCEPTED; marker says
DO_NOT_INSTALL_WITHOUT_QA and current354 cannot parse the new region-only entry.
Current354/Hamlet/config/curios/44foreign files unchanged. No launch/input/save/
host/estate/install/restore355. Keep DD2 CLOSED until newer explicit permission.
Do not redo finished Hamlet or trolley. Memorial350/four347 drafts remain
uninstalled; bookshelf342 keep. Next offline art is distinct regional cache
fittings after actual installed provenance review. Heavy D:, no shared dirty
build/old restore, protect estates1/3/abandoned checkout, reserve7-8%.

LATEST354 HAMLET FINISHES INSTALLED OFFLINE:
local-art/ui-overhaul/hamlet-mountain-ground-guild-v92/CONTINUE.md. New human
screenshot reopened three Hamlet finishes: native Mountain replaces castle,
detailed flattened turf/moss/soil and matching Guild clay roofs. Runtime354,
Guild package/shadow bindings and selected turf-v02 installed while DD2 CLOSED
with exact predecessor guards/backups. No launch/input/native QA354. Release0
errors/3old warnings,1322Core/296UI pass. Native Mountain1050verts/1272tri/UVs
match install; preview paint is exact2048thumbnail of native4096source. Pose
X42 Y-45 Z190 width155/depth.25 keeps summit visible/skirt buried. Only2Guild
members change UV/material;655members/12777tri and primitive picking bounds
retain, batches28->26. Nine other raw/baked/Core models and50graded images exact.
Ground shadow gray exact, bindings refreshed; one fascia band rounds differently.
Selected generated turf paint is paint/hamlet-turf-v92-v02.png on D:, installed
as hamlet-turf-v92.png. First upright-clump paint and stale incremental study
REJECTED. Actual final layout/review/ground/preview are *final-v03. Do not repeat
the finished passes or run any earlier restore/installer. Installer354 consumed,
no pending restore;44foreign files/config/curio manifest preserved. Keep DD2
closed until explicit newer human permission to launch/drive; only native
visual/zoom/hover/return QA is pending for these three finishes. Curio351 work
can continue offline if no newer Hamlet feedback; its installed/candidate
distinctions remain, with runtime354 now the current baseline. Never restore
runtime350. Heavy D:, protected estates, no shared dirty build,7-8% reserve.

LATEST351 OFFLINE checkpoint:
local-art/ui-overhaul/curio-regional-coherence-v04/CONTINUE.md. No launch/input
permission. Existing external DD2 PID86036 observed351; agent did not launch,
drive, close or install into it. Do not claim game closed or infer permission.
Runtime350/wording pack/config/map unchanged,44 foreign files preserved,
10 artifact tests pass; no C# build/pack/deploy351. Native Plague Doctor story
bundles yield apparatus/sink/trolley: complete painted two-triangle cards,
UV/paint/cutoff0.5 retained. Correct yaw90/270 gives six studies; yaw0/180 is
empty/rejected. Sprawl alchemy trolley300px preferred offline over340px. Used
generation REJECTED for paint/wheel drift; no valid pair/fit/pack/acceptance.
Native trolley used state and regional-only/classic-fallback seam still needed;
do not force a global default to bypass builder. Source exports/provenance/
offline comparison on D:. Memorial350 remains uninstalled, bookshelf342 keep,
four347 drafts unaccepted. Accepted34IDs/26pairs unchanged;69 designs plus
FadedMemory pending. Heavy D:, protected estates, no stale restores/shared
dirty build, reserve7-8%. Hamlet/dossier parked. Read regional_context.md.

LATEST350 OFFLINE checkpoint:
local-art/ui-overhaul/curio-regional-coherence-v03/CONTINUE.md. KEEP DD2 CLOSED
until newer explicit human permission. Runtime350 + pack-wording-v01 installed
offline with exact348 predecessor guards/backup;12 cabinet result messages now
match regional cache/stores/coffer/cargo.52 accepted PNGs unchanged,34 IDs/26
pairs. Release/1322Core/290UI/10artifact and actual Core full-pack parse pass;
native QA pending. New Sprawl memorial for confession_booth is ONLY an offline
candidate: pack-memorial-CANDIDATE-v02, native-pair-v03. All1219 native triangles/
UVs preserved; complete book assembly5/6/10/12 moves, stone/camera fixed. Generated
paint-drift and orphan-page versions rejected. Do not install candidate until
authorised native QA. Hope altar hovering glyph is native/intentional; no support
repair. Existing bookshelf already native342, keep it.44 foreign WIP retained,
config/map339 exact, no game launch/estate/save/no pending restore. Remaining
69 designs plus FadedMemory and region coherence still unfinished. Continue
offline from actual installed provenance; field chemistry/regional fittings next.
Hamlet/dossier parked; protected estates and7-8% reserve remain.

LATEST349 OFFLINE checkpoint:
local-art/ui-overhaul/curio-regional-coherence-v02/CONTINUE.md. KEEP DD2 CLOSED
until explicit newer human permission. Runtime348/private pack-v01 unchanged;
regional native QA pending. New tools accept separate regional painting IDs
without new gameplay identities;9 artifact tests and byte-identical348 pack
rebuild pass.104-ID context ledger on D: distinguishes70runtime/27DLC/6legacy/
owner exception. Existing bookshelf already uses native ruined DD2 frame342;
349 archive duplicate REJECTED. Never install349 pack-v01, DO_NOT_INSTALL marker.
Native Hope altar is only a prayer study, no used state; confessional remains
next clear indoor mismatch. Review actual pair provenance before generating.
44 foreign WIP retained, no C# rebuild/install/launch349/no pending restore.
Read tools/curios/regional_context.md; preserve gameplay/classic defaults and
result wording context. Hamlet/dossier parked,7-8% reserve/protected estates.

OWNER LIMIT2026-10-25: KEEP DD2 CLOSED; work offline until explicit newer
permission. No game launch/input. Owner priority is regional/outdoor coherence,
not blanket DD1 furniture replicas. Read tools/curios/regional_context.md.
Latest local-art/ui-overhaul/curio-regional-coherence-v01/CONTINUE.md. Runtime348
and schema3 pack installed OFFLINE; cabinet -> existing locked coffer plus four
regional names. Same canonical IDs/outcomes/RNG/supplies/used/save data. One
shared body, NOT four new paintings. Release/1316 Core/290 UI/7 artifact pass;
native regional QA UNVERIFIED. Accepted art remains34 IDs/26 pairs,69 pending
designs plus FadedMemory. Four v07/347 candidates remain unaccepted/uninstalled
after40/76 native captures with IMainInstaller callback exception. No pending
restore; config/map339 exact,44 foreign WIP retained. Next audit bookshelves,
confessionals/armor for outdoor regional context; distinct native fittings later.
Hamlet333/dossier340 parked; protected estates and7-8% reserve remain. Never
run disabled accept347, stale installers/restores or shared dirty C# build.

Round 346 accepted the Eldritch Altar spiral-column and bloody used state.
Latest local-art/ui-overhaul/curio-native-quality-v06/CONTINUE.md. Installed34
exact IDs/26 pairs/52 PNGs,68 actual native state/input checks. Runtime343,
config/map339 exact, DD2 CLOSED/no estate/host/save/no pending restore.69 designs
plus Faded Memory remain. Resume347 only after ordinary usage permits; last
pre-QA83% five-hour/9% weekly, retain7-8% reserve. Hamlet333/dossier340 parked,
44 foreign WIP retained. No shared dirty build or old335/339 restore. Eldritch
Altar native table is material reference only; actual DD1 shape retained.
Normal saved campaign/actors/controller/performance QA still pending.

Round346 is a RESERVE PREFLIGHT ONLY. Latest checkpoint:
local-art/ui-overhaul/curio-native-quality-v06/CONTINUE.md. Installed accepted
state remains345/v05:33 IDs/25 pairs/50 PNGs,66 real native state/input checks,
runtime343/config/map339 exact, DD2 CLOSED/no estate/host/save/no restore.
No new generation/pack/launch346. Eldritch Altar prompt/reference ONLY; actual
DD1 is a spiral column with bloody used state, native cultist table is only
material reference. Resume346 after usage permits. Last88% five-hour/9% weekly;
check fresh and retain7-8% reserve.70 designs + FadedMemory remain. Parked
Hamlet333/dossier340,44 foreign WIP, protected estates and newer human limits
retain. Never rerun completed342-345 helpers or335/339 restores.

Round345 installed33 exact curio IDs/25 pairs/50 PNGs after66 real native
state/input captures. Latest local-art/ui-overhaul/curio-native-quality-v05/
CONTINUE.md. New bas-relief preserves DD1 octopus carving/split state and
DD2 Shroud materials. Runtime343/config/map339 exact; Hamlet333/dossier340
parked; DD2 CLOSED/no estate/host/save/no pending restore.70 designs plus
retained FadedMemory remain. Next346 refresh usage, retain7-8% reserve.
Eldritch Altar references only, NO generated pair; its original spiral column
differs from the native cultist table. Preserve44 foreign WIP, never compile
shared dirty C# or rerun335/339 restores/completed342-345 helpers. Startup
another-instance dialog was an orphan crash handler, final run passed after
exact orphan cleanup. Normal campaign/actors/controller/perf QA still pending.

Round344 installed32 exact curio IDs/24 pairs/48 PNGs after64 real native
state/input captures. Latest local-art/ui-overhaul/curio-native-quality-v04/
CONTINUE.md. Runtime343 unchanged, config/map339 exact, Hamlet333/dossier340
parked, DD2 CLOSED/no estate/host/save file/no pending restore.71 designs plus
retained FadedMemory remain. Bas-relief prompt/reference ONLY, no new art yet.
Resume345 after ordinary usage permits; latest before QA13%/13% remaining,
save and STOP before7-8%reserve. Existing heartbeat already continues this task.
Preserve44 foreign WIP files; do not compile shared dirty C# or rerun335/339
restores/completed342-344 helpers. Never redo accepted pairs or misread alpha0
RGB as a visible halo. Normal saved campaign/actors/controller/perf QA remains.

Round343 installed29 exact IDs/21 pairs and fixed large-painting cache starvation.
Latest local-art/ui-overhaul/curio-native-quality-v03/CONTINUE.md.58 final native
state/input captures pass;289 UI+5 artifact/Release pass; Core unchanged1307.
Fountains keep DD1 identities; Court egg art adds no encounters.74 designs+1
FadedMemory exception remain. All44 foreign WIP preserved; compile only isolated
curio changes. Runtime343/private pack-v01 installed, config/map339 exact,
Hamlet333/dossier340 parked, DD2 CLOSED/no estate/host/save/no pending restore.
Continue344 from existing pairs and inspected altar/fish/figurehead/relief refs.
Hidden RGB halo has zero alpha; inspect RGBA before unnecessary repainting.
Keep7-8%reserve, newer launch/input restrictions and protected estates. Never
rerun335/339 restores or completed342/343 checkpoint/install helpers.

Round342 installed the exact-ID curio renderer and26 base-runtime identities,
18 pairs/36 PNGs, after52 real native closed/used captures and actual click/drop
checks. Latest local-art/ui-overhaul/curio-native-quality-v02/CONTINUE.md.
All1307 Core+288 UI+4 artifact tests/Release pass. Private pack-v02 on D:;
curios junction installed, config/map339 exact, Hamlet333 parked, DD2 CLOSED.
No estate/native host/save file access; no pending restore.77 designs+1 retained
Faded Memory exception remain. Missing pairs retain exact original art; no
generic family/four-region switch. Old70-entry foreign prototype remains out.
Continue343 from selected pairs, do not regenerate. Native v02 closed captures
are INVALID; v03 is authoritative. Build only isolated reviewed curio changes,
preserve foreign WIP, never rerun335/339 restores or checkpoint342.py.
Check ordinary usage first, keep7-8%reserve and all newer launch/input limits.

Round341 changes ACTIVE TASK to all curio art. Hamlet333 and expedition339/
dossier340 are PARKED. Latest local-art/ui-overhaul/curio-native-quality-v01/
CONTINUE.md; heavy sources/prompts/art on D:.11 fitted offline pair candidates,
4 native bodies needing used states,88 pending,1 retained exception. Nothing
installed/natively verified.4 artifact tests and22-PNG/7-source audits pass.
Installed335/339 exact; no game/save/estate access, no pending restore. Preserve
foreign C# and original native curio WIP. Never install incomplete full-region
coverage, compile dirty shared C# wholesale or rerun335/339 restores. The older
launch deadline below has EXPIRED; obey newer human restrictions. Check usage
first, keep7-8%reserve; continue342 from selected pairs without regenerating.

HUMAN RESTRICTION (2026-10-24): Do not launch DD2 before 18:25:40 UTC / 20:25:40 Europe/Paris on 2026-10-24. Offline review only until then. See local-art/ui-overhaul/expedition-scenery-mask-v05/no-launch.json.

Round340 prepared native dossier art OFFLINE; installed339/runtime335 unchanged.
local-art/ui-overhaul/expedition-dossier-v06/CONTINUE.md is the latest checkpoint.
Map crops and dedicated native3D cluster thumbnails are REJECTED at menu scale.
Six native biome UI bundles yield26 complete Sprite/Texture exports. Native
biome_bg paintings now supply five pixel-exact657x219 candidate preview bands;
not installed/accepted/natively verified. Original657x1148 art and exact360x120
comparison on D:. Public native_dossier.py extracts safely outside repo/game.
Next341: fresh usage/repo; native dossier UI review only AFTER the human launch
pause above. No need to rerun full control/combat QA for these image-only files.
No340 game launch/input/save/installation; no QA armed, DD2 CLOSED/no restore.
Keep Hamlet333 parked, foreign WIP/protected estates, D: heavy files,7-8%reserve.
NEVER rerun335/339 restores. Do not repeat rejected miniature/map-crop studies.

Round339 accepted terrain-only crop painting; runtime remains335.
local-art/ui-overhaul/expedition-scenery-mask-v05/CONTINUE.md is the checkpoint.
Two real-resolution cropped paintings replace far-slope soil without scenery
halos. Same269 placements/native geometry/UV/paint; opaque scenery/roads/layout
exact,19.66% map pixels changed. All5 destination crops and unsaved native map
fixture/overview/city passed before the human launch pause. A later native
uninstall callback raised IMainInstaller KeyNotFoundException; cause unresolved.
Public recipes reproduce raw pixels exactly and final PNG byte-for-byte.
Map339 installed, other selector/runtime335/config/native profiles exact;
Hamlet333 parked, DD2 CLOSED, no pending restore. NEVER rerun335/339 restores.
Next340: fresh usage/repo check; prefer owner finishing notes over revisiting
rejected studies. Preserve foreign WIP/protected estates, heavy files on D:,
keep7-8% reserve. No game launch before the human deadline above.

You are continuing Darkest2in1: Darkest Dungeon 1's full game loop played inside Darkest Dungeon II, with DD2's heroes and DD2's combat. It is a BepInEx 5 / HarmonyX mod in C:\Users\Piral\DarkestDungeon3\mod (GitHub Stephane-Dedu/Darkest2in1, branch main). The owner instructed merging the former working branch and continuing directly on main on 2026-10-10. Continue from the latest Status and next round number in MODLOG.md.


Round338 completed native landform review and a targeted terrain painting study:
local-art/ui-overhaul/expedition-native-landforms-v04/CONTINUE.md.
Native skybox groups are distant cards;4 main-menu variants export completely.
Cull2 corrects inverted-outline black previews. Three native placements remain
REJECTED. One generated1672x941 paint draft plus2 masked4K composites are NOT
accepted: actual camera crops reveal retained-soil footprints. Raw generated
edit changes scenery and MUST NOT replace the installed map. Next339 inspect
material/ground-card coverage before further blending, then5 camera crops and
unsaved native QA only if offline quality passes. Accepted335 runtime/map exact,
Hamlet333 parked, DD2 CLOSED/no game/save access/no pending restore. All heavy
sources, render/mask/prompt evidence on D:. Check usage; retain7-8%reserve.
Never run335's already-used restore or repeat rejected native placements.

Round337 completed native terrain inspection and five offline map studies:
local-art/ui-overhaul/expedition-native-terrain-v03/CONTINUE.md.
Ten raw native FBX assets/0 final skips,6 native surface textures and material/
sampler settings were inspected. Complete source manifests and references on D:.
Connected faceted geometry can retain269 accepted scenery placements and protect
road/hub/bay heights. It remains an unaccepted prototype. Rough-ground, projected
rock and27-field UV treatments are REJECTED for visible patterns; do not repeat
or install them. Next338: inspect complete native Valley/Farm background landform
groups or real prefab material overrides, keeping artist geometry/UV/material
scale together. No new texture generation justified yet. Accepted335 map/runtime
and parked Hamlet333 retain exact hashes. No game launch/save access this round;
DD2 CLOSED, no pending restore. Check usage, preserve foreign/protected estates,
heavy outputs on D:, keep7-8%reserve. NEVER run the already-used335 restore.

Round336 completed the offline native terrain review:
local-art/ui-overhaul/expedition-terrain-review-v02/CONTINUE.md.
Both full-map eroded-pedestal placement studies are REJECTED. Their original
303-triangle bases, dark top rims and disconnected silhouettes do not blend
with slopes, even at82% burial/0.75 brightness. Skirt/cliff cards and cave wall
also fail this role. No game launch/deployment/save access; accepted335 runtime
and4K visibility map retain exact hashes. Hamlet remains parked333. DD2 CLOSED,
no pending restore. Next337: inspect genuine larger native cliff meshes with a
bounded container read, or join contiguous faceted slopes before mapping native
paint. No new texture generation justified yet. Do not repeat/install rejected
studies. Check usage first, heavy artifacts on D:, C:~300MiB free, keep7-8%reserve.

Round335 accepted the expedition visibility/detail pass:
local-art/ui-overhaul/expedition-visibility-v01/CONTINUE.md.
OWNER PARKED HAMLET at accepted333/v90; do not resume Hamlet without newer human
instructions. Current task is expedition selection. Native map3840x2160, exact
logical layout/camera/quest controls, reduced baked/live haze and32 VFX quads.
Local native root/stubble detail and Foetor thatch brightness reviewed. Release,
53 Core/5 UI and final unsaved native map fixture + fresh overview pass. New
runtime335 and private refined map are installed; Hamlet untouched. DD2 CLOSED,
no pending restore. NEVER run this checkpoint's one-use restore after acceptance.
Next336: fresh usage/baseline, inspect current code/checkpoint. Prioritise native
terrain/cliff detail and better visual depth without new fog/clutter or moving
quest controls. All heavy outputs on D:; C:~240MiB free. Preserve foreign WIP and
protected estates. The earlier cathedral trace334 stays parked with Hamlet.

Round333 accepted the shared slate finish: local-art/ui-overhaul/hamlet-service-material-review-v90/CONTINUE.md.
The Abbey and Guild armory now use the same existing slate grade as the
Sanitarium. Four material names previously omitted 'slate', selecting the generic
building finish. Original DD2 pixels, geometry, UVs and local factors retain.
Eight matched Core views and native1920 unsaved town QA pass. Complete raw/baked/
field libraries in v90 are installed; runtime298 and257 renderers remain.
DD2 CLOSED, no pending restore. Fresh usage/baseline next334.

Round332 accepted the Guild's native gable frame: local-art/ui-overhaul/hamlet-guild-gable-frame-v89/CONTINUE.md.
Eight complete DD2 inn timbers form kingposts, collars and inward braces on the
two large gables. The accepted331 lime,330 construction, native oak/roof/standards
and all27 original material definitions retain. Four matched Core-band views and
native1920 unsaved town QA pass. Complete raw/baked/field libraries in v89 are
installed; runtime298 remains and257 renderers are present. DD2 CLOSED, no
pending restore. Fresh usage/baseline next333.

Round331 accepted the Guild's detailed lime infill: local-art/ui-overhaul/hamlet-guild-native-infill-v88/CONTINUE.md.
Weathered grey-taupe plaster now fills the upper hall, armory, dormer cheeks and
gables. Finite fields replace the repeated broad masonry pattern and wrapped
gable paint. The stone foundation, native oak, oxblood roof, standards and330
architecture retain. Four matched Core-band views and native1920 town QA pass.
Complete raw/baked/field libraries in v88 are installed; runtime298 and256
renderers remain. DD2 CLOSED, no pending restore. Fresh usage/baseline next332.

Round330 accepted the Guild's projecting hall: local-art/ui-overhaul/hamlet-guild-frame-depth-v87/CONTINUE.md.
The upper floor now projects over the stone base with deeper sole plates,
supporting corbels and short oak knees in its window bays. Lower side rails and
their braces clear the casement glass. The original DD2 cloth standards move
rigidly with the wall. Native oak, oxblood roof, stone/plaster paint and all27
material definitions retain their colours. Four matched Core-band views and
native1920 town QA pass. Complete raw/baked/field libraries in v87 are installed;
runtime298 and256 renderers remain. DD2 CLOSED, no pending restore. Fresh usage/
baseline next331.

Round329 accepted the Abbey's stepped portal: local-art/ui-overhaul/hamlet-abbey-portal-depth-v86/CONTINUE.md.
Two projecting stone orders and a three-stone threshold give the left entrance
more depth. The outer stones use different approved fields from their inner
counterparts; the threshold stones have separate fields and narrow joints.
The DD1 opening, door, rose, lancets, native tower and accepted328 roof retain.
All23 materials, decoded paintings and colour factors remain unchanged. Four
Core-band building views, matched portal close views and native1920 town QA pass.
Complete raw/baked/matched-field libraries in v86 are installed; runtime298 and
256 renderers remain. DD2 CLOSED, no pending restore. Fresh usage/baseline next330.

Round328 accepted the Abbey roof silhouette: local-art/ui-overhaul/hamlet-abbey-architecture-v85/CONTINUE.md.
A continuous 0.6m extra dip breaks the nave's rectangular ridge while keeping
the eaves, verges, left portal, rose, lancets, native belfry and pinnacles in place.
The original DD2 slate and all 23 materials retain their paint and colour factors.
Four matched Core-band views and native1920 unsaved town QA pass. Complete raw
art/models-reviewed, baked art/HamletModels-reviewed and matching field are
installed. Runtime298 and256 renderers remain. DD2 CLOSED, no pending restore.
Fresh usage/baseline next329; keep7–8% reserve.

Round327 accepted native Graveyard post stone: local-art/ui-overhaul/hamlet-graveyard-stone-v84/CONTINUE.md.
Four existing posts and their pointed caps now use chipped, uninscribed stone
from the original 2048px DD2 common_gravestones atlas. Intact cap paint and local
0.39 linear-light compensation keep the new detail within the Hamlet's muted
stone palette. No source pixels were edited or generated. Four matched Core-band
views and the native 1920px unsaved fixture/fresh town capture pass. The complete
raw, baked and matched-field libraries in v84 are installed; runtime298 remains.
DD2 CLOSED, no pending restore. Fresh usage/baseline next328; keep 7–8% reserve.

Round326 completed an offline remaining-service review:
local-art/ui-overhaul/hamlet-service-review-v83/CONTINUE.md.
Installed art remains325 in hamlet-sanitarium-porch-v82: complete raw/baked/matched
field, runtime298. DD2 CLOSED/no pending restore. Eight actual Core-band views
preserve Stagecoach/Survivalist/native Nomad crest59; no repaint is justified.
Graveyard four posts/four caps are the next material candidate: valid200 UV
triangles, native512 foundation atlas with quiet individual-stone crops. Test
original2048 native gravestone stone fields before new extraction/generation.
See tools/hamlet_models/remaining_services_review.md. No candidate authored,
deployment, native QA or save access this round. Fresh usage/baseline next327;
keep7-8%reserve, preserve foreign work/protected estates and all accepted325 art.

Round325 accepted Sanitarium porch courses: local-art/ui-overhaul/hamlet-sanitarium-porch-v82/CONTINUE.md.
The porch now uses a fuller290x470 native Shroud field instead of240x240, giving
it smaller painted courses beside the finer324 tower roof. Both slopes and the
seven retained physical ridge caps share their existing world phase. Original
native pixels and slate finish remain. Only272 UV triangles change,104 on the
deck and168 on the caps; all444 members/15469 triangles,15197 other UV triangles,
24 material definitions/bindings,324 cap,322 lime detail, native glass/oak and
shared palette retain. Nine raw/baked services, Guild319/Abbey320/Smithy321 and
all444 Sanitarium323 visibility histograms remain exact. Bounds/normalization
and placed geometry retain; raw error is0.000000238419m. Ground-field parameters
and pixels remain318 with refreshed source identity. Four Core-band views and
native1920 unsaved fixture/fresh town/zero buffer reallocations over 5.025
seconds pass.255 renderers/runtime298 unchanged. DD2 CLOSED, no pending restore.
Complete raw art/models-reviewed/, baked art/HamletModels-reviewed/ and matched
art/HamletShadows-reviewed/ installed. Fresh usage/baseline next326.

Round324 accepted Sanitarium roof scale: local-art/ui-overhaul/hamlet-sanitarium-scale-v81/CONTINUE.md.
The tower cap now uses two finite original DD2 Shroud roof fields beneath the
existing opposite hip bindings. The fuller670x560 field replaces the670x350
strip, doubling the shingle frequency around the cap and using1.6times as much uphill
paint. Its smaller shingles sit more naturally beside the native Academic-house
roof. No pixels or colours were changed or generated. Only120 turret UV triangles
change; all444 mesh members/15469 triangles,15349 other UV triangles,24 material
definitions/bindings,322 lime detail, native glass/oak/roof paint and service
palette retain. Nine raw/baked services remain byte-exact, including Guild319/
Abbey320 visibility and Smithy321 UVs. The Sanitarium's fresh contact/facade bake
reproduces all444 accepted323 member-band histograms. Source bounds/normalization
and placed geometry retain; raw maximum positional error is0.000000238419m and
Core placed vertices match. Ground-field parameters and pixels remain318 while
source identity is refreshed. Four matched Core-band views and native1920 unsaved
fixture/fresh town/zero buffer reallocations over 5.023 seconds pass.
255 renderers/runtime298 unchanged. DD2 CLOSED, no pending restore. Complete raw
art/models-reviewed/, baked art/HamletModels-reviewed/ and matched
art/HamletShadows-reviewed/ installed. Fresh usage/baseline next325.

Round323 accepted Sanitarium facade visibility: local-art/ui-overhaul/hamlet-sanitarium-depth-v80/CONTINUE.md.
The Sanitarium now uses the existing directional visibility treatment accepted
on the Guild and Abbey. It adds modest separation beneath projecting floors,
eaves and porch details while preserving the owner's new322 lime painting,
native slate, oak, green medical glass and shared muted service palette. All
444 mesh members,456 Core primitives and15469 triangles retain positions,
normals, UVs, material definitions/bindings, source bounds and scale. Original
buffer bytes remain as a prefix.1498 triangles on158 members move to a darker
Core band;63 authored light/alpha triangles retain their bands. Nine other
baked services, including Guild319/Abbey320 visibility and Smithy321 UVs, every
paint file and ground field318 remain byte-exact. Four matched Core-band views,
retention/reproduction/path checks, full unsaved1920 fixture, fresh town capture
and zero buffer reallocations over 5.020 seconds pass.255 renderers and
runtime298 remain. DD2 CLOSED, no pending restore. Complete accepted baked
art/HamletModels-reviewed/ installed. Raw authoring remains accepted322 in
hamlet-sanitarium-finish-v79/art/models-reviewed. Fresh usage/baseline next324.

Round322 accepted Sanitarium lime detail: local-art/ui-overhaul/hamlet-sanitarium-finish-v79/CONTINUE.md.
The owner's feedback reopened the broad301 plaster finish. A reviewed1774x887
detail edit now adds chipped layered lime, smaller wear, rain streaks, dirty damp
patches and exposed grey masonry through the tower, upper stage, porch and
undercroft. It retains the muted stone family beside native oak, slate and green
medical glass. Three material paintings change; all24 factors/emission/alpha/
samplers,444 mesh members/15469 triangles, every UV, source bounds and scale
remain. Native Academic-house paint, roof, oak, medical cross and nine raw/baked
services remain byte-exact, including Guild319/Abbey320 visibility and Smithy321.
All444 contact-band histograms and placed positions retain. Source-matched ground
field is rebuilt with unchanged parameters and byte-identical pixels. Four
matched Core-band views and geometry/UV/material/paint/palette/Core/contact/field
audits pass. Full unsaved1920 fixture/fresh town/zero buffer reallocations over
5.025 seconds pass;255 renderers/runtime298 unchanged. DD2 CLOSED, no pending
restore. Complete accepted raw art/models-reviewed/, baked art/HamletModels-reviewed/
and matched art/HamletShadows-reviewed/ installed. Fresh usage/baseline next323.

Round321 accepted smithy roof-edge mapping: local-art/ui-overhaul/hamlet-smithy-reed-v78/CONTINUE.md.
Collapsed UVs on140 triangles of the main/dormer roof underlays now sample finite
painted areas, removing the stretched stripes along the reed edge. The detailed
existing painting, physical reed bundles, warm brown palette, brick317, native
oak/work props, and all199 mesh members/17590 triangles remain. The other17450
triangle UVs and all24 material definitions/factors/emission/alpha/samplers and
decoded paints retain. Nine raw and baked services remain byte-exact, including
Guild319 and Abbey320 visibility. All199 contact-band histograms, source bounds/
normalization retain; Core placement maximum error is under1 micrometre. The
matching ground field is rebuilt for the new source identity with unchanged
parameters and byte-identical pixels. Four matched Core-band views and raw
geometry/UV/material/paint/Core/contact/field audits pass. Full unsaved1920 fixture,
fresh town and zero buffer reallocations over 5.037 seconds pass with
255 renderers/runtime298 unchanged. DD2 CLOSED, no pending restore. Accepted raw
art/models-reviewed/ and complete baked art/HamletModels-reviewed/ installed;
matching field art/HamletShadows-reviewed/. Fresh usage/baseline next322.

Round320 accepted Abbey facade visibility: local-art/ui-overhaul/hamlet-abbey-facade-light-v77/CONTINUE.md.
The Abbey uses the same directional visibility treatment as the Guild, giving
its recessed lancets, buttresses and eaves more separation through the existing
material bands. The accepted detailed limestone, native slate, oak, amber panes
and shared muted service palette remain intact. All 757 mesh members, 777 Core
primitives and 18704 triangles retain their positions, normals, UVs, materials,
bindings, source bounds and scale. Original buffer bytes remain as a prefix.
Core review predicts 1724 triangles on 393 members moving to a darker band;
2684 authored light/alpha triangles retain their bands. Nine other baked services,
including Guild319, and ground field318 remain byte-exact. Four matched Core-band
views, retention/reproduction/path tests, full unsaved 1920 fixture, fresh town
and zero buffer reallocations over 5.019 seconds passed. 255 renderers and
runtime298 remain unchanged. DD2 CLOSED, no pending restore. Complete accepted
art/HamletModels-reviewed/ installed. Raw authoring library remains accepted317.
Fresh usage/baseline next321; heavy data on D:.

Round319 accepted Guild facade visibility: local-art/ui-overhaul/hamlet-guild-facade-light-v76/CONTINUE.md.
The Guild's existing light bands now include directional self-shadow visibility,
giving eaves, dormers and fitted frames more separation. Its muted ivory/clay/oak
family and all paintings remain. All624 mesh members/637 primitives/12373 triangles,
positions/normals/UVs/materials/bindings/bounds/scale and original buffer bytes
retain exactly. Core review moves1057triangles on252members to a darker band;381light/
alpha triangles retain their bands. Nine other baked models and ground field318
remain byte-exact. Four matched Core-band views, geometry/material/paint/export/
band audits, reproduction/path guards, roof/clear-side/unlit/planar tests, full
unsaved1920fixture, fresh town and0buffer reallocations/5.029sec PASS.
255renderers/runtime298 unchanged; DD2 CLOSED, no pending restore. Accepted
art/HamletModels-reviewed/ installed. Raw authoring library remains accepted317;
field remains318. Fresh usage/baseline next320; heavy data D:.

Round318 accepted shared sunlight direction: local-art/ui-overhaul/hamlet-sun-direction-v75/CONTINUE.md.
The 1024px ground-shadow field now follows the existing service light key
(-.35,.75,-.55), replacing the opposite (.60,.45,.55) bake. Building highlights
and ground shadows agree in direction; shorter shadows leave the lit approaches
readable. All ten building packages, geometry, UVs, material definitions, paintings
and facade colours remain byte-exact. No new or generated art. The same .6 ambient
floor, four samples, three-degree disc, receivers, casters and scene layout remain.
Controlled/default fields match exactly. Ray self-tests, field/source/geometry/
parameter audits, full unsaved1920 fixture, fresh town and zero buffer reallocations
over 5.022sec PASS. 255 renderers and runtime298 unchanged. DD2 CLOSED,
no pending restore. Accepted art/HamletShadows-reviewed/ installed; accepted317
models retained. Fresh usage/baseline next319, heavy data D:.

Round317 accepted Blacksmith brick courses: local-art/ui-overhaul/hamlet-smithy-firebrick-v74/CONTINUE.md.
The retained brick painting now uses a common2.4m physical period on both chimneys,
their caps and the furnace hood. Nominal course height falls from21.9cm to15cm,
giving the narrow stacks more readable courses and smaller bricks. World projection
also corrects the rear chimney's old mapping after it had been raised. The shared
muted fired-clay colour, all24 materials/decoded paints/factors and11 fitted arch
UVs remain. All199 meshes/17590 triangles,194 other UV sets, accepted wood/thatch/
fire/iron/native props and nine raw/baked services retained. Four views, geometry/
UV/material/binding/mapping/Core placement/package/contact/matched1024field audits,
full unsaved1920 fixture, fresh town and0 buffer reallocations/5.025sec PASS.
255 renderers and runtime298 unchanged. DD2 CLOSED, no pending restore. Accepted
raw art/models-reviewed/, baked art/HamletModels-reviewed/ and matched
art/HamletShadows-reviewed/ installed. Fresh usage/baseline next318; heavy data D:.

Round316 accepted Abbey masonry detail: local-art/ui-overhaul/hamlet-abbey-masonry-v73/CONTINUE.md.
A new detail repaint enriches the existing limestone faces with chipped edges,
fractured layers, fine tooling and restrained deposits. The same muted grey
family and all five material factors remain. 566 wall/buttress/arch/moulding pieces
receive the painting. All 757 meshes / 18704 triangles and every UV remain,
including native architecture, openings and the accepted roof. Nine raw/baked
services retained. Four views, pixel/material/geometry/UV/placement/layout/package/
contact/matched 1024 field proof, full unsaved 1920 fixture, fresh town and zero
buffer reallocations over 5.028 seconds PASS. 255 renderers unchanged.
Runtime298 unchanged, DD2 CLOSED, no pending restore. Accepted raw
art/models-reviewed/, baked art/HamletModels-reviewed/ and matched
art/HamletShadows-reviewed/ installed. Fresh usage/baseline next317; heavy data D:.

Round315 accepted Guild roof panels: local-art/ui-overhaul/hamlet-guild-clay-v72/CONTINUE.md.
A new painted clay field replaces coarse native marks on the hall/dormers;
original Shroud grey shingles replace the pink-tinted armory roof. Warm clay and
shared muted slate retain the Guild's identity within the service-building family.
All 624 meshes / 12373 triangles, 616 other UVs/materials, 47 physical ridge caps,
standards/crest/native frontage/wood/door/iron and nine raw/baked services retained.
Four views, paint/geometry/UV/placement/package/contact/matching 1024 field audits,
full unsaved 1920 fixture, fresh town and zero buffer reallocations over
5.017 seconds PASS. 255 renderers unchanged, runtime298 unchanged.
DD2 CLOSED, no pending restore. Accepted raw art/models-reviewed/, baked
art/HamletModels-reviewed/ and matched art/HamletShadows-reviewed/ installed.
Fresh usage/baseline next316; heavy data D:.

Round314 accepted denser Abbey shingles: local-art/ui-overhaul/hamlet-abbey-shingles-v71/CONTINUE.md.
Original DD2 Shroud2048 grey shingle paint replaces the Abbey's tinted inn-clay
roof field. One finite denser panel fits each curved slope; 31 physical ridge
caps use a finite shingle face. Shared .65/.69/.76 slate factor matches the
Sanitarium family. All 757 meshes / 18704 triangles, 753 other UVs/materials and
nine raw/baked services retained; source envelope/normalization exact.
Four views, pixel/geometry/UV/placement/package/contact/matched 1024 field audits,
full unsaved 1920 fixture, fresh town view and zero buffer reallocations over
5.025 seconds PASS. 255 renderers unchanged, runtime298 unchanged.
DD2 CLOSED, no pending restore. No generation or edited native pixels.
Accepted raw art/models-reviewed/, baked art/HamletModels-reviewed/ and matched
art/HamletShadows-reviewed/ installed. Fresh usage/baseline next315; heavy data D:.

Round313 accepted Blacksmith work props: local-art/ui-overhaul/hamlet-smithy-workprops-v70/CONTINUE.md.
Twelve retained props use original DD2 Shroud cut wood and Assistance oak.
The anvil stump has an intact cut end and vertical bark panels; the wheel rim
unwraps once, while the hammer, hub and spokes use aspect-fitted grain.
Muted factors keep the workshop in the shared service-building colour family.
All 199 meshes / 17590 triangles, 187 other UVs/material bindings/paintings and
nine raw/baked services retained. Four views, pixel/geometry/UV/placement audits,
contact and matching 1024 field, full unsaved 1920 fixture, fresh town capture
and zero buffer reallocations over 5.021 seconds PASS.
255 renderers (+1), runtime298 unchanged, DD2 CLOSED, no pending restore.
No generated art or edited source pixels. Accepted raw art/models-reviewed/,
baked art/HamletModels-reviewed/ and matched art/HamletShadows-reviewed/ installed.
Fresh usage/baseline next314; heavy data on D:.

Round312 accepted native Blacksmith timber: local-art/ui-overhaul/hamlet-smithy-joinery-v68/CONTINUE.md.
Original Assistance2048 oak paint fits108 framing/window/roof-binding members;
six fitted door boards share one continuous native inn paint field. Shared oak
and source-compensating door factors retain service colour harmony. Five finite
fields; original pixels intact. All199meshes/17590tri,85 other UVs/material bindings/
paintings, native architecture/thatch/fire/iron/work props/sign and nine raw/baked
services retained. Source envelope/scale exact. Four views/audits/contact/matching
1024 field/full1920 unsaved fixture/fresh town PASS;0 buffer reallocations/
5.02sec.254 renderers(+1). Runtime298 unchanged, DD2 CLOSED,
no pending restore. No generation. Accepted raw art/models-reviewed/, baked
art/HamletModels-reviewed/ and matched art/HamletShadows-reviewed/ installed.
Fresh usage/baseline next313; keep shared muted colours. Heavy data D:.

Round311 accepted native Sanitarium timber: local-art/ui-overhaul/hamlet-sanitarium-joinery-v67/CONTINUE.md.
Original DD2 Assistance2048 paint fits36 cornice/eave/bracket/post members;
native inn boarded-door paint fits the entrance. Shared oak factors retain town
colour harmony. Five finite aspect-fitted source fields, no edited/upscaled pixels.
All444 geometries/15469tri,407 other UVs/paint, native house/plinth/slate/plaster/
green panes/iron and nine raw/baked services retained; bounds/scale/Core placement
exact. Four model views/audits/contact/matching1024 field and full unsaved native
1920 fixture/fresh town view PASS;0 buffer reallocations/5.032sec.
253 renderers, one more for the separate door source. Runtime298 unchanged;
DD2 CLOSED, no pending restore. No generation. Accepted raw art/models-reviewed/,
baked art/HamletModels-reviewed/ and matched art/HamletShadows-reviewed/ installed.
Fresh usage/baseline next312; retain shared muted colours. Heavy data D:.

Round310 accepted native Guild standards: local-art/ui-overhaul/hamlet-guild-standards-v66/CONTINUE.md.
Two complete native DD2 Olde Guild Hall banners replace the DD1 cloth crops.
Original347x572 RGBA, full UVs/alpha/aspect; ivory cloth with muted teal accents
and explicit.90/.82/.68 factor. Existing rods/physical sword crest remain.
624 meshes/12373 triangles,68 fewer;622 other geometries/UVs/paints exact.
Nine raw/baked services and source envelope/normalization retained. Four model
views/geometry/paint/UV/placement/package/contact/field audits, full unsaved native
fixture/fresh1920 town view and0 buffer reallocations/5.037sec PASS.
252 renderers unchanged. Runtime298 unchanged; DD2 CLOSED, no pending restore.
No generation/raster edits. Accepted raw art/models-reviewed/, baked
art/HamletModels-reviewed/ and matched art/HamletShadows-reviewed/ installed.
Fresh usage/baseline next311; retain shared service colours. Heavy data D:.

Round309 accepted native Sanitarium shingles: local-art/ui-overhaul/hamlet-sanitarium-roof-v64/CONTINUE.md.
Original DD2 coast_buildings_03 weathered shingle paint replaces the repeated
turret/porch grids. Muted slate.65/.69/.76 retains the shared service palette.
One finite670x350 field wraps the swept cap with its seam under a rear hip;
porch/seven ridge saddles share a finite240x240 world projection. Original2048
pixels stay intact. Two dense grids removed; original decks restored.035/.12m.
444 meshes/15469 triangles,6456 fewer than308. Hips/finial, green windows,
Academic house/native plinth/plaster and other architecture retained. Nine raw/
baked services, source bounds/normalization and441 other UV sets exact.
Four views/geometry/paint/finite-UV/placement/package audits, native full unsaved
fixture/fresh1920 overview and0 buffer reallocations/5.039sec PASS.
252 renderers, two fewer. Contact/matching1024 field rebaked; runtime298 unchanged.
DD2 CLOSED, no pending restore. No generation or raster edits. Final raw
art/models-reviewed/, baked art/HamletModels-reviewed/ plus matched field installed.
Fresh usage/baseline next310; keep shared muted colours. Heavy data D:.

Round308 accepted native Guild timber: local-art/ui-overhaul/hamlet-guild-joinery-v63/CONTINUE.md.
Original DD2 Assistance2048 paint fits163 framing/eave members with the shared
Nomad/Abbey oak factor. Native inn opening boards fit the one recessed doorway,
with a separate factor for its darker source. Five finite aspect-fitted samples
follow grain; both original atlases stay intact. Two older wood materials become
two native ones. All624 meshes/12441 triangles,460 other UV sets, roofs, plaster,
stone, iron/native frontage and two leather grips retained. Nine raw/baked services
and source bounds/normalization exact. Four views/geometry/paint/finite-UV/placement/
package audits, native full unsaved fixture/fresh1920 overview and0 buffer
reallocations/5.017sec PASS.254 renderers unchanged. Contact and matching
1024 field rebaked; runtime298 unchanged, DD2 CLOSED, no pending restore.
No generation or native raster edits. Raw art/models-reviewed/, baked
art/HamletModels-reviewed/ plus art/HamletShadows-reviewed/ installed.
Fresh usage/baseline next309; retain shared muted service colours. Heavy data D:.

Round307 accepted native Guild roof paint: local-art/ui-overhaul/hamlet-guild-roof-v62/CONTINUE.md.
Original DD2 inn2048 paint fits the hall, two dormers and armory. Two different
intact sections provide denser courses on the tall hall; other slopes use finite
panels. Warm clay.70/.65/.59 and slate.62/.88/.91 retain identity and town harmony.
Four dense tile meshes removed, four original decks raised.12m;47 physical ridge
saddles, dormer flashing, ironwork/native frontage and other architecture retained.
624 meshes/12441 triangles,16180 fewer than306. Exact source bounds/normalization,
616 other UV sets and nine raw/baked services retained. Four views/geometry/paint/
finite-UV/placement/package audits, native full unsaved fixture/fresh1920 overview
and0 buffer reallocations/5.036sec PASS.254 renderers unchanged.
Contact and matching1024 field rebaked. Runtime298 unchanged, DD2 CLOSED, no pending
restore. No generation or native raster edits. Final raw art/models-reviewed/;
baked art/HamletModels-reviewed/ plus art/HamletShadows-reviewed/ installed.
Fresh usage/baseline next308; retain shared muted colour families. Heavy data D:.

Round306 accepted native Abbey roof paint: local-art/ui-overhaul/hamlet-abbey-roof-v61/CONTINUE.md.
Two continuous sections of the original DD2 inn2048 painting replace the dense
repeating roof grids. Curved decks return .15m to their original height; physical
ridge saddles, belfry/pinnacles, oak, stone and other service architecture remain.
Native source is red clay, explicitly tinted .62/.88/.91 to muted slate in DD2.
Original pixels retained. Two old meshes removed;757 meshes,18704 triangles,
11568 fewer than305. Exact bounds/normalization and nine raw/baked services retained.
Four views/geometry/paint/finite-UV/placement/package audits, native full unsaved
fixture/fresh1920 overview and0 buffer reallocations/5.018sec PASS.
254 renderers, one fewer. Contact and matching1024 field rebaked; runtime298 unchanged.
DD2 CLOSED, no pending restore. No generation or raster edits. Raw models-reviewed/,
baked HamletModels-reviewed/ and matched HamletShadows-reviewed/ under art/.
Fresh usage/baseline next307; retain interactive colour harmony. Bulky output D:.

Round305 accepted Abbey native oak: local-art/ui-overhaul/hamlet-abbey-portal-v60/CONTINUE.md.
Fifteen existing portal planks/backing/eave members use original DD2 Assistance2048
paint and the same muted oak factor as the Nomad. Finite, aspect-fitted samples
follow each member; quieter board samples avoid the first study's broken ends.
Two old wood materials become one;255 renderers, one fewer. All759 meshes/geometry,
stone/slate/iron/native architecture, other UVs and nine raw/baked services retained.
Abbey30272 triangles and exact bounds/normalization. Contact/matching field rebaked.
Four views/geometry/paint/finite-UV/placement/package audits, native full unsaved
fixture/fresh1920 overview and0 buffer reallocations/5.037sec PASS.
Runtime298 unchanged, DD2 CLOSED, no pending restore. No generation or raster edits.
Raw art/models-reviewed/, baked art/HamletModels-reviewed/ plus matched field.
Fresh usage/baseline next306; retain interactive colour harmony. Bulky output D:.

Round304 accepted native Nomad crest: local-art/ui-overhaul/hamlet-nomad-sign-v59/CONTINUE.md.
The native DD2 Nomad Wagon crest replaces the last DD1 eye sprite on this service.
Original427x464 RGBA pixels, alpha/full UVs/aspect retained on a rigid hanging sign.
Existing crossbar/posts, native303 oak/302 canvas and174 other meshes/UVs/paints
stay intact. Exact bounds/normalization and nine other raw/baked services retained.
Nomad5601 triangles,34 fewer;256 renderers unchanged. Contact/matching field rebaked.
Four views/geometry/paint/aspect/placement/package audits, native full unsaved fixture,
fresh1920 overview and0 buffer reallocations/5.027sec PASS. Runtime298 unchanged.
Game CLOSED, no pending restore. No generation. Raw art/models-reviewed/; baked
art/HamletModels-reviewed/ with matched shadow field. Fresh usage/baseline next305.

Round303 accepted Nomad joinery: local-art/ui-overhaul/hamlet-caravan-joinery-v58/CONTINUE.md.
Original DD2 Assistance2048 paint replaces the old noisy wood on109 authored
members. Seven finite native plank/beam samples follow the actual member grain
and face aspect; wheel rims unwrap once. Existing302 oak material/tint reused,
so no new paint/material and one fewer renderer. All175 meshes/geometry, canopy,
native parts, other UVs, bounds/normalization and nine raw/baked services retained.
Nomad remains5635 triangles. Matching contact and guarded ground field rebaked.
Four views/geometry/paint/finite-UV/placement/package audits and native full unsaved
fixture/fresh1920 overview/buffer PASS.256 renderers,0 reallocations/5.025sec.
Runtime298 unchanged, game CLOSED. No generation or pending restore. Source
art/models-reviewed/, baked art/HamletModels-reviewed/ and matched shadow field.
Fresh usage/baseline next304; bulky output on D:. Preserve interactive colour harmony.

Round302 accepted Nomad canopy: local-art/ui-overhaul/hamlet-caravan-canopy-v57/CONTINUE.md.
Native DD2 Assistance upper canvas and four oak hoops replace the simple barrel
shell and thin ribs. Original 2048px atlas, selected face UVs, uniform proportions
and winding retained; explicit muted plum/oak material tints. Native paint also
replaces the old awning grain. Fitted end panels, eight hoop seats and two eye-sign
brackets close/support the new roof. Door, crest, lamps and living body retained.
158 old meshes retained, 55 roof/rib/end pieces replaced; 5635 triangles, 64 fewer.
Exact source bounds/normalization and nine other raw/baked models retained.
Final raw art/final/models-final/; baked art/final/HamletModels-reviewed/ plus
matched shadow field. Four views/geometry/paint/native face/package audits and
native full unsaved fixture/fresh1920 overview/buffer PASS. 257 renderers, one more;
zero buffer reallocations over 5.031 sec. Runtime298 unchanged, game CLOSED.
No generation, no pending restore. Fresh usage/baseline next303. Bulky output D:.

Round301 accepted Sanitarium plaster finish: local-art/ui-overhaul/hamlet-native-plaster-v56/CONTINUE.md.
One new1774x887 painting references native DD2 Academic-house plaster. Broad value
facets replace fine scratch noise; restrained cracks/peeling stone fit physical
wall scale. Four authored surfaces remapped, all446 meshes/geometry/native paints
and material factors retained. Sanitarium21925 triangles; nine other raw/baked
services exact. Native atlas enlargement and first generated grain study rejected.
Final source art/models-accepted/; baked art/HamletModels-reviewed/ plus matching
guarded shadow field. Four views/geometry/paint/package audits/native full unsaved
fixture/fresh1920 overview/buffer PASS;256 renderers,0 reallocations/5.025sec.
Runtime298 unchanged, game CLOSED, no pending restore. Fresh usage/baseline next302.
Generated paint/prompts/provenance stay private; bulky output on linked D: storage.

Round300 accepted Sanitarium rubble relief: local-art/ui-overhaul/hamlet-sanitarium-plinth-v55/CONTINUE.md.
Three staggered courses use52 placements of six native Academic-house stone faces.
Original2048 paint/retained UVs/uniform proportions; hidden black backing removed,
solid original tower closes the relief. Reuses the existing native house material.
All445 original meshes/UVs/factors, bounds/normalization and nine other raw/baked
services retained;199 added triangles, Sanitarium21925. Contact/matching ground field
rebaked. Four views/geometry/paint/native-face/package audits and full unsaved native
fixture/fresh1920 overview/buffer PASS;256 renderers,0 reallocations/5.025sec.
Runtime298 unchanged, game CLOSED, no pending restore. Fresh usage/baseline next301.
Accepted output art/final/ on linked D: storage; earlier studies are rejected.

Round299 accepted Abbey pinnacles: local-art/ui-overhaul/hamlet-abbey-roof-v54/CONTINUE.md.
Four complete native Sprawl corner columns restore DD1's front eave pinnacles.
Original native1024 paint/UVs/proportions,755 Abbey meshes and all other material
factors retained; shared rear-belfry materials, no added render batches. Bounds/
normalization and nine other raw/baked services exact. Abbey30272 triangles.
Four views/geometry/paint/native-part audits, full native fixture/fresh1920 overview/
buffer PASS;256 renderers,0 reallocations/5.024sec. Matching shadow field
rebaked. Runtime298 unchanged, game CLOSED, no pending restore. Fresh usage/baseline
next300. art/ and models-before/ link to D: task storage after C: filled; preserve links.

Round298 accepted ground shadows: local-art/ui-overhaul/hamlet-native-shadows-v53/CONTINUE.md.
Runtime298 plus unchanged Guild296 models; optional private HamletShadows-ref/
package installed. Geometry-derived sunlight shades existing earth/paving maps
on the worker, before doorway light; no new GPU texture or per-frame rays.
Complete geometry/model guards allow only0.1mm CLR/Mono numeric differences;
native maximum0.032mm, topology exact. Release/1294 Core/native lifecycle/fresh
1920 overview/buffer PASS,256 renderers. Game CLOSED, no pending restore.
Fresh usage/baseline before299; preserve source colour harmony. Trees/background
cottages and façade cast lighting remain outside this field. Keep those limits.

Round297 offline shadow study: local-art/ui-overhaul/hamlet-shadow-study-v52/CONTINUE.md.
shadow_field.py bakes guarded geometry-derived ground occlusion from matching
Core layout/model reviews.1024 data PNG/NPZ, original geometry/paint untouched;
procedural rays/stale source/pixel-row guards and packed reprojected render PASS.
Two light directions compared; lower sunset helps grounding. STUDY ONLY: no
runtime shadow loader, no game launch/deploy. Normal293/Guild296 art installed,
game CLOSED. Native shadow appearance/cache integration remains next298.

Round296 Guild frontage: local-art/ui-overhaul/hamlet-guild-frontage-v51/CONTINUE.md.
Raw models-reviewed/; baked HamletModels-reviewed/. Three native Tangle swords
and a native battered shield on shared oak replace the tiny axe. Original native
2048 paint/UVs/proportions,616 retained Guild meshes, bounds/normalization and
nine other raw+baked services exact. Four views/matched town/native full fixture/
fresh1920 overview/buffer PASS,256 renderers. Runtime293 unchanged, game CLOSED.
Fresh usage/baseline next297; no pending restore. Shared civic colours retained.

Round295 Core material review: local-art/ui-overhaul/hamlet-material-review-v50/CONTINUE.md.
ModelReviewExport uses the actual Core glTF reader, palette, tint, contact bands
and world placement.41 graded paint variants; native_model_review.py binds unlit
geometry through town_preview --native-models. Geometry/UV/winding/paint/alpha and
packed-scene audits PASS, render compared with native294. One Guild standard resize
and remaining shader differences are approximate. Tool-only; normal293/camp292
art unchanged, game CLOSED. Fresh usage/baseline next296; no pending restore.

Round294 offline ground review: local-art/ui-overhaul/hamlet-native-paint-v49/CONTINUE.md.
native_paint_capture.py prepares a PRIVATE frozen capture fixture, then converts
the game's three4096px maps with exact decoded pixels/row origin. town_preview.py
--native-ground <capture> uses them without duplicate grade/tint, rejects stale
Core source stamps/altered paint, and keeps reviewed model textures. Core layout
exact; packed Blender render viewed. Normal293/camp292 art restored byte-exact,
game CLOSED, no capture fixture installed. Buildings still render too dark offline;
next295 align their material review with native evidence. Fresh usage first.

Round293 accepted: checkpoint local-art/ui-overhaul/hamlet-paving-light-v48/CONTINUE.md.
Paving retains existing foundation contact shade and doorway glow at full stone
coverage. Earth/valley paint exact; road margins retain ground pixels. No new art,
geometry, material batch or palette change. Two regressions reproduced the old
loss; Release/1287 Core/native lifecycle/fresh overview/buffer PASS. Runtime293,
unchanged camp292 art,254 renderers, game CLOSED. Fresh usage/baseline next294.

Round292 accepted: checkpoint local-art/ui-overhaul/hamlet-camp-v47/CONTINUE.md.
Raw models-scaled/; baked HamletModels-scaled-reviewed/. Native Tangle double-peak
tent replaces21 coarse shelter/rope/bedroll pieces. Original2048 paint/UVs/uniform
proportions retained; eight camp equipment/flame meshes and nine other services exact.
Horizontal service footprint retained, intentional taller5.3m tent. Small6.4m study
rejected; final width8.7m. Native lifecycle/fresh overview/buffer PASS,254 renderers,
runtime291 unchanged, game CLOSED. Fresh usage/baseline next293; shared colours retained.

Round291 accepted: checkpoint local-art/ui-overhaul/hamlet-cliff-form-v46/CONTINUE.md.
Bounded angular cliff relief outside fixed routes/building pads/boundaries, cached
shared grid, unchanged painting/assets/constructed geometry. Release/1285 Core
checks/native lifecycle/fresh overview/buffer PASS. Runtime291 installed, same
v45 medical/model package,258 renderers, game CLOSED. Fresh usage/baseline next292.
Survivalist canvas still uses a small thatch strip; native Tangle tents are in kit.

Round290 accepted: checkpoint local-art/ui-overhaul/hamlet-medical-review-v45/CONTINUE.md.
Raw ../hamlet-medical-sign-v44/models-reviewed; baked v45/HamletModels-reviewed.
Native rope-bound medical cross retains original UV/2048 paint/proportions; nine
other raw/baked services exact. Native lifecycle/fresh overview/buffer PASS,
runtime283 unchanged, game CLOSED. Fresh usage/baseline before next291.
Wider terrain/cliff form/lighting remain; preserve service colour harmony.

Round290 prepared, native QA PENDING: local-art/ui-overhaul/hamlet-medical-sign-v44/CONTINUE.md.
models-reviewed/ is offline only; accepted289 v43 remains installed, runtime283,
game CLOSED. Native hospital rope-bound medical cross replaces two flat primitives.
Four views, retained geometry/paint, native UV/shape/pixel/bounds audits PASS.
Nine other GLBs exact. No new generation. Fresh usage and QA baseline, then package,
contact bake/native lifecycle/fresh overview/probe before installing/accepting.

Round289 accepted: newest checkpoint local-art/ui-overhaul/hamlet-moulding-paints-v43/CONTINUE.md.
Raw models-reviewed/, baked HamletModels-reviewed/. Shared reviewed stone faces on
legacy mouldings/verges, finite end caps; geometry/native art/earlier paint retained.
Runtime283 unchanged, native lifecycle/fresh overview/buffer PASS, game closed.
Fresh usage/baseline first. Never rerun accepted restores. Next290 wider terrain,
cliff form/lighting or remaining small service details, preserving shared colours.

Round288 fitted trim: newest checkpoint local-art/ui-overhaul/hamlet-trim-paints-v42/CONTINUE.md.
Accepted raw models-reviewed/ and baked HamletModels-reviewed/. Reuse wall286
whole stone faces for fitted courses across three services; no new bitmap/factors.
All geometry/native art/roof287/entrances retained. Native lifecycle/overview/
allocation PASS, runtime283 unchanged, game closed. Fresh usage/baseline first.
Next289 broader scene work: legacy moulding/verge paint, ground/cliff form and lighting.

Round287 roof paint: newest checkpoint local-art/ui-overhaul/hamlet-roof-paints-v41/CONTINUE.md.
Accepted raw models-reviewed/ and baked HamletModels-reviewed/. Two large-face
slate/clay atlases, all courses/geometry retained; finite Abbey cut-side mapping.
Runtime283 unchanged; native lifecycle/fresh overview/allocation PASS, game closed.
New usage/baseline first, never accepted restores. Next288 fitted stone trim paint
still has the older mottled finish; keep native references/common service colours.

Round286 facade paint: newest checkpoint local-art/ui-overhaul/hamlet-facade-paints-v40/CONTINUE.md.
Accepted raw models-reviewed/ and baked HamletModels-reviewed/. Three native-reference
wall paintings, Sanitarium mapping/paved platform; geometry/native paint retained.
Runtime283 unchanged; native full fixture/fresh overview/allocation PASS, game closed.
Fresh usage/baseline first; never run accepted restore scripts. Next287: roof/trim
painting remains busier than native DD2 facets; preserve common service colours.

Round285 fitted oak: newest checkpoint local-art/ui-overhaul/hamlet-oak-planks-v39/CONTINUE.md.
Accepted raw models/ and baked HamletModels-reviewed; runtime283 unchanged. Six
continuous-grain Abbey planks, same painting/palette, iron/backing retained.749
original surfaces/UVs, exact bounds/nine other models. Native checks/fresh overview/
allocation PASS, game closed. Fresh baseline/usage first. Next286 broader materials,
terrain dressing or scene lighting; do not redo accepted284/285 entrance work.

Round284 accepted: newest checkpoint local-art/ui-overhaul/hamlet-abbey-review-v38/CONTINUE.md.
Abbey iron raw source v37/models-reviewed, baked package v38/HamletModels-reviewed.
Full native checks, fresh overview and buffer probe PASS,256 renderers. Runtime283
and all other accepted art retained. Game closed, fresh usage/baseline first. Never
run v37/v38 restores after accepted deployment. Next285: facade/door plank painting,
ground dressing and wider lighting. Earlier publisher startup stall did not recur;
no startup code changes, cause unknown. Pending preparation status is superseded.

Round283 cliff sampling: newest checkpoint is local-art/ui-overhaul/hamlet-cliff-sampling-v36/CONTINUE.md.
Installed runtime283 and unchanged baked v35 sign package. Whole private tile Repeat/
square UVs, native fallback crop/aspect retained.1283 Core tests, Release/native checks/
overview/allocation PASS;254 renderers, game closed. Fresh baseline/ordinary usage first.
Raw models remain v35/models. Next284 broader cliff shape/ground dressing/facade wear.

Round282 native Tavern sign: newest checkpoint is local-art/ui-overhaul/hamlet-cliff-relief-v35/CONTINUE.md.
Raw geometry now v35/models; baked runtime package v35/HamletModels-reviewed. Runtime281
and shared palette unchanged. Native checks/overview/allocation PASS; game closed.
Native cliff study is rejected/uninstalled. Next283: fix private seamless cliff crop/
mirror/aspect and compare native. Fresh baseline and ordinary usage first.

Round281 contact shading: read local-art/ui-overhaul/hamlet-contact-v34/CONTINUE.md first.
Accepted runtime281 and baked package HamletModels-reviewed; raw geometry v33/models.
Shared palette retained.1282 Core tests/synthetic probes/native lifecycle/fresh overview
PASS,255 renderers unchanged, game closed. Fresh baseline/usage first. Next282.

Round280 Guild masonry: read local-art/ui-overhaul/hamlet-guild-masonry-v33/CONTINUE.md first.
Accepted models source v33/models; runtime279 shared palette retained. Fitted portal,
bonded quoins, armory surround; nine exact other GLBs and exact bounds. Native checks/
overview pass, game closed. Fresh baseline/usage gate first. Next281; older notes historical.

Round279 shared service palette: read local-art/ui-overhaul/hamlet-palette-v32/CONTINUE.md first.
Owner requires harmony across interactive buildings. Common stone/wood/slate/clay/cloth
finishes installed; native detail and service accents retained. All ten models remain
accepted278 v30/models-final; runtime279. Native checks/build1274 tests PASS, game closed.
Usage gate/fresh baseline first. Next round280; earlier handoffs historical.

Round278 Tavern supports: read local-art/ui-overhaul/hamlet-signs-v30/CONTINUE.md first.
Accepted source models-final; sign/backplates attached, chain crossbar added.
Native lifecycle/overview passed. Normal272 plugin unchanged, game closed.
Fresh baseline/usage gate first. Next round279; older handoffs historical.

Round277 native building lanterns: read local-art/ui-overhaul/hamlet-lanterns-v29/CONTINUE.md first.
Six native lamps on four services, fitted brackets, original proportions/UVs,
exact service bounds and six exact GLBs. Accepted source models-final. Final native
lifecycle/overview PASS, normal272 binaries unchanged; game closed. Fresh baseline
and usage gate before future work; preserve7-8% reserve, foreign WIP/protected estates.
Next round278. Earlier handoffs historical.

Round276 Guild/Sanitarium roof joins: read local-art/ui-overhaul/hamlet-roof-joinery-v28/CONTINUE.md first.
Accepted source models-final. Fitted clay/slate courses, ridge saddles, dormer flashing,
eave rafters and retained turret bindings. Eight exact GLBs, exact outer bounds.
Offline coverage/four-view and native lifecycle/overview PASS, normal272 binary.
Check usage/current deployment first; fresh baseline for future work. Preserve7-8%
reserve, foreign WIP and protected estates. Next round277. Earlier handoffs historical.

Round275 Smithy roof finish: read local-art/ui-overhaul/hamlet-roof-finish-v27/CONTINUE.md first.
Accepted source models-accepted. Raised underlay and side/end-cap UV repair; nine exact
GLBs, all bounds/counts retained. Offline and native lifecycle/overview PASS, normal272 binary.
Check usage/current deployment first, fresh baseline for further work; preserve7-8%
reserve, foreign WIP and protected estates. Next round276. Earlier handoffs are historical.

Round274 physical roof courses: read local-art/ui-overhaul/hamlet-roofs-v26/CONTINUE.md first.
Abbey fitted slate/ridge caps and Smithy overlapping reed bundles with painted underlay.
Final source models-final; four offline reviews, coverage and native lifecycle/overview pass.
Asset-only; normal272 plugin unchanged, eight exact GLBs and exact service footprints.
Check usage, current deployment and fresh baseline; preserve7-8% reserve, concurrent WIP
and protected estates. Next round275. Earlier handoffs are historical.

Round273 Abbey/Sanitarium masonry: read local-art/ui-overhaul/hamlet-masonry-v25/CONTINUE.md first.
Fitted arch/buttress courses, roof drainage details, cellar/rear openings and tower plaster.
Asset-only; normal272 plugin unchanged, eight exact GLBs. Final native fixture/overview pass.
Check usage and current deployment hashes; preserve7-8% reserve, concurrent WIP and
protected estates. Next round274. Earlier handoffs are historical.

Round272 service terraces: read local-art/ui-overhaul/hamlet-terraces-v24/CONTINUE.md first.
Six services use native paving/retaining paint at consistent scale; connecting stairs
use continuous floor UVs. Graveyard reuses reviewed earth. Final ten-service native
checks and fresh overview passed. Check deployment hashes and usage before work,
preserve7-8% reserve and protected estates. Foreign gameplay WIP excluded. Next round273.

Round271 ground/nurse pass: read local-art/ui-overhaul/hamlet-ground-v23/CONTINUE.md first.
New native street cobbles, generated earth, grouped native grass, no Sanitarium nurse or foreground humanoid.
Private frozen build excludes foreign gameplay WIP. Check final native/deployment status
and usage before work; preserve7-8% reserve and protected estates. Next round272.

Round270 smithy reconstruction: read local-art/ui-overhaul/hamlet-smithy-v22/CONTINUE.md
first for final deployment/evidence. Continuous thatch and enclosed workshop replace
the old cottage/canopy collision. Nine other GLBs unchanged; asset-only, normal267 plugin.
Next round271. Check usage first; stop with 7-8% reserve. Preserve foreign gameplay WIP,
protected estates and current installed hashes. Earlier handoffs are historical.

Round269 workshop materials/geometry: read local-art/ui-overhaul/hamlet-workshops-v21/CONTINUE.md
first for exact final native/deployment status. Three revised services, seven unchanged GLBs.
Preserve foreign gameplay WIP and protected estates. Usage reserve7-8%; check before work.
Next round270. Earlier handoffs are historical.

Round268: independent service materials and removal of legacy DD1 building-detail bitmaps.
Read local-art/ui-overhaul/hamlet-material-v20/CONTINUE.md for current deployment, native
evidence and remaining work. Asset-only round; normal267 plugin unchanged. Nine generated
paintings reference native DD2, native glass replaces DD1, physical rose tracery. Ten-model
pixel audit and native unsaved lifecycle pass. Further forge/wagon/crest art remains. Preserve
foreign gameplay work and protected estates. Check usage first; keep the owner's7-8% reserve.
Next round269. Earlier handoffs are historical.

Round267: fuller town plus rebuilt Abbey/Guild/Sanitarium. Latest private checkpoint:
local-art/ui-overhaul/hamlet-material-v19/CONTINUE.md. Read it before deployment. Native
unsaved lifecycle/service checks and1551 tests pass; art parity remains unfinished.
Source/package/provenance/build/QA records are in v19. Owner wants continued iteration,
especially buildings, while stopping with7-8% account usage left; hourly heartbeat resumes
after reset. Check usage first. Never touch estates1/3. Other gameplay/Shieldbreaker work
is foreign and must stay intact. Next round268. Earlier handoffs are historical.

Round266 installs a cinematic Hamlet pass, focused separately from the other
agent's gameplay fixes. DD1 epilogue25.5sec is the reference: lower camera,
larger services, original dark rock/UV scale with stronger contrast, native
Valley roof infill, small Sprawl estate and cropped DD1 cloudy sky instead of
the huge Mountain/starry Camp sky. All buildings remain3D. Compact title/
controls and dark roster header improve framing. Finally installs the approved
v15 Abbey/Guild/Sanitarium/Tavern details; six other models/textures unchanged.

Release+1,267 Core+284 UI, native unsaved ten-service/controls/full-release/
reload/cache/resize/keyboard/still-camera fixture pass. Final1920x1080 native
skyline inspected;189 renderers/four plumes, zero buffer reallocations/5.042sec.
Forced release/resize can leave roster portraits black; fresh launch correct.
Cause unestablished. Bespoke facade/cliff paint, NPC/upgrade exteriors, saved
transactions/controller/arbitrary sizes/full performance remain open.

Frozen HEAD7846597+12 owned files excludes concurrent gameplay/Shieldbreaker
WIP. Normal plugin installed, SHA2562d3a3b7079521a125a2b07bf0d04185622ef66388c32e300d8ed52a040e859f3;
nine scenery file changes only.66 hero model files,13 other plugin files,2 configs,
estate2 and39 native profiles preserved; protected1/3 never accessed. Game closed.
Evidence/Blender/layout/build/source hashes/fresh baseline/deployment.json:
local-art/ui-overhaul/hamlet-cinematic-v16. Use fresh installed hashes before
deploying; old QA restores would undo this build. See tools/hamlet_3d.md and
tools/hamlet_models/README.md. Next round267. Earlier handoffs are historical.

Round265 refreshes the Remotion trailer. presentation/out/darkest2in1.mp4
(darkest2in1-v02.mp4 alongside) is 79.03 s, 1080p30, H.264/AAC 48 kHz stereo.
New unsaved Sprawl footage of Leper/Crusader/Flagellant/Jester with the accepted
round264 walk: 9 s walking, a 4.4 s battle opening, then 8.53 s of Smite and two
native Leper deathblows; the full battle is not shown. Game audio normalized to
-20 LUFS under ducked music. Raw takes, private fixture, backups and
video-verification.json: local-art/presentation-v02; no media committed. Render
with concurrency 1, a 512 MB video cache and TEMP on D: (C: is nearly full).

Game closed; the round264 normal build, assets, configs, estate 2 and native
profiles match the backups; protected 1/3 never accessed. Independent
Shieldbreaker/journal WIP retained. Gameplay and accepted gait unchanged. Owner
permits launch/record. Next round266. Capture fresh installed hashes before
deploying; old restore scripts would undo current work.

Round264 adapts the owner's private Vilhelm walk to native heroes. HumanoidWalk
samples coordinated hips/spine/knees/foot roll; native proportions and weapon
poses remain. HumanoidFootContact supports the rolling heel/toe, with incoming
heels planted only once moving backward. Prediction/rendering use the same
blended foot rotation. Vilhelm's own motion is unchanged; missing/bad private
packs fall back to the previous procedural layer. No game assets committed.

Owner accepts normal-paced walking, then flags a fast beginning. Actual opening
button pan463.9px/s versus held279px/s. Driver.StepTiming captures duration from
square pixels and fitted speed, including smoothstep's1.5 peak/mean factor.
Reverse stays half speed, distance and accepted steady gait unchanged. All
slide/input/fixture clocks share that duration. Final button278.3-279.0px/s.

Release+1,270 Core+284 UI pass. Contact red/green and premature-heel negative
control, five red opening-pace cases plus duration/repeat guard. Transient native
reference party with Vilhelm and final owner party pass all four regions,
button/forward/reverse/stop/repeated input. Final16,343 authored actor samples,
sole slip<0.630px/P95<0.238px, IK error0.1953px.35s native videos/poses inspected;
final walk-preview.mp4 includes the opening step. Other classes/scales and
ordinary saved handoffs remain broader acceptance. Keep accepted steady gait.

Installed447-source normal snapshot,14 owned files, manifests/fresh rollback,
failed native iterations/red-green logs: local-art/walk-authored-v19. Temporary
observer/private classes excluded.190 scenery,66 model,13 other plugin,2 config,
estate2 and39 native profile files preserved; protected1/3 untouched. Independent
Shieldbreaker/journal work retained. All owned QA closed; owner permits launch/
record. Next round265. Capture fresh hashes before deploying; old restore scripts
would undo this build. See tools/corridor_heroes.md. Earlier handoffs historical.

Round263 corrects excessive backward thigh swing. Native hip/knee traces show
35.67 degrees during continuous walking with an almost locked knee after liftoff.
CorridorKneeRecovery retains last support angle, then relaxes toward20 degrees
over60ms. Only the free knee goal changes; the shin aims at its original target,
allowing the free ankle to lift/retract. Plants/step distance/pace/support remain
unchanged. Hidden/stop/restart paths reset recovery state.

Three red geometry cases +one ground/toe-off/reset case. Release+1,266 Core+278 UI
pass,73 focused. Unsaved owner's Leper/Shieldbreaker/Flagellant/Jester pass all
four native regions forward/reverse/stop. Settled airborne maximum35.67->22.58,
all settled legs23.94 degrees; all-frame42.78->30.75. Contact slip0.527px, IK error
0.1953px. Revised35s1600x900 recording/poses inspected. Baseline video was a tiny
strip, so baseline evidence is native bone traces. Wide initial combat contacts
still blend out. Other classes/scales/saved handoffs and Vilhelm remain broader
acceptance work. See tools/corridor_heroes.md. Next round264.

Installed442-source normal snapshot,3-file overlay,fresh backup/red-green/native
comparison and walk-preview.mp4: local-art/walk-rear-reach-v18. Observer/private
fixture excluded.190 scenery/model files,13 other plugin files,2 configs,estate2
and39 native profiles preserved; protected1/3 untouched. Shieldbreaker/README/
presentation/journal WIP retained. All owned QA closed; owner permits launch and
record. Capture fresh installed hashes before deployment. Older restores would
undo this build. Earlier handoffs below are historical.

Round262 softens the owner's stiff walking. Quintic ankle roll/toe recovery and earlier
0.12-leg lift retain existing horizontal foot travel, step distance,55% stance and fitted
pace. Native traces exposed a hard support-bit hip jump. Ground-anchor anticipation/release
now preserves each actual liftoff combat stance through CorridorSupportContact, including
reverse travel. Middle swing remains free and ground constraints retain full support.

12 new red/green cases;69 focused and Release+1,266 Core+274 UI pass. Final unsaved owner's
Leper/Shieldbreaker/Flagellant/Jester pass all four regions, forward/reverse/stop/repeated
buttons. Video/100ms poses inspected. Contact jumps>5px516/606->16/576, max32.03->7.23px;
all-frame max32.03->15.43px,95th percentile unchanged3.52px. Foot slip0.578px, IK error0.1953px.
Some startup/native idle/class/scale motion and saved-campaign handoffs still need broader
acceptance. Vilhelm imported motion is separate. See tools/corridor_heroes.md. Next round263.

Installed442-source normal baseline,3-file overlay,fresh rollback,failed native iterations,
bone comparison/red-green logs and walk-preview.mp4: local-art/walk-softness-v17. Observer
and private fixture excluded.190 scenery/model files,13 other plugin files,both configs,
estate2 and39 native profiles preserved; protected1/3 untouched. Shieldbreaker WIP intact.
All owned QA closed; owner permits launch/record. Capture fresh installed hashes before
another deployment; older restore scripts would undo this build. Earlier handoffs below
are historical.

Round261 uses new owner authorization: "you can launch and record". The earlier launch hold
is superseded. Use unsaved QA or estate2 only, never protected1/3. All owned QA is now closed.

Native video/bones exposed a common-pelvis squat from long rear contact and airborne targets.
Stance55% and supporting-only walking pelvis constraints retain1.0 projected leg/step through
Stride=2*Stance. Current154–202px fitted rigs also exposed slow0.89–1.17steps/s under180px/s.
Ceiling320 keeps the party-minimum1.8 leg lengths/s rule, giving277–279px/s native travel.
Reverse stays half speed;100ms catch-up cap/tiles/doors/scenery remain. Vilhelm is separate.

Release+1,266 Core+262 UI/57 focused checks pass. Two unsaved parties cover eight native
classes across all four regions; owner's Leper/Shieldbreaker/Flagellant/Jester included.
Videos/100ms poses inspected. Their continuous contact slip<0.58px, IK error max0.1953px.
Not every class/scale or saved-campaign handoff is certified; some startup/native idle poses
remain deeper than idealized geometry. See tools/corridor_heroes.md. Next round262.

Installed442-source normal snapshot,6-file overlay, fresh rollback, red/green/native logs,
bone traces and walk-preview.mp4: local-art/walk-observe-v16. Observer/private QA class list
excluded.190 scenery/model files,13 other plugin files,both configs,estate2 and39 native
profiles preserved. Independent Shieldbreaker WIP intact. Capture a fresh installed baseline;
historical restores would undo this build. Earlier handoffs below are historical.

Round260 addresses distance per visible walking step. Round259 retained only0.726 projected
leg lengths per footfall despite reducing speed. Contact arc1.24 at unchanged62% stance
now covers1.0 projected leg length/step,37.8% longer. Rate uses the same arc, preserving
planted-foot/floor velocity. Ground speed remains180px/s; recorded102.6px rig replay
gives103px/step and1.75steps/s versus74px/2.42. Imported Vilhelm root motion is separate.

Three crop/gait and five actual held-loop red cases reproduced the short step. Full
Release+1,266 Core+256 UI and51 focused reach/restart/contact checks pass. Installed
442-source normal build overlays only3 code/test files on round259, with exact source
hashes and fresh rollback in local-art/walk-stride-v15. Native comfort is NOT verified.

Keep DD2 CLOSED until the owner explicitly says OK. No launch/input/estate access this
round. Sustained four-region walking, rig projection/comfort and handoffs remain open.
Preserve current scenery/doors/typography/stress/loading/heroes and independent
Shieldbreaker WIP.190 scenery/model files,13 other plugin files and both configs retained.
Capture a fresh installed baseline; historical restores would undo this build.
See tools/corridor_heroes.md. Next round261. Earlier handoffs are historical.

Round259 addresses the owner's remaining issue during continuous walking. Real held keys,
mouse and routes were extracted into Driver.Walking.cs and replayed against Core Crawl,
actual projection and gait. Nine red cases found309/600px/s,4.15 steps/s on the recorded
102.6px leg and247–480px stall jumps. Physical180px/s target, smaller fitted-rig limit and
100ms movement catch-up cap now produce180px/s,2.42 steps/s and18px stall advance. Reverse
motion is half speed. Crop/art/poses/stride and explicit doors remain; larger logical
squares take longer to traverse. The separate developer-step easing stays1.2s.

Fourteen new cases and42 focused checks pass; full Release+1,266 Core+251 UI pass. Native
visual resolution is NOT claimed. Keep DD2 CLOSED until the owner explicitly says OK.
No launch/input/estate access. Sustained four-region walking, rig projection/comfort,
asset adoption and real controls remain UNVERIFIED. See tools/corridor_heroes.md.

Installed442-source normal snapshot,12-file overlay, fresh round258 rollback, red/speed-
only/green/full logs and actual-loop replay metrics: local-art/walk-pace-v14. Normal DLL
cf5e8b8a9a0972ce51ffd6f537eea9e438413120fc49a8cf0b89251470d3921e.
190 scenery/model files,13 other plugin files and both configs preserved. Retain doors,
typography, loading, stress, installed heroes and independent Shieldbreaker WIP. Capture
a fresh installed baseline; historical restores would undo this build. Next round260.
Earlier handoffs are historical.

Round258 adds explicit corridor doors and stronger projected travel. Movement/map routes
stop at both ends; click the passage to enter/return through0.3s fade-out and existing
fade-in. Core validates endpoints/pending events; traps/obstacles permit return behind
them, fights pin both doors. Reload/retreat metadata and single-square halls are covered.
Outdoor passages use runtime-masked installed DD1 doorway art; legacy walls remain.

Camera targets360px per square with six-square minimum span and1.6x maximum zoom.
Tested native plates move360â€“371px versus186â€“247; pose/stride code and1.2s square
duration are unchanged. Props/doors/particles/feet share the actual crop. First8 red
symptom cases now pass. Frozen Release+1,266 Core+237 UI and four offline compositions
pass. Native comfort/click/hover/fade/battle acceptance remains [?].

KEEP DD2 CLOSED until the owner explicitly says OK. No launch/input/estate access in258.
Installed440-source build retains typography/stress/loading/heroes and190 scenery/model
files. Independent Shieldbreaker WIP is excluded. Fresh round257 rollback, exact source/
overlay, logs/compositions and artifact hashes: local-art/corridor-doors-v13. Next round259.
Make a fresh baseline; historical restore scripts would undo current changes.
Earlier handoffs are historical.


Round257 makes native DD2 typography the shared default, beginning with trinkets. Dunkel
headings/Alegreya body use explicit virtual-pixel sizes with consistent measurement. No
DD1 bitmap scaling outside campaign panels. Trinket tooltips match native24/30px sizes,
120% headings/80% hints, installed colours and the nine-sliced native frame. Long content
widens/scrolls without shrinking; localized names strip presentation tags. Font loading
waits for the catalog and is independent of scenery/node art. Activity/memorial/path/hero
measurements now use the rendered native font.

Release+1,250 Core+236 UI pass;382 offline native-font layouts have no horizontal overflow.
Installed436-source normal build overlays only17 owned files onto round256's verified430
source baseline.190 scenery/model files and both configs preserved. No launch/input/estate
access. The owner explicitly renewed the hold on2026-10-17: KEEP DD2 CLOSED UNTIL THEY SAY OK.
Native visual/hover/scroll/large-font/window/localization acceptance remains UNVERIFIED.
IMGUI uses native source fonts; TMP SDF materials/inline token sprites are not reproduced.

Source/artifact manifests, fresh round256 backup, extracted metadata,191 trinket descriptions,
font-packing checks, contact sheet and logs: local-art/typography-v01. Normal plugin SHA256
7dc3e07dc9ac051ad45b7d6719da155da8b2c023dd9aa2c8c8b405b0d14aa2c2.
See tools/ui_typography.md. Preserve independent Shieldbreaker WIP and capture a fresh
baseline before future QA; historical restores would undo this build. Next round258.
Earlier handoffs below are historical.

Round256 fixes corridor projection and traversal clocks. Props/arrival cues now share the
painted ground's projected square spacing, endpoints include the half-square door approach,
and visible known props survive the old neighbour limit. One registered perspective plate
replaces independently shifted baked depths; complete scenes suppress tiled roads under
battle opacity. Actual Driver traversal marks only moved locations, preserves rejected-step
carry, removes the extra hall-entry sweep and starts room fade on the same frame.

Red/green cases reproduce all three reported symptoms; owner says camera jumps are worst.
Final combined Release+1,250 Core+228 UI pass. Installed430-source normal build layers these
fixes onto the verified round255 stress425-source build, retaining loading and installed
Shieldbreaker/Vilhelm.190 scenery files/config are unchanged. Native comfort, mouse/input,
rig, asset adoption and full room-hall-battle handoff remain UNVERIFIED. KEEP DD2 CLOSED until
the owner lifts the hold; no launch/input/save access in round256.

Exact source hashes, fresh round255 rollback, red/green logs and deployed artifact hashes:
local-art/corridor-motion-v12. Normal DLL bfc9b693b5054fa5f8e94a4c2ad32d15d5681a82ab79d29e8467b0f69e06767e.
Capture a fresh installed baseline for future QA; older walkthrough/gait/loading/stress
restores would undo the current combined build. Preserve Shieldbreaker WIP. Next round257.
Earlier handoffs below record historical deployments and remaining checks.

Round255 stress rework is installed and offline checked. DD1 resolve at100, seven afflictions,
five virtues, cure at0 and200-stress heart attacks replace normal DD2 meltdown for expedition
heroes. Flagellant retains native Toxic self-effects through the quest/reload, without stress
reset or replaying the onset heal/cooldowns. Compatible fractional saves, resolve persistence,
permanent heart deaths and0–200 HUD are built. Frozen Release+1,242 Core+221 UI pass;24 native
method/field targets match metadata. Native gameplay acceptance remains [?]. Limits and exact
acceptance cases: tools/stress_system.md. Private425-file source, overlay, original round254
rollback, final artifact hashes and deployment: local-art/stress-system-v01.

The owner explicitly answered "Keep DD2 closed; finish offline." Do not launch until the owner
lifts that hold. No launch/input/estate access was performed for round255. Config,190 private
scenery/model files and installed heroes/cadence/cache are preserved. Shared corridor work,
including unrelated CrawlUi hunks, and Shieldbreaker WIP are excluded from this build/commit.
Normal plugin SHA256 05260b7d62f72375929083ef00d48308badfbc6759a2637974c31dea23eef4aa; Coreb55e2ee7a541c401eb09e21cf6f394de6fa9daff4aa7d6722ce322885e14bc99.
Use a fresh installed baseline; older rollback helpers would undo round254/255. Next round256.
Earlier deployment statuses below are historical.

Round254 loading update is installed. Hamlet prewarms from objective completion and through
both recap pages/native return from Driver.Update. Its terrain bake overlaps model preparation.
Separable native tile lookups and at most4 CPU workers preserve the complete2048px output
byte-for-byte. One content-keyed process cache reuses unchanged48MiB paint; it does not retain
the whole town through an expedition. Cancellation/source changes and concurrent requests pass.
Frozen Release+1,221 Core+221 UI pass. .NET8 old/new/hit2,508/541/2.7ms; native first bake4,372ms
versus prior17,126ms, HamletReady before leaving a completed private quest. Full native recap,
warm second-return, instant-skip/cancellation and visual acceptance remain pending.

The owner confirmed another agent is using DD2 QA and requested KEEP DD2 CLOSED. Do not launch
until that request is lifted. Owned9208 was already gone before recap/capture; no later launch
or input. Normal419-source build is installed with private hooks removed;190 scenery files and
config preserved, installed heroes/cadence/current room-corridor packs retained. Independent
fractional-stress and Shieldbreaker work remains outside this deployment. Private exact source,
baseline, timing/state logs, comparisons and deployment: local-art/hamlet-return-v11. Make a
fresh installed baseline; historical walkthrough/room backups would undo the loading change.
Next round255. Earlier deployment statuses below are historical.

Round253 is installed: all32 native room floors replace the old repeating road/board grid
with regional DD2 paint, independent mapping periods, irregular joins, contact shading and
haze. Camera/footline/native arena UVs stay fixed. All32 actual DD2 captures and50 camera
projections pass. Recipe: tools/room_art.md. Private room pack, source manifests, captures,
comparison and rollback: local-art/scenery-rooms-v10. Active complete corridor pack remains
local-art/scenery-coast-v09; verified round252 gait and installed Shieldbreaker/Vilhelm retained.

Final native acceptance closes the round251 supply query guard, ordinary bandage use, targeted
final ward activation/results/return, campaign panels/equipment drag and worker terrain paint.
Cold pending-fight resume now waits for idle road mode and automatically enters native combat;
actual Q reaches the normal retreat roll. Final combined Release+1,216 Core+221 UI pass.
Terrain17,126ms and64 grades run on workers; terrain upload spans3 frames, BuildGround main
max19.93ms. Final measured Homecoming gap max215.34ms versus old cold-Hamlet17,899ms painting
stall; one instrumented return/prewarm run, not an overall cold-start benchmark. Total cold
preparation still about20s. UI Week15 is stored week14, not a demonstrated extra week advance.

Normal production has the private observers/profiler/capture hooks removed. Exact417 source
and four artifact hashes, native evidence, acceptance.json and new post-peer rollback:
local-art/walkthrough-fixes-20261015. Its historical manage.py restore MUST NOT run: it would
undo the current plugin before rejecting newer scenery. Make a fresh installed baseline.
All owned games closed, last26200; DD2 stopped. Private fixtures only; no estate accessed.
Remaining: deliberate armour alpha-hit hover confirmation, naturally played full quest,
bosses/balance, ordinary estate-file handoff, broader gait/actor coverage, long-session FPS.
Native arena lighting/animated water/VFX are approximate. Preserve independent Shieldbreaker
source/art/journal WIP and protected estates1/3. Next round254.

Earlier handoffs below are historical; this round supersedes their deployment/pending status.

Round252 fixes excessive corridor steps and installs Shroud water detail. Native DD2 gait
uses a 0.90-leg contact arc, current-foot phase on restart and explicit skipped lift/landing
tracking after long frames. Short halls use a centred painting span; button steps share
the 1.2s walking duration and reject repeated steps until the pan finishes. Four regions'
forward/reverse/stop/restart/button cases pass over 3,804 native motion frames: maximum
2.770 steps/s, 206.3px/s and 0.195px planted-target error, no duplicate actor updates.
Frozen Release + 1,176 Core + 219 UI pass; shared Release + 1,216 Core + 219 UI pass.
The final installed build excludes the private probe.
Private exact source/install hashes, native log/video/captures and plugin rollback:
local-art/gait-cadence-v10. Production is the previously installed round248 snapshot
plus gait changes, preserving its Shieldbreaker/Vilhelm state. Round251's committed
repairs and unfinished room/UI/combat work require their own final combined deployment
and native acceptance; do not assume every current main source is installed.

The active complete scenery pack is local-art/scenery-coast-v09, based on v08 with
restrained native ocean cloud/foam detail in six Shroud ground passes. 12 images and
the manifest changed; 181 scenery/plugin files preserved. Eight Python cases, 24 clear
footlines and all 24 native choice/depth previews pass; all captures inspected with
DD1 reference bodies. Back/middle depths, other regions and walking-surface pixels
remain identical. This is baked water detail, not an animated ocean shader.
All owned QA games are closed, DD2 is stopped, no estate was accessed/OS input sent.
The game window is released to the other chat after coordination. For future tests,
make a FRESH installed baseline. Do not run walkthrough-fixes-20261015/manage.py restore:
it would restore old DLLs before failing against newer scenery. Preserve historical
rollback files, protected estates1/3 and independent Shieldbreaker/room WIP.

Round251 repairs the walkthrough audit: actual16-slot starting pack reservation and legacy overflow
recovery; shared seated native camp formation/picking; class/mode/inactive-payload quirk filtering;
4-food cap; persisted travel DoTs/treatment; native shared combat supplies; consistent unfinished-
fight pack/status rewind; exploration-wipe results and hall curio spacing. Scoped DD2 campaign panel
skin and cancellable worker terrain/material grading are built. Frozen shared Release+1,216 Core+
207 UI pass,14,400 map stress cases have0 adjacent ordinary duplicate curios/missing objectives.
Native camp body clicks, food cap, ordinary bandage/antivenom cures/pack charge and travel treatment
pass. Dedicated final-build stale-slot, armour hover, successful activation/results/return/panels
and async Hamlet profile remain pending. Old baseline17,899ms frame gap is measured, not a new
performance result. No estate accessed. See latest MODLOG/PARITY and private walkthrough-fixes-
20261015/combat-supplies-20261015 evidence. Owned23124 closed and original production DLL/config,
190 scenery/39 native profile files restored before the art/gait chat's QA window. Keep DD2 stopped
until the round252 handoff above. Preserve its gait/corridor art and Shieldbreaker WIP. New room-floor
renderer/preview work is separate; do not overwrite a newer approved corridor pack with old backups.

Round249 installs the approved Tangle treatment across all four regions,24 corridors total.
Sprawl has native rubble/near masonry, Foetor has earthen wear/crop banks/low walls,
and Shroud has varied boards/wreckage/posts/fish remains with the sea view retained.
Native paint patches vary by corridor. Tangle's approved v07 images are byte-identical.
Camera, gait, rooms, depth travel and runtime image budgets are unchanged. Eight Python
cases,24 clear footlines and all24 unsaved native loader/depth previews pass. Every native
variant capture was inspected with DD1 reference bodies. This does not repeat the separate
native movement/interaction/battle fixtures.49 files installed;145 scenery/plugin files,
including the current four DLL/PDB artifacts, hash-preserved. Owned preview14208 closed;
DD2 is stopped, no estate selected/persisted and no OS input sent.
Round249 pack, source hashes, all end/centre crops, native captures/log and exact rollback:
local-art/scenery-regions-v08. Round252's v09 supersedes it as the active complete pack. Older installers
can restore older regions. Preserve independent Shieldbreaker WIP and the current shared plugin.

Round248 verifies Vilhelm's original DS3 locomotion and visible Blackflame in DD2.
The native Move behavior uses a002_020000, not the almost stationary a002_004000.
The private 13-clip pack adds its 41-sample, 2 m root curve; signed rendered ground
travel drives the imported pose at fitted model scale. Original meshes/nodes and
the previous 12 clips are unchanged. Native forward/reverse/stop passes in all four
regions over 3,370 frames, with calibration and per-frame imported pose checks.
Five native skills/base/mastered loadouts/buff expiry/transient recruitment and
four-region travel/torch/curio/trap/obstacle/reversal/fight/return also pass.
Actual rendered ignition frames verify visible dark/pale native-atlas flame and
removal of borrowed hard AND soft cast rims through native material overrides.
Shared Release, 1,171 Core and 204 UI tests pass. Installed hashes match all 403
frozen shared sources/four plugin artifacts/43 model files; 39 native profile files
are unchanged. All owned QA games are closed; no estate selected/persisted or OS
input sent. Private evidence/backups: local-art/vilhelm-v01, especially
final-acceptance-20261015.json, final-native-cast and motion-20261015-085111.
Local Stagecoach Invite Sir Vilhelm remains enabled; public default is off.
Read tools/vilhelm/README.md. Full DS3 FXR/cloth/audio/final balance, native death/
corpse and saved recruitment/homecoming acceptance remain open. Native DD2 foot
contact bounds are not numerical acceptance of imported feet. Preserve independent
Shieldbreaker WIP. Round249 subsequently installs the Tangle art and the other regions;
its art-only installation preserves this shared plugin. Recheck processes before deploy.

Round247 prepares a denser Tangle pack for the owner's repeated-floor screenshot: six variants with
irregular native root paint, nearer individual trunks and small undergrowth. Twelve images change;
84 other images are byte-identical. Eight Python cases, six clear-footline checks and all six variants'
start/centre/end crops pass. Camera, gait, rooms, other regions and runtime texture budgets are unchanged.
Original private Tangle pack/comparisons/provenance: local-art/scenery-woodland-v07.
Round249 installs its approved images unchanged inside local-art/scenery-regions-v08 and verifies
all six Tangle variants in the unsaved native preview. The active v09 pack retains those images.
No DLL changes or estate access were needed for this art pass.
Preserve independent Shieldbreaker/Vilhelm changes and their installed plugin; stage only owned notes.

The October14 launch pause expired at19:38:14 UTC /21:38:14 Europe/Paris.
Use owned unsaved fixtures for native checks; do not open an ordinary/protected estate automatically.
Round245 improves18 Tangle/Foetor/Shroud corridors with closer rear scenery, irregular native low verges,
restrained ground value variation and restored distant Tangle earth banks. Sprawl is byte-identical.
Private pack/comparisons/rollback: local-art/scenery-verges-v06. Art-only installation changed49 files and
preserved143 scenery/plugin files. Eight Python checks and all18 clear-footline measurements pass.
The unsaved native preview rendered all24 corridor choices and depth sets; regional captures inspected.
Round246 separates the doorway transition from the motion fixture's steady-route measurement. Its real
native run then exposed an unreachable Plague Doctor contact: requested2.408 units/reach2.231/error8.398px.
Both foot targets now constrain pelvis height before either leg solves. A red/green reach test and204 UI
cases pass; shared Release and unchanged1,170 Core pass. Final native23528 passes four regions' continuous
forward/reverse/stop, planted targets within6px and no pan jumps over4,077 observed frames. Real-actor
regional captures inspected. All owned games are closed, no estate accessed/persisted or OS input sent.
Private source/install hashes, plugin/art rollback, native logs/video: local-art/scenery-verges-v06.
Both-entrance native visits, discrete button gait, torch/props/battle-return on these depths, cadence
comfort for other hall lengths/heroes, imported Vilhelm stride and GPU frame-timing precision remain open.

Round244 corridor work uses native-painted DD2 depths, local ground contact, quieter floor paint,
and curated/grounded Tangle walls. Code, offline renders and before/after/motion evidence are under
local-art/scenery-depth-v05. Read tools/corridor_art.md and MODLOG/PARITY for installation and checks.
Its verified pack/shared plugin are installed with a rollback zip; 93 other private scenery files
were preserved. The owner's sliding report reproduced five offline failures. Gait now follows the
rendered pan in virtual pixels, including fitted rig scale, stops, reverse, button steps, tile carry
and frame hitches. Forward view works from both entrances without reflected artwork. The native
fixture checks planted-foot target error; actual GPU/brightened-frame timing remains to inspect.
Native four-region walking/reversal/torch/props/same-scene battle return and actual upload timing
are pending after the launch pause. Never select or persist a protected estate for these checks.
Vilhelm's latest five native skills, base/mastered loadouts and transient coach recruitment passed before
this restriction. Original diffuse-map and particle-pass corrections are now offline work and need native
visual acceptance later. Read tools/vilhelm/README.md and the latest MODLOG/PARITY before resuming.

Round242 (October14) is owner-approved for commit. Preserve the original darker native cliff paint/UV
scale with the improved Mountain, foothill mist, worn world-space paving and four fitted building finishes.
Review holds are resolved. The current native capture and approved private package are under local-art/
ui-overhaul/hamlet-surface-v15; see tools/hamlet_3d.md and tools/hamlet_models/README.md. Review previews
restored the exact prior installation. Install that package with current shared sources at the next
stopped-game deployment; preserve the other agent's native test and source work.

The October13 timed launch pause has expired. Round241 used owned unsaved previews and closed them;
do not relaunch ordinary play automatically. Preserve protected estates and independent agent work.

Round241 (October14) adds the approved Hamlet visual pass: broken cliff ledges, nine grounded outcrops,
17 native service-yard props, restrained roof/wall material bands preserving warm windows, stronger contact
and small amber entrance paint, quieter roads,50 smaller grass clumps and two distant mist layers/foothills.
Original ten GLBs, service sites/routes and camera retained. Frozen Release+1,145 Core+190 UI and53 Hamlet
cases pass. Unsaved native services/controls/full release/reload/cache identity/park/resume/resize/keyboard/
still-camera/smoke pass; final overview inspected. Zero repeated URP allocations over5.040sec on final full run.
Cold screenshot caught round239's black IMGUI page covering the Canvas flame. Its opaque background now
shares the torch Canvas, while IMGUI labels/retry stay above it. Native screenshot regression goes0->5,508
bright torch pixels with opaque margins; fixed screen inspected. Both preview aliases supported by probe.
Private evidence, frozen build/source/install hashes, backups and packed render: local-art/ui-overhaul/
hamlet-set-dressing-v13. No estate accessed/OS input sent; owned previews closed. Preserve Shieldbreaker and
scenery WIP/notes outside this commit. Remaining: saved Homecoming/transactions/embark, full default-map/
provisioner/estate-picker torch fixtures, custom facade/NPC/upgrade/cloth art and full performance/comfort.

Round239 fixes the reported 2D flash/reload on Back to Hamlet. EmbarkUi retains the existing town through
quest selection/hero sheets/provisioning; its camera/particles park, and returning reuses the same texture
and model resources. Actual departure still clears after three unused frames. Homecoming prewarms behind
results. Cold/retry entry blocks on the opaque torch gate until the real town has rendered; painted/hybrid/
DD1 town drawing removed. Build completion no longer depends on camera.enabled. Hidden resize invalidates
presentation until a fresh frame. Release + 1,141 Core + 188 UI pass, including three red/green lifecycle tests.
Updated Hamlet native fixture asserts cache identity, camera/particle parking, resume and cold torch instead
of selector cleanup. NO native run this round; no game launch or estate access. Private frozen build/source/
install hashes and backup: local-art/ui-overhaul/hamlet-return-cache-v12. Full native torch composition,
services/park/resume/resize/retry, real results return and round238 default map/estate torch remain pending.
Do not automatically launch after the pause. Preserve independent Shieldbreaker WIP.

Round238 promotes Hamlet/embark3D to standard views, removes mode switches/config entries/preview overrides,
and adds a slope-painted eastern cliff beyond the workshop pads. Camera motion/reset/retry and automatic
loading/recovery remain. Returning-estate torch gate waits for the actual native Hamlet; new estates/expedition
resumes keep their own route. Release+1,138 Core+188 UI and19 cliff/layout cases pass; installed/source hashes
match. Native startup removes only the two legacy view keys, retaining other values. Default Hamlet opened ten
services before the owner paused launches; no full PASS or final native cliff capture. Map/torch checks not run.
Final artifacts deployed with DD2 stopped. Read tools/hamlet_3d.md, tools/expedition_map3d.md and private
local-art/ui-overhaul/hamlet-embark-default-v11/acceptance.json. Its guarded launch helper supports hamlet,
expedition and torch modes. After the pause, finish full native lifecycle/resize/keyboard/motion, default map/
effects/provisioning, read-only torch prewarm/cancel/reopen and buffer/capture checks. No estate accessed or OS
input sent. Preserve concurrent Shieldbreaker sources/notes; they remain outside this commit. Full custom art,
controller, saved transactions/real embark and long-session/frame-time acceptance remain broader work.

Round237 enlarges the Mountain to width500/pivot(-12,-78,112), about2.9x wider/1.75x taller, with its base
buried beyond the ridge.15 native Tangle clusters and darker outer earth enclose the safe clearing; approach,
service sites, camera and Painted town rollback remain. Native kit assets stay private. Release+1,137 Core+
188 UI and full unsaved native services/controls/rollback/reload/Embark/return/resize/keyboard/still-camera pass.
The first Mountain-only run failed keyboard while live input could clear synthetic focus; active QA now isolates
live pointer/key events, with ordinary input restored after checks. Native overview inspected;0 repeated URP
allocations/5.036sec, installed/source hashes match, config unchanged. Owned final QA PID25580 closed and DD2
stopped; no estate accessed or OS input sent. Read tools/hamlet_3d.md and private local-art/ui-overhaul/
hamlet-mountain-v10. Preserve independent Shieldbreaker code/notes and check live processes before deploy.
Full custom art/controller/saved transactions/long-session acceptance remain separate.

Round236 improves Hamlet material/terrain fidelity without replacing the ten v02 GLBs or approved camera.
Building paint retains atlas aspect/detail up to 2048px, native cutout keywords and transparent backing alpha.
Only Hamlet's owned camera uses the installed featureless renderer; owned terrain uses the native URP Unlit
shader to avoid the main-menu LUT colour cast. Native cameras/renderers remain untouched. Foetor eroded rock,
restrained paving, foundation/bank contact, apron wear and cooler woodland/haze improve the landscape.
Release + 1,135 Core + 188 UI pass. Final unsaved native ten-service, controls, rollback/full release, reload,
Embark/cleanup/return, resize, keyboard/still-camera/smoke and shader/alpha checks pass. Native overview inspected;
zero repeated URP reallocations over 5.053sec. All four installed artifacts and 15 owned sources match; config
unchanged. Owned final QA PID25176 closed; DD2 stopped. No estate accessed or OS input sent. Read tools/hamlet_3d.md
and local-art/ui-overhaul/hamlet-fidelity-v09. Painted town rollback and default-off flag retained. Bespoke cliff/
facade art, NPC/exterior variants, controller/other sizes, saved transactions and full performance remain open.
Preserve concurrent Shieldbreaker sources/notes. The shared frozen build includes them and committed round235
hero work; neither is part of this Hamlet commit. Check live processes before deployment. Round235's final
Abomination portrait visual acceptance is still separate; its earlier QA PID references below are historical.

Round235 verifies native Abomination human/beast/human models, five-skill form HUD and ordinary homecoming/
stage release. Captures exposed Color portrait falling back to human. Art now caches mode-specific portraits
and prefers a distinct native CombatBar portrait; built/included in the shared Hamlet snapshot, but final beast
portrait visual/stronger native assertion remains pending while separate Hamlet QA owns the install. Last observed
QA PID23348 belongs to that other task; leave it alone and recheck processes before any deployment. Frozen
Release + 1,134 Core + 188 UI pass. Do not count the interrupted second capture run as complete acceptance.
Native missing-callback/GameSpeed quit errors reproduce with process-local DOORSTOP_DISABLE=1 and DD3 absent;
no broad shutdown patch was applied. The October 12 launch restriction has expired. Read tools/hero_paths.md and
local-art/hero-paths-v02. All independent Hamlet/Shieldbreaker changes remain unstaged by this hero round.

Round234 adds all 42 native DD2 specialisations alongside Resolve/Guild progression, plus the missing owned
Abomination and Duelist recruits. All 15 installed native DD2 classes are in the coach pool when owned; Bounty
Hunter remains permanent with Professional. Existing offers remain until the normal weekly refresh. Guild ->
hero -> Choose Path, Resolve 2, 1,000 gold before discount. Real native replacements/effects preserve canonical
learned/mastered/equipped progress; Abomination has independent human/beast kits and HUD, automatic Transform/
Revert. Monarch Oath survives between-battle reconstruction/checkpoints but resets after homecoming.
Release + 1,133 Core + 188 UI and final unsaved real Guild confirmation/114 native Path/mastery actor cases pass.
Native Abomination/Duelist/Crusader/Bounty Hunter expedition party inspected; DLL/PDB/config/native profile checks
recorded privately, owned QA closed, no estate accessed. Final actor-only rerun avoids OS input while the owner
is active. Native uninstall/quit exceptions follow PASS; the process closes before the final form HUD capture.
Shutdown/final HUD visual, cold rare conditional tooltip details, full ordinary combat/balance, controller and
long-session acceptance remain open. Owner requests no launches before 2026-10-12 19:18 UTC / 21:18 Europe/Paris.
Read tools/hero_paths.md and
local-art/hero-paths-v01. Independent Shieldbreaker WIP is deliberately outside this commit; preserve it.

Round233 rebuilds all24 native corridors with ground beneath distant scenery and softened card/horizon joins;
32 typed room PNGs remain unchanged. Shared native fire/smoke/spark/mist/cloud atlases animate travel and the
same in-place battle backdrop, with frozen crop and continuous effect time. Native mesh projections anchor16
fires in six Sprawl rooms. Fog/cloud conversion uses white RGB/native mask alpha to avoid double attenuation.
Release+1112 Core+188 UI pass. Unsaved native Driver checks pass torch/curio/trap/obstacle/reversal, actual DD2
actors, room battles and same-scene return in all four regions; victories use debug damage/kills, not skill kills.
The first battle pins the Pit Fighter zero-HP regression; the fixture finishes survivors through native debug kill.
All56 final panorama views pass and their contact sheets were inspected. Evidence:local-art/scenery-atmosphere-v03;
read tools/corridor_art.md and tools/native_corridor_audit.md. The round227 VFX pack is now installed and tested
in the crawl; expedition-map input/camera/lifecycle acceptance remains separate. Native HDR/bloom, water motion,
foreground depth, controller/pointer gameplay, saved reload and long-session/frame-time checks remain open.
Final QA PID98200 closed. Normal DD2 launch95604 appeared afterward and is left running untouched. Four deployed
DLL/PDB hashes, config and39 original native profile files match. No final restore/deploy over the running game.
Preserve independent Shieldbreaker code/notes and the Hamlet changes. Check current processes before deployment.

Round232 implements the owner's approved3D Hamlet overlook.22-degree pitch/36-degree verticalFOV retains
ten DD1 service sites; Mountain offset, quieter stone, continuous native-painted valley/outward road and14
grounded native Valley groups improve framing. Backed names, Tab/arrows/Enter service navigation and Camera
motion On/Off are installed. Motion off keeps a still overview and stops chimney smoke; explicit pan/zoom/reset
remain. Painted town is immediate rollback, Look.Hamlet3D defaultfalse and existing local preferences preserved.
Release+1097 Core+188 UI pass; final42 Hamlet cases pass after the ridge adjustment. Native unsaved1600x900 QA
passes ten services/Escape, view controls, rollback/full resource release, reload/re-entry, Embark/cleanup/return,
1440x900 resize/restore and keyboard/still-camera/smoke toggles. Native overview/service panel inspected.0 repeated
URP allocations/5.055sec; four installed DLL/PDB hashes match. Config only gains default HamletCameraMotion=true.
Private evidence/packed preview:local-art/ui-overhaul/hamlet-overlook-v08; read tools/hamlet_3d.md. The frozen build
preserves tracked concurrent hero code already in the shared install; that code is outside the Hamlet commit.
Owned QA PID95980 is closed and DD2 stopped; no estate selected/read/saved or OS input sent. Finer art/lighting,
NPC/upgrade variants, controller/other window/text sizes, saved transactions and long-session/frame-time checks
remain. Preserve concurrent corridor/atmosphere and Shieldbreaker sources/notes; check live processes before deploy.

Round230 is research/offline design only for the clickable3D Hamlet. Read tools/hamlet_hub_research.md and
private local-art/ui-overhaul/hamlet-camera-study-v01/index.html. Six camera/background studies retain all service
positions; E22-degree pitch/36-degree verticalFOV is the modest overview candidate. F's native mountain offset,
quieter stone and plain ridge blockout test composition, not finished DD2 art. All60 door-proxy checks, six PNGs,
source hash and review script choices/toggles pass. Color/grayscale sheet inspected; browser layout unobserved.
No code/config/save change, build/deploy/game launch. Next art pass needs actual HUD/panels, connected valley and
painted woodland, facade hierarchy and native full-building/picking/resize/motion acceptance. Do not install the
placeholder ridge blockout as production scenery. Preserve concurrent corridor/room and Shieldbreaker work.

Round229 is a completed offline curio design pass. Review tools/curios/README.md and the private
local-art/ui-overhaul/curio-design-v01/index.html. There are104 original proposals,39 native source-reference
groups and12 preliminary prop assemblies; none is installed curio art. Exact inventory coverage, image files,
Python compile and JavaScript filter checks pass; both render sheets were inspected. Browser automation timed
out, so browser layout remains unobserved. No runtime code/deploy/game launch/save access in this pass. Preserve
Faded Memory's explicit DD1 appearance. Start production with containers, books/bones and camps, then bespoke
silhouettes; retain ID/supply/outcome/save contracts and a reversible presentation fallback. All extracted
assets, fonts and previews stay private outside Git. Independent Shieldbreaker work and round227 expedition
VFX install/native acceptance remain separate.

Round228 quick input fixes are installed and verified with native synthetic fixtures. Hamlet buttons now have
brass text hover/controller feedback and a full-rect hit surface; estate rows accept left double-click through
the existing torch gate. Expedition formation swaps also work when a selected hero is dragged from the roster.
All1080 Core+187 UI tests and Release pass. -dd3-menu-input-check passed hover/reset/focus and single/right/
invalid/double-click cases; -dd3-roster-check passed real IMGUI swaps, replacement, fast release, cancellation,
click removal, empty-rank addition and return to roster. Both fixtures select no estate path and never persist.
Ordinary PID85280 had exited before deployment; owned QA PIDs90412/89568/88908/83932 are closed and DD2 is
stopped. Config hashes are unchanged; no estate access or restore. Private evidence:
local-art/ui-overhaul/menu-roster-input-v01. Do not leave debug preview/check flags on a normal game launch.
The round227 map VFX pack/full native acceptance still belongs to that separate task; this input pass did not
install the VFX pack. Preserve the independent uncommitted Shieldbreaker work and notes.

Round227 expedition work is built and tested offline; read tools/expedition_map3d.md. One persistent valley
image now has a continuous retargetable camera, fixed quest controls and optional native fire/smoke/mist/cloud
atlases. The private pack is local-art/expedition-vfx-v01; copy only its manifest and five top-level PNGs to the
active PrivateExpeditionArt/vfx after backup and DD2 shutdown. All1071 Core+187 UI and Release Deploy=false
pass. -dd3-expedition-check is built but unrun, using only the existing unsaved fixture. The Hamlet agent's
later shared deploy includes this map code; its own native check passed. Normal DD2 PID85280 is now in battle
and was left untouched. The VFX folder is still absent. Plugin/art/config backups are ready (MODLOG round227).
No estate access or restore occurred. Installation/native expedition acceptance needs a safe restart window.
Run native input/lifecycle and visual acceptance before marking verified; retain the owner's config choice,
painted rollback, independent round226 Hamlet grass and Shieldbreaker changes. Restore normal launch after QA.

The owner's timed launch pause expired on2026-10-11 at17:47:37 UTC /19:47:37 Paris. Standing native test
authorization applies. Round223 uses only the unsaved Hamlet fixture; retain estate protection and verify
DD2 is stopped before deploying. Close only the exact owned QA PID; never select a campaign in this fixture.

Round226 adds grass around the town: native short turf with route/building-apron clearance, a2048px owned
world paint and170 low tufts in one mesh. A reviewed4096px Foetor gate atlas gives sharper grass silhouettes
than the512px biome grass grids; bind the original native material/texture, never package extracted art.
Runtime/offline use the same Core placement/crops. Release+1068 Core+182 UI pass; private complete preview
and packed scene:local-art/ui-overhaul/hamlet-grass-v07. The owner approved closing ordinary PID77236.
Installed with matching hashes, then owned unsaved QA PID86776 passed alpha/crops, all ten services/Escape,
controls, rollback/resource release, re-entry, Embark/cleanup/return and resize/restore. Final141 renderers,
four plumes and0 repeated URP allocations over5.029 seconds. Owned QA closed, no estate accessed. A later
ordinary DD2 PID85280 is running; leave it untouched and check live processes before any deployment.
The independent map build replaced DLLs after grass acceptance; latest installed/build hashes match and
accepted Hamlet sources are unchanged. post-map-build-hashes.json records that later deployment; original
native evidence retains its accepted-build hashes. Keep independent Shieldbreaker edits/notes outside this pass.

Round225 continues the Hamlet pass. Building albedo no longer adds the author's preview emission into roof/wall
tints; real glass/forge light remains. A continuous valley ring and ten native wooded background placements
replace the isolated plateau edge. Higher-contrast rough-road paving, tileable terrace stone and coursed retaining
stone replace the faded atlas choices. Owned world-space earth/gravel paint adds broad stains. Gentle roads
remain ramps; real stairs have separate treads/landings, correctly scaled face UVs and no intersecting cobble strip.
Road branches share UVs, and walls no longer flip projection at individual triangle normals.
Read tools/hamlet_3d.md before changing renderer ownership, paint or targets. Private current native/offline evidence:
local-art/ui-overhaul/hamlet-landscape-v06. All1044 Core+182 UI pass; Release has three unrelated warnings.
Round223's native HDR format/window-size fix remains: untagged Main Menu Camera means Camera.main alone misses
the native view, and mismatched targets caused roughly480 repeated URP allocations/sec before the fix.
Keep Hamlet3D defaultfalse/localtrue, immediate Painted town rollback and other agents' Expedition Map3D/Shieldbreaker
changes. Round224 is the independent Shieldbreaker pass. NPC/exterior variants, finer sculpture/trim, saved
transactions and full frame-time/long-session memory acceptance remain separate.

Round220 (2026-10-11) supersedes the round219 terrain: compact DD1 building placement, a high left Survivalist
cliff, upper Abbey/graveyard and small low square. Core HamletTerrain/HamletGroundwork bake the same soil,
rock, paths, stairs and masonry for Unity and offline Blender preview; see tools/hamlet_3d.md before changing
the stage. Private preview/packed scene: local-art/ui-overhaul/hamlet-landscape-v03. All1030 Core+182 UI and
Release pass; five final geometry/layout checks pass. Deployed with DD2 stopped and local Hamlet3D=true
retained. No game was launched or estate read/saved in this round, including after the timed pause elapsed.
Round223 supersedes the native layout/lighting/picking/buffer checks for this terrain; saved acceptance remains separate.
Keep the painted rollback and independent Expedition Map3D/Shieldbreaker dirty files. Pre-change plugin
backup is universal-modder hamlet-landscape-v03-plugin. Source feature default remains false.

Current owner direction (2026-10-04): DD2 regions are the primary campaign areas; DD1 regions stay optional through
region toggles. Keep DD1 systems and native DD2 combat. Choose art/transitions for coherence and responsiveness;
preserve campaign progress. CLAUDE.md is authoritative for this direction and the latest launch permission.
Active install since round199: C:\Users\Piral\darkestwithdlc\game for DD2 and runtime DD1 data.
The machine-local build override and playtest helpers target it. Preserve the previous install and both
reverse-engineering workspaces; their references remain valid. The owner authorized launching again after round205.
Latest expedition UI round213 (2026-10-11): preserve DD1's inset scroll, regional progression plates and medallions,
right roster, bottom party and original shopkeeper/shelf/pack placement. Native DD2 fonts/icons/banners/frames
and ivory/brass/red styling are deployed; region names have thin dark outlines/shadows. Approved map hubs,
inline next arrows and quests beneath each region are unchanged. Native unsaved preview verifies purchases,
pack movement/return, cancel/reopen, party removal/roster drag and correct hero inspection. All979 Core+182 UI
tests and Release pass. Real campaign embark, busy pagination, restrictions and remaining area switches need
native acceptance. See Round213 for evidence and tools/expedition_selector_design.md for owner art direction.
-dd3-expedition-preview is temporary QA only: no estate path, guarded Persist and blocked embark. Normal DD2
was relaunched without QA flags (PID59072). Do not automatically open the ordinary estate picker.
The owner authorized a reversible 3D Hamlet after the painted hillside v05 landed in round214.
Round215 adds `Look.Hamlet3D` (default off) and town buttons for immediate 3D/painted switching. Read
tools/hamlet_3d.md before changing the stage: it copies only installed visual components, owns all temporary
resources, and retains the existing service dispatch. DD1 forge, guild and abbey details are atlas-mapped in
world space. Native unsaved QA covers ten services, pan/zoom/reset, rollback/reload, Embark, cleanup and return.
No campaign was selected or saved; do not open the ordinary picker automatically. The painted town remains
the default. Static composition, additional texture fitting, NPC idles, upgrade/event exteriors and campaign
transaction acceptance remain. The other agent's road/arena extraction pipeline is independent; do not alter it.
Normal DD2 was restored without QA flags (PID37708), reached MAIN_MENU and attached the native Hamlet entry;
`Look.Hamlet3D=false` remains the default. Dirty Shieldbreaker and independent corridor changes remain outside
the Hamlet commit. The corridor agent subsequently started its own native QA (PID60456, corridor preview/check
flags); do not stop that session or redeploy over its test. Trinket HUD remains later scope.
Round216 supersedes that process status: native corridors are installed in the active `PrivateScenery`,
six each for Sprawl/Foetor/Tangle/Shroud, replacing the eight generated hallways. Existing rooms/arenas
are unchanged. Read tools/corridor_art.md and tools/native_corridor_audit.md before replacing the pack.
Native unsaved QA rendered all 24 choices through the real loader; corrected Foetor/Tangle framing is
shown with DD1 reference bodies, not live DD2 actors. Real quest/curio/battle acceptance remains pending.
The two corridor-check processes ended; v02 logged the previously observed native IMainInstaller shutdown
exception after PASS. No estate was selected. Use the latest MODLOG Status for the restored normal process.
The extraction pipeline is untouched, all game-derived assets remain private, and prior generated scenery
has a complete rollback backup. No new generated art is needed before fixing native layout/materials/depth.
Round218 refines all ten offline Hamlet building models with native DD2 painted geometry, original UVs,
cloth/timber panels and service details. Read tools/hamlet_models/README.md before rebuilding/integrating.
Private gallery: local-art/ui-overhaul/hamlet-buildings-v02; v01 is retained for before/after comparison.
Ten GLBs/.blend documents and fifty renders pass topology/bounds/textures, 99 base/emission factor checks
and native alpha thresholds (101,646 triangles, zero bounds change). Explicit Principled emission and
KHR_materials_emissive_strength preserve native preview paint brightness. At round218 the model set was not installed:
coarse Ancestor sculpt, repeating surfaces/trim, upgrades/locked variants and native materials/lighting
remain. GltfModel.Load requires external JSON glTF/buffers/images and lacks painted color factors; adapt
that seam before binding models into HamletStage. Keep Look.Hamlet3D and the painted fallback. This round
did not launch/deploy/access saves; independent Expedition Map3D and Shieldbreaker work remains separate.
Round219 integrates v02 into HamletStage through a private `PrivateScenery/HamletModels` package, preserving
painted factors, node transforms, original UVs and cutouts. Core HamletLayout defines level foundations on
three rising terraces; a curved road/approaches, retaining stone and a higher camera replace broad flat paving.
Read tools/hamlet_3d.md and tools/hamlet_models/README.md. First native unsaved run fully passed interaction,
controls, rollback/reload, Embark, cleanup and return. Second brightness/front-wagon framing pass passed all
ten services, controls, rollback/reload and Embark cleanup before the owner's pause; final return/overview
capture remain. All1028 Core+182 UI and Release pass. Private evidence: local-art/ui-overhaul/hamlet-ingame-v02.
DD2 is stopped. Source flag stays off by default; owner's existing local Hamlet3D=true is retained. No estates
were selected/read/saved. Existing Map3D/Shieldbreaker dirty files stay outside this round. Ancestor/trim,
upgrades/event exteriors, final visual acceptance and repeated native URP RTHandle reallocation need follow-up.
Latest owner UI task, round212 (2026-10-11): native Hamlet main-menu entry, DD2-style estate selection, named
creation beyond3 slots, delete confirmation and an animated native torch during actual asset preparation are
built and deployed. All979 Core+175 UI tests pass. Native asset gate and synthetic summaries were checked without
opening estate files. The owner mistook the intentionally held read-only preview for infinite loading; the game
was relaunched normally without any QA flags. Debug preview now explicitly says "Asset check complete".
Do not leave -dd3-menu-check or -dd3-menu-preview active for the owner to play: both prohibit gameplay handoff.
The owner's normal session subsequently passed the gate in2.88s and reached the Hamlet, quest map and combat.
Actual create/delete controls, long lists and saved-expedition resume remain live-acceptance items; see Round212 and
the latest Status in MODLOG. Quest-selection cohesion is updated in round213 above; trinket HUD follows.
Existing Shieldbreaker work was left untouched and outside the UI commit.
Shieldbreaker task, round206: remodeled from Hellion's actual native body surfaces. Read
tools/shieldbreaker/README.md before changing its private model pipeline or runtime binding.
The native-body remodel is installed, with corrected triangle winding, native outline materials and
vertex channels. Offline model/pose/walk checks pass; the game is reopened for the owner's review.
Its appearance and combat timing remain unverified in DD2. Do not open the normal estate picker for
an automated check: it reads protected slots. Use an isolated estate-2 entry for future agent tests.
Estate 2 includes Shieldbreaker Hachet for the owner's test; the previous pack and corridor rig bound
successfully in native logs. Keep the roster addition, and do not automatically restore its pre-test backup.
Owner focus (2026-10-08): reverse engineer and match the main DD1 quest flow first: Hamlet, selection,
room/hallway travel and curios, battles and proper transitions. Fix reported defects before return-XP tuning.
Use tools/quest_parity_map.md and the latest MODLOG Status; later progression/trinket ideas are in PARITY.md.
For the owner's memory-curio, Mountain, camping-item, stun or DD2 supply/curio proposals, read
tools/overhaul_roadmap.md. Item research starts at tools/dd2_item_mapping.md and its private catalogue;
retain native facts separately from proposed interactions. These tracks are not enabled gameplay.
Faded Memory and Haunting Memories now have owner-defined rules in tools/faded_memory_design.md.
Read it for their placement, sprite-only transformation, two victory rewards and future switch retirement.

## The handoff of 28 December 2026, 03:10

*Handoff, 28 December 2026*

Start here, then read `CLAUDE.md`. The journal is `MODLOG.md` (1.2 MB: read its last ten entries, search the rest), the checklist
is `PARITY.md`, the project's words are in `GLOSSARY.md`. Older handoffs are in `tools/handoff_history.md`.

### Now (28 December, 03:10; a wake-up message starts here)
The owner, 27 December evening: "this is still too low quality" (the Sprawl's gate), "you can also iterate so each little detail is high
quality, in every regions", "can you auto continue, when limits hits then resets? also show me the whole list of the rest of what need to be
implem". So carry on without asking, commit and push often, and show them pictures drawn at the game's real quality (`DRAFT=1 LEAN=0`).
1. **Installed 28 December, 03:05:** build `8690e4a` and all the new art (packs `dd2_city`, `dd2_farm`, `dd2_forest`, `dd2_coast`, `camp`, `gates`,
   `props`). Nobody has played it yet. Back: `rollback-307d155` in the scenery folder and `*.307d155-rollback` beside the plugin, always both.
2. New in it: sharp places, camps, gates and objects; heroes who speak (road, fire, fights, Hamlet, stagecoach); close-ups; what a curio gives.
3. Then the list below from "Sharper loading page" downwards.

### Where things stand
- Darkest Dungeon 1's game loop runs inside Darkest Dungeon II. The owner plays it and sends what they find.
- **Source**: `main`, which holds Codex's branch `codex/expedition-continuation` too. Leave the old `mod` checkout on the PC and its local
  changes intact.
- **Installed on the owner's PC:** build `8690e4a` with the new art, see "Now". The last one the owner played is `307d155` (27 December, from 18:25).
- Last checks, in the cloud: Core 1,868 of 1,868, Ui 269 of 270 (one needs Windows), 113 hooks fit and the same 14 cannot be checked under Mono.
- `[?]` in PARITY means built and checked on drawn pictures, not yet confirmed by the owner. Most of December is `[?]`.

### The owner's words that rule now
Newest wins.
- 26 Dec, 08:37: "don't launch the game from now on". The owner launches it. Claude tests with the suites, the stand-in and the
  bench, and reads the owner's log afterwards.
- 26 Dec, 00:10: the goal is "an immersive end to end loop, from textures, models, characters animation, transitions, game sense". "for all
  textures fixing, add, 3D models etc you can make your own decisions". Questions only for directions that need a choice, all at once.
- 26 Dec, 22:00: a long list after playing. It stands word by word with its state in PARITY, "The owner's list of 26 December 2026". Decided
  there: no blur in fights, no death's door for monsters, stuns that need no combo, the expedition page, gold, loot and difficulty of DD1.
- 27 Dec, 08:08 to 08:35: the quest map always clear; blurry walls "rebuilt like the ground"; no mask on the results page without a
  change; upgrades in DD1's order; trinkets bottom right; lettering "more darkest dungeon and readable" (replaces October's DD2 fonts).
- 27 Dec, 08:54: "you can use the case study to improve our game" (https://claude.ai/artifact/Cc8Vq2967HEKqWvuxuGrH8). Its nine gaps are
  the work list: PARITY, "What Darkest Dungeon 1 has and this mod lacks".
- 27 Dec, 09:25 and 09:29: new rooms and corridors are built from DD2's scenery like the present ones. Monsters: "DD1 skills on DD2 bodies
  first". A model made from DD1's drawing only for doubtful ones (gargoyle, Fungal Scratcher, Drowned Thrall, sea snail), and only after
  the owner has liked a test picture.
- 27 Dec, 10:11, on Sir Vilhelm: "for later on, we need to make him more darkest dungeon 2 style if possible, maybe remaking his entire
  model if necessary". Show a picture before changing him in the game.
- Saves: estates 1 and 3 are the owner's, and so are slots 9 and 10 (their own test estates). Estate 2 is for tests.

### After the owner's next test
Read `BepInEx\LogOutput.log` and `scenery-check\speed.txt` with its pictures (beside the estates). Look for:
1. `[letters] headings and texts in DD1's letters`. This is the first time the real engine opens `letters.bundle`. A `[letters]` warning
   means DD2's fonts stayed; a file `letters.trying` beside the estates means the engine died while opening it, and the mod leaves it alone
   from then on.
2. No `stuck death` lines. In build `0f3fe7b` a DD1 monster killed by blight stood dead for 8 seconds; `Dd2/BorrowedBodies.cs` repairs it.
3. The end of a mission shows the real place left and right of the page (`ExpeditionViewStage.Farewell`), and on "Quest Complete" the
   skills underneath no longer react.
4. `[speed] The longest frames`. Before this build: road 8.5 to 9 ms a frame, fights 10.8 to 11.2, single frames of 0.13 to 0.48 s on
   loading pages and up to 0.38 s on the results page.

### What comes next, in this order
1. **What the owner reports.** Always first.
2. **New places** (gap 8). `tools/artkit`: `things.py` takes DD2's models, `fresh.py` bakes them sharp, `gates.py` is the example of a whole
   scene; `again.py` repaints one that exists. The Sluice and more rooms a region.
3. `block_move`: an afflicted friend who will not give way when the player moves a hero in a fight (rule in MODLOG "Heroes who speak").
4. **Sharper loading page.** It shows `preview-<zone>.jpg` (1074 wide) from pack `estate`. Make stills about 2560 wide in the stand-in
   (`raw=name`) and read them first in `ExpeditionMapArt.Region`.
5. **A way back for trinkets lost in a wipe** (gap 5): DD1's Shrieker, `plot_trinket_retention_0/1/2`. Today `Core Homecoming.cs` loses them.
6. **Sir Vilhelm's new look.** He costs 2.5 to 3 ms a frame in fights (65,946 triangles; 15 to 20 thousand would do). Two ways: DD2's
   proportions and bolder paint on his model, or a new model on DD2's Crusader skeleton with his helmet, mantle and Onyx Blade.
7. **Speed:** the long frames on loading pages and the results page.
8. The rest of the nine gaps: money that forces a choice, second bosses, the Mountain's own places.

Small open points: "Laden Lantern", "Minor Anchoring Charm" and "Minor Sacrificial Host" show their name instead of a picture; plot
quests' "trinket of rarity" rewards show "?"; the lit beacon's flame stands still; black shapes in front hide heroes at rest in some halls.

### Traps
- **The original checkout on the PC is old.** `C:\Users\Piral\DarkestDungeon3\mod` stands at `b453e9d`
  with local changes and private art. A build from there would overwrite the installed mod. Use the separate
  `dd3-codex` worktree. Leave the owner's original checkout intact.
- **The PC's C: drive is nearly full** (1.4 GB free on 27 December). Put nothing big there. D: has 9.6 GB.
- The painted packs are not in Git: `D:\CodexArtifacts\DarkestDungeon3\painted-scenery-1` (config `PaintedSceneryFolder`). Neither are
  Sir Vilhelm's model (`game\PrivateHeroModels`) and the letters (`letters.bundle`, made by `tools/artkit/letters.py`).
- Never commit game files, extracted art or decompiled code; the repository is public.
- Never patch `ResourceDatabaseAddressable<,>.GetResource` (it breaks the loading of heroes). `GetClampedStatValue` does not know
  `RESISTANCE`. What IMGUI draws first gets a click first: a page over others must take the events before them.
- The stand-in's settings must say what the owner's game says (`SceneryDetail = 2`).

### How to work
**On the PC:** `dd3-codex` defaults to offline builds through local props. Use `-p:Deploy=false` for checks.
Only deploy with the game closed. `dotnet test
tests/DarkestDungeon3.Core.Tests` and `tests/DarkestDungeon3.Ui.Tests`.

**In the cloud** (Linux, no game):
- Libraries in `/home/user/refs/{managed,bepinex,urp}`, DD1's data in `/home/user/dd1`, DD2's tables in `/home/user/dd2`; tests need
  `DD3_TEST_DD1` and `DD3_TEST_DD2`. Build with `-p:Deploy=false -p:GameManaged=/home/user/refs/managed`.
- Pages, places, camps and fights as pictures: `tools/standin/README.md`. Whole fights by DD2's rules: the same file, "Whole fights".
  Objects, floors, icons, portraits, letters, packs: `tools/artkit/README.md`.
- The project's files hold what a new machine needs and Git may not have, in `handoff/`: `toolbox-2026-12-27.tgz` (helper scripts:
  `build.sh`, `both.sh`, `one.sh`, `runs.sh`, `commit.sh` and the analysis scripts), `standin-private-2026-12-27.tgz` (libraries and
  translated shaders of the stand-in), `art-sources-2026-12-27.tar` (letters, objects, floors, Vilhelm). DD2's bundles and DD1's data come
  from the PC's game folder.

**Installing from the cloud:** the game is closed when `LogOutput.log` can be staged without `open_in_another_app`. Build from the pushed
commit, copy the four plugin files on the PC to `<name>.<old build>-rollback`, send the new ones (and changed `data/*.json`, packs), compare
sha256, keep a copy in the project's files as `build-<commit>/`.

**Every round:** one gap, smallest change that matches DD1; rules in Core with a test, the bridge and pages in the plugin; suites, hooks check
(`tools/standin/patches.sh`) and a drawn picture; PARITY and MODLOG; commit and push; tell the owner in short plain English what changed,
how it was checked and what they need to look at.

## Start
1. In C:\Users\Piral\DarkestDungeon3\mod: inspect `git status`, switch to `main` with a clean tree, and `git pull --ff-only`. Preserve any local work or divergent remote commits before proceeding.
2. Read CLAUDE.md (owner's rules, machine paths, build/test/drive, skills), then the last "## Status" section at the end of MODLOG.md (where things stand, what to check first, anything pending), then PARITY.md (the checklist against real DD1).
3. Owner authorized launching DD1, DD2 and the mod for tests on 2026-10-09. Use estate 2 only; protected estates remain off limits. Deploy only while DD2 is stopped.

## How a round works (one gap per round)
Follow tools/parity_loop.md exactly; when the owner asks for the loop, run `/loop` with that file's text.
- Pick the highest-impact `[ ]` or `[?]` line: broken > missing > wrong numbers > looks different. Skip `[user]` and `[blocked]`.
- Find how DD1 does it (cite the file and field: DD1 install data, the Unity port as reference) and how the mod does it (DD2 decomp for internals). Write the difference into PARITY.md before coding.
- Smallest change that matches DD1. Rules in Core with a test; bridge/UI in the plugin; match the existing code. Split big items into sub-items and do the first.
- `dotnet build src/DarkestDungeon3 -c Release` (add `-p:Deploy=false` while the game runs) and `dotnet test tests/DarkestDungeon3.Core.Tests`: all green.
- Verify in game only if launching is allowed (tools/test_*.sh, debug keys, screenshot, LogOutput.log + Player.log). Otherwise mark `[?]` with exact steps to check.
- Update PARITY.md (status + one line of evidence) and MODLOG.md ("Round N: ..." findings, decomp facts, gotchas). Commit with a message saying what now matches DD1, ending with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`, and push.
- New gaps found on the way go into PARITY.md, not into this round.

## Habits that matter (learned the hard way)
- Write multi-line patches with the Write tool or Python scripts that assert the old text exists; Git Bash heredocs eat backslashes.
- Before driving the game, check idle time (`tools/um win drive --proc explorer idle`); keep sessions short; kill processes only by exact PID.
- Saves: estate 2 is the only test slot. Never read or modify estates 1 or 3. Back up and hash-check estate 2 before native tests, restore it after the test game exits, and verify hashes. Avoid the normal picker, which reads protected slots; use an isolated test entry when needed.
- Never commit game files, extracted assets or decompiled code. Never read C:\Users\Piral\Documents\DD1inDD2.
- Time-box in-game checks: if two tries can't produce the evidence, mark `[?]` with what to look at and move on.
- Talk to the owner in short plain language: what changed, what was verified and how, what needs them.

## Handoff, so the next session (or the previous one) can resume
- At the end of every round and before stopping, refresh the last "## Status <date>" section at the end of MODLOG.md: last round done, what's built but not verified (with how to check), pending save restores or running processes, next candidate items, open `[user]` questions.
- Keep PARITY.md current. Commit and push everything; never leave uncommitted work, never rewrite history or force-push. Only one agent works on the branch at a time.
