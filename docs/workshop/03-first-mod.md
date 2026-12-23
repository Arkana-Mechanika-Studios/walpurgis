# Your first mod in 15 minutes

In this chapter you build a small mod from nothing. It adds a little shrine on the road before a city's gate. An old
pilgrim sits there. If you drop a coin in his bowl, he gives you a gift: a walking staff that exists only in your mod.

You will make:

* a **mod** (the folder the Workshop keeps everything in),
* one **card** (one story event) with two pages and two choices,
* a **picture** for the card,
* a **line on the city gate's menu** that takes the player to your card,
* one **new item**, the pilgrim's staff, that a shop may sell too,

and then you will **check** it, **try** it in the real game and **pack** it into a zip to share.

You need the Workshop and your own copy of the game. If the Workshop does not know your game folder yet, or you have not
started it before, read [chapter 1](01-getting-started.md) first. The finished mod looks like the bigger example that
comes with the Workshop, [the wayside shrine](../mods/wayside-shrine/mod.json). You can open that example any time from
the start page to compare.

A few things to know before you start:

* **Nothing is lost by trying.** Every change is one step you can take back with **Undo** (Ctrl+Z).
* **Save** (Ctrl+S) writes your work to disk. **Check**, **Try** and **Pack to share…** all save for you first.
* Text boxes keep what you typed when you leave the box (click somewhere else) or press **Enter**. Number boxes too: while
  what you typed is not kept yet, a small blue **↵ Enter** shows inside the box.
* Use the plain letters of a keyboard in the texts of your cards (no curly quotes or accents). The game's fonts are small
  and the Workshop will tell you if a letter cannot be shown.

## Part 1: Make the mod

**1. Open the start page.** When the Workshop starts it shows two doors: **Translate the game** and **Make a mod**.

![The Workshop's start page with its two doors](images/03-start-page.png)

**2. Press New mod…** in the **Make a mod** door. (With a mod already open you find the same thing in the **…** menu
at the right of the toolbar.)

**3. Fill in the small form.**

* **Name**: type `My little shrine`. This is the name players see in the launcher's Mods tab. You can change it later:
  **…** menu › **About this mod**, or on the Overview.
* **Id (the name of the mod's folder)**: the Workshop proposes `my-little-shrine` as you type the name. Leave it. The id
  is how cards and saved games know your mod, so once you have shared a mod you should never change its id.
* **Made in**: the game's `mods` folder is already filled in. Leave it.

The form says in grey which folder it will make. If something is wrong (an id that is too short, a folder that is not
empty) a red line under the form says why, and **Make the mod** stays grey.

![The New mod form, filled in](images/03-new-mod-form.png)

**4. Press Make the mod.** The mod window opens on the **Overview**.

**5. Look around once.** You will use these places all the time.

* The **header** at the top shows where you are (*Mods › My little shrine*), how many changes are not saved, and the
  toolbar: **Save**, **Undo**, **Check**, **Try in the game ▾**, **Pack to share…** and **…** (the rest).
* The **sidebar** at the left lists the parts of your mod in four groups: **Story** (*Cards*, *Quests and state*, *On the
  road, at gates*, *City states*), **New in this mod** (*Places*, *Items*, *Saints*, *Enemy types*, *Potions*), **Changes to the game** and
  **Pictures and sounds**. The number beside a part says how much your mod holds there.
* On the Overview, **To do before sharing** says what is missing. Right now it says to add something (the game plays a
  mod only when it has a card or changes a record) and that the description and author are still to be written. You will
  do both.

![The Overview of a new mod: header, sidebar and the to-do list](images/03-overview.png)

## Part 2: Your first card

A **card** is one story event: a scene with some text, a picture and choices. The cards live under **Story**.

**6. Click Cards** in the sidebar, under **Story**. A mod with no card shows the **Story map**, the board that will show
every card of your mod at once, still empty. In the middle it says *The mod has no card yet. A card is one story event:
press New card to start one, or copy the shape of one of the game's.* and a big **New card** button waits under it.
(You will see the map filled in part 5.)

**7. Press New card** and choose **A new, empty card** in the little menu. (The other choice, *Copy the shape of one of the
game's cards…*, is for later.)

![The empty Story map with its big New card button](images/03-no-cards.png)

The Workshop gives the card the first free number, 366, and opens it as a **storyboard**: a board with a box for every
page of the card. You see one box (the card's first page, marked **▶ Start**), the card's tab at the top, a tile
**✎ Picture** at the top left and, at the bottom, the bar **Add a page — drag onto the board:**. The first time, a blue
strip explains the board. Press **Got it** to hide it for good.

![A new card's storyboard: the tab, the first page and the Add-page bar](images/03-first-card.png)

## Part 3: Build the storyboard

**8. Click the box of the first page.** A **drawer** opens at the right. This is where a page is written.

**9. Write what the player reads.** In **What the player reads**, replace the placeholder with:

```
A little shrine stands by the road before the gate of $PlaceName. An old pilgrim sits beside it, a wooden bowl at his feet.
What will you do?
```

Leave the box by clicking elsewhere. The box on the board and **The page as the game draws it** at the bottom of the
drawer both show your new words.

Did you notice `$PlaceName`? A **`$`-word** is a word the game fills in when the page is shown. `$PlaceName` becomes the
name of the city the party is in. Under the text box the drawer explains each `$`-word you used, and below it, **Put in a
$-word (the game fills it in)** offers a button for each one the game knows: press one and it goes in where your cursor
was. In the preview the Workshop shows an example name in its place.

![The page drawer with the text and the row of $-word buttons](images/03-page-drawer.png)

**10. Give the page choices.** Under **Where it leads**, press **+ Add a choice**. The page now has a first choice and
becomes a page *with choices*: its box on the board grows a row, with a round **handle ●** at its right edge, for each
choice. (The Workshop says *choice* everywhere, as the player sees it. In the files of a mod, `mod.json`, the same thing is
called `"options"`: you will meet that word only if you open them.)

The new choice is open in the drawer. In **The player reads**, write:

```
...drop a groschen into the bowl.
```

The three dots at the start are how the game's own choices begin: they continue the sentence "What will you do?".

**11. Add a second choice.** Press **+ Add a choice** again and write:

```
...nod and walk on to the gate.
```

A new choice leads *back where the party came from* ("⟲ back where the party came from" on its row) and this one should,
so leave it alone. When the party leaves your card this way it is back at the gate.

**12. Add the page the gift comes on.** At the bottom of the board, the bar **Add a page — drag onto the board:** has one
chip for each kind of page: **Text**, **Choices**, **If…**, **Skill test**, **Chance**, **Battle** and **Dungeon**. Drag the **Text**
chip onto an empty place of the board, to the right of your first page. (A click on a chip adds the page too, but a
drag puts it exactly where you let go.)

A new box appears and its drawer opens. In **Title (for you only)**, type `gift` and press **Enter**. The title is the
name of the page for the Workshop alone: the player never sees it. In **What the player reads**, write:

```
The coin rings in the bowl. The old man smiles and presses a gift into your hands. "May the road be kind to you, friends."
```

(You will add `$ItemName` to it in part 6, once the item exists.)

**13. Link the first choice to the gift by dragging.** Press the mouse on the **handle ●** at the right end of the first
choice's row, drag over the **gift** box (it lights up) and let go. An arrow now runs from the choice to the page. Open the
choice in the drawer: under **Leads to** its button now says *the page "gift"*. (That button opens a list of every other
place a choice may lead, such as another card, if you prefer picking to dragging.)

If you let go on empty board instead, the Workshop makes a new page there and links it. If you change your mind while
dragging, press **Esc**.

**14. Make the choice cost a groschen.** Open the first choice in the drawer (click its header; click again to fold it).
It has small buttons under it:

* Press **Shown only if…** and pick **The party has an amount of money (else the choice is greyed)**. A sentence appears,
  *the party has at least 1 groschen*. That is what we want.
* Press **Add an effect**, then **Money and time**, then **The party gets or pays money**. A sentence appears, *The
  party gets 1 groschen*. Change **gets** to **pays** in its first list.

Now the choice only shows to a party that can pay, and paying takes the coin.

![The storyboard: the first page linked to the gift page, and the first choice open in the drawer](images/03-choices-linked.png)

![The same choice with its condition and its effect, written as sentences](images/03-choice-effects.png)

**15. Take a look.** Press **Fit** (bottom right of the board) to zoom to the whole card. Each box shows its whole
text. A line leaves each row: to the gift page, or a small pill for the ways that leave the card.

## Part 4: Card settings

**16. Press ⚙ Card settings** at the top right of the card. A drawer with the card as a whole opens. (A card's settings
change how it is found and shown; most of the time you never need them, but this card does.)

![The Card settings drawer](images/03-card-settings.png)

**17. Name in the list.** Type `The shrine at the gate`. This is the card's name in the Workshop's tabs and map. Only you see it.

**18. Picture.** Press **Choose a picture…**. The drawer shows a picker:

* **This mod's pictures**: *No picture*, then every picture in your mod (none yet), then **Use a picture of my own…** to take
  a PNG file from your disk.
* **The game's pictures**: a grid of thumbnails, drawn from your own game folder.

Click a thumbnail of the game's pictures that you like (a road or a gate fits) and the picture is set. The tile at the top
left of the board and the card's tab show it now. To use your own artwork later, see
[the picture rules in MODS.md](../MODS.md#pictures-picture-of-the-mods-own).

![The picture picker with the game's pictures as thumbnails](images/03-picture-picker.png)

**19. Where the player finds it.** Under **Where the player finds it** the Workshop says, in a warning colour, that nothing
leads to your card yet: the game would never show it. Press **A line on a menu** and choose **The city gate**.

A sentence appears: *A line on the menu of [the city gate] [by day]: [...write the line here.]*. Click into the box of
words and write:

```
...stop at the little shrine by the road.
```

and press **Enter**. This is the line the player sees on the gate's menu, after the gate's own lines. **Show the menu** draws that
menu under it, with your line at the end; **Hide the menu** folds it away. (Do not leave the
placeholder words: players would read them. **Check** lists them as warnings and **Pack to share…** asks before it packs.)

![Where the player finds it: a line on the city gate's menu](images/03-way-in-line.png)

**20. Saved games: nothing to do.** Look at **Saved games**, just below. It already says the card is filed at the city
gate by day, and a grey line explains: *It follows the card's way in: the player comes from the city gate.* The moment you
added the line, the Workshop set this for you. Why it matters: saved games keep the 1992 game's format, so a game saved on
your card must name one of the game's own cards, and it still loads in the game without your mod. If you ever want another
place, **Change…** picks it (hold the pointer over the button to read the reason in the Workshop's words).

Press **✕** at the top of the drawer to close it.

## Part 5: See the whole mod

**21. Press the Story map tab**, the first tab at the left of the card tabs. The Story map shows *everything* of your mod's
story on one board:

* a **green box** at the left, **At the city gate**, is a *way in*: your line, with the words you wrote on its row;
* a box for your **card**, with its picture, its number and its title, and how many pages it has;
* an **arrow** from the line to the card.

![The Story map of the shrine mod](images/03-story-map.png)

Press **Open ▸** on the card (or double-click it) to go back into its storyboard. The tab **Story map** brings the map
back. You can drag the boxes about; the Workshop remembers where you put them.

**22. See where your line is listed.** In the sidebar, under **Story**, click **On the road, at gates**. This page lists
the lines your mod adds to the game's menus (under **Lines on the game's menus**) and the encounters it adds to the road
(**Encounters on the road**; none yet). Each line has its **Try it, by day** button. To add one more way, the buttons
**Add a line…** and **Meet a card on the road…** ask which of your cards, then open that card's settings at **Where the
player finds it**: ways are always made from the card they lead to, as you just did.

## Part 6: One new item

An item that is new in your mod lives under **New in this mod**.

**23. Click Items** in the sidebar, under **New in this mod**. With none yet, the page shows the form that adds one.

**24. Fill in the form.**

* The name box: type `Pilgrim's staff` (20 letters at most). The id the Workshop makes from it drops the apostrophe:
  `pilgrims-staff`.
* **Kind**: the list. The kind decides what the item *is*: a trinket, a tool, a light, an instrument, a mount, a weapon,
  ammunition, armour or a shield. A weapon, ammunition, armour or a shield also has a *category*. Choose
  **weapon · polearm**. The grey line under the list says what that makes: a weapon fought with the Polearms skill.

Press **Add a new item**.

**25. The item's page.** Its top row shows the name, its id and its kind (changeable). Below:

* **Short name**: where the game has little room. Type `Staff` and press **Enter**.
* **Value**, **Weight**, **Quality**, **Rarity**: empty boxes. The grey text beside each says what an empty box means: the
  game's plain item that a saved game holds in its place, and for quality and rarity what the numbers mean. Leave them, or
  type your own numbers and press **Enter** after each.
* **Trade**: whether shops buy and sell it (*as its kind*, *traded*, *not traded*).

**26. Fighting numbers.** A weapon fights with numbers of its own: **Hands**, **Blow time**, **Damage**, **Penetration**,
**Least skill**, **Least strength**, **Full strength** (a missile weapon also has **Reload**). They start as the numbers of
the plain item, here a short spear. To start from another weapon of the same kind, use **Start from** at the top of the
block and pick a game item. Then change what you want. For a gentle staff set **Damage** to `5` and **Blow time** to `45`.
Press **Enter** after each box. A box that is applied has a gold edge; one the game would refuse stays red and the line
under the block says why, with the range (for example *from 1 to 20*).

**27. Shops.** Press the list **Sold in shops** and choose **By chance**. The kinds of shop that deal in polearms are
ticked for you, in plain words (*Artificers' guild*, *Monastery*, and so on; the others stay grey, with the reason on hover),
and a line says so: *Every kind of shop that deals in this kind of item is ticked for you. Untick the ones that should not
sell it.* Untick what you do not want. Leave **Only in these cities** empty to mean every city. A line under it says how
likely a small, a middling and a large city is to have the staff. (**Always in stock** and **Not sold** are the other choices.)

**28. Carry it to the shop.** At the bottom of the item's block, the **Try** row starts the game with the first member of the
party carrying the new item: *Try: the first member carries it at [the shop that sells it] of [a city]* and a button. Under
it, **Sold in:** lists, as buttons, every city whose shops stock your staff *in this game* (a shop's stock by chance is the
same on every visit of one game). Click a city to choose it: that only fills the city box, and a line says so (*A city only
chooses where the Try starts; press the button above to start it.*). The Workshop already picked a city that stocks the
staff. The button says where it will go, for example **Carry it to the Artificers' guild of [the city]**; press it and the
game opens inside that shop. (The first box also offers *the city gate* and your own cards. If no city stocks the staff, a
line says why and which box to change.)

![A new item's page: kind, fighting numbers, shops, and the Sold in line](images/03-new-item.png)

**29. Let the pilgrim give it.** Go back to **Story › Cards**, open the **gift** page, and under **When the page opens**
press **Add an effect**, then **Items**, then **Give an item**. A sentence appears, *Give 1 × [an item] to [the leader]*.
Nothing is chosen for you: the button says **Choose an item…**. Press it. A list opens with a **Search by name…** box, and
under the heading **This mod** your **Pilgrim's staff** comes first, before **The game's** own items. Click it. (A "Give" with
no item chosen is a warning in **Check**.) Then change the text of the page to:

```
The coin rings in the bowl. The old man smiles and presses a gift into your hands: $ItemName. "May the road be kind to you, friends."
```

(Use the `$ItemName` button under the box.) In a card of your mod, `$ItemName` is the item the page's own effect gives.
The line **If the party has no room** under the effect can stay as it is for now ([chapter 5](05-storyboard.md#the-page-drawer)
says what it is for).

![The gift page giving the new item](images/03-give-item.png)

## Part 7: Check

**30. Write about your mod.** Go to the **Overview**. Under **About this mod** type a description (a sentence on what the
mod does) and your name under **Authors**, then press **Save these now**. This is saved at once, not with Ctrl+S, and Undo
does not take it back; the page says so beside the button (*Saved at once, not with Ctrl+S.*). The mod's other changes keep
their own **Save**.

**31. Press Check** in the toolbar. The Workshop saves your mod and reads it the way the game will. When all is well the
status bar at the bottom says that the check found nothing and the game plays the mod. If something is wrong, the
**problems panel** opens at the bottom: each line says what is wrong and where, and a click on it goes there. A red mark
beside **Check** counts mistakes; the sidebar and the boxes of the board are marked too. Fix what it says, press **Check**
again. Texts still holding the editor's placeholder words, and a "Give an item" with no item, show as **Warning** lines
too: the game would play them, so the check does not call them mistakes, but each one jumps to the page to write it.

![After a check that found nothing: the Problems line and the status bar at the bottom say so](images/03-check.png)

A mistake means the game would not play the mod, and **Pack to share…** refuses it. Warnings and notes do not stop you.

## Part 8: Try it in the game

**32. Try the card.** Open the card and press **Try this card** at the top right. The first page opens with a **Try**
panel. It starts the game on this card with the choices you make: the **city** (the place `$PlaceName` shows), where the party
**came from** (the city gate, from your line), and **by day** or **by night**. Press **Play from page "start"**. The Workshop
saves, checks, and the game opens beside it on your card.

![The Try panel in the card's drawer](images/03-try-panel.png)

**33. Try it as a player would.** In the card's settings, under **Where the player finds it**, the little **▶** at the
end of your line starts the game *at the city gate*. Look for your line in the gate's menu and choose it. The first choice
shows only while the party can pay a groschen: choose it and look for the staff in the pack.

![The game, with the shrine's line on the city gate's menu](images/03-in-game.png)

The game's own saved games from your tries go into the Workshop's own folder, not your normal saved games.

**34. Try the item.** On the item's page, press the **Carry it to the …** button of step 28. The game starts inside the
shop of the city in the Try's box that sells your staff, with a staff in the first member's pack too (a shop shows what it
pays for it). The toolbar's **Try in the game ▾** offers the same button while the item is open.

## Part 9: Pack to share

**35. Press Pack to share…** The Workshop saves and checks. If a text is still a placeholder, a panel says **Some texts are
still placeholders** and lists the first few, with three buttons: **Show me** (runs Check, so you can jump to each text),
**Pack anyway** and **Cancel**. Write your own words and press **Pack to share…** again. A mistake in the check stops the
pack, and the problems panel says why.

When all is well, the Workshop makes `my-little-shrine-1.0.0.zip` in the same folder as your mod's folder (the game's `mods`
folder) and a panel called **Packed** shows its size and its path, which you can select and copy. **Show in folder** opens
the folder; **Close** closes the panel. Send that zip to a friend. How a friend installs it is in
[MODS.md, "Playing with a mod"](../MODS.md#playing-with-a-mod) and
[the launcher's Mods tab](../MODS.md#the-launchers-mods-tab).

![The Packed panel after Pack to share](images/03-pack.png)

**Congratulations: you have made a mod.**

## Where to go next

* Add a **Skill test** page between the gift and the choices, or an **If…** page that only the party that carries your staff passes.
  The kinds of page are in [chapter 5](05-storyboard.md).
* Make the pilgrim also appear **on the road** (*A line on a menu* has a sister, *+ Met on the road*) and remember that the
  party has met him, with **state and quests** ([chapter 6](06-quests-state-ways-in.md)).
* Give a party with full packs a page of its own (**If the party has no room**, under the gift's effect), and make your own enemy type for a **Battle** page
  ([chapter 7](07-new-things.md)).
* Change what the game already has, as the prices of the shops, in [chapter 8](08-changes.md).
* Every detail of every field, effect and rule is in [MODS.md](../MODS.md), starting at
  [A card](../MODS.md#a-card), and the files of [docs/modding](../modding/README.md).
* The finished bigger version of this mod is the example [the wayside shrine](../mods/wayside-shrine/mod.json):
  open it from the start page (*Learn from an example*) and look at its Story map.
* For a whole storyline, with quests that lead to one another, a castle of its own and a siege, open **The Grey Keep** in the same
  place. [Chapter 6](06-quests-state-ways-in.md#a-whole-storyline-the-grey-keep) goes through it.

Next: [Story: the Story map](04-story-map.md).
