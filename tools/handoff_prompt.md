# Handoff, 29 December 2026

Start here, then read `CLAUDE.md`. The journal is `MODLOG.md` (read its last ten entries, search the rest), the checklist is `PARITY.md`, the project's words are in `GLOSSARY.md`. Older handoffs are
in `tools/handoff_history.md`.

## Now (29 December)
Carry on without asking, commit and push often, install only while the game is closed.
1. **PC baseline** was `930c376`. The updates include Claude's work through `166b36e`, the private Swine Prince in `9c68756`, the Necromancer in `b0008c5` and the Flesh head in `bef22cd`. The three remaining forms now have private models. Check the installed DLL's ProductVersion for the deployed commit. Previous builds are under `local-art` in `SwinePrince-Pilot/rollback-930c376`, `Necromancer/rollback-9c68756` `Flesh/rollback-b0008c5` and `Flesh/rollback-bef22cd` outside Git.
2. **The owner played last** at 11:58 to 12:05 with build `a60468f`: one fight with the Highwayman, no error, 10.7 ms a frame. Their word on the pilot is awaited; if they like it, the other heroes follow.
3. **New since then:** bosses and visitors as strong as the quest's level asks; a second boss in each region, each boss in a place of its own; saving on a thread of its own; bodies learnt while nobody strikes; the
   Shieldbreaker's points welded.
4. **Waits for the owner's yes:** Sir Vilhelm's lighter file (`sir_vilhelm_light.gltf` and `.bin`; the picture was sent on 28 December). Put both beside his export in `game\PrivateHeroModels\sir_vilhelm\`.
5. **Next** check the owner's Foetor and Sprawl altar fights. Look for `[drawn] Flesh head in 3D`, `[drawn] Swine Prince in 3D` and `[drawn] Necromancer in 3D`. Check each form, especially a duplicate after a mutation, the slam, healing pulse, ranged lash and shared death. The private pairs under `HeroModelFolder` are `formless_melee/head.bin`, `formless_guard/spine.bin`, `formless_weak/heart.bin`, `formless_ranged/rear.bin`, `swine_prince/prince.bin`, `necromancer/necromancer.bin` and their matching PNGs. The fallback is automatic. Keep models, paint and previews out of Git.

## Where things stand
- Darkest Dungeon 1's game loop runs inside Darkest Dungeon II. The owner plays it and sends what they find.
- **Source** on the PC is the `dd3-codex` worktree on `codex/expedition-continuation`. Push and fast-forward GitHub main after verification. Leave the old `mod` checkout and its local changes intact.
- Last checks on Windows passed all 2,094 Core and 270 Ui tests. The previews use the exported meshes and compiled motion sampler. No game launch. The cloud Mono patch checker needs its separate Linux workspace.
- `[?]` in PARITY means built and checked on drawn pictures or on the bench, not yet confirmed by the owner. Most of December is `[?]`.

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
- 27 Dec, 21:07 and 21:24: "this is still too low quality", "you can also iterate so each little detail is high quality, in every regions". Show pictures at the game's real
  sharpness (`DRAFT=1 LEAN=0`).
- 28 Dec, 06:24: skills in the Guild are chosen by a click, as in DD1. 28 Dec, 06:53: no work on new regions of our own for now.
- 28 Dec, 07:06 and 07:09: "dynamic combat". The Highwayman is the pilot: a breath at the touch and the body thrown, a ball seen in flight, marks that stay, sparks on a shield, a chip out of
  the wall. Order set then: the pilot, small fixes, a second boss in each region, the Darkest Dungeon's own quests.
- 28 Dec, 11:02: "will need to see that ingame; for the dodge, maybe sideway would look better than matrix dodge" (built).
- Sir Vilhelm: the owner asked for a rebuild in his exact design. That is not done here, under any name: his file in the owner's game stays what it is and may be made lighter; a knight of our
  own ("Osric Vane, the Snuffer") is an idea only. Figures in films are practice figures of our own, and the owner is told so.
- Saves: estates 1 and 3 are the owner's, and so are slots 9 and 10 (their own test estates). Estate 2 is for tests.

## After the owner's next test
Read `BepInEx\LogOutput.log` and `scenery-check\speed.txt` with its pictures (beside the estates). Look for:
1. **The long frames of a fight** (145 to 576 ms inside "DD3 expedition fight camera"; cause unknown). The report splits them now: `of it: seeing / its passes / handed over / listeners`, the card's
   memory, pictures made anew, and how many frames took over 16 ms and why.
2. "the campaign saved", "DD1's words read", and any click of ours over 20 ms: named in the same report.
3. A boss: does it stand in its place, does the fight begin at once, is it as hard as it should be (MODLOG, the tables of 28 December).
4. No `stuck death` lines, no `[letters]` warning.

## What comes next, in this order
1. **What the owner reports.** Always first.
2. **The Darkest Dungeon's four quests** are implemented through `166b36e`. Check the remaining private Mountain scenery packs on the PC and await the owner's playthrough.
3. Lairs built for the bosses alone, from DD2's own arenas; more rooms; the Sluice.
4. The brigands' attack on the town. DD1's rules still missing: trinkets against one kind of monster and for food or stress healing (`Core/Dd1/Dd1TrinketEffect.cs`, "monsterType"), experienced recruits
   with trained skills and steel, a town that stands still when a quest did not count, DD1's question before the provisioner.
5. The pilot's blows for the other heroes, if the owner likes them.
6. Coarse paints that are left: the Foetor's lane, the Sprawl's street (figures in PARITY).
7. The owner's later ideas: Haunting Memories, Faded Memory, DD2's shop supplies on curios, inn items at camp, Hamlet buildings that change, Death as a visitor for a party with the Flagellant.

Small open points: "Laden Lantern", "Minor Anchoring Charm" and "Minor Sacrificial Host" show their name instead of a picture; plot quests' "trinket of rarity" rewards show "?"; the lit beacon's flame
stands still; black shapes in front hide heroes at rest in some halls.

## Traps
- **The original checkout on the PC is old.** `C:\Users\Piral\DarkestDungeon3\mod` stands at `b453e9d`
  with local changes and private art. A build from there would overwrite the installed mod. Use the separate
  `dd3-codex` worktree. Leave the owner's original checkout intact.
- **The PC's C: drive is nearly full** (1.3 GB free on 28 December; the owner was told). Put nothing big there. D: has 8.7 GB.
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
