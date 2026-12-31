# Story: a card's storyboard

A card is built on a **storyboard**: a board with a box for every **page**. A page is one screen the player sees (some text
and choices) or a step with no text of its own (a test, a chance, a battle, a dungeon). Lines join the boxes, so you see the whole
event at a glance, and you build it by dragging, not by filling in lists.

Open a card from the Story map (**Open ▸**) or from its tab at the top of **Story › Cards**.

![A card's storyboard](images/05-storyboard.png)

## The parts of the screen

* **The tabs** at the top: the **▦ Story map**, one tab for each card (with its picture), **New card**, then at the right
  **⚙ Card settings** and **Try this card**.
* **The board** with the page boxes. The first page is marked **▶ Start · from the city gate** (or from wherever the card
  is reached from).
* **The picture tile**, **✎ Picture**, at the top left: a click opens the picture picker.
* **The Add-page bar** at the bottom: **Add a page — drag onto the board:** and seven chips.
* **The zoom** (**−**, the percentage, **+**, **Fit**) and the **mini-map**, bottom right, as on the Story map.
* **The drawer** at the right, which opens when you click a page. It is where a page is written.

A card's first-time strip says: *A card is one story event. Each box is a page: one screen the player sees. A line shows
where a choice leads: drag from a choice's ● to another box to change it.* **Got it** hides it for good.

## The kinds of page

Drag a chip from the Add-page bar onto the board. A click on a chip adds the page too, but a drag puts it where you let go.

| Chip | The page | What it does |
|---|---|---|
| **Text** | text | The player reads it, then the card goes on. |
| **Choices** | text and choices | The player reads, then picks one of the choices. |
| **If…** | a question, no text | Goes one way when a condition holds, another way when not. |
| **Skill test** | a test, no text | Goes one way when the party passes a skill or attribute test, another way when not. |
| **Chance** | a roll of the dice, no text | Goes one way by chance, else the other. |
| **Battle** | a fight | A fight against groups of foes, then the page of its result: won, or beaten (fled and gave up lead to beaten unless you set them). |
| **Dungeon** | a castle or a mine | The party goes through a castle or a mine of several floors, with your foes, treasure and an object to find, then the page of how it came out: won, left early, beaten, gave up. See [below](#a-dungeon). |

Pages without text show only a sentence on the board (*Goes on by chance 50 in 100, else the other way*). The details of
every kind are in [MODS.md](../MODS.md#pages), and of battles and skill tests in
[Battles](../MODS.md#battles), [Dungeons](../MODS.md#dungeons) and [Skill tests](../MODS.md#skill-tests).

## Joining pages: leading somewhere

Every way out of a page, and every choice, **leads** somewhere: to another page of the card, back where the party came from,
to another card, or to the end of the game. On the board each is a **handle ●** at the right of its row, and an arrow.

* **Drag from a handle onto a box**: the box lights up, let go, and the arrow joins them.
* **Let go on empty board**: the Workshop makes a new page there and joins it.
* **Esc** while dragging: nothing changes.
* A new page, and a new choice, lead **back where the party came from**. A small *⟲ back where the party came from*
  says so on the row, and the party leaves the card by the way it came in.
* **Leads to**, in the drawer, is a button that says where a way leads in words (*the page "gift"*). It opens a list
  called **Where should it lead?**: a new page, a page of this card, out of the card (into the city, back where the party came from, or
  one of the game's usual places, such as the travel map), another card of this mod, or any card of the game by its number (see
  [CARD-NUMBERS.md](../modding/CARD-NUMBERS.md)). Use it when dragging is awkward, for example across a big board.
* **Into the city**: a card shown when the party arrives at a city usually ends by letting it in. Press **Leads to** and pick
  **into the city (the gate, by day or at night)**. The Workshop adds a small page, *gate*, that asks the hour and goes on to the
  game's own gate by day or by night; every way of the card that you send into the city uses the same page.

![The storyboard with arrows between pages](images/05-linked-pages.png)

## The page drawer

Click a page's box and its drawer opens at the right. From the top:

* **Title (for you only)**: the page's name for the Workshop. The player never sees it. It is what the board and
  the problems panel call the page, and a translation's text keys are made from it, so it should hold only letters, digits,
  `-` and `_`. If you type a space or another sign, a warning appears under the box and a button, **Make it safe: [the
  nearest safe title]**, replaces it for you. Check lists any such title as a warning too.

![A page title with a space, the warning and the Make it safe button](images/05-safe-title.png)

* **What the player reads**: the text. Leave the box to keep it. Below it the drawer says
  what it found: a letter the font cannot show, and an explanation for every `$`-word you
  used.
* **Put in a $-word (the game fills it in)**: a button for each word the game knows. A **`$`-word** is filled in when the
  page is shown: a city's name, a member's name, an item's. Press a button and it goes in where your cursor was. The
  preview shows an example in its place. Below them stand the words of **every quest** of the mod (*giver*, *destination*,
  *reward* …), and under a choice or a line on a menu the button **Quest words** unfolds the same ones. A word whose quest
  lacks the detail is marked, and the line under the box says what to add: *the quest "A letter" has no giver yet*.
* **When the page opens**: the page's own **effects**: things that happen when the player gets here. **Add an effect** is a
  menu in groups: **Money and time**, **Items**, **The members**, **Saints and formulas**, **Standing and fame**, **Travel** (a ship to
  another land), **The mod's state**, **Quests**, **Later**, **A city or village changes**, **After a battle**, **Sound**. Each effect becomes a sentence you complete (*The party gets 1
  groschen*), and **✕** takes it out. An effect that gives an item adds the line **If the party has no room**: **+ Make a new
  page** makes the page a party with full packs is shown instead, joined by an arrow on the board.
* **Where it leads**: for a page of text, where it goes next. For a page with choices, **+ Add a choice**.
* For an **If…**, **Skill test**, **Chance** or **Battle**: its own sentence at the top (*Goes on if…*, the skill and its
  difficulty, the chance in 100, the field and groups of foes with **+ Add foes**), and its ways out, one for each result.
  A **Dungeon** has a form of its own ([below](#a-dungeon)).
* **Start the card here**: makes this page the first one.
* **Remove this page**.
* **Try from this page…**: starts the game at this page ([chapter 10](10-trying.md)).
* **The page as the game draws it**, at the bottom: your text over the card's picture, as in the game. It says how many of
  the choices have a condition (a choice whose condition fails is left out in the game).

![The page drawer](images/05-page-drawer.png)

## A dungeon

A **Dungeon** page builds a castle or a mine with the game's own builders. You choose; the game draws the rooms.

1. Click the picture of **A castle** or **A mine**, then a size.
2. **Who is in it**: pick each sort of foe from the list. Its figure stands beside it, as in battle. The numbers say how many stand
   together in one room. **They hold** says how many of the rooms are guarded. **+ Add a leader** puts one foe above the others.
   He waits *deep inside, far from the way in*, or *anywhere* if you prefer a surprise.
3. **Treasure**: **+ Add treasure** puts your own things in the chests. You may also empty the chests of what the game puts there.
4. **Something to find**: one object of your story, in the deepest chest or carried by the leader. The party can always reach it.
5. A line then says when the dungeon is won. Under it, choose whether what the party did **stays done** when it comes back, or the
   dungeon is new each time.
6. **An example** shows every floor from above, as the game builds it: the way in, foes, the leader, chests, stairs and doors, each
   in its colour. **Another example** builds the next one. If you like one, set **The rooms are** to *always the ones shown here*, and
   every player gets those rooms; else each game has its own. Point at a large level to see it at its full size.
7. **Where it leads** has an arrow for each way of coming out: won, left early, beaten, gave up.

![An example of a castle of four floors, the leader on the last](images/05-dungeon-example.png)

**Try from this page…** starts the game at the dungeon's door. The player may save inside whenever no fight is going on. A small mine has a
single level and no chests: there the leader carries your object and your treasure.

Use plain letters in your texts: the game's fonts are small, and a letter they cannot show is named by the drawer.
The rules of texts are in [MODS.md](../MODS.md#texts).

## Choices

A page with choices has one row on the board for each choice. Open the page and each choice is a folded card in the drawer.
Click its header to open it; click again to fold it.

* **The player reads**: the choice's line. By the game's custom a choice starts with three dots, so it continues the
  sentence the page ends with (*...drop a groschen into the bowl.*).
* **Leads to**, as above.
* **Shown only if…**: a condition. The choice is shown only while it holds. Pick what to ask from **Add a condition ▾**:
  money, a number that compares, the city or village the party is at, a member carrying an item, a member knowing a saint or a formula, a yes-or-no value of the
  mod, a [city state](06-quests-state-ways-in.md#city-states) that lasts, a quest, whether the party is where a quest leads or was given, the
  night or a festival, or a formula of your own. Add more with **And…**.
* **+ A test**: the choice asks for a skill or attribute test.
* **When chosen**, with **Add an effect**: what happens when the player picks it.
* **↑ Up** and **↓ Down**, or the grip **⠿** dragged: change the order the choices are shown in.
* **Remove this choice**: a page must keep at least one choice that is always shown.

A page has up to 20 choices.

![A choice with its condition and its effects written as sentences, beside its page on the board](images/05-choice.png)

In a condition or an effect, every word you may change is a small list or box in the sentence. Hover one for what it does.
**Check** warns about a "Give an item" with no item chosen, so a half-built effect is not forgotten.

### Choosing an item, a saint or an enemy type

Where a list is long, such as the game's items, the Workshop gives a **searchable** picker. The button says **Choose an
item…** (or a saint, a formula, an enemy type) until you pick; nothing is chosen for you. It opens a list with a **Search
by name…** box, and the things your **This mod** adds first, then **The game's** own.

## Card settings

**⚙ Card settings** (top right) opens a drawer for the card as a whole.

* **Name in the list**: the card's name in the Workshop's tabs and map. Only you see it.
* **Picture**: **Choose a picture…** opens the picker (below).
* **Music**: the music that plays on the card, one of the mod's sounds ([chapter 9](09-pictures-sounds.md)).
* **Where the player finds it**: the ways in. **A line on a menu ▾**, **+ Met on the road**, **+ At a spot on the map**, **+ On a date**, and a sentence for each way
  already there, with **Change…** and **Done**. A **▶** at the end of a way starts the game at that place.
  See [chapter 4](04-story-map.md).
* **Saved games**: the game's own card a saved game reopens at when it was saved during this card. Saved games keep the
  1992 game's format, so a game saved on your card must name one of the game's cards, and it then loads in the game
  without your mod. The Workshop sets it from the card's way in (a line at the city gate files it at the gate; an
  encounter files it at the travel map), and a grey line says why. **Change…** picks another place; a place you picked by
  hand stays when the card's ways change.
* **For experts**: the card's inner name, **All the texts** (every text key of the card, for translators), and **Remove this
  card**.

![The Card settings drawer](images/05-card-settings.png)

### The picture picker

**Choose a picture…** opens a picker with:

* **This mod's pictures**: *No picture*, every PNG of your mod, and **Use a picture of my own…** to take a PNG from your
  disk.
* **If the picture is missing, show**: the game's picture the card shows when yours cannot be loaded.
* **The game's pictures**: a grid of thumbnails, from your own game folder, with **Or by number** for a picture you know.

The size to aim for, and what the game does with other sizes, is in [chapter 9](09-pictures-sounds.md).

![The picture picker](images/05-picture-picker.png)

## A note on words

The Workshop says **choice**, as the player sees it. In the files of a mod (`mod.json`), a choice is called `"options"`
([MODS.md, Options](../MODS.md#options)).

Next: [Story: quests, mod state, encounters and lines on the menus](06-quests-state-ways-in.md).
