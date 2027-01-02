# Handoff, 2 January 2027

Start here, then read `CLAUDE.md`. The journal is `MODLOG.md` (read its last ten entries, search the rest), the checklist is `PARITY.md`, the project's words are in `GLOSSARY.md`, decisions in `docs/adr`. Older handoffs are
in `tools/handoff_history.md`.

## Now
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

## What to look at in the game first
Nothing since 31 December has been seen in the running game. In this order:
1. The main menu: does DD2 stand up, is "The Hamlet" there. In the Hamlet-only build: is it the only campaign, do the other buttons stand well without the three, does the gamepad go to it.
2. The log: `[patch] .. not applied`, `[hitch]`, `[cameras]`, `[assets]`, `[resolve]`, `[art] .. was read on the spot`, exceptions of ours. `scenery-check\speed.txt` beside the estates: frame times against those of 31 December (coast fight 13.5 ms, city fight 11.0, road 8.5, Hamlet 8.4), the memory kept, and
   **"camera pictures made anew": a handful in a fight, not thousands.** That was the cause of the freezes of .15 to .58 s (`Dd2/CameraSets.cs`).
3. Hits: the Cultist Brawler's own bones, heroes under a monster's blow, whoever is missed. Curios as bodies in the halls. Sir Vilhelm, who is one body now.
4. An altar's boss with DD2's design all round him. The Mountain's confession bosses (Ctrl+Alt+1 to 5), and whether the last one lets the player name who faces their failure.
5. Trinkets' rarity borders and pictures. The coach's experienced recruits. The caretaker's log after a week. Newcomers' stress at the first quest's gate.
6. The brigands' attack: Shift+F4, then Ctrl+Shift+F4 on estate 2; its place on the quest map, the burning streets, Vvulf and his keg.

## Where things stand
- Darkest Dungeon 1's game loop runs inside Darkest Dungeon II. The owner plays it and sends what they find.
- `[?]` in PARITY means built and checked on drawn pictures or on the bench, not yet confirmed in the game. Most of December and all of January is `[?]`.
- Done since the last handoff, each with its entry in MODLOG: DD1's trinkets for food, hunger and comfort; trinkets that came home empty; altar fights in DD2's design (the Brigand Pounder is DD2's own model, `"itself"` in `foes.json`); the Drowned Crew in 3D; the Mountain's five bosses measured in whole fights; the town's attack with Brigand Vvulf;
  DD1's stress for heroes sent above their level; the caretaker's log in DD1's sentences.
- **On the PC** the source is the `dd3-codex` worktree. The old `mod` checkout and its local changes stay as they are.
- **In the cloud** the mod runs without Unity in the stand-in (`tools/standin/README.md`): pictures, whole campaigns by a robot, whole fights by DD2's rules, comparisons of two builds.

## The owner's words that rule now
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

## What comes next, in this order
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

## Traps
- **The original checkout on the PC is old.** `C:\Users\Piral\DarkestDungeon3\mod` stands at `b453e9d` with local changes and private art. A build from there would overwrite the installed mod. Leave it, `dd3-codex` and `witch-motion` intact.
- **The PC's C: drive is nearly full**, E: has bad blocks, D: has 5 GB. Put nothing big on any of them.
- **Never install a build that lacks `WitchModel.cs`**, or the Cultist Witch is gone from the game. Never replace the nine button pictures of the installed plugin that differ from the repository's.
- The painted packs are not in Git: `D:\CodexArtifacts\DarkestDungeon3\painted-scenery-1` (config `PaintedSceneryFolder`). Neither are
  Sir Vilhelm's model (`game\PrivateHeroModels`) and the letters (`letters.bundle`, made by `tools/artkit/letters.py`).
- Never commit game files, extracted art or decompiled code; the repository is public.
- Never patch `ResourceDatabaseAddressable<,>.GetResource` (it breaks the loading of heroes). `GetClampedStatValue` does not know
  `RESISTANCE`. What IMGUI draws first gets a click first: a page over others must take the events before them.
- The stand-in's settings must say what the owner's game says (`SceneryDetail = 2`).

## How to work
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
