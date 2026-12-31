# A map of your own

A mod can bring a whole land beside the game's: its own coast, roads, towns, villages and castles. The party sails there from a
harbour of the game, or a new game begins there. The part **New in this mod › Maps** shows such a map, lets you put towns, places and ships on it,
tells you what is wrong with it, and starts the game on it.

The **land** itself is still drawn in a text editor, one letter for each square. [MODS.md](../MODS.md#a-map-of-your-own) says how, with a small example to
begin from. All the rest you do on the page.

![A made-up map on the Maps page, with a town chosen](images/14-map.png)

## Bringing a map in

1. Press **Bring in a map I have…** and choose the map's `world.json`. You can also drop the map's folder on the page.
2. The next page shows the map as it is, how many towns and places it has, which files are copied, and what the check has to say. Nothing is
   copied yet.
3. It may ask two things. **Its code** is the name of the map's folder in your mod. Stories and saved games know the map by it, so choose it
   well: it stays for good. When no ship sails to the map, it also asks **where a new game may begin**.
4. Press **Bring it in**. The files are copied just as they are, and **Save** writes the map into the mod. If a file cannot be copied, nothing is:
   the page says which one, and the mod is as it was.

Bring in only a map that is yours, or that you may use. A map with mistakes can come in too: the page shows each mistake at its place, and you mend it from there.

**Undo** takes the map out of the mod and leaves its files in the mod's folder, under `world`, with all you changed in them. The page then offers them
with **Use it**. A mod may have several maps: **Another map…** brings in the next, and the list at the top changes from one to the other.

What the page has no field for you write into the map's files or into `mod.json` in your text editor. You may do that while the mod is open
here: the page reads it when you come back, and **Save** keeps it. That goes for everything in `mod.json`, and for the files in `records`.

**Take this map out…**, at the end of the map's own panel, takes a whole map out of the mod again. It asks first, and names what of your stories speaks of
the map; that stays as it is, and **Check** tells of it. Games saved with the mod keep what they know of the map asleep, until the mod has a map with the
same code again. Nothing is deleted: with the next **Save** the map's files move to the Workshop's own folder, under `put-aside`, and the line at the foot of the window says
where. If another program had changed the map as well, both versions are kept, and the line names both folders. **Undo** brings the map back, also after that
Save; later, **Another map…** brings it in from there. If its files are gone from the disk meanwhile, the next **Save** writes the towns, the places and the
land again, as the Workshop still has them, and the tiles you changed since you opened the mod; other pictures that lay beside them it does not have.

## Looking around

| To do this | Mouse | Keys (click the map first) |
|---|---|---|
| Move the map | drag it | Shift and an arrow |
| See it larger or smaller | the wheel, or **+** and **−** | `+` and `-` |
| See all of it | **Whole map** | `0` |
| Look at one square | point at it | the arrows |
| Choose a town or place | click its mark | Enter, on its square |
| Go to its panel | | Enter again; then Tab from button to button |
| Go to the next one, or back | | Tab, Shift+Tab |
| Find one by its name | **Find a town or place…** | `F` |
| Start the game at it | **Try** in its panel | `T` |
| Let go of it | click the bare land | Esc |

Far away the land is drawn in plain colours, as on the game's small map. Close up you see it as the player will, in summer. At its edge the land is drawn as if it went on, in the game too: a sea there does not end in a meadow. The line under the map
says in words what is under the pointer.

Every town and place has a round mark with a letter. The ticks in the row **Show** say what the letters mean, and hide a kind you do not want to
see. Where many marks would cover each other, the smaller ones become dots until you come closer.

## A town or a place

Click a mark, and the panel on the right tells about it and has its fields. What you type is kept with Enter, or when you leave the field.

* **Name**: 20 letters at most, those the game's own letters can write. A new town or place takes its **code** from its first name. The code is what your
  stories and the players' saved games know it by, so once you have saved it, it stays when you change the name. **Change the code…** is there for the
  rare case you want another: in games begun with the old one, the town or place is then a new one.
* A town: **its shops, buildings and prices are those of** one of the game's own towns. Type "harbour" or "university" to find one that has it. Under that are
  how large it is, its ships, a line of yours read at its gate, and the names of its buildings and lords. What you leave empty is as the game has it.
* A place: **what it is**. A village, a mine or a monastery does what the game's own do.

**As the file has it** shows its lines in the file. You may write there too, and **Use this text** puts it into the map. **Open world.json** opens the
whole file in your text editor.

With nothing chosen (or with **About the map**), the panel tells about the whole map: its name, who can come here and how, **where a new game begins**, which
of the game's quests run here, the small map the player sees with F6, and the map's files. More of that is [below](#the-story-of-the-map).

In a narrow window the panel lies over the map and comes when you choose something, and the map moves aside if it must; **×** or Esc closes it.

## Putting down, moving, taking out

| To do this | Mouse | Keys (click the map first) |
|---|---|---|
| A new town | **+ Town**, then click its square | then the arrows and Enter |
| A new village, castle, mine… | **+ Place…**, choose its kind, then click its square | then the arrows and Enter |
| Move one | choose it, then drag its mark | `M`, the arrows, Enter |
| Move a town's gate | close up, drag its sign, the small **gateway** under the town | `G`, the arrows, Enter |
| Ships between two towns | choose one, drag from the **anchor** beside it to the other | `S`, Tab to the other, Enter |
| Take it out | **Take it out** in its panel | Delete |
| Let go without a change | right button | Esc |

While you hold something, its mark goes with the pointer. **Green** says it can stand there. A **white cross on red** says it cannot, and the line under the
map says why: the sea, the edge of the map, or a neighbour so near that the party would never come to one of the two.

Only the mark you have chosen can be dragged, so moving the map never moves a town by mistake. The right button on a square offers the same things for that
square.

A town brings its ground and its gate with it. The line under the map tells when it would lie on a road or a small river. Set it down there for a moment and
move it on, and what it lay on comes back; the page knows that until you close the Workshop. Where a town stood from the beginning, the land around closes the
gap. Roads you draw yourself, in the land's file: a town you have moved needs one to its new gate.

**Ships** between two towns sail both ways; the list in the panel says so, and there you can have them sail one way only. The map shows them as dashed lines,
with an arrow when there is no way back. **Ships to the game's lands…** gives a town a passage to one of the game's harbours, and that is how the party comes
to your map. Ships from one harbour can sail to four others at most.

A town or place that one of your stories names is not taken out: the page says which one names it. Take it out of the story first.

Two towns or places may have the same code by mistake, when one was copied by hand in the file. Choose the one that is to have another, and press **Change the
code…**: only that one changes. Where ships or stories name the code, the page asks which of the two they mean.

**Undo** takes back one step at a time. Nothing is written before **Save**, and then only what you changed: your own order of words, your comments and your
line ends stay as they are in both files.

If you change the map's files in another program while the page has changes that are not saved, it asks which to keep: **Keep mine**, or **Read the files
again**. Until you choose, Save leaves the files alone.

When a file cannot be read for a moment, because another program has it open or moved it, the page says so and goes on showing the map as it was. When a file
cannot be written, Save says which one, and leaves the map's files as they were: close the other program and save again.

## Stories on your map

Once your mod has a map, the card editor and the quests know its towns and places. A card is made as always (chapters 4 to 6); these are new:

* **A place in a sentence** ("the party is at …", "the standing at …", a state that begins at …) is a button. It opens the names of one land at a time,
  with the lands at the top and a search. **On the map…** shows that land, and you click the place. A place that has no code yet gets one as you pick it.
* **On coming to a place of a map…**, in **Card settings › Where the player finds it**, shows the card when the party comes to a town or place, from the
  road or by ship. In that card, **the card the place itself shows** leads on to the gate, the village or the wharf. Several cards at one place are asked
  in order, with **↑** and **↓**: the first whose condition holds is shown.
* **Met in**, **Shown in** and **Starts in** say in which lands a meeting on the road, a line on a menu or a date counts. A new one counts in the game's own
  lands only: click your map's name to add it.
* **At a spot on the map** asks for the land, then shows its map. It can also stand at a town or place by its name.
* A place on your map in the condition of a meeting that counts in the game's lands only could never hold. The card's settings say so,
  with a button that adds the land.
* **The party sails to…** among the effects puts the party on a ship: choose the land and the town. It is the last thing the card does. **If no ship sails**
  says where the card goes when the passage is closed.
* **The party is in one of the lands** is a condition of its own.
* A **quest** can lead to a town, a place or an empty spot of your map. A random place is always in the land where the quest starts.

The party's **standing** changes only in the land it is in, so on your map a card changes it "here".

## The story of the map

These stand in the panel of the Maps page, beside the map itself.

* **On coming here**, in the panel of a town or place, lists the cards shown when the party comes there. **+ Show a card of mine…** takes one you have, **+ A new
  card** makes one and opens it. It is the same list as in the card's settings, and **Only if…** gives each its condition.
* **Who can come here** says from which harbours ships sail. **Only once…** keeps them away until a condition holds, such as a quest done: until then the docks
  at home have no line for your map. A second condition is another way to open the passage: one that holds is enough. A crossing is like any voyage of the
  game, with the game's own fare, days and dangers. **Try the crossing** starts the game at the docks at home, with the passage open.
* **The game's quests here** has a tick for each kind of quest the game begins by itself: dragons, robber knights, the mines, the Wild Hunt, errands and the main
  story. Each says what it needs on the map and whether it is there; **Put one on the map** gives you the missing place in hand.
* **The small map (F6)** shows the picture the player sees. The game draws it from your land. For a picture of your own, press **Save a sheet to draw on…**: you get a
  sheet of the right size with your coast in thin lines. Draw on it in any program and drop the file on the panel. Draw no towns: the game puts their dots on it.

**Story › Quests and state** lists the games you saved while trying the mod. For a game saved on your map it says where the party is, with **Show it** to go
there, and what your mod remembers at each town and place. When you changed a code since, it says which one the saved game still has.

## Tiles of your own

Your land may look like no other: a moor, a desert, a country under snow. **Tiles…**, in the map's own panel, shows how it looks and takes your pictures.

![The tiles page with made-up tiles, the woods chosen](images/14-tiles.png)

On the left stands every kind of land, those on your map first. Choose one: a small **sample land** shows how its pictures join, and beside it stand its **sixteen
pictures**. Which of them a square gets depends on the squares at its four corners. The gold dots say at which corners the same land goes on. Click a square of the
sample land, and its picture is chosen: it is marked among the sixteen, and wherever it stands on the land.

A tile is a **diamond** in the middle of its picture, which is four wide to three high, with nothing round it: leave that see-through. A tree or a roof may stand up
out of the diamond.

* **One picture**: drop a PNG on one of the sixteen, or choose it and press **Choose a picture…**. It has 16 by 12 pixels at the least; 64 by 48 is a good size.
* **Several at once**: drop them anywhere on the page. A picture that has the name of a tile goes to its place by itself.
* **A whole sheet**: drop it on the page, or press **Choose a whole sheet…**. The folder of a [picture pack](../PACKS.md#the-travel-map) can be dropped as well.
  A place you leave clear (see-through) on a sheet stays the game's own; one with anything on it is yours, the ground as well.
* **A sheet to draw on…** saves an empty sheet with a thin line round every tile, and round its diamond. It has none of the game's pictures on it. In your drawing
  program, draw on a new layer **under** the lines, then hide the layer with the lines and save: a sheet that still has them is not taken.
* **Summer**, **Autumn**, **Winter** and **Spring** show the land in that season. A picture dropped while one of them is chosen counts for that season only; those
  for summer count all the year, wherever a season has none. If the file's own name says a season (`…#r14c15.winter.png`), it is for that one, and the pictures of a
  picture pack's folder keep the seasons they have there.
* **320x200** shows the small pictures of the 1992 look, which the Workshop makes from yours.
* **Take this picture out** and **Take all of this kind out** bring the game's back. A sheet goes out as a whole.

Leave out what you like: wherever you have no picture, the game's own is drawn, from the player's copy, and nothing of it is written into your mod. Your tiles are
seen on this map only, and they change nothing but its look. What the check says of a picture stands on this page too.

**Undo** goes back one step here as everywhere. **Save** copies your pictures into the map's folder, just as they are; those replaced or taken out move to the Workshop's
own folder, under `put-aside`. Draw your tiles yourself: do not copy the game's, or another pack's without its maker's leave.

## What the check finds

The page checks the map as the game does. A mark with a **red** ring has a mistake: the game would refuse the mod. A **yellow** ring is a
warning: the game plays the map, but something may not be what you want, such as a village nobody can walk to. Choose the mark to read it. The
one you chose has a thick **white** ring.

Some questions can only be asked once others are settled. While a town has a mistake, the page does not say which places can be reached on foot, and
while a file cannot be read at all, it says nothing of the rest: mend the mistakes, and look once more.

**Check** in the toolbar lists the same lines in the problems panel. Click one and the page goes there.

Mend it here on the map. What is wrong in the land itself you mend in your text editor: save the file and come back to the Workshop, and the page reads it
again by itself. After each change the page checks the map anew, a moment later.

## Trying it

* **Try at its gate** starts the game before the gate of the town chosen, and **At the docks** where its ships are.
* **Try beside it** starts the game on the map, a few steps from the place chosen.
* A click with the **right button** on any square starts the game there.
* **By day**, **At night** and **On another day of the year** say when. The land looks different in winter.
* **Try the crossing**, in the map's own panel, starts at the docks at home from which ships sail to it.
* The Try of a **card** starts at a town or place of your map too: choose it under **Where**. A line, a meeting or a date that counts only on your map starts there by
  itself. For a quest you may choose where it leads, in any land.

A map with mistakes cannot be tried: mend them first. A map also needs the **Fixed** or the **Restored** rules: with Original or Faithful the game has
only its own lands. What every Try does is in [chapter 10](10-trying.md).

## A land has room for so much

A land has at least 24 columns and 60 rows, and at most 2000 rows. A row may change from one land to another about 210 times, which leaves a map
room for at most 1470 columns, fewer when the land changes often. The game's own map has 327 columns and 931 rows.

The format reference: [MODS.md](../MODS.md#a-map-of-your-own).
