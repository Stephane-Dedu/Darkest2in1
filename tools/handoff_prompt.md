# Handoff, 31 December 2026

Start here, then read `CLAUDE.md`. The journal is `MODLOG.md` (read its last ten entries, search the rest), the checklist is `PARITY.md`, the project's words are in `GLOSSARY.md`. Older handoffs are
in `tools/handoff_history.md`.

## Now (31 December, evening)
Carry on without asking, commit and push often, install only while the game is closed.
1. **Branch `claude/bosses-3d`** is ahead of main: DD3 Studio, the 3D Prophet, Siren and Hag, the boss keys, the 3D bosses' shader, size and motion, Escape on an expedition, and the Mountain's five confessions.
   Read the last six entries of `MODLOG.md`. Check the installed DLL's ProductVersion for the deployed commit. This branch also changes `data/zones.json`: it has to go into the plugin's `data` folder with the DLLs.
   **Installed on 31 December, 18:10: `1.0.0+6e2f222`** (after his "yes" at 17:51), with the ten painted figures (`PrivateHeroModels/<family>/figure`) and the pack `past`. The twenty later rooms are not on the PC.
   Way back: `<file>.22ee5ff-witch-rollback` beside the four plugin files and `data/zones.json`. He has not played it yet. In the log look for "8 rooms beyond the altars", "the altar opens", "the past closes", `[drawn]` and `[confession]`; in `scenery-check` for the frames while an altar burns.
2. **His last words, 31 December:** play it through and tell the major flaws; hits first, curios second; "priorise yours findings with my findings, so we have a list to work on"; "blinding gas should stun". The answer is the work list below.
3. **The owner played last** on 29 December, 18:17 to 18:20, with `0ecfb86`: the Hag, the Prophet and the Swine Prince were seen in 3D, no error of ours. The motion that came after (`22ee5ff`) and the Mountain have not been played.
4. **Asked for and built, waits for the game**: the Mountain ends each of its five quests with one of DD2's confession bosses. Look for `[confession]` in the log. Ctrl+Alt+1 to 5 calls them in a region.
5. **Waits for the owner's yes:** Sir Vilhelm's lighter file (`sir_vilhelm_light.gltf` and `.bin`; the picture was sent on 28 December). A second knight of our own was drawn and then not wanted ("nevermind lets no do that").
   **The Cultist Witch in 3D** (30 December) is on this branch since; she is in the installed plugin. Never install a build that lacks `WitchModel.cs`, or she is gone from the game.
6. **His to decide:** the mod's own ending (`tools/overhaul_roadmap.md`, "The last thing to face"). DD2's close-up cuts off tall bosses' heads (offered, no answer).
7. **Next**, unless he reports something: a map and places for the fifth quest; the confession bosses measured on the bench; then the list below. DD1's question before the provisioner is built (`SecondThoughts`).

## Where things stand
- Darkest Dungeon 1's game loop runs inside Darkest Dungeon II. The owner plays it and sends what they find.
- **Source** on the PC is the `dd3-codex` worktree on `codex/expedition-continuation`. Push and fast-forward GitHub main after verification. Leave the old `mod` checkout and its local changes intact.
- Last checks on Windows passed all 2,094 Core and 270 Ui tests. The previews use the exported meshes and compiled motion sampler. No game launch. The cloud Mono patch checker needs its separate Linux workspace.
- `[?]` in PARITY means built and checked on drawn pictures or on the bench, not yet confirmed by the owner. Most of December is `[?]`.

## The owner's words that rule now
Newest wins.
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

## After the owner's next test
Read `BepInEx\LogOutput.log` and `scenery-check\speed.txt` with its pictures (beside the estates). Look for:
1. **The long frames of a fight** (145 to 576 ms inside "DD3 expedition fight camera"; cause unknown). The report splits them now: `of it: seeing / its passes / handed over / listeners`, the card's
   memory, pictures made anew, and how many frames took over 16 ms and why.
2. "the campaign saved", "DD1's words read", and any click of ours over 20 ms: named in the same report.
3. A boss: does it stand in its place, does the fight begin at once, is it as hard as it should be (MODLOG, the tables of 28 December).
4. No `stuck death` lines, no `[letters]` warning.

## The work list of 31 December (the owner's points and those of a played-through campaign, ranked; he has it as a doc with pictures)
1. **Hits** (owner, "too goofy … more use of the mesh"). DD2's bodies take one still clip and `Stand.Push` tips and slides the root (`Blows.cs`, `BlowRules.Throw`: .53 units, 21.9 degrees). Wanted: the blow runs through the bones
   (chest, then head, arms, weapon), feet planted, a step back for a heavy one, cloth after the body, axe turns, stab folds, club throws. The bosses bend already (`BossBend.Struck`). One monster and one boss first, filmed before and after:
   `foes=brigand_cutthroat_A,… fight …`, then `blow=maa_crush,hero:1,foe:0,hit+crit,.5` and `frames=name,36,30,9,.44,.18,.78,.68`.
2. **Halls** half as long as DD1's and crammed: `MapGenerator` lays `spacing - 1` squares. DD1: `spacing` squares and an empty one at each door. Then look at light, hunger, stress and torches for a whole quest again (`bench=mission`, robot).
3. **Curios** as DD1 drew them, in 3D and with the DD2 painting, like the bosses, closed and used. By how often they are met: four chests and the torch holder; the four pairs that share a model; twenty others (giant fish, old tree, coral, cabinet, iron maiden…); sack, pack, crate, books last. Table and order: `tools/curios/remake.md`; `tools/curios/compare.py` draws both side by side.
4. **The Old Road counts as two quests** (`Estate.QuestsCompleted = 1`, `Homecoming` adds one): everything opens one quest early. Small.
5. **A curio hides behind the leader** when the party comes from the right or stops on it, looks like the scenery until the party stands there, and has no key (DD1 has one).
6. **One rank of the Guild decides veteran quests** (rank 2 26 %, rank 3 93 % of the parties come back whole). The owner's call.
7. **Nothing explains the game** in the dungeon: DD1's forty help cards (`shared/tutorial_popup`, texts `tutorial_popup_*`) lie in his DD1.
8. **A curio's result is written twice**, the second time in a tip under the mouse, over Continue. 9. **The Old Road pays the loot of a random group.** 10. **Quest marks look alike**, their tip shows no reward. 11. **"Camera motion" and "Reset view"** stand in the
   Hamlet's sky. 12. **At low light the fourth monster nearly vanishes** (his call). 13. **Blinding Gas** (owner) stuns: built, waits for his yes to install.

## What comes next, in this order
1. **What the owner reports.** Always first.
2. **The Mountain's five quests** are there. Check the remaining private Mountain scenery packs on the PC and await the owner's playthrough.
3. Lairs and more rooms are made (30 December, `tools/artkit/lairs.py`, `rooms.py`), put under DD1's hard light the same evening (`harsh.py`; it needs `DD1_ROOMS`) and shown to the owner; they are installed once he has said yes. A DLL that knows `old_place` (31 December) goes with the older packs too; the new packs need a DLL that knows "lair". One older hall (`halls.py`) was relit as a sample; the others follow if he wants them. Then more halls, and the Sluice's own places.
4. The brigands' attack on the town. DD1's rules still missing: trinkets for food or stress healing (`Core/Dd1/Dd1TrinketEffect.cs`), experienced recruits
   with trained skills and steel, a town that stands still when a quest did not count.
5. The pilot's blows are there for all of DD2's heroes (30 December, `BlowRules.Skills`). Watch the first fight with a Plague Doctor or Runaway: is the flask seen twice?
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
