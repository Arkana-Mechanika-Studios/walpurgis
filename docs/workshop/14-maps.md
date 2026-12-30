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

What the page has no field for, such as `gameQuests`, you write into `mod.json` in your text editor, under `maps`. You may do that while the mod is open
here: the page reads it when you come back, and **Save** keeps it. That goes for everything in `mod.json`, and for the files in `records`.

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

Far away the land is drawn in plain colours, as on the game's small map. Close up you see it as the player will, in summer. The narrow green strip along the edge of the land is in the game too. The line under the map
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
of the game's quests run here, the small map the player sees with F6, and the map's files.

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

A map with mistakes cannot be tried: mend them first. A map also needs the **Fixed** or the **Restored** rules: with Original or Faithful the game has
only its own lands. What every Try does is in [chapter 10](10-trying.md).

## A land has room for so much

A land has at least 24 columns and 60 rows, and at most 2000 rows. A row may change from one land to another about 210 times, which leaves a map
room for at most 1470 columns, fewer when the land changes often. The game's own map has 327 columns and 931 rows.

The format reference: [MODS.md](../MODS.md#a-map-of-your-own).
