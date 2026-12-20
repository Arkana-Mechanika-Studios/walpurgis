# New in this mod

Under **New in this mod** you make things the game never had: an **item**, a **saint**, an **enemy type**, a **potion**.
Each has its own part in the sidebar and works the same way.

* The page lists what your mod has. At the top of the list, the button **New …** (*Add a new item*, *Add a new saint*, and so
  on) shows the form that adds one. A new thing needs a **name** and a **base**: the game's own thing it starts as.
* A new thing is the game's thing with your name and numbers. A saved game holds the base, so a game saved with your
  thing still loads in the game without your mod. The mod's cards give, teach or fight the new thing by its **id**.
* Every page has a **Try in the game** for the thing, and a note says what the Try starts ([chapter 10](10-trying.md)).

## Items

An item is anything the party can carry.

![A new item's page](images/07-new-item.png)

### Adding one

Press **Add a new item**. The form asks for:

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

* **Add a new saint**: type a name, choose the saint it starts on, and press the button.
* **The saint**: its name and description.
* **Who can reach it**: five numbers. A prayer reaches the saint with enough Divine Favor and Virtue; the chance rises with
  both. Empty boxes are the base's.
* **Help of its own**: what the saint does when a prayer is heard, written in **blocks** (raise a skill for a day, heal,
  standing, protections, gifts), with **If** and **Otherwise** around any part. **Read as a player would** shows the
  result in words. Without a base, a saint needs help of its own.
* **Notes**: what the check says about it.
* **Pray at the church**: starts the game at a city's church, the first member knowing the saint and praying to it.

The game's monasteries and cards never teach a new saint; your cards do, with **Teach a saint**, and test it with **A member
knows a saint**. Saints are numbered from 136 in load order, and 24 new ones fit. Details: [New
saints](../MODS.md#new-saints) and [SAINT-HELP.md](../modding/SAINT-HELP.md).

## Enemy types

A new enemy type copies one of the game's types, its **base**, with **sheets** of its own: copies of the base's sheets, one for
each band, that you give your own numbers.

![A new enemy type's page](images/07-new-enemy.png)

* **Add a new enemy type**: a name, the type it is a copy of, and the button.
* Its page lists the sheets with the numbers to change; a box says which sheet the numbers go on (every sheet, or the first,
  second…). Boxes that the game would refuse say why.
* **Fight a band** starts a battle on the road against the new type.
* A **Battle** page of a card can name it, in its groups of foes.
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

* **Add a new potion**: a name, the potion it is on, and the button.
* **Open the alchemy bench** starts the game at the alchemy bench, the first member knowing its formulae.
* Your cards give or teach it as they do items and saints.

More: [New potions](../MODS.md#new-potions).

## Using a new thing in a card

A card uses what you made through its effects and conditions ([chapter 5](05-storyboard.md)): **Give an item**, **Teach a
saint**, **Teach a formula**, a **Battle** with your enemy type, **A member carries an item**, **A member knows a saint**. The
pickers show **This mod** first, so yours is at the top.

Next: [Changes to the game](08-changes.md).
