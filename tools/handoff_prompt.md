# Handoff, 1 January 2027

Start here, then read `CLAUDE.md`. The journal is `MODLOG.md` (read its last ten entries, search the rest), the checklist is `PARITY.md`, the project's words are in `GLOSSARY.md`. Older handoffs are
in `tools/handoff_history.md`.

## First: a refactor stands half done (1 January, 19:35)
Branch **`claude/refactor`**, commits on `claude/bosses-3d` (`828df3b`). His order of 14:39: keep every feature, no bugs, no loss of data; faster and better built; then a build in which only the Hamlet can be played.
**Its first half is installed since 1 January, 21:00: `1.0.0+00ce3af`** ("can you push and install evertyhing"); way back `<file>.343199c-rollback`. All 33 tours ran without a failure and the long campaign saves the same byte for byte
(MODLOG, last entry, also on how to compare builds that load for different times). He has not played it yet. Go on in this order:
1. His next log: frame times against MODLOG's numbers of 14:40, `[hitch]`, `[patch] .. not applied`.
2. The rest of the refactor, only where it pays: `EstateStage` and `HamletStage.Painted` share about 150 lines; large classes; fewer allocations on the results page (147 KB a frame) and the map.
3. The Hamlet-only build, as a switch of the build (`Ui/CampaignMenu.cs` adds "The Hamlet" to DD2's main menu). Not started.
4. MODLOG, PARITY, an ADR; ask him before installing.

## Now (1 January)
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

## Where things stand
- Darkest Dungeon 1's game loop runs inside Darkest Dungeon II. The owner plays it and sends what they find.
- **Source** on the PC is the `dd3-codex` worktree on `codex/expedition-continuation`. Push and fast-forward GitHub main after verification. Leave the old `mod` checkout and its local changes intact.
- Last checks on Windows passed all 2,094 Core and 270 Ui tests. The previews use the exported meshes and compiled motion sampler. No game launch. The cloud Mono patch checker needs its separate Linux workspace.
- `[?]` in PARITY means built and checked on drawn pictures or on the bench, not yet confirmed by the owner. Most of December is `[?]`.

## The owner's words that rule now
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

## After the owner's next test
Read `BepInEx\LogOutput.log` and `scenery-check\speed.txt` with its pictures (beside the estates). Look for:
1. **The long frames of a fight** (145 to 576 ms inside "DD3 expedition fight camera"; cause unknown). The report splits them now: `of it: seeing / its passes / handed over / listeners`, the card's
   memory, pictures made anew, and how many frames took over 16 ms and why.
2. "the campaign saved", "DD1's words read", and any click of ours over 20 ms: named in the same report.
3. A boss: does it stand in its place, does the fight begin at once, is it as hard as it should be (MODLOG, the tables of 28 December).
4. No `stuck death` lines, no `[letters]` warning.

## The work list of 31 December (the owner's points and those of a played-through campaign, ranked; he has it as a doc with pictures)
All built on 1 January, none of it seen by him in the game yet. What to look at, and where it is:
1. **Hits** (his): `Reeling`, `Stand.Reel`, `PackedBones`; the 3D figures `BossBend.Gives`, `Twists`; whoever is missed `Sidestepping`; a hero under a monster's blow `Blows.Suffer`. In the log: `[blows] mdl_fanatics_flayer: .. bones unpacked`.
2. **Halls** as long as DD1's: `MapGenerator.DoorSquares`. Light and torches for a whole quest were measured again.
3. **Curios** (his) as DD1 drew them, in 3D: `tools/curios/remake.md`, `solid.py`, `varnish.py`. The recipes and the objects are private (his D: drive, never in Git).
4. **The Old Road** is no finished quest. 9. Its bandits pay for themselves.
5. **A curio within reach** has its name and DD1's key over it, in front of everybody: `CrawlUi.Reach.cs`.
6. **The Guild's second level** goes two thirds of the way to DD2's mastery: `SkillFacts.Might`. Rank 2 brings 49 of 100 veterans' parties home whole (26 before), rank 3 87.
7. **DD1's help cards**: `HelpCards`, `HelpPage`; off under Options.
8. A curio's result is written once. 10. Quest marks show their reward. 11. No camera buttons in the sky. 12. Low light darkens the place before the figures (`TorchDark`). 13. Blinding Gas stuns (`OpenStuns`).

## What comes next, in this order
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

## Traps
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
