# Story: quests, mod state, encounters, lines on the menus and city states

Two things make a story more than a chain of pages. A mod can **remember** things between cards (has the party met the
pilgrim? how many times?) and it can set **quests**. And a mod decides **where** its cards come up. This chapter covers the
pages under **Story** besides **Cards**: **Quests and state**, **On the road, at gates** and **City states**, and how you make what
they list.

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
4. This only makes the value or the quest: nothing sets or starts it yet. Press **Add an effect** again, and pick **Set a value of
   the mod's state** or **Start a quest**.

The value or quest is now in the lists of the effects (**Set a value of the mod's state**, **Clear a value of the
mod's state**, **Start a quest**, **Move a quest's journal on**, **End a quest**) and of the conditions on pages and
choices (**A yes-or-no value of the mod's state is set**, **A quest of the mod stands as …**, and a number that compares: *a
value of the mod …*).

A small example: the pilgrim's first choice sets a flag, *metThePilgrim*, and a later card asks for it. Set it in the
choice with **Add an effect › The mod's state › Set a value of the mod's state**. Ask for it, in another choice's **Shown only
if…**, with **A yes-or-no value of the mod's state is set**.

A new quest starts with a placeholder title and one journal entry, *start*. You fill in the rest on its form (next).

The full rules of values (flags, counters, dates, per place) are in [MODS.md, Mod state](../MODS.md#mod-state).

## Companions: somebody who joins the party

A guide, a miller's daughter, a knight who has business in the same town: a card can let **somebody join the party for a time**. He or she is a full
member, on the party's list and in battle.

1. In the choice where they agree, press **Add an effect** and, under **The members**, pick **Somebody joins the party for a time**. Write the
   name, the short name for the party's list (ten letters) and for how many days.
2. That gives you a man as able as those the game itself lets join. To say more, press **Say more: woman or man, age, looks, skills…** under the
   sentence. It makes a **companion** of him or her and opens the form on **Story › Quests and state**, under **Companions**. (You can also begin
   there, with **+ Add a companion**, and then pick the name in the effect.)
3. In the form choose a woman or a man, how she looks in battle (click a figure), her age, and the attributes and skills you want different.
   A number in grey is the game's own; write another to change it, and empty the box to have the game's again. Tab goes from box to box.
4. The party has five places. Under the effect, **If the party has no room** leads to the page shown when all are taken: always make one.

**✕ Take this companion out** is refused while anything in the mod still names him or her, a card, a line on a menu or a card on coming to a place, and says where.

**Is she there?** Under **Shown only if…** and **Only if…**, pick **A companion is with the party**, then who (or somebody, whoever it is), and whether
she is or is not. So the choice that asks her along can be hidden while she is with the party, and another line can wait until she is.

She says goodbye by herself when her days are over. To send her away earlier, use the effect **Somebody a card let join leaves the party**.

More: [Companions](../MODS.md#companions) in MODS.md.

## A quest's form

**Story › Quests and state** has a form for each quest. Click a quest's name to open or close it. Only the title and one
journal entry are needed; everything else may stay empty.

![The form of a quest, with an example of its page on the quest screen](images/06-quest-journal.png)

* **Title**: what the quest screen calls it.
* **Who gives it**: nobody in particular, a name you type, or a name from the game's lists (a merchant, a woman and so on). A name
  from the lists is another one in each new game.
* **Where given**: nothing to fill in. The game remembers the place the party is in when the quest starts.
* **Where to**: nowhere special, one place you choose, or a random one. For a random place, tick the kinds you allow and say
  how far. **Near** is about 2 to 6 days of walking, **medium** 7 to 15 and **far** 15 to 30. The form says how many places
  there are to choose from. The game never chooses a place that is destroyed, closed, held by a dragon or a witch cult, or that the party cannot walk to.
  **Pick on the map…** opens the whole map: click the place you want. Your mod's own places ([chapter 7](07-new-things.md#places)) are first in
  the list, and **new place of this mod** lets the game choose among them.
* **Where to, an empty spot**: a quest may also lead into the open country. Choose **this spot on the map** and click it on the map, or
  **a random empty spot on the map** and how far. Your texts then say something like "a spot in the forest, two days north of
  Ulm". Nothing waits there by itself: in the settings of the card for that spot, press **+ At a spot on the map** and choose **the spot of**
  your quest in its sentence. The form and Check tell you while no card is there.
* **Reward**: money, an item, fame, a better standing where the quest was given, or several of them. For money and standing, give
  two numbers and the game chooses between them. The quest screen shows the reward, unless you tick **do not show the reward on
  the quest screen before it is paid**.
* **Deadline**: how many days the party has. Every **Start a quest** uses it, unless that effect gives its own. **When it
  passes** names a card that starts by itself once the time is up and the quest is still under way.
* **Journal**: a box for what the player's journal says at each step. **+ Add a journal entry** adds a step (*step2*, *step3* and
  so on), which the effect **Move a quest's journal on** can then choose by name.
* **In the game**: the page the player will see, with an example of everything the game chooses. Press **Another example** to see
  other names and places, or choose another city to start in.

What the game chooses, it chooses **once**, when the quest starts. The name, the place and the reward then stay the same until
the end.

A box still holding the editor's words is amber until you write your own; Check warns about it and Pack to share… asks before it
packs.

### Naming the giver or the place in your texts

You cannot know which name or place the game will choose, so you put in a **word that the game fills in**. Under the journal
boxes, press **giver**, **where given**, **destination**, **reward** or **days left**: the word goes in where you were typing. Your other quests' words stand below them.
*A parcel for $deliveryDestination* becomes *A parcel for Ulm*. The card editor has the same buttons under **What the player
reads**, for each quest.

Start the quest in the **choice** that leads to the page naming these things. A page's own effects run after its text is shown, so
a page that starts the quest itself could only say "someone" and "a place". Check tells you when that happens, and so does the page's drawer: its button **Start it
in the choice before** moves the start, with its deadline, into every choice that leads to the page.

### A delivery, step by step

1. Make a card where a merchant asks for help. In the choice that accepts, press **Add an effect** and make a new quest,
   *delivery*. Then press **Add an effect** again and pick **Start a quest**. The choice leads to a second page.
2. On **Quests and state**, give the quest a giver, a random city that is near, a reward and 30 days.
3. On the second page, write what the merchant says, with the buttons **giver** and **destination**.
4. Make a second card, where the parcel is handed over. Give it a line on the city square's menu, and for its **Only if…** choose
   two conditions: **the quest is active**, and **the party is at the destination** of the quest.
5. In that card's choice, add the effect **Pay the reward of a quest**. Let the choice lead to a last page where the merchant's
   friend says thanks, and give that page the effect **End a quest**, as done.

**A reward is never paid by itself**: a card has to pay it, and it is paid only once. If you prefer the party to fetch it from the
merchant, end the quest at the destination, and pay in another card with the condition that the party is **in the place where it
was given**. Until then the quest screen lists it under *Rewards waiting*. Check tells you when no card pays a promised reward.

**If the party has no room.** A reward with an item needs room in somebody's pack. When every pack is full, nothing at all is
paid. Under the effect **Pay the reward of the quest** the drawer then says **If the party has no room**: press **+ Make a new
page** and write there what happens (*"Your packs are full. Come back when you have room."*). The board shows it as a row of its
own under the choice (*if no room*), with an arrow to the page. The other effects of the choice still happen, so do not end the quest in the same
choice: end it on the page the choice leads to, and a party without room still has the quest. Without such a page the card goes on
as if the reward had been paid; Check warns about it. The effect **Give an item** has the same line.

More: [Quests](../MODS.md#quests) and [Quest details](../MODS.md#quest-details) in MODS.md.

## The Quests and state page

**Story › Quests and state** lists what your mod declares and how the games you tried left it. Its quests and companions are written here; the rest is for reading, with one
Try on it.

![The Quests and state page](images/06-quests-state.png)

* **Quests**: each quest's form (above), the card lines that start, move, end or pay it, and the notes the check has on it (for
  example a quest that is started but never ended).
* **Companions**: a form for each ([above](#companions-somebody-who-joins-the-party)), and the card lines that let them join or go.
* **Values**: each value, its kind, whether it is per place, and how many card lines set or read it, with the check's notes
  (a value that is set but never read, or the other way round).
* **Encounters on the road**, **At spots on the map**, **On a date** and **Lines on the game's menus**: the same lists as the road page below.
* **Saved games of your tries**: for each game saved while you tried the mod, its quests (status, dates, journal) and its
  values. This is how you see that your cards did what you meant.
* **Try a quest**: starts the game on one of your cards, by day, with a quest already at a status and journal entry you
  choose, and with the values you type (as if earlier cards had set them). For a quest that leads somewhere, **the quest leads
  to** says where: drawn as in the game, the place the game starts in (to try the arrival at once), or a place you choose; for a spot on the map, one right where the party stands. Press
  **Play the card**.

## On the road, at gates

**Story › On the road, at gates** lists the ways a mod can put a card in the player's path, besides another card
leading to it.

![On the road, at gates](images/06-road-gates.png)

* **Encounters on the road**: cards met while travelling. If one leads to a card of the game that needs a town, a village or a castle and none is
  near, the party goes back to the map; the check tells you of such a way. Each is one sentence (*card 366 on road, woods, by day, weight 2,
  not again for 7 days*) and a line saying its share of the roll on each terrain. The **weight** (1 to 30) is how often it is
  chosen against the game's other meetings. **Try it, by day** (or **by night**) starts the game as if the party had just
  met it near the city in the **Try near** box.
* **At spots on the map**: cards that come up when the party walks to a spot of the travel map. Each is one sentence (*card 366: Woods,
  about a day north-east of Ulm; within 2 squares, by day, once in a game*). **Try it** starts the game on the map a few steps beside
  the spot: walk there to meet the card. A card at the spot of a quest is there only while that quest is under way; its Try
  starts the quest first.
* **On a date**: cards that start by themselves. Each is one sentence (*card 366: on 24 June, in a city*). **Try it, on its day**
  starts the game on that day, where the card may start; on the travel map it comes after your first step.
* **Lines on the game's menus**: lines added at one of the city's places (the gate, the streets, the market, the church, the
  docks …), a village's square, a castle or a country monastery. Each shows the line's words, then where it stands (*on the cityGate by day (card 2), to card 366*), and
  **Try it, by day** or **by night**, in the city in the **Try in** box, or at the nearest place that has such a menu (not
  every city has docks, and a castle is in the country). A line or encounter with a condition says so: the Try on this page sets none of the mod's values,
  so open its card and use the **▶** there.

Under them, **Meet a card on the road…**, **Put a card on the map…**, **Start a card on a date…** and **Add a line…** make a new way. They ask for the card (the mod's own cards
only) and open that card's settings at **Where the player finds it**, where the way is added and edited. When the mod has no
card yet, they are greyed, and a hover says to make one under **Story › Cards** first.

**In one city only.** A line shows in every city, and an encounter all over the map, unless you say otherwise: in the card's
settings, at **Where the player finds it**, press **Only if…**, pick **The party is at one city or village** and choose it
from the list. The **▶** beside the line then starts the game there. On the road, the nearest city counts, so an encounter
with this condition is met only in the country around that city.

How often the party meets something stays the game's own; an encounter *adds* to what may be met.

Four reference buttons open MODS.md: **Encounters**, **Spots on the map**, **Events on a date** and **Lines on the game's menus**.

### Good to know

* A line's words start with three dots as a choice's do, since a line is a choice on the game's menu. Write it as the
  continuation of the question the menu asks.
* **The `if` of an encounter or a line** may ask for a value, a quest or an item; the check counts that as reading it.
* The ▶ Trys start with the values, quests, items and saints you picked under **Try from this page…** (the toolbar's
  **Try in the game**), so a line that asks for something can be tried with it.
* There is no limit to the lines on a menu: every line that holds shows, and a long menu is read in pages. Conditions keep
  a menu short: ask for the city, or for the quest the line belongs to.
* **The game may come first.** In a city in unrest the party may be drawn into the city's own trouble as it leaves the main
  street, the square, the market, the church district or the side street, and at night thieves lurk in the side street.
  The Workshop says so under a line at such a place. After trouble in the city the party must choose your line again.
* **Not every city has every place**: docks, a fortress, a town hall, a university, a monastery and slums are only in some.
  A line that a quest depends on is safest at a place every city has.

## City states

A story can change a city for a time: a siege shuts it, a fair fills its square, a plague empties its market. Such a **city state**
is described once, on **Story › City states**, and a card then begins it in the cities or villages you choose. When it ends, the city is
as it was before.

1. On **Story › City states**, press a ready state (**Under siege**, **Preparing for war**, **A fair**, **Guards on the alert**), or type a
   name of your own and press **Make it**.
2. Fill in what you want of its form; what you leave alone stays the game's:
   * **The city is**: tick what the game's own cards should see. They then show what they know of it: in a besieged city hardly a
     boat leaves, prices rise and the watch looks out. Tick nothing for a state of your own.
   * **On arriving**: one of your cards, shown when the party comes to the city from the travel map. Give that card a way on into the
     city: press **Leads to** and pick **into the city (the gate, by day or at night)** ([chapter 5](05-storyboard.md#joining-pages-leading-somewhere)).
   * **Prices**: what the party pays and is paid, in percent of the game's prices. A shop never pays more for a thing than it asks for it.
   * **Closed shops**: tick the shops that are shut.
3. Under **Menus**, choose a place. Its menu is drawn as the game draws it. **Click a line to leave it out**, and again to bring it back. **Drop
   a PNG picture on the menu** to put it behind the words, or press **Choose a picture…**. Under it, write the words the player reads
   before the lines. When the lines come, the game pales the picture so that the black words can be read, and this drawing shows it so. A very
   dark picture of your own stays too dark for black words: tick **white words** for it, and the game darkens the picture instead. The way out of a menu always stays; hover over a line to read why.
4. Let a card begin it. Open the page or the choice, press **Add an effect › A city or village changes › A state begins**, and complete the sentence:
   *The state "Under siege" begins at Ulm and also Bremen for 30 days.* **A state ends** ends it sooner. A choice or a page may ask for it
   too, with the condition **A state of a city or village lasts, or does not**.

**Or let it come by itself.** Under **By the calendar**, press **+ Let it come by itself in…** and choose the place, on one of your maps too. The
state then comes and goes on days of the year, without a card, wherever the party is: click a day to choose it on the calendar, or take a
saint's day or a day around Easter, say until which day it lasts or for how many, and whether it comes every year or only once. Once, it may last for
years: *from 1401 to 1404*. The line under the days says which is the last one. **+ Another place…** and **+ More days…** add to it. In [MODS.md](../MODS.md#city-states) these are `dates` and `in`.

**Try this menu** starts the game on the menu shown, with the state on, in the city you choose. **Try arriving there** starts it beside
the city: walk in to see what the party meets.

The state works in villages too, and in a [new place](07-new-things.md#places) of your mod: choose it by its name in the sentence. Its card on
arriving, prices and closed shops count there; the menus only where one of your cards leads to that menu of the game. If the game's own story has changed a village, its story comes first and your state does not show there.
An uprising in a city stays the game's own.

More: [City states](../MODS.md#city-states) in MODS.md, with the lines of every menu.

## A whole storyline: The Grey Keep

The Workshop comes with a finished storyline that uses nearly everything of this chapter. Open it from the start page: **Make a mod › Learn from
an example › The Grey Keep**. It opens as a copy, yours to change. Start with its **Story map**, then look at each part:

| What happens | Where to look |
|---|---|
| A clerk in Ulm asks the party to carry a letter to a city near by. The city, her name and the reward are the game's choice. | **Quests and state**, the quest *letter*; the card *The clerk's errand* and its line in the crafts quarter |
| Nobody brings the letter in time. | the card *Too late*: **+ On a date**, at the end of the quest's deadline |
| A forester lies wounded somewhere in the wild. | the quest *watch* leads to a random empty spot; the card *The forester's fire* waits at **the spot of** that quest, with a picture of its own as the mark |
| Ulm and Augsburg are besieged. | **City states**, *Under siege*; the forester's card begins it, the card *Before the besieged city* is shown on arriving |
| A robber captain sits in his castle. | **New in this mod › Places**, *Grey Keep*; the card *Before Grey Keep* holds the **Dungeon** page |
| The captain is beaten, and the castle is a ruin from then on. | the page *won* sets a value of the mod; the second place, *Ruin of Grey Keep*, on the same square, asks for it under **When it is there** |

To play it from the start, use the **▶** at the end of the line on the card *The clerk's errand*: the game starts in Ulm by day, in the crafts
quarter.

Next: [New in this mod](07-new-things.md).
