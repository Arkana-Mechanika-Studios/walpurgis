# Story: quests, mod state, encounters and lines on the menus

Two things make a story more than a chain of pages. A mod can **remember** things between cards (has the party met the
pilgrim? how many times?) and it can set **quests**. And a mod decides **where** its cards come up. This chapter covers the
three pages under **Story** besides **Cards**: **Quests and state** and **On the road, at gates**, and how you make what they
list.

## Remembering things: values and quests

A mod keeps its memory in the **saved game's companion file**, never in the game's own save file, so a game saved with
your mod still loads in the game without it.

* A **value** is a named thing the mod remembers. It comes in three kinds: **yes or no (a flag)**, **a number (a counter)** and
  **a day (a date)**. A value may be **one for each place** (a flag for each city, for example) or one for the whole game.
* A **quest** has a title, a **journal** (named entries the player reads) and a status: not started, active (with a
  deadline in days, if you give one), past its deadline, done or failed. In the game, the quest screen of the Comfort
  interface (Alt-J) lists a started quest with the game's own, your mod's name after its title, and shows the journal entry
  it has reached.

You declare them from the card that needs them. There is no separate form to start with:

1. Open a page, or a choice, and press **Add an effect**.
2. Under **The mod's state**, pick **A new value of the mod's state…**, or under **Quests**, pick **A new quest of the mod…**.
3. A small row opens: **New value** (or **New quest**), a name box, and for a value its kind and **one for each place**. Press
   **Make the value** or **Make the quest**. A name starts with a letter, then letters and digits.
4. The effect is added, ready to complete.

After that the value or quest is in the lists of the effects (**Set a value of the mod's state**, **Clear a value of the
mod's state**, **Start a quest**, **Move a quest's journal on**, **End a quest**) and of the conditions on pages and
choices (**A yes-or-no value of the mod's state is set**, **A quest of the mod stands as …**, and a number that compares: *a
value of the mod …*).

A small example: the pilgrim's first choice sets a flag, *metThePilgrim*, and a later card asks for it. Set it in the
choice with **Add an effect › The mod's state › Set a value of the mod's state**. Ask for it, in another choice's **Shown only
if…**, with **A yes-or-no value of the mod's state is set**.

A new quest starts with a placeholder title and one journal entry, *start*. Write their words on **Story › Quests and state**
(below). The **Quests** block there holds a **Title** box and, for each journal entry, a box for what the player's journal says
at that step. **+ Add a journal entry** adds a step (named *step2*, *step3* and so on), which the effect **Move a quest's
journal on** can then choose by name. A box still holding the editor's words is amber until you write your own; Check warns
about it and Pack to share… asks before it packs. More: [Quests in MODS.md](../MODS.md#quests).

![A quest's title and journal entries on Quests and state, one still amber](images/06-quest-journal.png)

The full rules of values (flags, counters, dates, per place) are in [MODS.md, Mod state](../MODS.md#mod-state).

## The Quests and state page

**Story › Quests and state** lists what your mod declares and how the games you tried left it. Its quests are written here; the rest is for reading, with one
Try on it.

![The Quests and state page](images/06-quests-state.png)

* **Quests**: each quest's **Title** and id (boxes you can write in), its journal entries in order (also boxes, with **+ Add a journal entry**), the card lines that start, move or end it, and the
  notes the check has on it (for example a quest that is started but never ended).
* **Values**: each value, its kind, whether it is per place, and how many card lines set or read it, with the check's notes
  (a value that is set but never read, or the other way round).
* **Encounters on the road** and **Lines on the game's menus**: the same lists as the road page below.
* **Saved games of your tries**: for each game saved while you tried the mod, its quests (status, dates, journal) and its
  values. This is how you see that your cards did what you meant.
* **Try a quest**: starts the game on one of your cards, by day, with a quest already at a status and journal entry you
  choose, and with the values you type (as if earlier cards had set them). Press **Play the card**.

## On the road, at gates

**Story › On the road, at gates** lists the two ways a mod can put a card in the player's path, besides another card
leading to it.

![On the road, at gates](images/06-road-gates.png)

* **Encounters on the road**: cards met while travelling. Each is one sentence (*card 366 on road, woods, by day, weight 2,
  not again for 7 days*) and a line saying its share of the roll on each terrain. The **weight** (1 to 30) is how often it is
  chosen against the game's other meetings. **Try it, by day** (or **by night**) starts the game as if the party had just
  met it near the city in the **Try near** box.
* **Lines on the game's menus**: lines added at the city gate, the city square, the main street, the inn, the church or a
  village's square. Each shows the line's words, then where it stands (*on the cityGate by day (card 2), to card 366*), and
  **Try it, by day** or **by night**, in the city in the **Try in** box. A village's square is reached from the map, so it
  has no Try here. A line or encounter with a condition says so: the Try on this page sets none of the mod's values,
  so open its card and use the **▶** there.

Under both, **Add a line…** and **Meet a card on the road…** make a new way. They ask for the card (the mod's own cards
only) and open that card's settings at **Where the player finds it**, where the way is added and edited. When the mod has no
card yet, they are greyed, and a hover says to make one under **Story › Cards** first.

How often the party meets something stays the game's own; an encounter *adds* to what may be met.

Two reference buttons open MODS.md: **Encounters** and **Lines on the game's menus**.

### Good to know

* A line's words start with three dots as a choice's do, since a line is a choice on the game's menu. Write it as the
  continuation of the question the menu asks.
* **The `if` of an encounter or a line** may ask for a value, a quest or an item; the check counts that as reading it.
* The ▶ Trys start with the values, quests, items and saints you picked under **Try from this page…** (the toolbar's
  **Try in the game**), so a line that asks for something can be tried with it.
* At most three mods' lines fit on one card of the game.

Next: [New in this mod](07-new-things.md).
