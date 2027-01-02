# The Hamlet-only build is the same mod with one switch

The owner asked for "a new build that only allows to play the hamlet version of the game". It is not a second project and not a setting: `dotnet build -p:HamletOnly=true`
sets one constant, which only `Edition.HamletOnly` reads, so all code is compiled and tested in both builds. Plugin name, settings and estates are the
same, and either build can take the other's place without losing anything.

With it DD2's main menu puts away what leads to its own campaigns (Confessions, Kingdoms, continue and new game, the side of its mods), and "The Hamlet" is the
button DD2 goes to first. Settings, profile, films, notes and the way out stay, and so does everything inside DD2 that hosts the Hamlet's fights:
a campaign of DD2's that the player has begun is neither touched nor shown.

A setting would have left the way back open, which is what the build is for.
