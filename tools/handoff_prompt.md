# Handoff, 27 December 2026

Start here, then read `CLAUDE.md`. The journal is `MODLOG.md` (1.2 MB: read its last ten entries, search the rest), the checklist
is `PARITY.md`, the project's words are in `GLOSSARY.md`. Older handoffs are in `tools/handoff_history.md`.

## Now (27 December, 22:30; a wake-up message starts here)
The owner, this evening: "this is still too low quality" (the Sprawl's gate), "you can also iterate so each little detail is high quality, in
every regions", "can you auto continue, when limits hits then resets?". So carry on without asking, commit and push often, and show them
pictures drawn at the game's real quality (`DRAFT=1 LEAN=0`).
1. **Sharp places.** MODLOG "Sharp places" has the reasons and the way: `origins.py` traces a baked place back to DD2's models, the picture
   is painted again from DD2's clean paint under the old light without its grain. First every room and corridor of the four regions, weakest
   corridors first; then entrances, camps, and the gates of the Foetor, Tangle and Shroud in `gates.py` (the Sprawl's is done).
2. **Install** the new gate only together with a build from this commit or later (the signpost moved). Only while the game is closed.
3. After that the list below, from "Heroes who speak" (done on the road, at the fire and in fights; the Hamlet's roster and stagecoach are
   left, rules in MODLOG) downwards.

## Where things stand
- Darkest Dungeon 1's game loop runs inside Darkest Dungeon II. The owner plays it and sends what they find.
- **Source**: `main`, which holds Codex's branch `codex/expedition-continuation` too. Leave the old `mod` checkout on the PC and its local
  changes intact.
- **Installed on the owner's PC:** build `307d155`, 27 December 15:56. The owner played it from 18:25 (MODLOG). The build before it (`0f3fe7b`) lies beside
  it as `*.0f3fe7b-rollback`.
- Windows passed 1,828 Core tests, 270 UI tests and 10 art checks. The two loose Sprawl wall textures are installed
  over the packed art. The plugin remains at `307d155`. See MODLOG for the offline checks and rollback paths.
  The previous Linux hooks check reported 107 fitting patches and 14 that cannot be checked under Mono.
- `[?]` in PARITY means built and checked on drawn pictures, not yet confirmed by the owner. Most of December is `[?]`.

## The owner's words that rule now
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

## After the owner's next test
Read `BepInEx\LogOutput.log` and `scenery-check\speed.txt` with its pictures (beside the estates). Look for:
1. `[letters] headings and texts in DD1's letters`. This is the first time the real engine opens `letters.bundle`. A `[letters]` warning
   means DD2's fonts stayed; a file `letters.trying` beside the estates means the engine died while opening it, and the mod leaves it alone
   from then on.
2. No `stuck death` lines. In build `0f3fe7b` a DD1 monster killed by blight stood dead for 8 seconds; `Dd2/BorrowedBodies.cs` repairs it.
3. The end of a mission shows the real place left and right of the page (`ExpeditionViewStage.Farewell`), and on "Quest Complete" the
   skills underneath no longer react.
4. `[speed] The longest frames`. Before this build: road 8.5 to 9 ms a frame, fights 10.8 to 11.2, single frames of 0.13 to 0.48 s on
   loading pages and up to 0.38 s on the results page.

## What comes next, in this order
1. **What the owner reports.** Always first.
2. **Blurry walls.** The Sprawl gate posters and blue-lantern gatehouse are installed. The audit covered 44 places.
   The close approaches still stretch, especially the side walls of the Sprawl and Shroud. See the art kit README.
   Use DD2's own textures where they hold more, otherwise repaint with the ink lines kept. Limits are 20 pictures
   a place, 4096 a side and 32 MB a file.
3. **The scene baker.** The tool that built the painted places was lost on 25 December; the rest of the kit is back in `tools/artkit`. New
   rooms, corridors and the Sluice need it. Formats: MODLOG "The painted places" and "floors drawn anew"; `place.py` reads and draws a
   place, `bake.py` lights objects.
4. **Heroes who speak** (gap 2). `Core Dd1/HeroLines.cs` reads DD1's lines, `Ui/Balloon.cs` draws them. Still to call: acts and refusals
   (`Dd1Stress.Acts.cs`: `Turn`, `Refuses`, `Reaction`), misses, camp, curios; on the road rarely, 20 seconds apart at least.
5. **Close-ups for curios, traps and rubble** (gap 3). `Core Presentation/CloseUp.cs` with DD1's values from `scripts/timescript`: curio
   zoom 1.2, saturation .5, a 1 s drift; trap zoom 1.3 on the hero, shudder 5 to 0 in 1.8 s. Never blur.
6. **Sharper loading page.** It shows `preview-<zone>.jpg` (1074 wide) from pack `estate`. Make stills about 2560 wide in the stand-in
   (`raw=name`) and read them first in `ExpeditionMapArt.Region`.
7. **A way back for trinkets lost in a wipe** (gap 5): DD1's Shrieker, `plot_trinket_retention_0/1/2`. Today `Core Homecoming.cs` loses them.
8. **Sir Vilhelm's new look.** He costs 2.5 to 3 ms a frame in fights (65,946 triangles; 15 to 20 thousand would do). Two ways: DD2's
   proportions and bolder paint on his model, or a new model on DD2's Crusader skeleton with his helmet, mantle and Onyx Blade.
9. **Speed:** the long frames on loading pages and the results page.
10. The rest of the nine gaps: money that forces a choice, second bosses, the Mountain's own places.

Small open points: "Laden Lantern", "Minor Anchoring Charm" and "Minor Sacrificial Host" show their name instead of a picture; plot
quests' "trinket of rarity" rewards show "?"; the lit beacon's flame stands still; black shapes in front hide heroes at rest in some halls.

## Traps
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

## How to work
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
