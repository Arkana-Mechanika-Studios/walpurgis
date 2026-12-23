# Story: the Story map

Everything you write for the story of a mod lives in **cards**. A card is one story event: some text, a picture, a few
choices. The player meets a card at a city gate, on the road, at a spot on the map, on a date, or because another card leads to it. The **Story map** is the
page that shows all of this at once, for the whole mod: which doors lead to which cards, and which cards lead to which.

Open it from the sidebar: **Story › Cards**. The first tab at the top, **▦ Story map**, is the map. The other tabs are
your cards, one each (chapter 5).

![The Story map of the wayside shrine](images/04-story-map.png)

## What you see

The map is a board of boxes joined by arrows, drawn left to right.

* **Green boxes at the left are the ways in.** There is one for each place of the game's menus where one of your lines
  stands (**At the city gate**, **At the city square**, **At the main street**, **At the inn**, **At the church**, **At the
  village square**, each marked *On the game's menu*), one for the road (**On the road**, marked *Encounter*), one for the
  spots you picked on the travel map (**At spots on the map**), one for the cards that start by themselves (**On a date**), one
  for the cards seen on arriving at one of your own [places](07-new-things.md#places) (**Arriving at a new place**), and one
  for the cards seen on arriving at a city in one of your [city states](06-quests-state-ways-in.md#city-states) (**Arriving at a city**).
  A box has a row for each line, encounter, spot or date your mod adds
  there, with the words of the line, the terrain an encounter is met on, where the spot is, or the day.
* **Card boxes are your cards.** A box shows the card's picture, its number, its name, and a sentence like *3 pages, 1 way
  out to other cards*.
* **Arrows** run from a way in's row to the card it leads to, and from a card to the cards it leads to. A
  row with a small clock (*7 days later*) leads to a card that comes by itself after that time.

Nothing on the map changes your mod when you move it about: drag a box where you like, and the Workshop remembers the place.
Only the boxes' places change.

### The first-time strip

The first time, a blue strip says: *The story map shows the whole mod. Green boxes are the ways in (a line on a menu, the
road, a spot on the map, a date); each other box is a card. An arrow shows where a way leads. Press Open on a card, or double-click it, to build its
pages; the Story map tab brings you back.* **Show me how** opens this chapter. **Got it** hides the strip for good.

### Moving around the board

* **Drag** the empty board to pan it. Zoom with **Ctrl and the mouse wheel**, or with **−**, **+** and **Fit** (bottom right); the
  percentage between them says how far you are. **Fit** zooms so the whole map fits the window.
* A small **mini-map** shows the whole board. Its gold frame is what you see now; click or drag in it to move the view.

## Working from the map

* **Open ▸** on a card box (or a double-click) opens that card's storyboard, in its own tab. The **▦ Story map** tab brings
  you back.
* **New card** (the tab beside the cards) adds a card. It offers **A new, empty card** and **Copy the shape of one of the
  game's cards…**, which makes a card with the same pages as one of the game's, with placeholder words, to change. A mod
  with no card shows an empty map with one big **New card** button in the middle.
* The toolbar's **Try in the game ▾** works on the map too: it asks which card (**Try the card**) and starts the game on
  it, at its first page. See [chapter 10](10-trying.md).

## Ways in: how the player finds a card

A card nobody can reach is never seen: the Workshop says so, in a warning colour, in the card's settings. There are six
ways to a card.

1. **A line on a menu.** The game's places have menus (the city gate's, the market's, a castle's). A line you add shows at the end of such
   a menu, and choosing it moves on to your card. You add it from the card: **⚙ Card settings › Where the player finds it ›
   A line on a menu ▾**, then the place: eighteen in a city, three in the country, as chips. The line's words, and whether
   it shows by day, by night or any time, are written in a sentence right there, and under it the menu is drawn as the
   player will see it, with your line at the end. You can also add one from **Story › On the road, at gates › Add a line…**, which asks
   for the card and opens the same place.
2. **Met on the road.** The party meets the card while travelling. **+ Met on the road** in the same place, or **Meet a
   card on the road…** on the road page. Terrain chips say where, and a *weight* how likely it is next to the game's own
   meetings; *not again for N days* spaces it out.
3. **At a spot on the map.** The card comes up when the party walks to a spot you pick. **+ At a spot on the map** in the same
   place puts a spot near a city and opens the whole travel map: drag it, zoom with the wheel, click where the card
   should come up. A sentence says how near the party must come (the circle on the map), by day or night, how likely, and once or
   again after some days. Tick **Show a mark on the player's travel map** to put a small red pennant there, or a small picture of
   your own ([chapter 7](07-new-things.md#a-picture-of-your-own)); without a mark, let your texts say where to go. If one of your quests leads to a spot on the map, the sentence can also say **the spot of** that quest
   ([chapter 6](06-quests-state-ways-in.md)).
4. **On a date.** The card starts by itself. **+ On a date** in the same place opens a calendar: click the day (a dot marks a saint's
   day). The first list of the sentence has the other moments: a saint's day, a feast round Easter, some days after a quest was
   started, the end of a quest's deadline. Then say where the party must be. If the party is staying at an inn on that day, the stay
   ends and the card starts. **▶** starts the game on the day, so you need not wait for it.
5. **Arriving at a place.** Under **New in this mod › Places** you put a village, a castle or a cave on the travel map, and
   choose the card shown when the party walks in ([chapter 7](07-new-things.md#places)). A [city state](06-quests-state-ways-in.md#city-states)
   can do the same at one of the game's cities, for as long as the state lasts.
6. **Another card leads to it.** A choice or a page of another card ends in this one: drag its arrow here, or pick the card
   with the **Leads to** button ([chapter 5](05-storyboard.md)). It can also bring this card **some days later**: the effect
   **Add an effect › Later › Another card comes some days later…** asks which card, and the sentence says in how many days.

A card can have several ways in, and the map shows all of them. When a card is reached from a gate's menu the Workshop also
files its **Saved games** place at the gate, so a game saved on the card reopens in the right place.

Details of each way, as the file holds them, are in MODS.md: [encounters](../MODS.md#encounters),
[map events](../MODS.md#map-events), [events on a date](../MODS.md#events-on-a-date) and [attachments (lines on the menus)](../MODS.md#attachments). [Chapter 6](06-quests-state-ways-in.md) goes on with the
Workshop's page that lists them.

## The game's own cards

The **…** menu has **The game's cards, a list to search**. It opens a page with every card of the game, read only. The first time, it takes about
a minute to read them from your copy of the game. Then you see a list at the left, with a search (a number, or words such as
*gate* or *church*), and the card you click at the right: what it is, where the game shows it, where it leads, and its texts.

* Use it to find the number of a card you want to lead to (the list is also in [CARD-NUMBERS.md](../modding/CARD-NUMBERS.md)).
* **Copy into my mod** makes a new card of your mod with the same pages and choices, and placeholder words for you to write. This is
  also where **New card › Copy the shape of one of the game's cards…** brings you.
* A map of the game's cards, every card as a box with arrows, is for **Developer mode** (**…** menu). The entry is then called
  **The game's cards, a list and a map**, and the map is under **Graph**, with the research details beside it.

Next: [Story: a card's storyboard](05-storyboard.md).
