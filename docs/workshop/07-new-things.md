# New in this mod

Under **New in this mod** you make things the game never had: a **place** on the map, an **item**, a **saint**, an **enemy type**, a **potion**.
Each has its own part in the sidebar and works the same way.

* The page lists what your mod has. At the top of the list, the button **New …** (*New item…*, *New saint…*, and so
  on) shows the form that adds one. A new thing needs a **name**, and what it starts as: a **kind** for a place or an item, one of the
  game's own (its **base**) for a saint, an enemy type or a potion.
* A new thing (a place apart) is the game's thing with your name and numbers. A saved game holds the base, so a game saved with your
  thing still loads in the game without your mod. The mod's cards give, teach or fight the new thing by its **id**.
* **Remove** takes a new thing out of the mod, and **Undo** brings it back. While something in the mod still names it (a card, a quest's
  reward, a condition, another saint's help), it stays, and the Workshop says where it is named.
* Every page has a button that tries the thing in the game ([chapter 10](10-trying.md)). For an enemy type and a potion it is at the
  foot of the page. The toolbar's **Try in the game ▾** has the same one.

## Places

A place is somewhere the party can walk to on the travel map: a village, a castle, a cave, a hermitage, a ruin, or a town made of your
cards. Press **New place…**, type its name, say what it is, and press **Add the place**. Its page asks the rest from top to bottom:

* **Name**: up to 20 letters. The small name beside it (`old-mill:mill`) is what your story and saved games know the place by; it stays the
  same when you change the name.
* **Where**: the whole travel map. Drag it, turn the wheel to zoom, and click where the place stands. Close up you see the land as the player does, in the game's own pictures,
  with your place on it; far out each square is a dot of colour. Dark squares cannot be picked. Under
  the map, *Picked* names the square where the place stands, and a second line the square under the pointer, or why your click was refused. Your other places are outlined in white.
* **What it is**, and how it looks on the map. Choose **one of the game's icons** and click a small picture: they come from your own copy of
  the game, and the player sees them from theirs; your mod holds none. Or choose **a picture of my own** ([below](#a-picture-of-your-own)). Under
  either you see the place at its square on the real travel map, in summer and in winter, just as the game draws it: some of the
  game's icons are half hidden by the land in front of them.
* **On arrival**: a plain page with the place's name, or one of your cards. **Make a new card for it** adds a card and opens it.
* **Its name**: the travel map shows no names, and none for your place unless you tick this. Ticked, the name is written below the place's
  picture when the party is near: 3 squares is proposed, change it if you like. The pictures of the map above show it at once.
* **When it is there**: always, or only while a condition holds, written with the same phrases as a card's. For a mill that burns
  down, make two places on the same square, the mill and its ruin, each with its condition.
* **Try**: **Start a few steps beside it** saves, checks and starts the game on the travel map near the place, by day. Walk onto it.

The page cannot make a whole new city with the game's shops and menus. The game's own quests never lead to your place; your quests
([chapter 6](06-quests-state-ways-in.md)), conditions, city states, cards on a date and spots on the map can. **Take this place out** is refused while one of them names it, and says which.

A player who already has a game under way finds the place there too. A game saved in your place still loads without your mod: the party
stands on the map at that spot.

### A picture of your own

Under **a picture of my own**, click one of your mod's pictures, press **Choose a picture from my disk…**, or drop a PNG file on the form. It is copied into
your mod.

* Draw it **16 pixels wide and 12 high**, one square of the map, on a **transparent background**. 32x24 or 64x48 shows finer drawing in a
  window. A larger picture is made smaller, up to 512x512; beyond that it is refused, with the reason.
* On the map it is tiny: one plain shape in strong colours reads best. Look at the two previews, summer and winter.
* It is always seen whole, on top of the land, and keeps its colours all year.
* If the file is missing in the game, the map shows the game's icon for that kind of place. **Check** tells you before that, and warns when nothing of the
  picture is transparent.

The mark of a card's spot on the map ([chapter 4](04-story-map.md)) has the same choice: **a small red pennant** or **a picture of my own**.

More: [New places](../MODS.md#new-places) and [A picture of your own on the map](../MODS.md#a-picture-of-your-own-on-the-map) in MODS.md.

## Items

An item is anything the party can carry.

![A new item's page](images/07-new-item.png)

### Adding one

Press **New item…**, fill in the form, and press **Add a new item**. The form asks for:

* **Name**: up to 20 letters. The id is made from it (an apostrophe is left out: *Pilgrim's staff* becomes `pilgrims-staff`).
* **Kind**: the kind decides what the item *is*. The list reads like *trinket*, *tool*, *light*, *instrument*, *mount*,
  *weapon · edged*, *weapon · impact*, *weapon · flail*, *weapon · polearm*, *weapon · thrown*, *weapon · bow*,
  *weapon · crossbow*, *weapon · handgun*, *ammunition*, *armour* and *shield*. A grey line under the list says what the
  kind makes: a weapon is fought with a skill, armour protects.

The kind also fixes the **stand-in**: the plain game item a saved game holds in the new item's place. That is how a game
saved with your item still loads without your mod.

### Its page

The item's top row shows its name, its id and its kind (the kind can still be changed). Then:

* **Short name**: where the game has little room (10 letters at most).
* **Value**, **Weight**, **Quality**, **Rarity**: boxes that start empty. Empty means *the plain item's number*; the grey
  text beside each box says what that is. Type your own and press Enter (a small **↵ Enter** shows until it is kept).
  * **Quality** is usually 25; relics and quest items go up to 99. A shop sells an item at the middle between the item's
    quality and its own, so an item of quality 25 is on sale at 39 at most, in the best shops.
  * **Rarity** goes from 0 (common) to 12 (relics). An item of rarity 4 and quality 25, in a shop of quality 25, is on sale
    45 % of the time in a small city and always in the largest. The higher the number, the rarer the item.
* **Trade**: whether shops buy and sell it: *as its kind*, *traded*, or *not traded*.

### Fighting

A weapon, ammunition, armour or shield has a **Fighting** block.

* A weapon shows the numbers it fights with: **Hands**, **Blow time**, **Damage**, **Penetration**, **Least skill**, **Least
  strength**, **Full strength**, and for a missile weapon **Reload**, with an **Animation**. They start as the plain item's.
  **Start from** takes the numbers of another game weapon of the same kind; then change what you want.
* A box that was kept has a gold edge. A box the game would refuse stays red, and a line under the block says why, with the
  range, for example *from 1 to 20*.
* Armour shows its protection; a shield and ammunition say why they have no numbers of their own.

### Shops

**Shops** decides whether shops stock the item.

* **Sold in shops**: *Not sold*, *Always in stock* or *By chance*.
* The kinds of shop that deal in this kind of item are ticked for you, in plain words (*Artificers' guild*, *Monastery*,
  *Marketplace merchants*, *Arms outfitter*, *Pawnshop*, *Stables*, *Castle armoury*, *Road caravans*, and the other
  guilds). A line says so, so the ticks are no surprise; untick any you do not want. Kinds that do not deal in this
  kind of item stay grey; hover for the reason.
* **Only in these cities**: empty means every city.
* A line under says how likely a small, a middling and a large city is to stock it.

### Carrying it in the game

At the bottom of the page, the **Try** row starts the game with the first member of the party carrying the item. See
[chapter 10](10-trying.md). **Sold in:** lists the cities whose shops stock it in a game, as buttons that choose the city.
A shop's stock by chance is drawn once for each game, so a shop that sold it in one game may not in another, and the page says
so.

More: [New items in MODS.md](../MODS.md#new-items).

## Saints

A new saint starts on one of the game's saints, its **base**, and prays as the base does until you give it help of its own.

![A new saint's page](images/07-new-saint.png)

Press **New saint…**, type a name, choose the saint it starts on, and press **Add a new saint**. Its page has four tabs:

* **The saint**: its name, short name, description, the picture of the prayer screen, and the base.
* **Help**: choose **Prays as its base** or **Help of its own**. Help of its own is written in **blocks** (raise a skill for a day, heal,
  standing, protections, gifts), with **If** and **Otherwise** around any part. **Read as a player would** shows the
  result in words, and **Notes** what the check says about it. Without a base, a saint needs help of its own.
* **Who can reach it**: five numbers. A prayer reaches the saint with enough Divine Favor and Virtue; the chance rises with
  both. Empty boxes are the base's.
* **All fields**: everything the saint holds, by its name in the mod's files.

**Pray to it**, at the top right, asks which city, then **Pray at the church** starts the game at its church, the first member knowing the
saint and praying to it.

The game's monasteries and cards never teach a new saint; your cards do, with **Teach a saint**, and test it with **A member
knows a saint**. Saints are numbered from 136 in load order, and 24 new ones fit. Details: [New
saints](../MODS.md#new-saints) and [SAINT-HELP.md](../modding/SAINT-HELP.md).

## Enemy types

A new enemy type copies one of the game's types, its **base**, with **sheets** of its own: copies of the base's sheets, one for
each band, that you give your own numbers.

![A new enemy type's page](images/07-new-enemy.png)

* **New enemy type…**: a name, the type it is a copy of, and the button **Add a new enemy type**.
* Its page lists the sheets with the numbers to change; a box says which sheet the numbers go on (every sheet, or the first,
  second…). Boxes that the game would refuse say why.
* **Fight a band**, at the foot of the page, starts a battle on the road against the new type. Choose how many they are, and which sheet.
* A **Battle** or a **Dungeon** page of a card can name it among its foes, or as a dungeon's leader.
* A mod that gives two types of one kind different numbers for the same field is warned: only the last one plays.

**The battle's E screen.** The game's equipment screen shows armour and weapons with a *grade word* beside them. Read it as
a grade of the enemy's edged-weapons skill (its bows skill after a missile weapon), in steps of 20 skill points: the lowest
word at 0 to 19, the top one at 100. It is not the quality of the gear or the skill of your party, and *Expert* difficulty
shows no word. The Try panel and the enemy's page say this, and show the band of the skills of the sheet.

For battle figures of your own (the drawings of a new type in battle) see [FIGURES.md](../modding/FIGURES.md); the numbers
are in [New enemy types](../MODS.md#new-enemy-types).

## Potions

A new potion is on one of the game's potions, its base: drunk or thrown in battle, it does what the base does, under your
name, formula and grades.

![A new potion's page](images/07-new-potion.png)

* **New potion…**: a name, the potion it is on, and the button **Add a new potion**.
* Its page has the potion's name, value and weight, then its three **grades**: the ingredients, the mystic number and the risk of each.
* **Open the alchemy bench**, at the foot of the page, starts the game at the alchemy bench, the first member knowing its formulae.
* Your cards give or teach it as they do items and saints.

More: [New potions](../MODS.md#new-potions).

## Using a new thing in a card

A card uses what you made through its effects and conditions ([chapter 5](05-storyboard.md)): **Give an item**, **Teach a
saint**, **Teach a formula**, a **Battle** with your enemy type, **A member carries an item**, **A member knows a saint**. The
pickers show **This mod** first, so yours is at the top.

## Maps

A **map** is a whole land of your own beside the game's. It has a page and a chapter of its own: [A map of your own](14-maps.md).

Next: [Changes to the game](08-changes.md).
