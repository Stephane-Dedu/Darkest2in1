# The dungeon's view is a stage that asks small classes; reading, building and showing are kept apart

`ExpeditionViewStage` had grown to 23 files, 5,272 lines and 231 fields, all in one class. Every effect could reach every other one's
state, so nobody could say what a change would touch, and the files were read, turned into Unity's objects and drawn by the same code.

Now the stage decides what stands where and when it is drawn. Around it:

- **Reading** (`KitReader`, `PaintedReader`, `PaintedPacks`) turns files into `SceneBytes`. It has no state and runs beside the game.
- **Building** (`KitBuilder`, `PaintedBuilder`, `PaintShaders`) makes Unity's objects of them, piece by piece, on the game's own thread.
- **Showing** is asked of one small class for each thing that lives by itself: `Starfield`, `BurningSheet`, `Halo`, `AncestorImages`, `DustClouds`,
  `PassingShapeView`, `CloseUpShot`, `SceneCurios`, `WallScars`, `LastSight`, `LivingProp`. Each owns its state, its paint and its release, is
  given what it needs when it is asked, and does not know the stage. Where the red light is wanted, the `Halo` is handed over, not a delegate: that
  would be garbage in every frame.

What stays parts of the stage is what cannot be told apart from it: the place on show and its neighbours, the gates and the way through them,
the objects and the light on them, the party's camera and the fight's. They read and write the same dozen fields in every frame; classes of
their own would only hand these back and forth.

The road's page (`CrawlUi`, 2,506 lines in 11 files) was parted by the same rule: the page decides the order in which things are drawn and who gets a
click first, and asks `RoadScene` (the upper strip; `FlatScenery`, `HallThings` and `PassageDoors` under it), `ReachSign`, `HeroNumbers`, `RoadTalk`,
`PartyPanel`, `PackPanel`, `CrawlMapUi`, `CampPage` and `RoadScrolls`. `ScrollPage` is DD1's paper with its buttons and words, `PagePicture` draws a part of a page
into a picture. What the scrolls ask of a hero they ask of `IHands`, which is the page: only it can take the camera to them (`CrawlUi.CloseUp`, `CrawlUi.HandsOn`).

`Driver` stays one class. Its walking, doors, fights and homecoming read and write the same state in every frame, and its parts are files already; a walker of
its own would only hold a hand back to the driver.

A new effect is a new class of the third kind. The rest of the mod still asks `ExpeditionViewStage.Instance`, which passes the question on.
