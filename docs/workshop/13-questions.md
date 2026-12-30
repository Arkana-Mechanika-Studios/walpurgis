# Questions and troubles

These are the things people tripped over while making their first mods with the Workshop, each with its answer. The
first dry runs of the tutorial found most of them, and many are fixed in the Workshop since; the answers say what you will
see now. A history of the fixes is in the
[rough spots of the 1.3 tutorial](../workshop-releases/1.3.0-tutorial-rough-spots.md).

## Starting

### The buttons on the start page are grey.
The Workshop does not know your game yet. Press **Choose the game folder…** and pick the folder that holds `DARKLAND.EXE`.
Hover a grey button: its tip says why it is grey.

### Try says the game's program is not there.
The Try starts the game's program from the folder the Workshop folder is in. Unzip the Workshop into the game's `Walpurgis`
folder, beside the program ([chapter 1](01-getting-started.md)). The message names the place it looked.

### I opened the example and it looks empty.
The example opens as a **copy** in your `mods` folder, so your changes never spoil the original. Click **Story › Cards**
and the **▦ Story map** tab to see its story.

### Where do I change my mod's name, description or author?
**…** menu › **About this mod**, or on the Overview under **About this mod**. Press **Save these now**: those five values are
saved at once, not with Ctrl+S, and Undo does not take them back.

### I closed the Workshop without saving. Is my work lost?
Not without a question: when a mod has changes not saved, the Workshop asks **Save the changes to …?** before you leave it. Only
**Don't save** loses them. See [chapter 2](02-mod-window.md#leaving-a-mod).

### The Workshop stopped with a mistake of its own. Is my work lost?
No: it puts the mod aside first, with the changes not saved, and offers it at the next start. The last ten copies are in the folder
`put-aside` of the Workshop's own folder. See [chapter 2](02-mod-window.md#when-something-goes-wrong).

### Can I see a finished story?
Yes. On the start page, under **Learn from an example**, open **The Grey Keep**: a whole storyline with three quests, a dungeon, a castle on the
map and a siege. [Chapter 6](06-quests-state-ways-in.md#a-whole-storyline-the-grey-keep) says what to look at.

## Cards and pages

### The Cards page says the mod has no card yet, and nothing else.
A mod with no card shows the empty **Story map** with a big **New card** button in the middle. Press it.

### My card is never shown in the game.
Nothing leads to it. Open its settings (**⚙ Card settings**); **Where the player finds it** says so in a warning colour.
Add **A line on a menu**, **+ Met on the road**, **+ At a spot on the map** or **+ On a date**, or lead to it from another card ([chapter 4](04-story-map.md)).

### My card should come on its date, and does not.
It waits until the party is free: at a place's menu, on the travel map, or lodging; never in the middle of another card or a battle.
Look at its sentence: where must the party be, how long may it still come, and does its **Only if…** hold? In a game you began
before the card had its date, a day already past this year comes next year. **▶** beside the date starts the game on the day.

### My city state does not show.
Look at **Begins** on its form (**Story › City states**): a card must begin it, at the city the party is in, and its days must not be
over. A village the game's own story has changed shows no state. **Try this menu** shows the menu with the state on.

### Why do my choices start with three dots?
In the game a choice continues the sentence the page asks. Keep the dots so it reads as one. The same goes for a line on a
menu.

### Can I drag a card's arrows to another card?
Drag from a choice's ● to a box of the same card. To lead to another card, press **Leads to** and pick one under **Another card of this
mod**, or type a number under **Any of the game's cards, by number**.

### Another mod has a card 366 too.
That is no trouble: each mod's numbers are its own, and both cards play ([chapter 11](11-check-pack-share.md#the-order-of-mods)).

### My card on arriving at a city leaves the party outside.
A card shown on arriving must let the party in. Press **Leads to** and pick **into the city (the gate, by day or at night)**
([chapter 5](05-storyboard.md#joining-pages-leading-somewhere)).

### A text still says "Write what the party sees here." or "...write the choice here." (or a quest, an encounter)
That is the editor's placeholder. **Check** lists each one as a warning with a click to it, and **Pack to share…** asks
before it packs. Write your own. The same goes for a quest's title and journal words, and for an encounter with no terrain chosen.

### A letter in my text is refused.
The game's fonts hold printable plain letters only (no curly quotes, no accents). The drawer says which letter. Use the plain
ones.

### The preview shows every choice, but the game left one out.
A choice with a condition (**Shown only if…**) is left out in the game when the condition fails. The preview says how many
of the page's choices have a condition.

### `$ItemName` names the wrong item.
In a mod's card, `$ItemName` is the item the page's own effect gives or takes. Put the effect on the same page as the text.

### Why does my page need a Title, and what is "Make it safe"?
It is the page's name in the Workshop, never shown to the player, and the name a translation's text keys are made from. Use
letters, digits, `-` and `_`. If you type a space or another sign, a warning says a translation could not use it, and **Make it
safe: …** replaces the title with the nearest one that works. **Check** lists such titles as warnings.

## Saved games

### What is "Saved games" in a card's settings?
The game's own card that a saved game reopens at, when it was saved during your card. Saved games keep the 1992 format, so a
game saved on your card must name one of the game's cards, and it loads without your mod. The Workshop sets it from the way in
(a line at the gate gives the gate, an encounter gives the travel map). A grey line says why. **Change…** picks another place.

### I loaded a game saved with my mod, without the mod. My item is something else.
That is right: the saved game holds a **stand-in**, the plain game item of your item's kind. Load it with the mod and your
item is back. The item's page has **Load a saved game without the mod** and **…with the mod** to see both.

## Items and shops

### The new item is not in the shop I tried.
A shop's stock **by chance** is drawn once for each game, so a shop that has it in one game may not in another. Use the **Sold
in:** line on the item's page: it lists the cities whose shops stock it in *this* game, and **Carry it to the …** starts in
such a shop. A city button only chooses the city; press the **Carry it to…** button to start.

### Why are some kinds of shop ticked for me?
Choosing **By chance** ticks every kind of shop that deals in this kind of item. Untick the ones that should not sell it.

### My item's id lost its apostrophe.
The id is made from the name with apostrophes left out (*Pilgrim's staff* is `pilgrims-staff`). It is only the id.

### A number box does not take my number.
A number box keeps what you typed when you press **Enter**, or when you click somewhere else. A small **↵ Enter** inside the
box says it is not kept yet. A red box is a number the game would refuse; the line under it says why and gives the range.

### A "Give an item" has no item.
The picker starts on **Choose an item…**: nothing is chosen for you. Press it and pick, from **This mod** first or **The game's**.
**Check** warns about each one.

## Enemies

### In the battle, the grade word of my enemy did not change.
The word on the game's equipment screen grades the enemy's edged-weapons skill (bows after a missile weapon) in steps of 20
points. It is not the gear's quality or your party's skill, and Expert difficulty shows none. See
[chapter 7](07-new-things.md#enemy-types).

### Two enemy types, one mod, different numbers: only one plays.
Enemy types of one kind share a sheet, so only the last value for a field plays. **Check** warns about it.

## Changes

### "Change many" changed more than I expected.
It changes one field of every record in its list, and, for enemy types, the sheets they share. The dialog's table shows each
record, **Now** and **After**, and says when it reaches more than it lists, before you press **Apply**. **Undo** takes the
whole thing back at once.

## Pictures and sounds

### My picture looks squeezed or stretched.
The game stretches a picture over the card. Make it 16:10; **1280 by 800** is the advised size ([chapter 9](09-pictures-sounds.md)).

### My picture is missing in the game.
A card whose picture cannot be loaded shows the fallback you chose under **If the picture is missing, show**. Check the
file: the Pictures page lists any problem.

### My place's picture is a block on the map.
Its background is not transparent. Save the PNG again with a see-through background, 16 by 12 pixels
([chapter 7](07-new-things.md#a-picture-of-your-own)).

## Trying, checking and packing

### The Try starts the game but I do not see my line.
The line shows after the menu's own lines, and by day or night as you set it. A line with a condition does not show until
it holds: use **Try from this page…** to start with the values, quests and items it needs. The docks, the
fortress, the town hall, the university, a monastery and slums are only in some cities; the **▶** beside the line starts in
one that has the place. When the menu says "(more choices ...)", the line may be on the next page.

### The Try's saved game says a strange date.
A Try starts on 24 May, the first day a new game may start on.

### A Try cannot show a line that asks for an item or a quest.
The Try buttons of a card's line and encounter start with what you chose under **Try from this page…**, so choose the item
or quest there first.

### Check says everything is fine, but my card is unfinished.
Check reads what the game needs. It does warn about placeholder texts and an item left unchosen. It cannot know your story is
complete: play it once from the way in.

### Pack made the zip beside my mod's folder.
That is where it goes: next to the mod's folder, normally the game's `mods` folder. A folder of the same mod wins over its
zip when both are there. **Show in folder** on the **Packed** panel opens it.

### Where do the saved games of my tries go?
To the Workshop's own folder (`workshop-data`, under `try`), never your own saved games.

## Quests

### I made a quest: where do I write its title and journal?
On **Story › Quests and state**. The **Quests** block has a **Title** box and a box for each journal entry; **+ Add a journal
entry** adds a step. Boxes still holding the editor's words are amber, **Check** warns about them, and **Pack to share…**
asks before it packs.

### My quest leads to a spot on the map, and nothing happens there.
A spot is empty until a card waits at it. Open that card's settings, *Where the player finds it › + At a spot on the map*, and choose
**the spot of** your quest in the sentence ([chapter 6](06-quests-state-ways-in.md)).

### Can my mod add a village, or a city?
A village, a castle, a cave, a ruin, and a town made of your cards: yes, under **New in this mod › Places** ([chapter 7](07-new-things.md#places)). A
whole new city with the game's shops and menus: no.

### My new place is not on the map.
Look at **When it is there** on its page: while its condition does not hold, the place is hidden. A village alone is also small on the map,
like the game's own: look for its roofs, or give it another picture.

### Can my mod start the game's own war?
No. Bringing the game's own war back belongs to the [Restored](../RESTORED.md) rules, not to mods.

## Help

### "Show me how" opens a chapter of this guide.
On the Story map it opens [chapter 4](04-story-map.md); on a card's storyboard, [chapter 5](05-storyboard.md). "Modding
guide" in the **…** menu opens the guide's [front page](README.md).

### I want every detail of a field.
The format reference: [MODS.md](../MODS.md) and the files of [docs/modding](../modding/README.md).

### I found a bug.
**…** › **Report a problem…** gathers a zip with what is needed. You attach it to the report form yourself. Nothing is sent
by itself.
