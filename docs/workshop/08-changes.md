# Changes to the game

Besides adding things, a mod can change what the game already has: what an item costs, how strong a band of enemies is, how
a saint is reached. These are the **Changes to the game**, and a mod that only changes numbers needs no card at all.

Each kind of record the game keeps has its own part in the sidebar, under **Changes to the game**: items, cities, places,
formulae, saints and enemy types. A part with changes in your mod shows how many (*3 changed*) and a gold mark.

![A record page under Changes to the game](images/08-record-page.png)

## The page

Each part is a list at the left and the chosen record at the right.

* **Search**: type a name or a number to find a record.
* **All** and **Changed**, with a count each, show every record or only those your mod changed.
* **Change many…** (below).
* Each kind comes with a sentence on how a saved game treats it (for example, whether a change reaches a
  game already saved or only new games). Read it before you change a kind.

The chosen record shows its fields, each with a label, a box and a small **?** that explains the field in plain words. Type
a number and press **Enter**; the box shows **↵ Enter** until it is kept. A field you changed has a gold edge and, beside
it, *was 40* and **undo**, which puts that one field back to the game's value. A number the game would refuse stays red, with
the reason and the range (*from 1 to 20*).

Every change is one step of the toolbar's **Undo** (Ctrl+Z), and the whole is saved with **Save** like the rest.

## Changing many at once

**Change many…** changes one field of every record the list shows, by a percentage of the game's value. Search first to
narrow the list (the list is what is changed), then:

![Change many with its preview](images/08-change-many.png)

1. Press **Change many…**. The dialog says **Change [a field] by [N] % of the game's value**, for example *Change Price (pfennigs) by
   +10 %*. It opens on the field and percentage you used last.
2. The table under it, the **preview**, lists each record with its number (**No.**), its name, its value now (**Now**) and
   the value it would have (**After**). A line says *N of the M records change.*
3. Check the list. Press **Apply** (or **Cancel**).

The whole Apply is one step of Undo: one press of **Undo** takes it all back.

Two things to keep in mind:

* Change many reaches the records of the list, and for enemy types it can reach more than it lists, because an enemy type's
  numbers live in a sheet other types share. The dialog says when this happens, before Apply. Read it.
* If two enemy types of one kind are given different values for one field, only the last plays. The check warns you.

## Moving a place on the map

**Places** shows a village's, a castle's or another place's spot on the whole travel map, with a pin on it.

* **Drag** the map to move it, turn the **mouse wheel** (or press **−** and **+**) to zoom, **Whole map** to see all of it,
  **To the spot** to come back to the pin. **Go to a city or a place…** moves the map to a name.
* **Click a square** to put the place there. The line under the map says the square in words. **Dark squares cannot be
  picked**: water, a bridge, a city's ground, the map's edge, an island the party never comes to. The line says which.
* With the keys: the **arrows** move over the squares (**Shift**: ten at a time), **Enter** picks, **+** and **−** zoom,
  **0** shows the whole map, **Home** goes back to the pin.

A city and a dragon's lair do not move; their map only shows where they are. The same map is used wherever your mod puts
something on it.

## Trying a change

While a record is open, a button at the top right of its page tries it, and so does the toolbar's **Try in the game ▾**: an item or a
city at a shop, an enemy type in a battle, a saint at a church, a formula at the alchemy bench, a place in a new game that starts
there. See [chapter 10](10-trying.md).

## Saved games

A change to the game's numbers changes new games and, for kinds the page names, games already saved. The page of each kind
says which. When you hand out a mod that changes records, its description is a good place to say whether a player should
start a new game.

The file format and the full list of fields are in [RECORDS.md](../modding/RECORDS.md) and
[DATA-MODS.md](../modding/DATA-MODS.md).

Next: [Pictures and sounds](09-pictures-sounds.md).
