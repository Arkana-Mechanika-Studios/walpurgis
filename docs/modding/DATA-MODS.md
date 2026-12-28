# Data mods: writing a card

For writers. A data mod adds to what the game does: a new **card** (a scene with a picture, a text and choices), a
different card in place of one of the game's, or different values for the game's **items, cities, enemies, formulae and
saints** (prices, weights, shops, a tougher band of foes, a cheaper potion, an easier saint; see [Changing the game's items
and cities](#changing-the-games-items-and-cities), [Enemies](#enemies) and [Formulae and saints](#formulae-and-saints)). Unlike a picture or sound pack, a data mod changes the game itself, so a game
played with one is *modded* and no longer plays as the 1992 game would. This page is a short, friendly introduction.
The full reference, with every key and rule, is [MODS.md](../MODS.md). The game's records (items, cities, places, formulae, saints,
enemies), with every field and which ones a mod may change, are listed in [RECORDS.md](RECORDS.md).

## Safe by design

A mod is data: a `mod.json` file in a folder of its own, and the files it names. Reading it never runs anything, so a mod cannot harm your computer
or your saved games. It is played whole or not at all: if anything in it is wrong, the game starts without it and the console says
which mod and which field.

## The folder and the file

```text
mods/
  my-first-mod/
    mod.json
    sound/            (optional: music for your cards)
```

Put the folder in a `mods` folder next to the program. `mod.json` allows comments (`//`, `/* */`) and trailing commas:

```json
{
  "spec": 1,
  "id": "my-first-mod",
  "name": "My first mod",
  "version": "1.0.0",
  "description": "What the mod does, in a sentence.",
  "engine": ">=1.3.0 <2.0.0",
  "kinds": ["cards"],
  "cards": [ ]
}
```

The mod's id is its folder name, and `id` says it again. `engine` is the program versions it runs on, `kinds` what it holds
(here cards; a mod that changes records adds `"records"`): [MODS.md](../MODS.md#modjson) explains every field.
`Walpurgis --check-mod my-first-mod` checks it without starting the game. Play it in one of three ways:

* the launcher's **Mods** tab: tick it;
* command line: `Walpurgis --mod my-first-mod` (once per mod; they load in that order);
* settings file: `"mods": ["my-first-mod"]` ([SETTINGS.md](../SETTINGS.md)).

When the game starts, the console says what each mod added, replaced or refused.

## What a card is made of

The game moves from card to card, and each card says which comes next. The game's own cards are numbered 0 to 365. Your
cards:

* a **new card** takes a number from 366 up (to 32767);
* a card with one of the game's numbers **replaces** that card, and only if it says `"overrides": true`. The game's own
  card stays available to it as `"next": "original"`.

A card has `pages`, run one after another until one leads to another card. A page is one of six kinds:

```json
{ "id": "start", "text": "Some text.", "next": "more" }
{ "id": "ask", "text": "A question?", "options": [ ... ] }
{ "id": "roll", "chance": 25, "next": 366, "otherwise": "original" }
{ "id": "back", "ifPreviousCard": [2, 366], "next": "original", "otherwise": "roll" }
{ "id": "light", "if": { "has": "item:58" }, "next": "lit", "otherwise": "dark" }
{ "id": "climb", "test": { "attribute": "Agility" }, "next": "top", "otherwise": "fall" }
```

* a **text** page shows text over the picture, and goes on to `next`;
* an **options** page shows text with choices, each leading somewhere;
* a **chance** page has no text: `next` with that chance in 100, else `otherwise`;
* an **ifPreviousCard** page has no text: `next` if the card shown before was one of the numbers, else `otherwise`;
* an **if** page has no text: `next` if its test holds (money, an item carried, a saint known, an expression), else `otherwise`;
* a **test** page has no text: `next` if a skill or attribute test passes, else `otherwise`.

An option is `{ "text": "...", "if": { "groschen": 1 }, "do": { "groschen": -1 }, "next": "gift" }`: a line the player picks, an
optional condition (`if`: money, or a test of items and saints, which leaves the line out when it fails), what choosing it
does (`do`: money, `hours` that pass, or an item or saint action), and where it leads.

## Items and saints

A card can give, take and test the game's own items and saints, by their numbers in the game's lists: `item:58` (0 to
199) and `saint:22` (0 to 135). The Workshop lists them all with their numbers (*Changes to the game*, or the game's records read only); its Check names each one
your mod uses. The names never go into your mod: they are the game's words, in the player's language.

```json
{ "text": "...drop a groschen into the bowl.", "if": { "groschen": 1 },
  "do": { "groschen": -1, "giveItem": "item:58" }, "next": "gift", "ifNoRoom": "no-room" }
{ "text": "...light a candle.", "if": { "has": "item:58", "who": "anyone" }, "do": { "takeItem": "item:58", "from": "anyone" }, "next": "light" }
{ "id": "light", "if": { "not": { "knows": "wayside-shrine:travellers-patron" } }, "next": "saint", "otherwise": "vigil" }
{ "id": "saint", "text": "...", "do": { "teachSaint": "wayside-shrine:travellers-patron" }, "next": 2 }
```

(The shrine's candle teaches a saint of the mod's own, a [new saint](#new-saints); a game saint is named `saint:22` the same way.)

The actions are `giveItem` (with `count`, `quality`, `to`), `takeItem` (`count`, `from`), `loseItems`, `keepItems`
(`percent`), `teachSaint` and `teachFormula` (`grade`, `to`); the tests are `has` (with `count`, `quality`), `knows`,
`knowsFormula` (`grade`) and `not`, for `who`. Each runs
the game's own rule, so your candle is the game's candle. When a pack is full the item goes to the next member with room;
when nobody has room it is not given and `ifNoRoom` leads on. After a gift the text can name it: `$ItemName`. The full
tables are in [MODS.md](../MODS.md#items-and-saints).

## Skill tests, standing and fame

An option can test a skill or an attribute as the game's own cards do, then lead one way or the other:

```json
{ "text": "...kneel at the shrine and pray a while.", "do": { "hours": 1 },
  "test": { "skill": "Religion", "who": "best", "chance": "skill(chosen, Religion) + 15" },
  "next": "blessed", "otherwise": "prayer" }
{ "id": "blessed", "text": "$ChosenOneName prays with the old pilgrim ...", "do": { "reputation": [1, 3] }, "next": 2 }
```

The able member best at it is tested (or `worst`, the `leader`, a member's number); the text then names them
`$ChosenOneName`, and a later action can say `"to": "chosen"`. The chance is kept between 1 and 99 and rolled as the
game's cards roll it (40 passes 41 times in 100), and the skill is practised either way unless `"practice": false`.
Holding Shift over the line shows the chance. A chance or an `if` may be a short expression in quotes
(`"fame >= 100 and skill(leader, Religion) > 30"`), checked when the mod loads.

A card can also change skills and attributes (`addSkill`, `addAttribute`, `practice`), wound and heal (`injure`,
`heal`), pass days or wait for an hour (`days`, `until`), and change the party's standing at a city (`reputation`: the
game's own random change, here or at a named city) or its fame (`fame`: a prize, or a cost). Each runs the game's own
rule under the rules preset being played. A fame cost under the **Original** preset follows a bug of the original
program, as on the game's own cards: the fame becomes the cost minus the fame. Under Fixed and Restored the cost is just
taken off; the Workshop's Check reminds you. The full tables are in [MODS.md](../MODS.md#skill-tests).

## What a mod remembers

A mod can keep its own values in a game: flags (yes or no), counters and dates, one for the whole game or one per city
or place. It declares them at the top of `mod.json`, and its cards set and read them:

```json
"state": { "visits": { "kind": "counter" }, "blessed": { "kind": "flag", "scope": "place" } }

{ "id": "visit", "if": "state.visits >= 1", "next": "again", "otherwise": "shrine" }
{ "id": "shrine", "text": "...", "do": { "set": "visits", "to": "state.visits + 1" }, "options": [ ... ] }
"do": { "set": "blessed", "to": true, "for": { "days": 30 } }
```

The values are kept in the saved game's companion file, never in the `.SAV` or in the game's own events. A game loaded
without the mod keeps them, unused, in every later save, so they come back with the mod. A new version of the mod keeps
every value whose name, kind and scope it still declares. An expression can also read a few of the game's own place
values, without changing them: `inCity`, `citySize`, `festival`, `hasBuilding(Cathedral)`, `standingBand`. The full rules
are in [MODS.md](../MODS.md#mod-state).

Two more things are useful on a new card: `savesAs`, the game's own card that a saved game names in your card's place, so
that the original game can still load the save (without it, the travel map: a game loaded without the mod goes on from the
map), and a `picture` (a number or name; 4 is a city gate). A card with a `name` can be led to by it
(`"next": "$Chapel"`, or `"other-mod:$Chapel"` from another mod: [MODS.md](../MODS.md#a-card-by-its-name)). The numbers are
listed, with our names for them, in [CARD-NUMBERS.md](CARD-NUMBERS.md) (12 the travel map, 98 the end of the game, the six
places' cards, and every card a mod may lead to or save as) and [PICTURE-NUMBERS.md](PICTURE-NUMBERS.md) (each picture with
the cards that show it).

## Met on the road

A mod's card can be met on the travel map, as the game's own road encounters are. List it in `encounters`, beside `cards`:

```json
"encounters": [ { "card": 366, "terrain": ["road", "woods"], "when": "day", "weight": 2, "notAgainDays": 7 } ]
```

How often the party meets something stays the game's own; the mod only adds to what may be met. `weight` counts entries of
the terrain's own table (the road has 29: weight 2 is met 2 times in 31), the game's own encounters keep their odds between
them, and with no mod encounter that applies the game draws exactly as before. When the encounter's cards lead back to the
map (`"next": 12`), the party is back in the open country. Such a card saves as the map
(`"savesAs": 12`, or none written). The full rules are in [MODS.md](../MODS.md#encounters).

## On a date

A mod's card can start by itself: on a day of the year, a saint's day, around Easter, some days after a quest was started or when its
deadline passes, or some days after a choice (`later`). List it in `events`, beside `cards`:

```json
"events": [ { "id": "midsummer", "on": { "day": 24, "month": 6 }, "card": 366, "where": "city" } ]
```

It starts at the next menu or step on the map, never in the middle of another card, and a stay at an inn ends on that day. The full
rules are in [MODS.md](../MODS.md#events-on-a-date).

## A city changes for a time

A mod can besiege a city, hold a fair in it, or put it in a state of your own. Describe the state in `cityStates`, beside `cards`, and
let a card begin it with an effect:

```json
"cityStates": { "plague": { "title": "Plague", "prices": { "buy": 150 }, "menus": [ { "at": "citySquare", "hide": ["market"] } ] } }
```

```json
"do": { "cityState": "plague", "at": "city:12", "for": { "days": 30 } }
```

The conditions, the menus' lines and the rest are in [MODS.md](../MODS.md#city-states).

## At a spot on the map

A mod's card can also come up when the party walks to one spot of the travel map. List it in `mapEvents`, beside `cards`:

```json
"mapEvents": [ { "id": "hermit", "at": [152, 410], "within": 2, "card": 366, "when": "day", "repeat": "once", "mark": true } ]
```

`at` is the square's column and row; the Workshop's card settings pick it on the whole map. The card comes up when the party is
within so many squares (`within`, 0 to 10), once in a game or again after some days (`{ "days": 30 }`), always or with a
`chance`; `mark` shows a pennant on the player's map, or [a small picture of your own](../MODS.md#a-picture-of-your-own-on-the-map). Saved games remember it by its `id`. Give the card `"savesAs": 12`. The
full rules are in [MODS.md](../MODS.md#map-events).

## A place of your own on the map

A mod can put a village, a castle, a cave or a town of its own cards on the travel map. List it in `places`, by a key of your own:

```json
"places": { "mill": { "name": "Old Mill", "kind": "village", "at": [152, 410], "card": 366 } }
```

The party walks onto it and card 366 opens; without a `card` a plain page says the name. `if` makes the place come and go with your
story, a quest can lead there (`"destination": { "place": "old-mill:mill" }`), and games already begun get it too. The travel map shows its
name only with `notice` (how near the party must be, in squares). A saved game loads without
the mod: the party then stands on the map at that square. The Workshop's *New in this mod › Places* picks the square on the map and the
picture among the game's. The full rules are in [MODS.md](../MODS.md#new-places).

## A line on the game's menus

A mod can add a line to one of the game's menus, leaving the card's own lines as they are: in eighteen
places of a city (the gate, the main street, the market, the inn, the church, the docks ...), a village's square, a castle
or a country monastery, by day or night. List it in `attachments`:

```json
"attachments": [ { "at": "cityGate", "when": "day", "card": 366, "text": "...stop at the old pilgrim's shrine by the road." } ]
```

The line comes after the card's own, in their colour; an `if` shows it only while something holds. Choosing it moves on to
your card, and `"previous"` leads back: the game's card runs again from its start. Give such a card the way in's card as
`"savesAs"` (2 for the gate). There is no limit to the lines; a menu that grows too long is shown in pages. The full
rules are in [MODS.md](../MODS.md#attachments).

## A first mod: a card of your own

Here is a small card that nothing leads to yet, and then the card that leads to it. Save it as `mods/my-first-mod/mod.json`:

```jsonc
{
  "spec": 1,
  "id": "my-first-mod",
  "name": "My first mod",
  "version": "1.0.0",
  "description": "A signpost before a city's gate.",
  "engine": ">=1.3.0 <2.0.0",
  "kinds": ["cards"],
  "cards": [
    {
      // new card: a signpost by the road
      "number": 366,
      "name": "$Signpo0",
      "savesAs": 2,
      "picture": 4,
      "pages": [
        {
          "id": "post",
          "text": "By the road to $PlaceName stands a leaning signpost, its arms carved with the names of towns you have never heard of.\nWhat will you do?",
          "options": [
            { "text": "...rest here an hour.", "do": { "hours": 1 }, "next": 2 },
            { "text": "...walk on to the gate.", "next": 2 }
          ]
        }
      ]
    },
    {
      // the game's card 2 (the city gate by day): one time in four, the signpost comes first
      "number": 2,
      "overrides": true,
      "name": "$SigGt00",
      "pages": [
        { "id": "start", "ifPreviousCard": [2, 366], "next": "original", "otherwise": "roll" },
        { "id": "roll", "chance": 25, "next": 366, "otherwise": "original" }
      ]
    }
  ]
}
```

Card 366 shows picture 4, a text and two choices, and leads back to card 2. Card 2 is the way in: coming from the signpost
or from the gate itself it runs the game's own gate card at once; otherwise it sometimes goes to 366 first. Without the
override, nothing in this mod would lead to the new card. (There are easier ways in: [a line on the game's
menus](#a-line-on-the-games-menus), [a meeting on the road](#met-on-the-road), [a spot on the map](#at-a-spot-on-the-map) or [a date](#on-a-date).)

Start the game with `--mod my-first-mod` and come to a city by day. Look at the console for lines such as
`card 366 (0x16E): added by mod ...`.

## Texts

Printable ASCII and line breaks (`\n` in JSON). Names such as `$PlaceName`, `$Money1`, `$ChosenOneName`, `$he` and `$his` work as in
the game's own cards (the list is `src/Darklands.Cards/TextVariables.cs`); a `$` always starts a name, so a plain `$` cannot be
shown. Keep texts short enough to fit the card window, as the game's own cards are. A card's `name` is 1 to 12 characters,
without spaces, and not one of the game's.

**Translating your mod.** Every page text and option line has a key made from your mod's id, the card and the page's
`id` (`mod-my-mod-card-366-start`, `mod-my-mod-card-366-start-option-1`). The Workshop's **Copy the cards' text keys** (its *…*
menu) copies them all with your English words, ready to paste into `text/<language>/cards.ftl` in your mod and translate; a
language pack may translate them too, and wins where both do. Without a language pack your own words show.
[MODS.md](../MODS.md#translating-a-mod) has the details.

**In the Workshop** you need not write any of this by hand. With a mod open, *Story › Cards* shows the mod's cards on a **story
map**, and each card as a **storyboard**: a box per page, joined by dragging, with a drawer to write the page's text and
choices, and what they ask and do as phrases with lists and boxes. *Save* writes `mod.json` and keeps everything else in it as you wrote it,
comments included. *Try from this page…* starts the game at the page shown. *Copy from the game's cards…* gives your mod a new
card with the shape of one of the game's (its pages, choices and picture) and words of your own to write: the game's words are
never copied. The guide shows it all with pictures: [the story map](../workshop/04-story-map.md), [the
storyboard](../workshop/05-storyboard.md).

## Music for a card

A card may name a sound file of your own (`.ogg`, `.wav` or `.mid`, inside the mod's folder):
`"music": "mod:my-mod/sound/signpost.ogg"` (or, as before 1.3, `"music": "sound/signpost.ogg"`). It plays while the card is
shown, in place of the game's piece. The rules for music per card (and the ten cards that silence music) are in
[AUDIO.md](AUDIO.md#music-per-card). A `.mid` needs a SoundFont, which you supply.

## Pictures and sounds of your own

*Beta, release 1.3: the format may still change before the mod format is final.*

A card may show a picture you made and play a sound you made. Put them in the mod's folder (say `pictures/` and
`sound/`) and name them `mod:<the mod's id>/<path>`, the id being the folder's name:

```json
{
  "number": 366, "savesAs": 2, "name": "$Signpo1",
  "picture": "mod:my-mod/pictures/signpost.png",
  "pictureFallback": 4,
  "pages": [ { "text": "...", "do": { "sound": "mod:my-mod/sound/creak.ogg" }, "next": 2 } ]
}
```

* **The picture** is a PNG, best 1280x800 (four times the game's 320x200; up to 2560x1600). The party's column covers its
  left 240 pixels (60 of 320) in the game. The game makes the 320x200 picture in its 256 colours from it, the one it
  fades and greys and the one the replay and plain screenshots see; players with *Mod pictures: Full* (the default)
  see your PNG itself over it, sharp. Or draw the 320x200 version yourself (`"smallPicture"`). The card's text is black;
  `"lightText": true` makes it white over a dark picture. `"pictureFallback"` is the game's picture shown if your file
  cannot be (missing, too large, not a PNG).
* **A sound** (`.ogg` or `.wav`, in a page's or an option's `"do"`) plays once, over the game's music and sounds, when the
  page shows or the option is chosen; at most 30 minutes and 200 MB.

Every detail: [MODS.md](../MODS.md#pictures-picture-of-the-mods-own).

**In the Workshop.** With a mod open, the sidebar's *Pictures* and *Sounds* (under **Pictures and sounds**): each picture
is shown as the game will draw it, the card window with the text of a
card that shows it, the 320x200 picture the game makes and your large one; each sound with its length and where the cards
play it, and *Play* opens it in your system's player. *Import a picture…* or *Import a sound…* copies a file into the mod's `pictures` or `sound` folder;
*Copy* gives the line a card needs in `mod.json` (the page does not write `mod.json`, so your comments stay as they are).
*Check* finds what the game could not use (a missing file, a picture too large or interlaced, a hand-made picture that is not
320x200, a sound too long) and notes what is only advice (proportions far from 16:10, a file no card uses), each in the
problems panel at the bottom; *Pack to share…* refuses a mod with such a problem.

## Changing the game's items and cities

*Beta, release 1.3: the format of these files is provisional and may still change before the mod format is final.*

A mod can also change the game's own records: an item's price, weight or rarity, a city's shops, its buildings. It does not
need any card for that: a `mod.json` whose `kinds` are `["records"]` (and no `cards`), and a folder `records`:

```text
mods/
  dearer-roads/
    mod.json
    records/
      items.json
      cities.json
```

Each file lists records by their id and the fields the mod sets, under the names of [RECORDS.md](RECORDS.md):

```json
// records/items.json: these items cost more
{
  "item:59": { "value": 55 },
  "item:71": { "value": 260, "rarity": 4 }
}
```

```json
// records/cities.json: city 5's merchant keeps better wares
{
  "city:5": { "shopMerchant": 40 }
}
```

The value written is the value the field gets; every field the mod does not name keeps the game's value. The game checks
the files when it starts, like the cards: a field it does not know, a value out of range or a record it does not have
leaves the whole mod out, and the console says which file, record and field. Two mods setting the same field conflict: the later one is
not played, unless it names the earlier in its `loadAfter` or `requires`; then its value wins, and the console says so
([MODS.md](../MODS.md#two-mods-on-one-card-or-one-field)).

**In the Workshop.** The Workshop's mod window edits these files for you ([MODS.md](../MODS.md#making-a-mod-in-the-workshop)
has the whole of it). *New mod…* (the start page's *Make a mod*, or the *…* menu) asks the
mod's name, proposes its id from it (`My first mod` → `my-first-mod`; you may type another) and makes the mod's own folder,
`mods/<id>`, in the game's `mods` folder (*Browse…* chooses another place); it refuses a folder that is already a mod, holds
mods (the `mods` folder itself) or holds other files. *Open a mod…* opens a mod folder. The Overview's *About this mod*
edits the mod's name, version, description, authors and licence in `mod.json` (the file's other lines and comments stay);
until you write them, the Overview lists the placeholder description and the missing author under *To do before sharing*.
Choose a kind under *Changes to the game*, pick an item or a city and type the new values: a changed field says *was 16 ·
undo* beside it (*undo* puts the game's value back), and Ctrl+Z takes back the last change of all. *Change many…* (above
the list) changes one field of every record listed (a search narrows the list) by a percentage, after a preview of each
record's value now and after. *Save* writes the record files; *Check* gives the game's own messages about the files as
saved, and the check of the mod's own pictures and sounds (above), in the problems panel: with changes not saved yet it says
so first, and that they were not checked, never that the game plays the mod. *Try in the game ▾* (which saves first) starts the game with the mod at one of a city's shops, or arriving in the city: the cities are
listed by name, and only the shops the chosen city has (a quality above 0, with the mod's changes). *Pack to share…* saves, checks
the mod and makes `<id>-<version>.zip` beside its folder, ready to share: one folder inside, a `README.txt` and a
`CONTENTS.sha256` with each file's checksum. The values the page shows are read from your game folder; a packed mod holds
only the numbers it sets.

**Items in a saved game.** A stack in a pack keeps its own copy of its item's type and weight. In a game played with a mod
that changes them, the packs take the mod's values when the game loads; loaded without the mod, they keep the values saved.

## Enemies

*Beta, release 1.3: the format is provisional.*

A mod can make the game's foes tougher or weaker: their attributes, skills, weapons and armour, in `records/enemies.json`.
A record names an **enemy type** (`enemy:7`) and changes the sheets of the kind it fights with:

```json
// records/enemies.json: the road's bandits, every variant, tougher
{
  "enemy:7": { "attributeStrength": 26, "skillEdgedWeapons": 50, "armourQuality": 32, "weapon2": 3 }
}
```

* **Variants.** An enemy's kind has one to five sheets; a battle picks one by the band's quality. A record changes them
  all, or only one with `"variant": n` (`{ "enemy:7": { "variant": 3, … } }`).
* **Shared kinds.** Several types fight with the same kind, and a change reaches all of them. The example's type 7 shares
  its kind with seven other types, so they get tougher too. The Workshop lists them before you change anything: on the
  enemy's form, and in *Change many*, which names every type outside the list that a listed type's kind reaches.
* **Weapons and armour** are written as item numbers; the game puts the item's type beside each one, as it keeps them.
* **From the next battle.** A battle saved in progress keeps its own enemies. How many foes a band has is a battle's, not
  an enemy's: a card's battle page gives it ([Battles](../MODS.md#battles)), and its foes of a changed type are the
  mod's. The enemy's page (its tab *In the mod's cards*) lists the battles of the project's cards that fight it, each with *Play card*.

**In the Workshop.** Under *Changes to the game*, *Enemy types*: the tabs *Fighting numbers* and *Weapons and armour* hold
the fields; *The sheet in battle* shows the enemy's sheet as the battle's information screen (E) draws it, the game's beside the mod's, the types that share its kind, and a choice of *every variant* or one.
That screen is the game's own: it shows the enemy's armour and weapons, each with the game's word for how good the fighter is
with it, but not its strength or other numbers, which show in how it fights. The word grades the enemy's edged-weapons skill (its
bows skill after a missile weapon), one step for every 20 skill points (the lowest word at 0-19, the top one at 100); it is not the
quality of the gear or your party's skill, and on Expert difficulty the game shows no word. To see it move, change the enemy's edged or
bows skill; the page shows the band of the sheet's skills. In a battle the band's group bonus can lift a fighter one step above its sheet. *Check* warns when two types of one kind are given
different values for the same field: they write the same sheets, so only the last in the file plays.
Weapons and armour are picked by name from your game's items. *Try in the game* → *Fight a band* starts the game with the
mod in a battle on the road against a band of that enemy, the same band each time; press E there to see their armour and
weapons.

The example is [`docs/mods/tougher-band`](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/mods/tougher-band/mod.json) (in a release: `Workshop/examples/example-mod-tougher-band`).

## Formulae and saints

A mod can change an alchemical formula's numbers, in `records/formulae.json`, and a saint's, in `records/saints.json`:

```json
// records/formulae.json: Solomon's Eater Water, easier and with fewer ingredients
{
  "formula:12": { "mysticNumber": 97, "ingredient1Count": 1, "ingredient5Count": 0 }
}
// records/saints.json: St.Christopher, reached with less Virtue
{
  "saint:22": { "minVirtue": 10 }
}
```

* **A formula** has a mystic number (the lower, the likelier a brew succeeds: the chance is 100 + Intelligence + Alchemy −
  mystic number for one batch), a risk (0 low, 1 medium, 2 high: how badly a failed brew goes) and up to five ingredients,
  each a count and an item. The items are the 23 the brewing bench counts, Pure Gold to Melancholic Base. A count of 0
  empties a slot, and the ingredients end at the first empty one: the Check refuses a filled slot after an empty one, and a
  formula with none. Which potion a formula makes, and at which grade, stays the game's: it follows from its number.
* **A saint** has a feast day (the day of the year, shown on the prayer screen; in the Restored rules a prayer on it gives
  back half the favor offered: [the saint's own day](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/restored/saint-day-refund.md)), the least and the most Divine Favor a
  prayer spends, the least Virtue that reaches the saint, and a base chance. The chance is (Virtue − least Virtue) / 2 +
  base chance + favor spent − least favor. The saint's picture, and what a prayer does, stay the game's.
* **At once.** The bench and the prayer screen read the mod's numbers. A brew already started keeps its chance.

**In the Workshop.** Under *Changes to the game*, *Formulae* (its tab *On the alchemy screen*) shows the formula's page as the alchemy screen draws it (mystic number,
risk, ingredients, the chance of an alchemist with Intelligence and Alchemy 30), the game's beside the mod's; the ingredients
are picked by name. *Try in the game* → *Open the alchemy bench* starts the game with the mod at the bench, the first member
knowing the formula and carrying its ingredients. *Saints* (its tab *Feast day and chance*) shows the feast day as the prayer screen does and the prayer's
"Success" for members of Virtue 20 to 80; *Pray at the church* starts the game at a city's church, the first member praying
to the saint, on its feast day if asked.

The example is [`docs/mods/feast-and-brew`](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/mods/feast-and-brew/mod.json) (in a release: `Workshop/examples/example-mod-feast-and-brew`):
formula 12 cheaper, with four ingredients, and St. Edward the Confessor's feast day on 5 January.

## New items

A mod can add items of its own, in `records/items.json`. Each says what it is, its **kind** (a trinket, a tool, a light, an
instrument, a mount, a weapon, ammunition, armour or a shield, with a category for the fighting kinds): the game treats it
as it treats items of that kind, and a saved game holds the kind's plain game item in its place, so the game loads without
the mod. A weapon fights with numbers of its own, an armour protects with its own, and shops may sell it:

```json
// records/items.json of the wayside shrine: the pilgrim's badge, and a staff sold by chance at two kinds of shop
{
  "wayside-shrine:pilgrim-badge": { "kind": "trinket", "name": "Pilgrim's badge", "shortName": "Badge", "value": 8, "notTraded": true },
  "wayside-shrine:pilgrims-staff": {
    "kind": "weapon", "category": "polearm", "name": "Pilgrim's staff", "shortName": "Staff", "value": 12, "weight": 6, "rarity": 7,
    "hands": 2, "blowTime": 45, "damage": 5, "penetration": 1, "leastSkill": 8, "leastStrength": 14, "fullStrength": 30,
    "animation": "item:22",
    "shops": { "stock": "chance", "at": [ "artificer", "monastery" ] }
  }
}
```

* **The id** is the mod's id, a colon, and a name of lower-case letters, digits and `-`. `kind` (with its category) and
  `name` are required; `shortName`, `value`, `weight`, `quality`, `rarity` and `notTraded` are the plain item's when not
  written.
* **A weapon's numbers** (`hands`, `blowTime`, `damage`, `penetration`, `leastSkill`, `leastStrength`, `fullStrength`, and
  `reload` for a missile weapon) are all required, each in a range the check gives; `animation` borrows a game weapon's
  battle picture of the same category. **An armour** gives its `protection`. A shield and ammunition have none.
* **Sold in shops**: `"shops"` with `"stock": "always"` or `"chance"` (the game's own chance by city size and rarity), the
  kinds of shop that sell it (only those that deal in its kind), and optionally the cities. Whether a shop has it is fixed
  for a whole game, as the game's own stock, and never moves the game's dice; a mod added to a game under way stocks its
  items as if it had always been there.
* **Cards give it by its id**: `{ "giveItem": "wayside-shrine:pilgrim-badge" }`, and test it with `has`. Loot never draws
  a new item.
* **55 at most** in all the played mods (numbered 200 on, in load order).
* **A saved game** holds the plain item, and its companion file where the new item was (in a pack, a slot, a store, loot):
  loaded without the mod, the badge is an iron spike; with it, the badge is back.
* **Older mods** name a game item with `"standIn"` instead of a kind: they load exactly as before (the item takes that
  item's kind and numbers, and saved games hold that item); the Workshop writes the kind when it saves them.

The example is the wayside shrine's pilgrim's badge, which the pilgrim gives when the pilgrimage is done, and its pilgrim's
staff. [MODS.md](../MODS.md#new-items) has every field and rule, the kinds and their plain items, the fighting numbers with
the game's own, and the kinds of shop; in the Workshop, the sidebar's **New in this mod › Items** lists the mod's new items.

## New enemy types

A mod can add enemy types of its own, in `records/enemies.json`: each is one of the game's types, its **base**, with sheets
of its own. It looks and fights as the base does (its figures and colours, the weapons it may carry, missiles and spells),
under the mod's name and with the numbers the mod sets:

```json
// records/enemies.json of the wayside shrine: the road robbers, built on the Bandit
{
  "wayside-shrine:road-robbers": { "base": "enemy:7", "name": "Road robber", "attributeAgility": 22, "armourQuality": 15,
                                   "variants": { "3": { "armourQuality": 25 } } }
}
```

* **The id** is the mod's id, a colon, and a name of lower-case letters, digits and `-`. `base` and `name` (20 letters at
  most) are required. The numbers are those of a game enemy's record ([Enemies](#enemies)): attributes, skills, armour,
  shield, missile weapon, ammunition, hand weapons and their qualities. Written at the top, a number goes on every sheet;
  in `"variants"`, on one variant's sheet only (a band's quality picks the variant).
* **Its own sheets.** The type gets copies of its base's sheets, one per variant, so its numbers never change a game enemy,
  and another mod that changes the base (such as the tougher band) does not change it. The game's rules for a sheet (which
  troops keep their missiles, the monks' and alchemists' training, the Hell Locust's potion, the knights) treat the copies
  as the base's sheets. A mod cannot set `template`, `weapons`, `usesMissiles` or `castsSpells`: choose a base that fights
  as wanted.
* **How many.** The game numbers new types from 82 on and their sheets from 71 on, in the played mods' load order. All the
  played mods' new types may take 185 sheets: a type takes one per variant of its base's kind (the Bandit's three). A mod
  whose types would pass it is left out whole, with a line in the log.
* **Where it fights.** Only in the mod's cards' battles (`"enemy": "wayside-shrine:road-robbers"`) and the Workshop's Try:
  the game's own encounters never bring it.
* **Saved games.** Nothing of it is saved in the `.SAV`. A card's battle is not saved in the middle, as the game's road
  ambushes are not, so no saved battle holds a new type.

The example is the wayside shrine's road robbers, who fall on the pilgrim on the road. [MODS.md](../MODS.md#new-enemy-types)
has every field and rule; in the Workshop, the sidebar's **New in this mod › Enemy types** lists the mod's new types.

## New saints

A mod can add saints of its own, in `records/saints.json` beside the game saints' changes: each is on one of the game's
saints, its **base**. A prayer to it does what a prayer to the base does, under the base's own conditions, unless it has
**help of its own** (below); the mod gives its name, short name, description, one of the prayer screen's pictures and its
numbers:

```json
// records/saints.json of the wayside shrine, shortened: a patron of the roads on saint 81 (its help of its own left out)
{
  "wayside-shrine:travellers-patron": { "base": "saint:81", "name": "St. Wayfarer", "shortName": "Wayfarer",
                                        "description": "Patron of those on the roads.", "feastDay": 200, "background": 3 }
}
```

* **The id** is the mod's id, a colon, and a name of lower-case letters, digits and `-`. `base` and `name` (23 letters at
  most) are required. `shortName` (12 letters; else the name's first letters), `description` (348 letters, shown on the
  prayer screen), `background` (the prayer screen's picture, 0 to 13), and the numbers of a game saint
  ([Formulae and saints](#formulae-and-saints)): `feastDay`, `minFavor`, `maxFavor`, `minVirtue`, `baseChance`. What it does
  not give is the base's, as the game has it: another mod's change to the base does not reach it.
* **The base's prayer.** Whom the prayer is for, what it does, and its conditions are the base's: a saint on St. Agnes's
  number (saint 2) still needs an able woman in the party. Two saints on one base share what the base keeps running (a
  second prayer renews it). The Check notes the bases whose prayer teaches another saint (27 and 30) and those whose prayer
  differs between the Original rules and the Fixed and Restored ones.
* **Help of its own.** Its `help` is a list of the game saints' own building blocks with the mod's numbers (raise a skill
  for a day, heal, standing, a protection, a gift ...), with conditions around any part (`{ "if": "open-country", "help":
  [...], "else": [...] }`); [SAINT-HELP.md](SAINT-HELP.md) lists every block. A saint with help of its own may leave out
  its base and give all five numbers instead.
* **How many.** The game numbers new saints from 136 on, in the played mods' load order: 24 in all. A mod whose saints would
  pass it is left out whole, with a line in the log.
* **Where it is known.** Only the mod's cards teach it (`"teachSaint": "wayside-shrine:travellers-patron"`) and test it
  (`"if": { "knows": "wayside-shrine:travellers-patron" }`); an expression's `knows(m, saint:N)` takes the game's saints only.
  The game's own monasteries, hermits and libraries never give one. A member who knows it finds it on the character sheet's
  Saints scroll, after the game's saints, and prays to it there.
* **Saved games.** The `.SAV` never holds a new saint: the companion file lists who knows it. Loaded without the mod, the
  member does not know it; the game remembers it, and once the mod is back, the member knows it again.

The example is the wayside shrine's St. Wayfarer, taught at the candle. [MODS.md](../MODS.md#new-saints) has every field and
rule; in the Workshop, the sidebar's **New in this mod › Saints** lists the mod's new saints, each with its help built
block by block on its *Help* tab and *Pray to it*.

## New potions

A mod can add potions of its own, in `records/formulae.json` beside the game formulae's changes: each is on one of the game's
potions, its **base**. Drunk or thrown, it does what the base does; the mod gives its name, short name, value and weight, and
three formulae of its own, grades 1 to 3:

```json
// records/formulae.json of the wayside shrine: a draught for the road, on potion 115 (two grades left out here)
{
  "wayside-shrine:pilgrims-draught": { "base": "item:115", "name": "Pilgrim's draught", "shortName": "Draught", "value": 360,
    "grades": [ { "mysticNumber": 71, "risk": 0, "ingredient1Count": 1, "ingredient1Item": 77, "ingredient2Count": 1, "ingredient2Item": 83,
                  "ingredient3Count": 3, "ingredient3Item": 92, "ingredient4Count": 3, "ingredient4Item": 93 }, ... ] }
}
```

* **The id** is the mod's id, a colon, and a name of lower-case letters, digits and `-`. `base` (`item:95` to `item:116`),
  `name` (20 letters at most) and `grades` are required; `shortName` (10 letters), `value` and `weight` are the base's when
  not given. Each grade has the numbers of a game formula ([Formulae and saints](#formulae-and-saints)): `mysticNumber`,
  `risk` and its ingredients, and may give a `name`, `shortName` and `description` of its own.
* **The base's effect.** A potion on a drunk potion is drunk; one on a thrown potion has its own line in the battle's Throw
  list and throws the base's effect. The Check says which, and notes the bases whose effect differs between the Original
  rules and the Fixed and Restored ones.
* **How many.** A new potion is also a [new item](#new-items) (55 in all, with the mods' other new items). The game numbers
  its formulae from 66 on, in the played mods' load order: 20 potions in all. A mod that would pass either is left out whole.
* **Where it is known.** Only the mod's cards teach a formula (`"teachFormula": "wayside-shrine:pilgrims-draught", "grade": 1`)
  and test it (`"if": { "knowsFormula": "wayside-shrine:pilgrims-draught", "grade": 1 }`); a game formula is `formula:12`,
  without a grade. The game's own alchemists never teach one. A member who knows it finds it at the alchemy bench and on the
  character sheet's Formulae scroll, after the game's formulae.
* **Saved games.** The `.SAV` holds the base in the potion's place and never a new formula: the companion file lists who
  knows which, and a brew under way is written as the base's. Loaded without the mod, the member does not know the
  formula (the game remembers it for when the mod is back), and the brew makes the base potion.

The example is the wayside shrine's pilgrim's draught, taught to the best alchemist when the party saves the pilgrim from the
robbers. [MODS.md](../MODS.md#new-potions) has every field and rule; in the Workshop, the sidebar's
**New in this mod › Potions** lists the mod's new potions, with *Open the alchemy bench* for each.

## Moving a place

A mod can change the game's places too, in `records/places.json`: move a village, castle or other site to another square,
give it another icon, make it more dangerous, or have it lead to a card of the mod's own. A saved game holds its own
places, so these changes reach **new games only**: start a new game with the mod to see them.

```json
// records/places.json: Glogau, a village, three columns east, arriving at the mod's card 380; Sagan's castle more dangerous
{
  "place:128": { "x": 269, "arrivalCard": 380 },
  "place:332": { "danger": 6 }
}
```

Card 380 is in the mod's `mod.json` with `"savesAs": 133`, the village square, which a saved game holds in the village's
record. The check refuses what would break a place: a city cannot move (its square is part of the world map itself), the
dragon lairs stay the game's, and a moved place stands on land inside the map. It warns when a moved place stands next to
another, as the party arriving there may enter either. A place's name is words, changed by a language pack.

In the Workshop, *Places* shows the whole travel map with a pin where the place stands: drag it, turn the wheel to zoom,
and click a square to put the place there (dark squares cannot be picked); the check of that square is shown below it, and *New game at this place* starts a game with the mod standing there. The example is
[`docs/mods/moved-village`](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/mods/moved-village/mod.json); [RECORDS.md](RECORDS.md#places) has every field and rule.

## Saved games

A saved game stays in the original format. A new card is never written into the `.SAV`; its `savesAs` card is. Beside it,
`DKSAVE<n>.MODS.JSON` records the mods, the real card numbers, which kinds of record each mod changes, each mod's own state,
where its new items are (the `.SAV` holds their plain items), who knows its new saints and formulae, when its encounters were last met,
and the places mods the game was started with (a game started without one keeps the game's places, and is told so). Loaded with its mods, the game goes on where it was;
loaded without them, a message names the missing mods and the game carries on from the card the `.SAV` names. Nothing breaks.
A game once played with a mod stays marked, even after the mod is gone.

## What a data mod cannot do yet

Data cards cannot yet fight a battle kept on the disk (a card's own battle they can: [MODS.md](../MODS.md#battles)), be met on a river trip, in a street at night or in camp (only on the map), add a line on the map or in camp (only on the [ways in](../MODS.md#attachments)), or change the game's own events and place flags. A mod adds items only as [new items](#new-items) of a kind, enemy types as [new types](#new-enemy-types) on a
game type, saints as [new saints](#new-saints) on a game saint, and formulae as [new potions](#new-potions) on a game potion; it cannot add cities, nor yet set how many foes a band has. A mod may draw
an enemy type anew over the game's animations ([FIGURES.md](FIGURES.md)); animations with frames, steps or sizes of their own, and
the party's figures, come later. If you build the program yourself you can write cards in C#:
[MODS.md](../MODS.md#cards-in-c) and [CARD_SCRIPTS.md](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/CARD_SCRIPTS.md). The program does not load compiled code from mod folders.

## Where to go next

* Every key, rule and refusal: [MODS.md](../MODS.md).
* Making a mod in the Workshop, step by step and with pictures: [the Workshop guide](../workshop/README.md).
* A whole small storyline: [The Grey Keep](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/mods/grey-keep/mod.json) (in a release: `Workshop/examples/example-mod-grey-keep`; copied by hand, its folder is `mods/grey-keep`).
* A complete small mod with comments: [`docs/mods/wayside-shrine`](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/mods/wayside-shrine/mod.json) (in a release: the Workshop's `Workshop/examples/example-mod-wayside-shrine`; copy it into `mods` as `wayside-shrine`).
* A mod that only changes records: [`docs/mods/dearer-roads`](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/mods/dearer-roads/mod.json) (in a release: `Workshop/examples/example-mod-dearer-roads`; copy it into `mods` as `dearer-roads`).
* A mod that only changes enemies: [`docs/mods/tougher-band`](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/mods/tougher-band/mod.json) (in a release: `Workshop/examples/example-mod-tougher-band`; copy it into `mods` as `tougher-band`).
* A mod that moves a village: [`docs/mods/moved-village`](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/mods/moved-village/mod.json) (in a release: `Workshop/examples/example-mod-moved-village`; copy it into `mods` as `moved-village`).
* Every record and field: [RECORDS.md](RECORDS.md).
* Packs for the same game, which change only how it looks and sounds: [GRAPHICS.md](GRAPHICS.md), [AUDIO.md](AUDIO.md).

## Rights

Write your own scenes. Do not copy the game's own texts into a mod you share. The original's texts and pictures are not free.
