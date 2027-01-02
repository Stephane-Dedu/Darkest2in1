# Darkest2in1

Darkest Dungeon 1's campaign loop (Hamlet, quests, expeditions, curios, camping) played inside Darkest Dungeon II,
with DD2's heroes and DD2's combat.

## Expedition

**Corridor**:
The passage between two rooms on an expedition map, walked one square at a time.
_Avoid_: Hall, hallway

**Square**:
One step along a corridor; it can hold a curio, a trap, an obstacle or a fight.
_Avoid_: Tile, hall square

**Urge**:
What draws a hero to a curio against the player's will: a quirk or an affliction, the curios it is about, and its chance.
_Avoid_: Act-out, compulsion event

**Curio lesson**:
What the estate has seen an item do to a kind of curio, shown as a small sign on that item.
_Avoid_: Tracker entry, hint

**Room role**:
The purpose a room was given when its map was made, which decides its scenery even after the room is cleared.
_Avoid_: Room type

## 3D expedition view

**Scene pack**:
The private set of 3D scenes, built from DD2's own art, that draws one region's expedition view.
_Avoid_: Private pack, 3D pack

**Snapshot**:
The frozen frame of the 3D view that stays behind the live fighters while a fight plays where the party stands.
_Avoid_: Backdrop, battle background, fight capture

**Place**:
One painted room, hall or entrance of a region, whatever map square it stands for.
_Avoid_: Level, set, backdrop

**Deal**:
Which place each room and corridor of a map gets, decided once from the map's seed.
_Avoid_: Random pick, assignment

**Lair**:
The place where a region's boss waits; it is never used for another room.
_Avoid_: Boss room

**Object**:
A curio, obstacle or trap as a 3D thing of the place, made from DD2's models, with one shape before and one after use.
_Avoid_: Prop (only the code says prop), sprite, painting

**Stand**:
Where an object is put in a place: the spot of its square, which way it looks, and whether it has been used.
_Avoid_: Slot, anchor

**Rim**:
The thin line of light round an object the party can use from where it stands: gold for curios, red for traps.
_Avoid_: Outline, highlight, glow

**Floor**:
The ground of a painted place drawn anew and laid into it when the place is read; the place itself stays as it was.
_Avoid_: Ground texture, terrain, overlay

**Rest**:
The two rooms after setting out, eating or camping in which hunger keeps away.
_Avoid_: Hunger buffer, hunger cooldown

**Purse**:
The gold or gem every won fight pays besides what its monsters carried.
_Avoid_: Bonus loot, base loot

**Visitor**:
A monster that comes to a hall by itself instead of the pack that waits there: the Shambler in the dark, the Collector to a full pack.
_Avoid_: Roaming boss, random boss

## Hamlet

**Academy**:
The building where a hero takes up a path of their class; the Guild only teaches and trains skills.
_Avoid_: Path tab, specialisation page

**Campaign quirk**:
One of Darkest Dungeon 1's own quirks that Darkest Dungeon II has no counterpart for and that only touches the campaign: the Hamlet, curios, camps, meals, scouting, stress.
_Avoid_: DD1 quirk, mapped quirk

**Skill level**:
How far the Guild has trained a hero in one combat skill, from one to five as in Darkest Dungeon 1. The third is Darkest Dungeon II's mastered version.
_Avoid_: Rank, upgrade, tier

**Step**:
What every skill level but the third adds to a skill, on top of the version the hero uses.
_Avoid_: Bonus, grade

**Kit**:
The combat skills a hero brings, picked with a click at the Guild or on the hero's page: five at most, one at least.
_Avoid_: Loadout, brought skills, equipped skills

**Dark Sigil**:
Sir Vilhelm's own token. He gains one for striking a foe that burns, for Elfriede's Blackflame and for the Dark Shield, and holds three at most.
_Avoid_: charge, stack, dark token

**Dark Hand**:
Sir Vilhelm's great spell: a thrust of the left hand that spends all his Dark Sigils (it needs two) and gives him life.
_Avoid_: dark spell, lifedrain

**Seal**:
DD2's wax seal that stands for one path of a class.
_Avoid_: Path icon, badge

**House**:
A building that can be seen and entered in the 3D town; every service of the painted town has one.
_Avoid_: Model, node

**Letter**:
The sheet at the left of the quest map with everything about the chosen quest.
_Avoid_: Quest scroll, dossier, quest panel

**Close view**:
Where the quest map's eye stands when it has flown to a region; from everywhere else it sees the whole valley.
_Avoid_: Lean, zoom level

**Foe**:
A monster of Darkest Dungeon 1 as it fights here: its own life, skills and mind on a body of Darkest Dungeon II.
_Avoid_: Creature, port, converted enemy

**Body**:
The Darkest Dungeon II monster whose figure, movements and sounds a foe borrows.
_Avoid_: Donor model, skin

**Drawn foe**:
A foe Darkest Dungeon II has nothing like: Darkest Dungeon 1's own drawing stands in the fight, over a body nobody sees or hears.
_Avoid_: Sprite enemy, billboard

**Blow**:
What is seen of a skill's hit: the way of the weapon, the breath in which both stand still, the throw, what flies about.
_Avoid_: Impact, hit effect

**Mark**:
What a blow leaves on a body until the fight ends: a cut, a stab, a bullet hole, a burn, blight.
_Avoid_: Decal, wound texture

**Scar**:
What a shot that missed leaves on a wall of the place until the fight ends.
_Avoid_: Chip decal, bullet hole (that is a mark)

**Close-up**:
Darkest Dungeon II's own shot of a skill: striker and struck stand near for a second, filmed by a camera of their own, and go home.
_Avoid_: Zoom, cut-in (a hero at work on the road has a close-up too: say "the road's close-up")

## Working without the game

**Stand-in**:
The program in `tools/standin` that runs the mod's own code with the player's data on a machine without the game and draws its pictures.
_Avoid_: Simulator, emulator, mock

**Bench**:
The part of the stand-in that plays whole fights by Darkest Dungeon II's own rules and tells what they cost, without pictures.
_Avoid_: Combat simulator, auto battler

**Practice figure**:
One of two bodies of our own (a wooden fighter, a hooded brute) that stand in for hero and foe in films of the fights. Never part of the mod.
_Avoid_: Dummy hero, new model
