# A map of your own

A mod can bring a whole land beside the game's: its own coast, roads, towns, villages and castles. The party sails there from a
harbour of the game, or a new game begins there. The part **New in this mod › Maps** makes such a map or brings in one you have, lets you paint its land and put towns, places and
ships on it, tells you what is wrong with it, and starts the game on it.

You need no other program for it. If you like to know: the **land** is a text file, one letter for each square, and [MODS.md](../MODS.md#a-map-of-your-own)
says how it is written.

![A made-up map on the Maps page, with a town chosen](images/14-map.png)

## From nothing to a land you can walk on, in ten minutes

This is the quick way, with a land that is made for you. You can also [begin with an empty sea](#from-an-empty-sea) and make all of it yourself.

1. **Make it.** On the start page press **New map…** and give the mod a name. (In a mod you have open, go to **New in this mod › Maps** and press **Make a new map…**.)
   Type a name for the map, choose **An island, ready made**, and press **Another shape** until you like the picture. Leave the other
   answers as they are and press **Make the map**. You have a land with a harbour, a town inland, and a road between them.
2. **Walk on it.** Click the mark of the harbour, then press `T`. (That is the button **Try at its gate**, further down in the panel: turn the wheel over it.) The game starts
   there: follow the road to the other town. Then come back to the Workshop.
3. **Paint a wood.** Press **Paint the land** and turn the wheel over the map until you see the squares well. Choose **Woods**, make the brush **5** wide, and drag beside the
   road. If you do not like it, **Undo** (Ctrl+Z) takes the whole stroke back.
4. **Let a river flow.** Choose **Small river** and drag from the hills to the sea, across the road. Where they meet there is a **bridge** by itself. Press **Done painting**.
5. **Put a village there.** Press **+ Place…**, choose the village, and click its square. Give it a name in the panel.
6. **Lay a road to it.** Press **Paint the land** again, choose **Road** and then **Line**, and drag from the village to the road. Press **Done painting**.
7. **See it all.** Click the mark of the village and press `T` (or **Try beside it** in its panel). It saves the mod and starts the game a few steps from the village.

That is a land. From here on it only grows: more towns, [ships](#putting-down-moving-taking-out), [stories](#stories-on-your-map), and
[tiles of your own](#tiles-of-your-own) if you like to draw.

### From an empty sea

1. **Make it.** Press **New map…** or **Make a new map…** as above, type a name, leave **Empty sea** chosen and press **Make the map**. The whole map is sea, and the brush is in your hand with
   **Plain** on it.
2. **Paint an island.** Hold the left button and draw on the sea. You can also draw only its coast, all round, then choose **Fill** and click inside.
3. **Put down two towns.** Press **Put down a town** in the line above the map, click a square near the coast, and give the town its name in the panel. Do the same once
   more. Now you can try your map: choose a town and press `T`.
4. **Lay a road between them**, and paint the woods, hills and rivers, as in steps 3 to 6 above.
5. **Let ships come.** Press **About the map**. Under **Who can come here** you choose the harbour of the game from which ships sail to your town by the sea. A new
   game can begin in your towns already.

![An island painted on an empty sea, with one town; the line above the map says what comes next](images/14-empty.png)

**The line above the map** says what a map still lacks before you can try it, one thing at a time. **Try**, **Check** and **Pack to share…** say the same. Take your time: you
can save an unfinished map, close the Workshop and go on another day. Until it is finished the game leaves the mod out and says why. Your other mods play.

## Making a map

![The page that makes a new map: an empty sea is chosen](images/14-new.png)

* **What is it called?** The name the player reads, 31 letters at most. The map's **code** is made from it (Köln gives `koeln`). Your stories and saved games know the map by its code, so the code stays when you change
  the name later.
* **What is the land to begin with?** Four pictures to choose from.
  * **Empty sea**: you paint the land on it.
  * **Empty grassland**: open land, on which you paint the rest and cut your coast.
  * **An island, ready made**, or **Wide land, ready made** with a coast around: each has woods, hills, two towns and a road. **Another shape** gives the next one, with other
    bays and woods, as often as you like. The Workshop makes up each of these lands by itself. None is taken from the game's own map.

  The edges of the map are sea on all four, so the party never comes to its end.
* **How large is it?** Beside each size stands how many days a party walks across it, and how freely you can paint it. **Small** and **Medium** take anything. A wider map
  can change its land less often along a row: [more on that below](#a-land-has-room-for-so-much). The size is the one thing you cannot change later, so begin rather small: a small
  map is still nine days wide. **My own numbers** go from 24 by 60 to 1200 by 2000 squares.

Only a ready-made land asks the last two questions:

* **Its two towns.** One is a harbour, and the other lies about a day inland. You give each a name. They begin small; you choose their
  size, buildings and shops [in the town's panel](#what-a-town-has) once the map is made.
* **How does the party come there?** By ship from one of the game's harbours, in a new game that begins in your harbour, or both.

![The questions about the two towns of a ready-made land](images/14-new-towns.png)

**Make the map** writes it into the mod. You can try a ready-made one at once; on an empty one you begin to paint. **Undo** takes it out of the mod again, with its files: they go to the Workshop's own folder, under
`put-aside`, and **Redo** brings them back. Once you have saved the mod with the map, its files go there with the next **Save** after the Undo. For a second map press **Another map…**, then **Make a new map…**.

## Bringing a map in

1. Press **Bring in a map I have…** and choose the map's `world.json`. You can also drop the map's folder on the page.
2. The page that opens shows the map as it is, how many towns and places it has, which files are copied, and what the check has to say. Nothing is
   copied yet.
3. It may ask two things. **Its code** is the name of the map's folder in your mod. Stories and saved games know the map by it, so choose it
   well: it stays for good. When no ship sails to the map, it also asks **where a new game may begin**.
4. Press **Bring it in**. The files are copied just as they are, and **Save** writes the map into the mod. If a file cannot be copied, nothing is:
   the page says which one, and the mod is as it was.

Bring in only a map that is yours, or that you may use. A map with mistakes can come in too: the page shows each mistake at its place, and you mend it from there.

**Undo** takes a map you brought in out of the mod and leaves its files in the mod's folder, under `world`, with all you changed in them. The page then offers them
with **Use it**. A mod may have several maps: **Another map…** makes or brings in the next, and the list at the top changes from one to the other.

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
* A town: [**what it has**](#what-a-town-has), its ships, and a line of yours read at its gate.
* A place: **what it is**. A village, a mine or a monastery does what the game's own do.

**As the file has it** shows its lines in the file. You may write there too, and **Use this text** puts it into the map. **Open world.json** opens the
whole file in your text editor.

With nothing chosen (or with **About the map**), the panel tells about the whole map: its name, who can come here and how, **where a new game begins**, which
of the game's quests run here, the small map the player sees with F6, and the map's files. More of that is [below](#the-story-of-the-map).

In a narrow window the panel lies over the map and comes when you choose something, and the map moves aside if it must; **×** or Esc closes it.

## What a town has

![The panel of a town, with its buildings and shops](images/14-town.png)

A new town is a small one. In its panel you make it what you want. Point at a word to read what the player gets from it.

* **How large it is**, from a small town to one of the greatest cities. Prices, tolls and pay go by it.
* **Who rules it**: its own council, a lord's bailiff, or a lord you name.
* **Its fair**: the month in which a yearly fair fills the market, or none.
* **Buildings**: a tick for each. Beside it you can give it a name of its own. The marketplace, the main square, the church and the inn are in every town, so their ticks stay. Its
  lord needs a seat: the last of town hall and fortress stays too. The **harbour** is ticked while ships sail from the town: choose them under **Ships**.
* **Shops**: a tick for each, and how good it is, from poor to superb. The number beside it is the exact one, if you want it. The goods merchant, the
  artificer and the clothmaker are in every town.

The game's menus offer a few more without asking, so they have no tick: foreign traders, the pharmacists, the banks of the Fugger and the Medici, and the Hansa's
hall are at every market. A physician and an alchemist are in the crafts' streets, though not always in a smaller town.

**Take over from a town of the game…** sets all of this at once as it is in one of the game's own towns. The list says how large each is, what it has and which shops it
lacks: type "harbour", "university" or "no bowyer" to find one. You can change everything afterwards. Its names are not taken.

A game saved in a town goes on there when you change what the town has.

## Putting down, moving, taking out

| To do this | Mouse | Keys (click the map first) |
|---|---|---|
| A new town | **+ Town**, then click its square | then the arrows and Enter |
| A new village, castle, mine… | **+ Place…**, choose its kind, then click its square | then the arrows and Enter |
| Move one | choose it, then drag its mark | `M`, the arrows, Enter |
| Move a town's gate | close up, drag its sign, the small **gateway** under the town | `G`, the arrows, Enter |
| Ships between two towns | choose one, drag from the **anchor** beside it to the other | `S`, Tab to the other, Enter |
| A border with another land | **+ Border**, click its square, then the square on the other land | then the arrows and Enter |
| Take it out | **Take it out** in its panel | Delete |
| Let go without a change | right button | Esc |

While you hold something, its mark goes with the pointer. **Green** says it can stand there. A **white cross on red** says it cannot, and the line under the
map says why: the sea, the edge of the map, or a neighbour so near that the party would never come to one of the two.

Only the mark you have chosen can be dragged, so moving the map never moves a town by mistake. The right button on a square offers the same things for that
square.

A town brings its ground and its gate with it. The line under the map tells when it would lie on a road or a small river. Set it down there for a moment and
move it on, and what it lay on comes back; the page knows that until you close the Workshop. Where a town stood from the beginning, the land around closes the
gap. Roads you [paint yourself](#painting-the-land): a town you have moved needs one to its new gate.

**Ships** between two towns sail both ways; the list in the panel says so, and there you can have them sail one way only. The map shows them as dashed lines,
with an arrow when there is no way back. **Ships to the game's lands…** gives a town a passage to one of the game's harbours, and that is how the party comes
to your map. Ships from one harbour can sail to four others at most.

**Borders** let the party walk from one land into another. Press **+ Border** and click a square of your map. The page then asks **Where does the border lead?** and shows the other land:
the game's own, or another map of your mod. Click the square there and press **The border leads here**. Dark squares cannot be picked: water, or the ground of a town or place.

![A border with another land: its sign on the map, and its panel beside it](images/14-border.png)

* The sign with the red flag stands on both maps. Drag it, or press `M`, to move that side. **Go there** shows the other side, and **Another square…** leads the border elsewhere.
* The yellow square is where the party comes out. It is never on the border itself, so nobody is sent straight back.
* **The border is marked** puts a small red pennant on both squares for the player, or a picture of yours. Without the tick the player finds the border by walking onto it.
* **What the player is asked here** is a small card with two lines, cross or stay, drawn as the game shows it. Its words are the game's own until you write yours, and so is its
  picture. The card of the way back is folded in below.

A town or place that one of your stories names is not taken out: the page says which one names it. Take it out of the story first.

A map needs two towns before it can be played. You may take out the last ones all the same, to put others in their place: the line above the map then says
what is missing.

Two towns or places may have the same code by mistake, when one was copied by hand in the file. Choose the one that is to have another, and press **Change the
code…**: only that one changes. Where ships or stories name the code, the page asks which of the two they mean.

**Undo** takes back one step at a time. Nothing is written before **Save**, and then only what you changed: your own order of words, your comments and your
line ends stay as they are in both files.

If you change the map's files in another program while the page has changes that are not saved, it asks which to keep: **Keep mine**, or **Read the files
again**. Until you choose, Save leaves the files alone.

When a file cannot be read for a moment, because another program has it open or moved it, the page says so and goes on showing the map as it was. When a file
cannot be written, Save says which one, and leaves the map's files as they were: close the other program and save again.

## Painting the land

Press **Paint the land** (`P`). The brushes stand above the map, each with a picture of its land: your own tiles where the map has them. Choose one and drag. You see the
land as the player will, joined to what lies around it. **Done painting** or Esc ends it.

![Painting the coast of a made-up map with the sea, made-up tiles](images/14-paint.png)

| To do this | Mouse | Keys (click the map first) |
|---|---|---|
| Choose a brush | click its picture | `1` to `9` for the first nine, `R` for the road; Page Down and Page Up go through them all |
| Paint | drag | the arrows, then Enter; or Shift and the arrows, until you let go of Shift |
| A wider or narrower brush | **1** to **7** | `W` and `N`; or `]` and `[` |
| Take up the land under the pointer, the very kind | right click | `I` |
| A line from one end to the other | **Line**, then drag; or click from bend to bend | `L`, then Enter at each bend; Esc ends it, `B` takes the brush again |
| Fill a whole stretch of one land | **Fill**, then click in it | `F`, then Enter |
| Move the map | drag with the right or the middle button | the arrows, to its edge |

White lines on the map show the very squares the brush will paint. Everything you paint before you let go of the button is one step of **Undo**, and so is each line and each
fill.

* **Natural edge** gives a coast or a wood bays and points of its own. It is on for brushes of three squares and more. Without it the brush is round.
* **Roads** and **small rivers** are one square wide and have no gaps. Where a road crosses a river there is a **bridge** by itself, also where a ford was; the
  page says how many it made. A road drawn along a river goes a little beside it, so that it does not become a row of bridges. For a **ford**, click that brush on the
  river. The sea has no fords and bridges, and a road ends there.
* **Leave roads and rivers** lets a wide brush go round them, great rivers too, so you can put a wood on both sides of a road at once.
* Some lands come in several kinds, two sorts of light woods for one. Only squares of the same kind join, so the brush goes on with the kind it begins on or beside. The small
  arrow on its picture keeps it to one kind, and says how slow the party is there.
* **Town ground** makes a town larger, or smaller with **Take away**. It must touch the town, and reaches four squares and four rows from the town's own square: from
  further off it would lead nowhere.

The brush never spoils what stands on the land. It goes round the ground of a town. With the sea or a great river it also goes round every town and place, the square where the party
comes out of a gate, and the spots of your stories; and the spot of a quest stays free land, without a river or town ground. Those squares turn **red**, and the line under
the map names them. When your water cuts a town or place off, or leaves a harbour dry, the page says so at once and marks it: it asks the same check as the panel, which starts
where the party arrives and knows the ships. On a very large map that takes a second.

On a wide map each row has [room for so many changes](#a-land-has-room-for-so-much) from one land to another. When you begin to paint, the line under the brushes says how many more
its fullest row can take. Rows with room for only a few more have a **yellow** mark at the left edge of the map, and rows with room for none a **red** one. The line under the map
says it too while the brush is on such a row. The brush leaves a full row as it is and marks the squares it left **red**: paint long stretches of one land there.

Only the letters you paint change in the land's file. Its other letters and its line ends stay as you wrote them, and `world.json` is not touched.

## Stories on your map

Once your mod has a map, the card editor and the quests know its towns and places. A card is made as always (chapters 4 to 6); these are new:

* **A place in a sentence** ("the party is at …", "the standing at …", a state that begins at …) is a button. It opens the names of one land at a time,
  with the lands at the top and a search. When the name you type lies in another land, a line says in which, and a click goes there. **On the map…** shows that land, and you click the place. A place that has no code yet gets one as you pick it.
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
  The game itself never takes away a village that your story names or that a running quest leads to:
  * the dragon does not burn it;
  * a brew that explodes at its inn only leaves a bad smell;
  * no witch cult holds it (one that was lost before stays lost).
* **Who can come here** says from which harbours ships sail. **Only once…** keeps them away until a condition holds, such as a quest done: until then the docks
  at home have no line for your map. A second condition is another way to open the passage: one that holds is enough. A crossing is like any voyage of the
  game, with the game's own fare, days and dangers. **Try the crossing** starts the game at the docks at home, with the passage open.
  Borders are listed there too, and **Only once…** closes them in the same way: until then the square is plain land without a mark.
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

A tile's picture is four wide to three high. Its ground is a **diamond** at the **foot** of the picture, as wide as the picture and reaching down to its lower edge; its
middle is a little over two thirds of the way down. The room above is for what stands on the ground: a tree or a roof may reach up out of the diamond. Leave the rest
see-through. Fill the diamond to its edge, or a little over it: the squares in front cover what is too much, and what is too little shows as a gap.

* **One picture**: drop a PNG on one of the sixteen, or choose it and press **Choose a picture…**. It has 16 by 12 pixels at the least; 64 by 48 is a good size.
* **Several at once**: drop them anywhere on the page. A picture that has the name of a tile goes to its place by itself.
* **A whole sheet**: drop it on the page, or press **Choose a whole sheet…**. The folder of a [picture pack](../PACKS.md#the-travel-map) can be dropped as well.
  A place you leave clear (see-through) on a sheet stays the game's own; one with anything on it is yours, the ground as well. On a sheet for one season a clear
  place shows your own picture for all the year, and the game's only where you have none.
* **A sheet to draw on…** saves an empty sheet with a thin line round every tile, and round its diamond, which lies where the game's own tiles have it. It has none of the game's pictures on it. In your drawing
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

Mend it here on the map, the land with [the brushes](#painting-the-land). When the land cannot be read at all, mend its file in your text editor: save it and come back
to the Workshop, and the page reads it again by itself. After each change the page checks the map anew, a moment later.

## Trying it

* **Try at its gate** starts the game before the gate of the town chosen, and **At the docks** where its ships are.
  Each ship sails every third day, so the docks begin on the first day from 24 May on which one does; the words under the buttons name it.
  A day you choose yourself stays.
* **Try beside it** starts the game on the map, a few steps from the place chosen.
* **Try it from here** and **From the other side**, in the panel of a border, start the game a few steps from it.
* A click with the **right button** on any square starts the game there.
* **By day**, **At night** and **On another day of the year** say when. The land looks different in winter.
* **Try the crossing**, in the map's own panel, starts at the docks at home from which ships sail to it,
  on the first day from 24 May on which the ship sails.
* The Try of a **card** starts at a town or place of your map too: choose it under **Where**. A line, a meeting or a date that counts only on your map starts there by
  itself. For a quest you may choose where it leads, in any land.

A map with mistakes cannot be tried: mend them first. A map also needs the **Fixed** or the **Restored** rules: with Original or Faithful the game has
only its own lands. What every Try does is in [chapter 10](10-trying.md).

## A land has room for so much

The game has only so much room for each row of a map. A long row of one land takes some of it, and so does every change from one land to another, such as the edge of a wood. What lies
across the row takes two of them, one where it begins and one where it ends: a river, a road, a wood. So the wider the map, the fewer changes fit in a row:

| Squares wide | What a row can take |
|---|---|
| up to 210 | anything: it is never full |
| 320, about the game's own map | about 160 changes of land |
| 600 | about 120 |
| 900 | about 80 |
| 1200, the widest the Workshop makes | about 30 |

How many rows a map has makes no difference. A land has at least 24 squares across and 60 rows, and at most 2000 rows. A map made elsewhere can be up to 1470 squares wide, but then
hardly a coast fits on it.

The format reference: [MODS.md](../MODS.md#a-map-of-your-own).
