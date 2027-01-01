# Trying it in the game

The best way to know a mod works is to play it. The Workshop starts the game for you, in the place you are working on, so you
do not have to play for twenty minutes to reach your card.

![The game, started by the Workshop on a card of the mod](images/10-in-game.png)

## What every Try does

* It **saves** your mod and **checks** it first. If the check finds a mistake the game would not play, it says so and does not
  start.
* It starts the game **beside the Workshop**, with your mod switched on, at a place made for the test. The game's program must
  be in the game's folder, the one the Workshop folder is in. If not, the Workshop says where it looked.
* Your own saved games are **not touched**. The games a Try saves go to the Workshop's own folder (`workshop-data`, under
  `try`), apart from yours. A Try starts on 24 May, the first day a new game may start on
  (at the docks, for a ship to or from [your own map](14-maps.md#trying-it), on the next day it sails).
* Close the game window when you are done, and you are back in the Workshop. Change, and try again.

## Where the Try buttons are

The toolbar's **Try in the game ▾** tries the page you are on, and its tip says what it will do. It is greyed, with a
reason, when it has nothing to try there. Each page also has its own buttons, which do the same; a new enemy type and a new
potion have theirs at the foot of the page.

| You are on | The Try | Starts |
|---|---|---|
| **Story map** | **Try the card** (a list of your cards) | the card chosen, at its first page. |
| A card's storyboard | **Try this card**; **Try from this page…** | the card at the page open (the first page when none), see below. |
| A card's way in | the **▶** at the end of a line, an encounter, a spot or a date | the game at that place: the city's gate, the road, or the travel map a few steps beside the spot; for a date, on that day, with the card due. |
| **Story › On the road, at gates** | **Try it, by day / by night** | a line at its place in the city chosen in the **Try in** box, an encounter as if met near the city in **Try near**, a spot on the map from a few steps beside it, a date on its day. |
| **Story › Quests and state** | **Play the card** | one of your cards, with a quest at the status you set and the values you typed. |
| **Story › City states** | **Try this menu**; **Try arriving there** | the menu shown, in the city chosen, with the state on; or the travel map beside that city. |
| **Places** | **Start a few steps beside it** | the travel map near the place, by day; when its condition asks for simple values or quests, they are set so that it is there. |
| **Maps** | **Try at its gate**, **At the docks**; **Try beside it**; the right button on a square | the gate or the docks of the town chosen; the map a few steps from the place chosen; the map at that square, by day or at night. Not with the Original or Faithful rules, which have only the game's own lands. |
| **Items** | **Carry it to the …** | the shop that sells the item, the city's gate, or one of your cards, with a member carrying the item. |
| **Items** (page foot) | **Load a saved game without the mod** and **…with the mod** | the game's load screen on the Try's saved games, so you see the stand-in without your mod and the item with it. |
| **Saints** | **Pray to it**, then **Pray at the church** | a city's church, the first member knowing the saint and praying to it. |
| **Enemy types** | **Fight a band** | a battle on the road against the new type. |
| **Potions** | **Open the alchemy bench** | the alchemy bench, the first member knowing the formulae. |
| **Changes to the game** | the page's own Try | the shop, the battle, the church or the bench the record belongs to; for a place, a new game that starts there. |

## Try this card, step by step

Open the card and press **Try this card** (or **Try from this page…** in a page's drawer). A panel opens, titled *Try card N from
page …*:

* the **city** (the place the `$`-words such as `$PlaceName` show; in a mod with [a map of its own](14-maps.md) also a town or place of the map) and where the party **came from** (the city gate, the road);
* **by day** or **by night**;
* the mod's **values** and **quests**, set to whatever you choose, as if earlier cards had run; for a quest that
  leads somewhere, also the place it **leads to** (choose the place the game starts in to try the arrival; for a spot on the map, the one where the party stands);
* **The first member also carries and knows**: **Give** an item and **Teach** a saint, from the searchable lists;
* **Play from page "…"**.

The game opens **at that page** of that card. Pages before it were skipped, so use the values and items to make up for what
they would have done.

![The Try panel of a card](images/10-try-panel.png)

## Trying it as a player would

Trying a page is fast. Also try the whole way at least once, as a player: start from the way in. Use the **▶** at the end of a
line on **Where the player finds it** (it starts the game at the city gate), look for your line in the gate's menu, choose it,
and read the card from its first page. For an encounter, the **▶** starts the game as if just met on the road; for a spot on
the map, walk the last steps to it yourself.

## What you cannot do in a Try

* A Try does not play the whole game for you: it starts a scene. If a card leads to the game's own cards, the game plays them
  as usual.
* A shop's stock "by chance" is drawn once for each game. If the item you want is not in the shop that time, try again, or
  pick another city (the **Sold in:** buttons on an item's page list the cities whose shops stock it in this game).

## When it does not start

* *"The game's program was looked for at … and is not there"*: the Workshop folder must be inside the game's folder, beside
  the game's program. Unzip the Workshop there ([chapter 1](01-getting-started.md)).
* A line says the game is older than the Workshop needs: update the game. You can still edit and check.
* The check found a mistake: open the problems panel, fix, try again.

Next: [Check, Pack and share](11-check-pack-share.md).
