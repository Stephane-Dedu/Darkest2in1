# The party on the road uses the measures of DD2's fight

A fight plays where the party stands (0002), so the hero on the road and the hero in the fight are seen one after the other within a
second. The two were set up on their own: another size, another place, another angle, another light and another colour table. Every
difference showed as a jump, and evening them out while the fight fades in only moved the jump about.

The road now takes the fight's own numbers: 189 pixels to a model unit for every class, ranks at x 840, 648, 448 and 248, the angle at
which DD2's camera sees each rank, a constant gain, and the colour table of DD2's menu until the fight itself shows through. What the
painted places need (their scale, their light) is adapted to the heroes, never the other way round.

The cost: heroes are smaller than before on the road, all of them in proportion to each other, and a change to DD2's fight camera
has to be followed in `HeroFormation.Corridor` and `HeroStage.FightScale`.
