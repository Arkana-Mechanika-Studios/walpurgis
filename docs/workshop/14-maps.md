# A map of your own

A mod can bring a whole land beside the game's: its own coast, roads, towns, villages and castles. The party sails there from a
harbour of the game, or a new game begins there. The part **New in this mod › Maps** shows such a map, tells you what is wrong with
it, and starts the game on it.

For now the page **shows** a map and changes nothing in its files. The land is drawn in a text editor, one letter for each square, and the towns and
places are written in a second file. [MODS.md](../MODS.md#a-map-of-your-own) says how, with a small example to begin from.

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

What the page has no field for yet, such as `newGame` and `gameQuests`, you write into `mod.json` in your text editor, under `maps`. You may do that
while the mod is open here: the page reads it when you come back, and **Save** keeps it.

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

Click a mark, and the panel on the right tells about it: where it lies, which of the game's cities it is like, where its ships go, how many of its
buildings have a name. Close up, a yellow square on the map shows where the party comes out of a town's gate. **As the file has it** shows its lines in the
file. **Open world.json** opens the file in your text editor.

With nothing chosen (or with **About the map**), the panel tells about the whole map: who can come here and how, which of the game's quests run here, the small
map the player sees with F6, and the map's files.

In a narrow window the panel lies over the map and comes when you choose something, and the map moves aside if it must; **×** or Esc closes it.

## What the check finds

The page checks the map as the game does. A mark with a **red** ring has a mistake: the game would refuse the mod. A **yellow** ring is a
warning: the game plays the map, but something may not be what you want, such as a village nobody can walk to. Choose the mark to read it. The
one you chose has a thick **white** ring.

Some questions can only be asked once others are settled. While a town has a mistake, the page does not say which places can be reached on foot, and
while a file cannot be read at all, it says nothing of the rest: mend the mistakes, and look once more.

**Check** in the toolbar lists the same lines in the problems panel. Click one and the page goes there.

Mend the files in your text editor, save them, and come back to the Workshop: the page reads them again by itself.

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
