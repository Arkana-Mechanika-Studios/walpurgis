# Mods: adding a card

A mod adds to what the game does: new cards (scenes with a picture, a text and choices), or a different card in place
of one of the game's. Where a [pack](PACKS.md) only changes what the game looks or sounds like, a mod changes the game
itself, so a game played with a mod is a *modded* game: its saved games are marked (below) and it no longer plays as
the 1992 game would.

Without a mod nothing of this is used: the game runs exactly its own 366 cards, which stay the permanent
reference the restoration is checked against.

A mod is data: one `mod.json` file in a folder of its own, with texts, choices and a few effects. Reading a mod never
runs anything from its folder, so a mod cannot harm your computer or your saved games.

A mod may also change fields of the game's items, cities, places, enemies, formulae and saints, with `records/items.json`,
`records/cities.json`, `records/places.json`, `records/enemies.json`, `records/formulae.json` and `records/saints.json` in its folder (release 1.3, beta; the format is provisional): see [modding/RECORDS.md](modding/RECORDS.md#changing-records-with-a-mod)
for the rules and [modding/DATA-MODS.md](modding/DATA-MODS.md#changing-the-games-items-and-cities) for an introduction. A mod
of records only needs no `cards`.

## Playing with a mod

Name the mod when the game starts:

* the launcher's **Mods** tab (since 1.3: [below](#the-launchers-mods-tab)): tick it;
* command line: `Walpurgis --mod wayside-shrine` (one `--mod` per mod; they load in that order, corrected for the mods
  each one [requires or loads after](#the-order-of-mods));
* settings file ([SETTINGS.md](SETTINGS.md)): `"mods": ["wayside-shrine"]`;
* headless host (for testing): the step `mod:<folder or name>`.

A name is looked up as a folder first, then as a folder of that name in a `mods` folder: next to the program, in the
game folder, or next to the game folder; then as a zip `<name>-<version>.zip` in one of those `mods` folders (since 1.3:
[Zipped mods](#zipped-mods)). The release's `mods` folder is empty but for a README; your mods go there. Six
example mods come with the Workshop, on its read-only shelf `Workshop/examples`. The easy way to one is the Workshop's start page: it makes
a copy in `mods`. If you copy one by hand, **name its folder after the mod's id**: `example-mod-grey-keep` becomes
`mods/grey-keep`, and the example of this guide, `example-mod-wayside-shrine`, becomes `mods/wayside-shrine` (a mod's
folder name is its id: `--mod wayside-shrine`, and its saved games name it so). A mod is not played unless named.

### The launcher's Mods tab

The launcher's third tab, **Mods** (since 1.3), lists every mod in the `mods` folders: the ticked ones first, in the order
they are played, then the others by name. Each line shows the mod's name and version and whether it is **gameplay** (it
changes how the game plays; its saved games name it) or **cosmetic** (only its pictures, sound or text).

* Click a line, or press Enter or Space on it, to tick or untick the mod; a mod ticked is played after the ones above it.
* The small arrows of a ticked line, or Alt+↑ / Alt+↓, move it earlier or later.
* Under a line, in red, the reason the game would not play the mod ([the mod check](#the-mod-check)'s first problem: a mod
  it requires is not ticked, it needs a later program, two mods change the same card ...). When the game plays a ticked mod
  elsewhere in the order (after the mods it requires or loads after), the line under it says so.
* Drop a mod's zip (`<id>-<version>.zip`) on the launcher's window: it is checked, copied into the `mods` folder next to the
  program (or the first `mods` folder that can be written) and ticked.
* **Open mods folder…** opens the `mods` folder next to the program (made when missing). **Remove old copies** removes the
  unpacked copies of zips that are gone or changed ([Zipped mods](#zipped-mods)); the zips stay, and are unpacked again
  when played.

The ticks and their order are the settings file's `"mods"` list ([SETTINGS.md](SETTINGS.md)), written when you press Play or
Save and quit. Mods named on the command line (`--mod`) are shown but cannot be ticked there.

Under the list, the box **Developer mode (for making mods)** turns on [developer mode](#developer-mode) (the setting `dev.mode`).

Keep a zip of every mod you make: deleting the game's folder deletes its `mods` folder. Unpacking a new version of the game
over the old one leaves `mods` alone.

At the start the program writes a line for every card a mod adds or replaces, and for every card it refuses, with the
reason, to the console (the error output):

```text
card 2 (0x2): mod "The wayside shrine" 1.3.0 (wayside-shrine) overrides the game's card $CityG01
card 366 (0x16E): added by mod "The wayside shrine" 1.3.0 (wayside-shrine) (saved games name card 2 (0x2) in its place)
```

## Making a mod in the Workshop

The Workshop (since 1.3, beta) makes and changes a mod in one window. Its start page has two doors side by side: **Make a
mod** (*New mod…*, *New map…*, *Open a mod…*, the mods opened lately and those in the game's `mods` folder, and the examples of this
guide to learn from: a click opens a copy in the `mods` folder, made the first time and yours to change; the example
itself never changes) and **Translate the game** (the language packs, [TRANSLATING.md](TRANSLATING.md)). Under them,
**Look around the game** opens the game's cards (in plain words; their map in developer mode) and its records, read only,
without a mod.

With a mod open, the window shows:

* **The header**: where you are (*Mods › the mod › the part*), how many changes are not saved yet, and the toolbar in three
  groups: *Save* (Ctrl+S) and *Undo* (Ctrl+Z; Ctrl+Y makes it again); *Check* (with the count of its mistakes or
  warnings) and *Try in the game ▾* (the Try of the page shown: a shop, a battle, a prayer, the alchemy bench …);
  *Pack to share…* (saves, checks, and packs `<id>-<version>.zip` beside the mod's folder). The *…* menu holds the rest:
  *New mod…*, *Open a mod…*, *Copy the cards' text keys* ([Translating a mod](#translating-a-mod)), *Show file names*,
  *Developer mode*, the game's cards, the guide, *Report a problem…* and the way back to the start page.
* **The sidebar**: the mod's parts, each with what it holds. *Overview*; **Story**: *Cards*, *Quests and state*, *On the
  road, at gates*, *City states*; **New in this mod**: *Places*, *Items*, *Saints*, *Enemy types*, *Potions* (the mod's [new places](#new-places), [new items](#new-items),
  [saints](#new-saints), [enemy types](#new-enemy-types) and [potions](#new-potions)); **Changes to the game**: one part per
  kind of record, with how many records the mod changes ("8 changed"); **Pictures and sounds**.
* **The Overview**: what the mod holds (a click goes there), what is still to do before sharing it (its description and
  author, changes not saved, the last check's mistakes), its *About this mod* form (name, version, description, authors,
  licence: *Save these* writes them into `mod.json`), and what the last check read: the spec line and every line of its
  cards.
* **A record's page** (a part of *Changes to the game*): the list on the left (a search, *All* or *Changed*, and
  *Change many…*), the record on the right in tabs. Each field has a plain label; the *?* beside it says what the game does
  with it, its name in the mod's file, its range and when a change counts. The file names show on that hover, under the
  *All fields* tab (every field, as the mod's files name it), and under every label with *Show file names*. A field the mod
  changes has a gold edge and, beside it, *was 16 · undo*; the list marks the record ("● 8 fields"). *Change many…*
  changes one field of every record listed by a percentage of the game's value, after a preview of each record's value now
  and after (for enemy types, with the types not listed that change too); *Apply* is one step of the undo history.
* **The card editor** (*Story › Cards*). It opens on the **story map**: the mod's cards as boxes, the ways in as green boxes, and an
  arrow where each leads. A card opens in a tab of its own as a **storyboard**: a box per page, joined by dragging, with a
  drawer at the right to write the page, and the card's settings (where the player finds it, its picture and music, the card
  saved games record in its place). No file is written by hand, and *Try from this page…* starts the game at the page shown. The guide
  goes through it with pictures: [the story map](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/workshop/04-story-map.md) and [the
  storyboard](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/workshop/05-storyboard.md). *Save* writes the cards into `mod.json` and leaves the rest of
  the file as it was, comments included; a mod saved with no change is not written at all. In *Developer mode* a page can also
  be written as JSON. Where the boxes stand is kept in `workshop-layout.json` beside `mod.json`, which the game never reads and
  *Pack to share…* leaves out. The same file remembers the ids of events, places, city states and cards you took out of a saved
  mod: a player's saved game still knows them, so the Workshop gives them to nothing new. A card's *title* is a name for you
  only: the game never reads it.
* **The game's cards to copy from**: each card of the game in plain words (what it is, where the game shows it, where it
  leads, its texts as your own game has them, read from your game folder and shown only), and *Copy into my mod*: a new
  card of the mod with the card's shape (a page per text block, its options, its picture, saved games recording it as the
  game's card), every text a placeholder for your own words. The game's words are never copied into a mod. *Developer
  mode* (the *…* menu) adds the research details (numbers in hex, text file names, source places, statuses) and the
  research map.
* **The problems panel** at the bottom: every mistake, warning and note of the last check, each with where it is; a click
  goes there, F8 opens and folds it. The same marks show beside the record, the field and the part. A new mod is not warned
  about what it does not hold yet.
* **The status bar**: the last message ("Saved: …", "Packed: …"), the counts of the last check, the game folder.

## How cards are found

The game moves from card to card: each card returns the number of the next one. The game's cards are numbered 0 to
365 (`src/Darklands.Cards/CardTable.cs`); 12 is the travel map, 98 the end of the game.
[modding/CARD-NUMBERS.md](modding/CARD-NUMBERS.md) lists every number with our name for it (the card editor's words, or the
name of the card's script), what the places' cards are, and whether a card may be led to, named as a `savesAs` or
overridden; it is written from the code, so it never differs from what the game accepts.

* **New cards** take numbers from 366 up (to 32767). The number is the mod's own: every mod may begin at 366, and two mods with a card
  366 play together, each number in a mod naming its own card. Another mod's new card is named with its mod, `"other-mod:366"`
  ([Where a page leads](#where-a-page-leads-next-otherwise)). While the game runs, a card whose number an earlier mod has too gets a free
  one (the log says which); saved games and translations go by the mod and its own number.
* A mod card with one of the game's numbers **overrides** that card, and only when it says so (`"overrides": true`);
  otherwise it is refused. The card under it stays available to the override (`"next": "original"`): the game's own card,
  or the card of a mod it [lays over](#two-mods-on-one-card-or-one-field).
* The game's table itself is never changed: a registry holds it apart and looks a number up among the mods' cards first,
  then among the game's.
* Two mods that override the same game card **conflict**: the later one is not played, unless it names the earlier in its
  `loadAfter` or `requires`; then it lays its card over the earlier's ([below](#two-mods-on-one-card-or-one-field)).
  (Until 1.3 the later mod won.) A mod cannot replace another mod's new card.
* 12 (the map), 98 (the end of the game) and negative numbers (battles, quitting) are not cards and cannot be added or
  overridden. A card may still lead to them.

An override changes what a game card itself does. This one sends the party to a mod's card 366 one time in four when it
comes to a city gate by day, and otherwise (or when it comes back from 366) runs the game's own gate:

```json
{
  "number": 2,
  "overrides": true,
  "name": "$MyGate0",
  "pages": [
    { "id": "start", "ifPreviousCard": [2, 366], "next": "original", "otherwise": "roll" },
    { "id": "roll", "chance": 25, "next": 366, "otherwise": "original" }
  ]
}
```

To only add a choice to a game card's menu, a mod needs no override: an [attachment](#attachments) adds a line and leaves
the card as it is, beside other mods' lines.

## mod.json

Comments (`//`, `/* */`) and trailing commas are allowed. Since 1.3 a mod.json is written for spec 1 of the
[mod specification](modding/SPEC-DRAFT.md) (a public draft: its details may still change after the review):

```json
{
  "spec": 1,
  "id": "wayside-shrine",
  "name": "The wayside shrine",
  "version": "1.3.0",
  "description": "What the mod does, in a sentence.",
  "authors": ["..."],
  "licence": "CC-BY-4.0",
  "engine": ">=1.3.0 <2.0.0",
  "kinds": ["cards", "records", "pictures", "sound"],
  "requires": { "other-mod": ">=2.0.0" },
  "loadAfter": ["some-mod"],
  "conflicts": { "bad-mod": "*" },
  "languages": ["en", "de"],
  "state": { ... },
  "cards": [ ... ]
}
```

* `spec` (required): 1.
* `id` (required): the mod's id, 3 to 40 lowercase letters, digits and `-`. It must be the name of the mod's folder. The word `game`
  is kept for the game itself: no mod may have it.
* `name` (required), `description`: as players see them. `version` (required): a [semantic version](https://semver.org),
  three numbers (`1.3.0`), perhaps with a pre-release (`1.3.0-beta.1`, which comes before `1.3.0`).
* `authors`, `licence` (an SPDX id such as `CC-BY-4.0`, or `proprietary`), `homepage`: for people and sites; the mod check
  warns when the first two are missing.
* `engine` (required): the program versions the mod runs on, as a range (below). A program outside it does not play it.
* `kinds` (required): what the mod holds, among `pictures`, `sound`, `fonts`, `text`, `interface`, `cards`, `records`,
  `rules` and `world`. It must name every kind the mod holds, or the mod is not played: cards in `cards` (and [city states by the calendar](#city-states)); record changes in
  `records/`; pictures in `pictures/` or a card's picture of the mod; sound in `sound/` or a card's `music` or `sound`; text
  in `text/`; fonts in `fonts/` or `capitals/`; `interface/`. A kind named with nothing behind it is only a warning.
  `world` is for a mod with [new places](#new-places) or [a map of its own](#a-map-of-your-own), whose files are in `world/`. `rules` is not read yet: a mod that holds it is not played. A mod with `cards`, `records`, `rules`
  or `world` is a *gameplay* mod: it marks the saves it plays in. The others are *cosmetic*.
* `requires`: mods that must be played too, at the versions given; this mod is played after them. `loadAfter`: mods it is
  played after when they are played too (nothing is required). `conflicts`: mods it is never played with, at the versions
  given. See [The order of mods](#the-order-of-mods).
* `languages`: the languages its own text exists in ([Translating a mod](#translating-a-mod)); the first is the one it was
  written in.

A **range** is `*` (any version) or comparisons joined by spaces, all of which must hold: `>=1.3.0 <2.0.0`, `>2.0.0`,
`<=1.5.0`, `=1.2.0` (or `1.2.0` alone).

Name the version that knows the words you use. An older program does not know [companions](#companions), [`saintHelps`](#a-saints-help), a city state's `dates`, `otherLord` and `lord`, the words for [a map](#naming-a-land-and-a-place) (`world`, `arrivals`, `passages`, `sail`), a map's [`borders`](#borders-between-the-lands), or more than 64 values of
[`state`](#mod-state): it would call them mistakes instead of saying that it is too old. With any of them write `"engine": ">=1.3.0 <2.0.0"`; the mod check says so when yours lets an older program in.
The test versions 1.3.0-rc1 and 1.3.0-rc2 call themselves 1.3.0 too: they try such a mod and call the new words mistakes. Tell whoever tries your mod to take 1.3.0-rc3 or later. 1.3.0-rc3 does not know `borders` yet: a mod with them needs a later one.

Keys a spec-1 mod.json does not know are reported by the mod check and not read. A mod's folder may also hold `README.md`,
`LICENSE` and `tests/` for people; files the game does not know are reported as a warning and not read.

**An older mod.json** (before 1.3: no `spec`) keeps working as before: its id is its folder's name, it runs on any program,
and its kinds are taken from what it holds. Only `name`, `version` and `description` are its own; the mod check suggests
the upgrade. Older mods' versions need not be semantic versions.

`name` and `version` are shown in the log and recorded with modded saves; the mod's id (its folder's name) may not
be one of the kinds of record (`item`, `city`, `place`, `formula`, `saint`, `enemy`, `enemy-template`). `cards` may be left
out by a mod that only changes records. `state` (optional) declares what the mod remembers in a game
([Mod state](#mod-state)).

### A card

| key | |
|---|---|
| `number` | the card's number: 366 and up for a new card, 0..365 with `overrides` |
| `overrides` | `true`: replaces the game's card of that number |
| `savesAs` | new cards only: the game's card a saved game names in this card's place (below; the numbers it may take: [modding/CARD-NUMBERS.md](modding/CARD-NUMBERS.md)); default 12, the travel map: loaded without the mod, the game goes on from the map where the party stood |
| `name` | the card's text name, 1 to 12 characters without spaces (`"$Shrin00"`), not one of the game's; default `$Mod<number>`. The mod, and other mods, may [name the card by it](#a-card-by-its-name) |
| `title` | a name for the card in the Workshop only (its card editor shows it in the list and the graph); the game never reads it, so a mod plays the same with or without one; at most 80 characters |
| `picture` | a card picture: one of the game's by its number ([modding/PICTURE-NUMBERS.md](modding/PICTURE-NUMBERS.md) lists them with the cards that show each, e.g. 4 is `aproch1`, the city gate's) or its name, or a picture of the mod's own, `"mod:<id>/pictures/<file>.png"` (below); default: none, a page of pale paper under the words (an override takes the picture of the card it replaces) |
| `pictureFallback` | with a picture of the mod's own: the game's picture (number or name) shown if the file cannot be used; default: none |
| `smallPicture` | with a picture of the mod's own: a hand-made 320x200 version of it, `"mod:<id>/pictures/<file>.png"` (below) |
| `lightText` | with a picture of the mod's own: `true` writes the card's text in white, for a dark picture; default `false` (black) |
| `music` | a sound file of the mod (`.ogg`, `.wav` or `.mid`), `"mod:<id>/sound/<file>.ogg"` or a path relative to the mod's folder, that plays while the card is shown, in place of the game's piece (below) |
| `pages` | the card's pages, the first one first |

### The mod's own files (`mod:` names)

Since 1.3 a mod names its own pictures and sounds as `mod:<id>/<path>`: the mod's id (its folder's name), then the
file's path inside the folder with `/`, e.g. `"mod:wayside-shrine/pictures/shrine.png"`. A name only reaches a file inside
the folder of the mod that writes it: another mod's id, `..`, a drive or a path from the root is a problem, and the mod
is not played. The id is the folder's name, so an example copied by hand from the Workshop's shelf
(`example-mod-wayside-shrine`) must be named after its id (`mods/wayside-shrine`) to be played. The files are only
read (shown or played), never run. Nothing of them goes into saved games: a game saved on a card with a mod's picture or
sound names only the card, as it always did.

### Pictures (`picture` of the mod's own)

A card may show a picture of the mod's own, a PNG file in the mod's folder:

```json
"picture": "mod:wayside-shrine/pictures/shrine.png",
"pictureFallback": 4
```

* **Size.** Any size up to 2560x1600. The advised size is **1280x800**, four times the game's 320x200 screen; other
  proportions than 16:10 are stretched to it. A PNG must not be interlaced. The Workshop also refuses a damaged one.
* **The left of the picture is covered.** The game draws the party's column over the left 60 of 320 pixels (240 of
  1280) on every card; put nothing there that matters.
* **The game makes the small picture itself.** The game's screen is 320x200 in 256 colours. From the PNG the game makes
  that picture: shrunk to 320x200 (each pixel the average of those under it), then given 96 colours of its own, as
  the game's own card pictures have (palette entries 160 to 255, repeated in 32 to 127 as theirs are, so that the card's
  options appear when the picture fades; the other entries keep the colours all the game's card pictures share: the
  text, the card's frame, the drop capitals, the party's column), each pixel the nearest of them, with no dithering. A
  picture of many colours loses fine shading there; the large picture keeps it. The game fades and greys this picture as it does its own. It is the same on every machine,
  and it is what the replay, the plain game's screenshots (F12 without a picture pack or a mod's large picture) and
  problem reports see.
* **Or by hand.** `"smallPicture": "mod:<id>/pictures/<file>.png"` names a hand-made version, exactly 320x200: the game
  takes it in place of the one it makes (its colours still go to the 96 entries of the palette). One of another size is
  said in the log and the game makes its own.
* **The large picture.** With the player setting *Mod pictures: Full* (`display.modPictures` `"full"`, the default,
  [SETTINGS.md](SETTINGS.md)) the PNG itself is drawn over the small one, sharp at any window size, as a
  [picture pack](PACKS.md#picture-packs)'s pictures are; with *Matched* the card shows the small picture, as the game's own cards are.
  A picture pack may replace a mod's picture too, by its name (its file named `mod_<id>_pictures_<file>.png`, the name
  in capitals with `:` and `/` as `_`, as the pack's names are kept).
* **The text.** The card's text is written in black over the picture; `"lightText": true` writes it in white, for a dark
  picture. When the options come, a picture with white text fades toward dark, as the game's own dark pictures do, and one with black
  text pales; but a very dark picture stays too dark for black text. So give a dark picture white text and a light one black, on cards and on a
  city's menus. Keep the part under the text (the top of the card window) plain enough to read.
* **When it cannot be shown.** A file that is not there, is not a PNG, is interlaced or is larger than 2560x1600 is
  said once in the log, and the card shows `pictureFallback` (one of the game's pictures), or no picture without one.
  The mod is still played.
* Two cards that show the same picture give it the same `pictureFallback`, `smallPicture` and `lightText`.

The Workshop's *Pictures* (beta) shows each picture of a mod as the game will draw it, imports new ones and checks
them ([modding/DATA-MODS.md](modding/DATA-MODS.md#pictures-and-sounds-of-your-own)).

### Music (`music`)

A card may name a piece of music of the mod's own: `"music": "mod:wayside-shrine/sound/shrine.ogg"` (or, as before 1.3,
a path relative to the mod's folder: `"music": "sound/shrine.ogg"`). It plays while the card is shown, in
place of the game's piece, under the rules of [PACKS.md](PACKS.md#music-per-card): it starts when the card shows, the
next card with the same file keeps it playing, a card without music brings the game's piece back, a battle ends it,
music off in the game's options means none, and Alt-P holds it. A `.mid` file is played through the SoundFont
([PACKS.md](PACKS.md#midi-files-and-the-soundfont)); without one it is skipped. The file must be inside the mod's
folder; it is only played, never run. A [sound pack](PACKS.md) that maps the same card (`"card:<hex number>"` in its
`pack.json`) wins over the mod's music; of two mods the later one wins. Nothing of this goes into saved games: loading
a game shows its card again and its music starts again. The music works with or without a sound pack.

### Pages

A card runs its pages one after another until one leads to another card. A page is one of eight kinds:

```json
{ "id": "start", "text": "Some text.", "next": "more" }
{ "id": "ask", "text": "A question?", "options": [ ... ] }
{ "id": "roll", "chance": 25, "next": 366, "otherwise": "original" }
{ "id": "back", "ifPreviousCard": [2, 366], "next": "original", "otherwise": "roll" }
{ "id": "light", "if": { "not": { "knows": "saint:22" } }, "next": "saint", "otherwise": "vigil" }
{ "id": "climb", "test": { "attribute": "Agility" }, "next": "top", "otherwise": "fall" }
{ "id": "fight", "battle": { "foes": [ { "enemy": "enemy:7", "count": 4 } ] }, "won": "won", "beaten": "beaten" }
{ "id": "keep", "dungeon": { "kind": "castle", "foes": [ { "enemy": "enemy:7", "count": 3 } ] }, "won": "won", "beaten": "beaten" }
```

* **Text**: shown over the picture; the player reads it and continues to `next`.
* **Options**: the text with option lines under it; each option leads somewhere (below).
* **Chance**: no text; `next` with that chance in 100, else `otherwise`. It uses the game's random numbers.
* **ifPreviousCard**: no text; `next` when the card shown before this one is one of the numbers, else `otherwise`.
* **if**: no text and no `do`; `next` when the `if` holds (money, items, saints, an expression:
  [Conditions](#conditions-if)), else `otherwise`.
* **test**: no text and no `do`; a skill or attribute test ([Skill tests](#skill-tests)): `next` when it passes, else
  `otherwise`.
* **battle**: no text; a fight, then the page of its result ([Battles](#battles)).
* **dungeon**: no text; a castle or a mine to go through, then the page of how the party came out ([Dungeons](#dungeons)).

`id` names a page for `next` (default `page1`, `page2` ...). A text page may also set its place on the picture:
`x`, `y` (pixels from the card window's corner, default 10, 10) and `width` (default 232).

### Options

(The Workshop calls an option a *choice*, as the player sees it; in `mod.json` it stays `"options"`.)

The game draws the options as its own cards show theirs: a little room (4 pixels) between the text and the first option and 2
pixels between one option and the next. When that would push the last line past the foot of the card's window, the options
stand close together. You write nothing for it.

```json
{ "text": "...drop a groschen into the bowl.", "if": { "groschen": 1 }, "do": { "groschen": -1 }, "next": "gift" }
```

* `text`: the option line.
* `if` (optional): what the party must have ([Conditions](#conditions-if)). Without the money the line is shown but
  cannot be chosen; when an item or saint test fails the line is left out. At least one option of a page has no `if`.
* `do` (optional): what choosing it does. A text page can have a `do` too.
* `next`: where it leads.
* `ifNoRoom` (optional, with a `giveItem`): where it leads instead when an item it gives found no member with room
  ([Items and saints](#items-and-saints)). A text page with a `giveItem` in its `do` may have one too.
* `test` and `otherwise` (optional, together): a skill or attribute test made when the option is chosen, after its `do`
  ([Skill tests](#skill-tests)): `next` when it passes, `otherwise` when it fails. Shift over the line shows its chance.

### Effects (`do`)

| key | |
|---|---|
| `florins`, `groschen`, `pfennigs` | money the party gets (negative: pays; never below nothing). 1 florin = 20 groschen, 1 groschen = 12 pfennigs |
| `hours` | hours that pass (up to 168), with everything the game does as time passes |
| `sound` | a sound of the mod's own, `"mod:<id>/sound/<file>.ogg"` (`.ogg` or `.wav`), played once when the page shows or the option is chosen (below) |
| `giveItem`, `takeItem`, `loseItems`, `keepItems`, `teachSaint` | an item or saint action ([Items and saints](#items-and-saints)); one in a `do` object |
| `addSkill`, `addAttribute`, `practice`, `injure`, `heal`, `days`, `until` | a change to the members or the time ([Skills, wounds and time](#skills-wounds-and-time)); one in a `do` object |
| `reputation`, `fame` | the party's standing at a place or its fame ([Standing and fame](#standing-and-fame)); one in a `do` object |
| `set`, `clear` | a value of the mod's own state ([Mod state](#mod-state)); one in a `do` object |
| `rejoin`, `dropAway` | after a battle, the members who left the field come back, or are lost ([Battles](#battles)); `true`, one in a `do` object |
| `startQuest`, `journal`, `endQuest`, `payReward` | a quest of the mod starts, moves its journal on, ends, or pays its reward ([Quests](#quests)); one in a `do` object |
| `later`, `cancelLater` | a card of the mod comes by itself some days from now, or no longer comes ([Events on a date](#events-on-a-date)); one in a `do` object |
| `cityState`, `endCityState` | a city or village changes for a time, or is as before again ([City states](#city-states)); one in a `do` object |
| `sail` | the party goes over the sea to a map of a mod, or home ([A voyage a card orders](#a-voyage-a-card-orders)); the last one in a `do` |
| `joinParty`, `leaveParty` | somebody joins the party for a time, or leaves it ([Companions](#companions)); one in a `do` object |
| `saintHelps` | a saint's help, without a prayer ([A saint's help](#a-saints-help)); one in a `do` object |

A `do` object is done in this order: the money, the hours, then its one action. For more than one action, or
another order, `do` may be a list of such objects (up to 20), done one after another, with one `sound` in all:

```json
"do": [ { "takeItem": "item:58" }, { "hours": 1 }, { "teachSaint": "saint:22" } ]
```

A `sound` plays once, over the game's music and sounds (it does not stop them), when *Sound effects* are on in the game's
options. It needs no sound pack. A file that is not there or is larger than 200 MB is said in the log and nothing plays;
a sound may be at most 30 minutes long (the Workshop's check says so). The replay and saved games do not see it.

### Where a page leads (`next`, `otherwise`)

| value | |
|---|---|
| `"gift"` | the page of that id in this card |
| `366`, `2`, `12` ... | that card (a new card of this mod, one of the game's, the map) |
| `"$Shrin00"` | the card of this mod with that `name` ([below](#a-card-by-its-name)) |
| `"other-mod:366"`, `"other-mod:$Shrin00"` | the new card of the mod `other-mod` with that number or that `name`; this mod is then played only with that one (name it in `requires`) |
| `"original"` | the game's own card this card overrides, as if the mod were not there (overrides only) |
| `"previous"` | the card shown before this one |
| `"arrival"` | what the place the party is in shows on coming there: the gate of a city, a village's square; the wharf after a voyage. For the cards of [arrivals](#arrivals) and [voyages](#a-voyage-a-card-orders) (a page of the card with the id `arrival` is meant first) |

### A card by its name

Wherever a mod names one of its new cards by number, it may write the card's `name` instead: where a page or an option leads, in
`ifPreviousCard`, as the `card` of an encounter, a map event, an event on a date, a new place or a line on a menu, and as the `arrival` of a
city state. Another mod's card is named with its mod:

```json
"cards": [
  { "number": 366, "name": "$Shrin00", "pages": [ { "text": "...", "next": "$Chapel" } ] },
  { "number": 367, "name": "$Chapel", "pages": [ { "text": "...", "next": "wayside-shrine:$Shrin00" } ] }
],
"encounters": [ { "card": "$Shrin00", "terrain": ["road"] } ]
```

* Capitals do not matter (no two cards of a mod may have the same name). A page of the card with that very `id` is meant first, and so are the
  words `original` and `previous`; a name of digits alone is never read as a name.
* Each card keeps its `number`: saved games and translations know the card by it, so do not change it once the mod is published. A name may
  change, but mods that name the card by it must follow.
* A `records/places.json` that gives one of the game's places a card of the mod takes the number only.
* The Workshop shows such a link as the card it leads to, and leaves the name in the file as you wrote it. A link made or changed in the
  Workshop is written with the number.

### Battles

A battle page starts a fight inside the card, as the game's own road ambushes do: the battle is fought, and the card goes
on at the page of its result.

```json
{ "id": "fight",
  "battle": {
    "field": "road",
    "foes": [ { "enemy": "enemy:7", "count": { "from": 3, "to": 5 }, "quality": "lore / 4 + 1" } ]
  },
  "won": "won", "fled": "fled", "beaten": "beaten", "surrendered": "surrendered" }
```

| key | |
|---|---|
| `field` | where: `"road"` (the default: the road ambush's field), `"roadside"` (a stop on the road), `"camp"` (a camp in the open), `"street"` (a city street at night), `"alley"` (a city chase), or the game's field number 0 to 137 (`0x2F` is the road) |
| `foes` | one to three groups, each `{ "enemy": "enemy:<number>", "count": ..., "quality": ... }` |
| `enemy` | an enemy type, `enemy:0` to `enemy:81`; a mod that changes the type ([Enemies](modding/DATA-MODS.md#enemies)) changes these foes too. Or a mod's [new enemy type](#new-enemy-types) by its id, `"wayside-shrine:road-robbers"` |
| `count` | how many, 1 to 8; the groups together at most 8 |
| `quality` | 1 to 9 (default 1): the game's quality of the band, which picks the type's better or worse men and gear |
| `won`, `beaten` | where it leads after a won fight and after a lost one (needed) |
| `fled`, `surrendered` | where it leads after the party left the field, or gave up (optional: without one, `beaten`) |

**Amounts.** `count` and `quality` are each a whole number, an [expression](#expressions) (`"lore / 4 + 1"`), or a range
`{ "from": 3, "to": 5 }`, rolled with the game's random numbers just before the battle (3, 4 or 5, each as likely). A
number out of its limits is kept within them; a group that would go past 8 in all gets what is left, and a group with
nothing left is not fought. The check says when the highest counts together can pass 8: a battle holds the party's 5
places and 8 enemies, and more are not placed.

**The field.** The five names are fields the game's own cards fight on. Another number is allowed; the check warns when
that field has a setup of its own that a card's battle does not give it (a timer, reinforcement waves, the sabbat's
places, a mine's builder, or no map at all). Only two kinds of enemy can be drawn in one battle: three groups of three
different looks (their first figure and weapon) get a warning, as the third is drawn with another's figures.

**The result.** A won fight leads to `won`; a beaten party (everyone down, someone still breathing) to `beaten`; a party
that left the field through its edge to `fled` (also a battle that ended at the field's time or through a pit, as the
game's cards count them); a surrender to `surrendered`. When the whole party dies, the game is over, as in a battle of the
game's own.

**Members who left.** A member who left the field through its edge is away from the party, as in the game's ambushes. A
page after the battle says what becomes of them: `{ "rejoin": true }` brings them back (after a won fight, a flight, a
surrender), `{ "dropAway": true }` loses them for good (after a beaten fight the game's cards drop them). If the card
ends with members still away, they come back: the check and the Workshop warn about a result that reaches the end of
the card with neither.

**No save in the fight.** As in the game's ambushes, the battle's Game menu does not offer *Save Game*: the battle is
not kept on the disk, and a saved game is never in a card's fight. Saved on a page after the battle, the game opens at that
page again: the battle is not fought twice, and members who left the field still come back. The same holds for every page after the
first ([Saved games](#saved-games-of-a-modded-game)). Without the mod, or in the 1992 game, the party is on the card's `savesAs`.

**In the Workshop.** An enemy type's page (its tab *In the mod's cards*) lists the battles of the open project's cards that fight it, each
with its field, groups and results and a *Play card* button that starts the card at a city (a scenario, as for a try of
the type).

### Dungeons

A dungeon page sends the party into a castle or a mine of several floors, built by the game's own builders with the foes, the
leader, the treasure and the object you choose. When the party comes out, the card goes on at the page of the result.

```json
{ "id": "keep",
  "dungeon": {
    "kind": "castle", "size": "medium",
    "foes": [ { "enemy": "enemy:7", "count": { "from": 2, "to": 4 }, "quality": 3 } ],
    "leader": { "enemy": "enemy:12", "quality": 6 },
    "loot": [ { "item": "item:58", "count": 2 } ],
    "object": { "item": "wayside-shrine:pilgrim-badge", "in": "chest" }
  },
  "won": "won", "fled": "left", "beaten": "beaten", "surrendered": "surrendered" }
```

| key | |
|---|---|
| `kind` | `"castle"` (entered at its gate, its floors joined by stairs) or `"mine"` (entered at its mouth, its levels joined by ladders). Needed |
| `size` | `"small"` (the default), `"medium"` or `"large"`: a castle of two or three, four, or five floors; a mine of one, seven or eight levels |
| `foes` | one to six sorts, written as a [battle's](#battles) `foes`; `count` is how many stand together in one room, 1 to 8. Needed |
| `guard` | how many of the builder's posts are held: `"few"` (a third), `"some"` (two thirds, the default) or `"many"` (all) |
| `leader` | `{ "enemy": ..., "quality": ..., "waits": "deep" }`: one foe above the others (optional). `waits`: `"deep"` (the default), the farthest walk from the way in among the places where foes stand, on another floor than the way in if there is one; or `"anywhere"`, any of those places |
| `loot` | up to twelve `{ "item": ..., "count": ... }`, spread over the chests; what finds no room there the leader carries (optional) |
| `usualLoot` | `false`: the chests hold only what you put in them. `true` (the default): also what the game puts there, but never a relic |
| `object` | `{ "item": ..., "in": "chest" }`: one thing to find, in the deepest chest (the default) or `"in": "leader"`, carried by him (optional) |
| `newEachTime` | `true`: built anew at each visit. `false` (the default): what the party did stays done |
| `example` | 0 to 9999: the same rooms in every game, those the Workshop shows under that number. Left out, each game has its own |
| `won`, `beaten`, `fled`, `surrendered` | where it leads, as for a battle; without `fled` or `surrendered`, `beaten` |

**When it is won.** With a leader, when he is beaten; with an object, when the party has it; with both, when both are done; with
neither, when no foe is left. It counts over several visits: a party may beat the leader, rest, and come back for the
object. A party that walks out before that comes to `fled`. A castle without anything of yours in its chests ends when its
leader falls, as the game's own does; else the party may go on looking.

**What stays done.** The dead stay dead, emptied chests empty, opened doors open, and foes met but not beaten wait where they
stood. If you change the `dungeon` in a new version of the mod, it is built anew.

**It can always be done.** Before anybody enters, the game checks that the way out, the leader and the object can be reached
without finding a secret door, and unlocks the doors on the way to them. A dungeon that fails is thrown away and another
built. If none can be built, the player reads that the way in is blocked, and the card goes on at `fled`.

**Limits of the builders.** A floor shows two sorts of foe at most (the leader's floor, him and one sort), so a dungeon with
six sorts spreads them over its floors. A small mine has no chests: its object must be the leader's, and so must its loot, three
things at most. The game's other builders (the citadel, the tombs, the fortress) belong to its main story and are not
offered. A dungeon drawn by hand is for a later version: `"kind": "drawn"` and the key `map` are kept for it.

**Saving inside.** The player may save in a mod's dungeon, a castle too, whenever no fight is going on. (In the game's own
castles saving stays as in the original.) Loaded with the mod, the party stands where it stood, and the card gets its result.
Loaded without the mod, the party plays on in the same rooms and comes out at the card's `savesAs`; the mod's new enemies and
items are the game's own they are built on ([Saved games](#saved-games-of-a-modded-game)).

**In the Workshop.** The chip **Dungeon** of a card's storyboard adds the page; its form shows an example of the dungeon from above,
and **Another example** builds the next ([the storyboard](workshop/05-storyboard.md#a-dungeon)).

### Items and saints

A card gives, takes and tests the game's own items and saints by their ids: `item:<number>`, the item's number in the
game's list (`item:0` to `item:199`), and `saint:<number>` (`saint:0` to `saint:135`; a mod's [new saint](#new-saints) by its id). The names are not written in the
mod: they are the game's text, in the player's language. The Workshop lists every item and saint with
its number, and its Check names each id a mod uses, from your own game files. Each action runs the game's own rule for
it, under the rules preset being played, so a mod's candle is the game's candle and its Fixed fixes (an item given to the
whole party once, the chance of keeping each stack) apply as to the game's own cards.

| in `do` | example | |
|---|---|---|
| `giveItem` | `{ "giveItem": "item:58", "count": 2, "quality": 30, "to": "leader" }` | gives `count` (1 to 255, default 1) in one stack, of `quality` (1 to 99, default the item's own) |
| `takeItem` | `{ "takeItem": "item:58", "count": 1, "from": "anyone" }` | takes up to `count` (default 1); what is not carried is not taken and the card goes on |
| `loseItems` | `{ "loseItems": "leader" }` | the game's "things lost": heavy stacks always, light ones by Agility and Stealth; `"party"` also empties the purse, as in the game |
| `keepItems` | `{ "keepItems": "party", "percent": 50 }` | each stack is kept with that chance in 100 (the others are lost) |
| `teachSaint` | `{ "teachSaint": "saint:22", "to": "leader" }` | the member learns the saint (one known already: nothing) |
| `teachFormula` | `{ "teachFormula": "formula:12", "to": "best:Alchemy" }` | the member learns the formula: a game formula, `formula:0` to `formula:65`, or a mod's [new potion](#new-potions) by its id with a `grade` 1 to 3 (one known already: nothing) |

**Who.** `to`, `from` and the value of `loseItems` and `keepItems` name the member: `"leader"` (the default),
`"party"` (each present member: give, lose, keep, teach), `"anyone"` (take: from the first present member who has
one), a member's number 1 to 5 in the party's order (a member who is not there gets and loses nothing), or a member a
test picked: `"best:Religion"`, `"worst:Agility"` (the able member with the highest or lowest skill or attribute) and
`"chosen"` (the member the card's last test or pick chose, [Skill tests](#skill-tests)).

**A full pack.** A pack holds 64 stacks. When the member's pack has no room for the item (64 stacks and none it joins),
the item goes to the next present member with room, in the party's order. When nobody has room it is not given, and the
option's (or the page's) `ifNoRoom` leads on instead of `next`; without one the card goes on as written. (The game's own
cards lose such an item without a word; a mod's never does.)

**$ItemName.** After a `giveItem`, a `takeItem` or a `has`, the text may say `$ItemName`: the item's name in the
player's language. A page's own text already names the item its own `do` gives or takes (the first such action), though
the action itself runs after the text, as always ("Take this $ItemName." on the page that gives it). An option's `do` names
its item for the pages after it. A saint has no such name: write it in the mod's own words.

### A saint's help

A card can give the party **what an answered prayer gives**: the healing, the strength for a day, the safe road. Nobody prays: it costs no
Divine Favor, there is no chance to fail, and nobody needs to know the saint.

```json
{ "saintHelps": "saint:81", "to": "leader" }
{ "saintHelps": [ { "raise": "Endurance", "by": [2, 5] }, { "sparedFromAmbush": 168 } ], "to": "best:Religion" }
```

The value is a saint's id, one of the game's (`saint:0` to `saint:135`) or a mod's [new saint](#new-saints), or a list of the blocks a new saint's `help`
is written in ([modding/SAINT-HELP.md](modding/SAINT-HELP.md) has them all). `to` is one member: `"leader"` (when left out), a number 1 to 5,
`"best:<skill>"`, `"worst:<skill>"` or `"chosen"`; help that is for the whole party is for the whole party, whoever is named.

It is the game's own help, with the game's own numbers and limits:

* A saint who protects from ambush keeps the party from being surprised; robbers still come.
* The faster journey some saints give does something with the *Fixed* and *Restored* rules only; in the 1992 game it has no effect.
* Travel blessed by a saint lets the party walk over deep water too, for a day. Mind it when your story needs a river to stop them.

The words of the card are yours: the game says nothing of the help. A saint who teaches or gives something does so here too.

### Companions

A card can let **somebody join the party for a time**: a guide, a pilgrim, a knight who has business in the same town. He or she is a full member, seen on the
party's list, in the character screen and in battle, and is moved, equipped and healed as any other.

```json
{ "joinParty": "Dietmar of Ulm", "shortName": "Dietmar", "for": { "days": 20 } }
{ "leaveParty": true }
```

That is enough for a man as able as those the game itself lets join (a village's headman, the merchants' man). To say more of somebody, describe him or her at the
top of `mod.json`, beside `cards`, and name the id:

```json
"companions": {
  "anna": {
    "name": "Anna of the Mill",
    "shortName": "Anna",
    "woman": true,
    "age": 31,
    "attributes": { "Strength": 30, "Charisma": 40 },
    "skills": { "Healing": 45, "Virtue": 50 }
  }
}
```

```json
{ "text": "\"Come with us, Anna.\"", "do": { "joinParty": "anna", "for": { "days": 20 } }, "ifNoRoom": "full", "next": "road" }
```

| field | when left out | |
|---|---|---|
| the id | required | what the cards call it: a letter, then letters and digits. At most 32 companions |
| `name` | required | the full name, at most 24 letters |
| `shortName` | the first ten letters of the name | the name on the party's list, at most 10 letters |
| `woman` | `false` | `true` for a woman |
| `figure` | a man's or a woman's | how he or she looks in battle, one of the game's: `"F01"` a man, `"F60"` a woman, `"A00"` a scholar, `"C00"` a cleric |
| `age` | 25 | 15 to 90 |
| `attributes` | the game's own | only those you want different, up to what a character of the game can have: `Endurance` 43, `Strength` 43, `Agility` 43, `Perception` 46, `Intelligence` 57, `Charisma` 54, `DivineFavor` 99 |
| `skills` | the game's own | only those you want different, 0 to 99, by the names of [Skill tests](#skill-tests) |

More than a character of the game can have is refused by the mod check. Everybody brings what the game gives its own, in the pack and not yet put on: a long sword,
plate armour and chainmail for the legs.

**A full party.** The party has five places. When all are taken nobody joins, and the option's (or the page's) `ifNoRoom` leads on instead of `next`. Always give one:
a party of four has room for one only.

**How long.** `for` is a number of `days` (1 to 365) or `hours`. Then he or she says goodbye on the game's own card, the next time the party goes to the travel map, and takes along
whatever is in the pack. Without `for` it lasts until a card ends it. `joinParty` for one who is in the party already sets the time anew.

**Leaving early.** `leaveParty` takes an id, the full name of one you did not describe, or `true`: everybody your mod's cards let join (never the player's own people, nor
another mod's). The goodbye is the game's, as above; with `"quietly": true` he or she is gone at once and your card tells of it.

**Asking.** `"if": "companion"` holds while anybody your cards let join is alive and with the party, `"if": "companion(anna)"` for Anna alone, and `"not companion(anna)"` when she is
not there: dead, gone, or her time is up.

**Dead or left behind.** Somebody who is dead, or was left behind on a battlefield, is no longer with the party. `joinParty` then lets him or her join anew, for the whole time, as soon as a
place is free; while the game has not yet taken the lost one off the party's list, the place is taken, and `ifNoRoom` leads on. The last able one of a party never leaves
`quietly`: he or she says the game's goodbye.

**Saved games.** The companion is in the `.SAV`, as the game's own hired members are. Without the mod he or she stays until the time is up; with the mod back, your cards know him or her
again. The player can also send a companion away at an inn, as the game's own hired people, also when the time is up and the goodbye has not come yet.

### New items

A mod can add items of its own, in its `records/items.json` beside any changes to the game's items. A new item says **what
it is**: its `kind` (a trinket, a tool, a light, an instrument, a mount, a weapon, ammunition, armour or a shield), and for
a weapon, ammunition, armour or a shield its category. Its id is the mod's id, a colon and a name of lower-case letters,
digits and `-`:

```json
// records/items.json of the wayside shrine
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

**Why kinds.** The game treats an item by its type and kind bits: whether it is worn, which skill it is fought with, which
ammunition it shoots, which shops deal in it. A kind sets them, so a new item is treated as the game treats items of that
kind. And the game knows only its own 200 items, so a saved game holds, where a new item is, the **save item** of its kind:
a plain game item of that kind that no rule of the game or its cards tests by number. Loaded without the mod, the game
finds that item in its place and plays on; loaded with the mod, the new item is back.

| kind | category | save item | what it is |
|---|---|---|---|
| `trinket` | | iron spike (`item:60`) | a thing carried, of no use in a battle |
| `tool` | | grappling hook (`item:63`) | a tool |
| `light` | | torch (`item:57`) | a light |
| `instrument` | | flute (`item:66`) | a musical instrument |
| `mount` | | mule (`item:71`) | a mount the party rides |
| `weapon` | `edged` | dagger (`item:7`) | fought with Edged Weapons |
| | `impact` | mace (`item:14`) | fought with Impact Weapons |
| | `flail` | military flail (`item:17`) | fought with Flails; shields do not stop it |
| | `polearm` | short spear (`item:21`) | fought with Polearms |
| | `thrown` | javelin (`item:24`) | thrown with Thrown Weapons, and spent |
| | `bow` | short bow (`item:28`) | shot with Bows; it shoots arrows |
| | `crossbow` | crossbow (`item:30`) | shot with Missile Devices; it shoots quarrels |
| | `handgun` | iron handgun (`item:31`) | shot with Missile Devices; it shoots balls |
| `ammunition` | `arrow`, `quarrel`, `ball` | arrow, quarrel, ball (`item:33` to `35`) | shot by bows, crossbows, handguns |
| `armour` | `"wornOn": "body"` or `"limbs"`, with `"metal": true` or not | padded or scale armour (`item:37`, `41`, `46`, `50`) | worn on the body or the limbs; a clothmaker never sells metal armour |
| `shield` | `"size": "small"`, `"medium"` or `"large"` | small, medium, large shield (`item:54` to `56`) | carried in a battle |

| field | | |
|---|---|---|
| `kind` | required | the kind, with `category` (weapons, ammunition), `wornOn` and `metal` (armour) or `size` (shields) |
| `name` | required | 20 letters at most |
| `shortName` | | 10 letters at most; without it, the name's first 10 |
| `value`, `weight`, `quality`, `rarity` | | as the game's items ([RECORDS.md](modding/RECORDS.md#items)); without them, the save item's. `rarity` is also the chance a shop stocks it |
| `notTraded` | | `true`: shops neither buy nor sell it; `false`: they do; without it, as the save item |
| `hands` … `reload`, `animation` | weapons | its own fighting numbers (below) |
| `protection` | armour | its own protection (below) |
| `shops` | | the shops that sell it (below); without it, no shop does |

A mod cannot set a new item's `type`, `kinds` or `tradeBits`: its kind sets them.

**A weapon's or armour's own numbers.** A new weapon fights with numbers of its own, all of them required; the battle reads
them where it reads a game weapon's from the weapon tables, and the item's quality works with them as with a game weapon.
Its skill, its ammunition and whether it is thrown come from its category.

| field | what it does | range | the game's weapons |
|---|---|---|---|
| `hands` | 1: one hand, a shield may be carried; 2: two hands, no shield | 1, 2 (a thrown weapon: 1) | |
| `blowTime` | how long a blow takes: higher is slower | hand weapons 25 to 200, missile weapons 0 to 255 | the dagger 25 to the pike 140 |
| `damage` | the damage of a blow | 1 to 20 | 5 to 15 |
| `penetration` | how well it pierces armour, against the armour's protection | 1 to 9 | 1 to 7 |
| `leastSkill` | below this skill it fights worse | 0 to 99 | 7 to 30 |
| `leastStrength` | below this Strength it is too heavy | 1 to 99 | 10 to 24 |
| `fullStrength` | above this Strength blows hit harder; 99: never | `leastStrength` to 99 | 27 to 35, and 99 |
| `reload` | missile weapons only: the time to reload before aiming | 1 to 255 | 38 to 195 |
| `animation` | optional: the battle picture of a game weapon of the same category, `"item:22"` | | without it, the save item's |

The bounds keep the battle's arithmetic safe: a blow time of 25 (the dagger's, the quickest) keeps the attack rate above
zero, 20 damage stays inside the damage table with strength and potions, and the full strength's byte keeps room for the
flag the game stores beside it. A new armour has `protection`, 0 to 9 (the game's: padded 1, chainmail 4, plate 5). A
shield has no numbers of its own (it blocks by its size and quality, as the game's), nor has ammunition (the weapon that
shoots it decides the damage). The numbers belong to the new item alone: the game's own items keep the tables of their type,
and a mod cannot change those ([RECORDS.md](modding/RECORDS.md#items)). Without the mod the item is its save item, with the
save item's numbers.

**Sold in shops.** `"shops"` lets the game's shops sell the item:

* `"stock": "always"`: in stock at every visit of every shop named; `"chance"`: by the game's own chance, from its table by
  the city's size and the item's rarity (adjusted by its quality, as the game adjusts it).
* `"at"`: the kinds of shop, from the table below; without it, every kind that deals in the item. A shop **deals in** an
  item when the game's own shops of that kind sell items of its kind (the game's test of the kind bits against the shop's
  wares): only those may sell it, and the check names them when another is written.
* `"cities"`: optional, `["city:12", "city:40"]`: the shops in cities sell it only there. The shops outside cities (the
  village smithy and stable, a castle, a monastery, a caravan) sell it when named, whatever `cities` says.
* Refused: `shops` with `"notTraded": true`, an empty `at`, an unknown word.

| shop kind | where the game opens it | deals in |
|---|---|---|
| `blacksmith` | the blacksmiths' guild; the village smithy | weapons but crossbows and handguns, armour, shields |
| `swordsmith` | the swordsmiths' guild; the crafts quarter | as the blacksmith; the crafts quarter's, hand weapons only |
| `armourer` | the armourers' guild; the crafts quarter | as the blacksmith; the crafts quarter's, armour and shields |
| `bowyer` | the bowyers' guild | by day thrown weapons, bows, crossbows, handguns, ammunition; at night as the blacksmith |
| `artificer` | the artificers' guild | impact weapons, polearms, flails |
| `clothmaker` | the clothmakers' guild | armour that is not metal |
| `merchant` | the marketplace and the city's merchants | trinkets, lights, instruments |
| `arms-outfitter` | Soldiers' street | as the blacksmith |
| `foreign-trader` | the foreign traders, and the marketplace's | hand weapons, thrown weapons, bows, lights, ammunition |
| `pawnshop` | the marketplace's pawnshop | every kind but mounts |
| `stable` | the inn's stablemaster; the village stable | mounts |
| `castle` | a castle lord's household, for its guests | edged weapons, polearms, flails, bows, mounts |
| `monastery` | a monastery's abbot's clerk | impact weapons, flails, polearms, thrown weapons, armour that is not metal, trinkets, lights, instruments, mounts |
| `caravan` | a merchant caravan on the road | by its wares that day |

A shop's stock is **the same on every visit of a game**, as the game's own is: the game draws its stock from the party's
founding and the place, never from the day. A new item "by chance" follows the same rule: whether a shop has it is a fixed
answer of the party, the place, the shop's kind and the item's id, checked against the game's chance. It is worked out
apart from the game's own dice, so the game's own stock, its prices and everything after stay exactly as without the mod
(a mod's items are listed after the game's). So a mod **added to a game already under way** stocks its items from the next
shop visited, as if it had always been there; **removed**, its items stop appearing (those bought stay, as their save
item); a new version that changes an item's rarity, quality or shops changes the answers. A new item's price is the game's
formula with its own value, quality and rarity; where the game adds a little chance to prices, the new item's comes from
the same fixed answer. One trace of the mod remains in those few places: scrolling the shop's list down into the mod's
items redraws the game's lines above them, which draws the game's dice as scrolling always does.

* **The older way: `"standIn"`.** Mods made before kinds name a game item instead, `"standIn": "item:60"`: the new item is
  that item under the mod's name and fields, takes its kind, and a saved game holds that item. Such mods load exactly as
  before, and their saved games too; a weapon or armour named so fights with its stand-in's numbers. Written with a kind,
  `standIn` must be an item of that kind (a saved game keeps holding it). Not every item can stand in: the game and its
  cards test some by number (the ropes 15 and 59, the lockpick 64, the horse 67, the ingredients 72 to 94, the potions 95 to
  116, the guilds' papers 120 to 128, the quest items 129 to 149, the relics 150 to 171; 172 to 199 are empty), so the check
  refuses them. The Workshop writes `kind` when it saves such a mod, keeps the stand-in, and writes out its numbers.
* **Its number.** The game numbers new items from 200 on, in the played mods' load order, 55 in all at most (the game's
  item list holds 255). A mod whose new items would pass 55 is left out whole, with a line in the log.
* **Its cards.** Cards name it by its id: `{ "giveItem": "wayside-shrine:pilgrim-badge" }`, `{ "has": "wayside-shrine:pilgrim-badge", "who": "anyone" }`,
  `takeItem`. A card may name another mod's new item; the mod is then played only with that mod before it. An
  [expression](#expressions) cannot name a new item yet (`has(anyone, item:58)` takes only the game's items): use `has` in an `if`.
* **Where it is found.** The mod's cards give it, shops sell it when its `shops` says so, and the Workshop's Try; random
  loot never draws one. Once given it is an item like any: it can be carried, equipped, dropped, stored, sold (unless not
  traded), used in a battle as its kind is (with its own numbers), and lost. A member who equips it holds that item, never
  a game item of its type and quality in the same pack.
* **Its name in other languages.** The name and short name are texts of the mod: `mod-<mod>-item-<name>-name` and
  `-short` in the mod's translation (`mod-wayside-shrine-item-pilgrim-badge-name = …`); the Workshop's *Copy the cards' text keys* lists them.
* **Saved games.** A `.SAV` holds the save item wherever the new item is (a pack, an equipped slot, a city's store, a
  battle's loot), and the companion file where the new item is. Loaded with the mod, the new item is back (and equipped
  where it was); without it, the save item is there (the badge is an iron spike), and the game plays on ([Saved games of a
  modded game](#saved-games-of-a-modded-game)).

**In the Workshop.** With the mod open, the sidebar's **New in this mod › Items** lists the mod's new items; the page shows
the one chosen with its kind and category picked in a list (the line under it says what the kind makes the item), its
fields (empty: the save item's), *Remove*, and *Carry it there*, which starts the game with the first member carrying it at
a city's gate or at one of the mod's cards. A weapon has a **Fighting** part: its numbers in boxes with their ranges, *Start
from* a game item of its kind (which fills the numbers, the animation, and the value, weight and rarity left empty) and its
*Animation*; an armour its *Protection*. The **Shops** part has *Sold in shops* (not sold, always in stock, by chance), a
box for each kind of shop (those that do not deal in the item greyed, with the reason), *Only in these cities*, and for "by
chance" the chance in a small, a middling and a large city. *New item…* at the top of the list shows the form that adds
one: *Add a new item* makes one of the kind chosen, a trinket to start with, never the item on screen. *Try in the game ▾*
on the toolbar has *Load a saved game without the mod* and *…with the mod*, which open the game's load screen on the Try's
saved games, so a game saved while carrying the item can be loaded both ways.

### New enemy types

A mod can add enemy types of its own, in its `records/enemies.json` beside any changes to the game's enemies. A new type is
one of the game's types, its **base**, with sheets of its own: copies of the base's sheets, one per variant. It keeps what
the base looks like and how it fights (its figures and colours, the weapons it may carry, whether it shoots or casts
spells); the mod gives its name and the numbers on its sheets. Its id is the mod's id, a colon and a name of lower-case
letters, digits and `-`:

```json
// records/enemies.json of the wayside shrine
{
  "wayside-shrine:road-robbers": { "base": "enemy:7", "name": "Road robber", "attributeAgility": 22, "armourQuality": 15,
                                   "variants": { "3": { "armourQuality": 25 } } }
}
```

| field | | |
|---|---|---|
| `base` | required | the game type it copies, `enemy:0` to `enemy:81` |
| `name` | required | 20 letters at most |
| the numbers of an enemy's record | | `attributeStrength`, `skillEdgedWeapons`, `armour1`, `weapon1`, `weaponQuality` … as the game's enemies ([RECORDS.md](modding/RECORDS.md#enemy-types)); on every sheet; without them, the base's |
| `variants` | | `{ "<n>": { <numbers> } }`: numbers for one variant's sheet only, `"1"` to the base kind's number of variants |

* **Its own sheets.** A change to a game enemy reaches every type that shares its kind; a new type's sheets are its own, so
  its numbers change no game enemy, and another mod's change to the base does not reach it. The rules the game ties to a
  sheet's number (which troops keep their missiles, the training of the monks, alchemists, dwarves and the Overseer, the
  Hell Locust's potion, the knights' mark on one battlefield, one Leader's colours) treat the copies as the base's sheets,
  so a new type fights exactly as its base. (A mod cannot set a new type's `template`, `weapons`, `usesMissiles` or
  `castsSpells`: those are the base's.)
* **Its number.** The game numbers new types from 82 on and their sheets from 71 on, in the played mods' load order. A
  battle keeps a kind's sheet number in one byte, so all the played mods' new types may take 185 sheets; a type takes one
  per variant of its base's kind (1 to 5). A mod whose types would pass it is left out whole, with a line in the log naming
  how many sheets it needs.
* **Its cards.** A battle page names it by its id: `{ "enemy": "wayside-shrine:road-robbers", "count": 3 }`. A card may name
  another mod's new type; the mod is then played only with that mod before it. Each new type is a look of its own in a
  battle (the battle shows two enemy looks at once).
* **Where it fights.** Only in the mods' cards' battles (and the Workshop's Try): the game's own encounters and battles never
  bring a new type.
* **Its name in other languages.** The name is a text of the mod: `mod-<mod>-enemy-<name>-name` in the mod's translation
  (`mod-wayside-shrine-enemy-road-robbers-name = …`); the Workshop's *Copy the cards' text keys* lists it. The battle's information screen
  (E) shows it.
* **Saved games.** Nothing of a new type is written into the `.SAV`. A card's battle is fought inside the card and cannot be
  saved in the middle, as the game's road ambushes cannot, so no saved battle holds one.

**In the Workshop.** With the mod open, the sidebar's **New in this mod › Enemy types** lists the mod's new types; the
page shows the one chosen with its name, its base picked by name (with the sheets a copy takes), the sheet its numbers go on (every sheet,
or one variant's), every number in a box (empty: the base's, shown beside it), *Remove*, and *Fight a band*, which starts the
game in a battle on the road against a band of it. *New enemy type…* at the top of the list shows the form that adds one,
copying the game's type shown last.

**Its figures.** A new type looks like its base until the mod draws it anew: a `figures/` folder holds, for the new type
and for any of the game's types the mod redraws, one PNG per animation, laid out as the game's frames and drawn in the
game's colours. Only the pictures change: the type fights as before. The Workshop writes the game's frames as templates
to draw over. All of it is on [modding/FIGURES.md](modding/FIGURES.md).

### New saints

A mod can add saints of its own, in its `records/saints.json` beside any changes to the game's saints. A new saint has its
own name, short name, description, one of the prayer screen's pictures and its own numbers, and **its own help**: what it
gives when a prayer reaches it, written as a list of what the game's own saints give (raise a skill for a day, heal,
standing in a town, a protection, a gift ...). Or it simply helps as one of the game's saints does. Its id is the mod's id,
a colon and a name of lower-case letters, digits and `-`:

```json
// records/saints.json of the wayside shrine
{
  "wayside-shrine:travellers-patron": {
    "base": "saint:81", "name": "St. Wayfarer", "shortName": "Wayfarer", "description": "A pilgrim's saint of the roads ...",
    "feastDay": 245, "background": 3, "minFavor": 25, "minVirtue": 45,
    "help": [
      { "raise": "Endurance", "by": [4, 8] },
      { "raise": "Woodwise", "by": [10, 20] },
      { "if": "open-country",
        "help": [ { "raise": "Endurance", "by": [2, 5] }, { "raise": "Woodwise", "by": [5, 10] }, { "sparedFromAmbush": 168 } ],
        "else": [ { "travelBlessing": true } ] }
    ]
  }
}
```

St. Wayfarer raises Endurance by 4 to 8 and Woodwise by 10 to 20 for a day; out in the open country he gives a little more of
both and spares the party an ambush for a week, in a town he gives the travel blessing instead.

| field | | |
|---|---|---|
| `name` | required | 23 letters at most |
| `help` | | its own help: a list of blocks (below); without it, the saint helps as its base |
| `base` | required without `help` | a game saint, `saint:0` to `saint:135`: the saint it helps as (without `help`), or where it starts from (with `help`) |
| `shortName` | | 12 letters at most (the prayer pop-up's line); without it, the name's first 12 letters |
| `description` | | 348 letters at most, shown on the prayer screen; without it, none |
| `background` | | the prayer screen's picture, 0 to 13, as the game's saints have them; without it, the base's (without a base, St. Januarius's) |
| `feastDay`, `minFavor`, `maxFavor`, `minVirtue`, `baseChance` | required without `base` | as for a game saint ([RECORDS.md](modding/RECORDS.md#saints)); without them, the base's |

* **The prayer is the game's.** Whatever its help, a new saint is prayed to as a game saint is: on the prayer screen, with
  the Divine Favor the member offers, and the game's chance from Virtue, favor and the saint's five numbers. Only what
  happens when the prayer is heard is the saint's own.
* **Its help, in blocks.** Each block is how one of the game's saints helps, run by the very code that does it for that
  saint, which is checked against the 1992 game. That is why the list holds these blocks and no others: a help of another
  sort would be new code, not the game's. The blocks are granted in the order written, and each draws the random numbers
  that saint's draws, after the prayer's own.
* **Conditions.** `{ "if": "<condition>", "help": [ ... ], "else": [ ... ] }` wraps any part of the help (`else` may be left
  out). The conditions are the game's own: `woman` (the one prayed for is a woman, as for St. Agatha; a prayer said for the
  whole party takes the `else`, as in the game), `able-woman` (an able woman in the party, as for St. Agnes) and
  `open-country` (the party is not in a town or another place, the test the game's saints make before they give standing to
  the nearest town). A condition cannot stand inside another.
* **Without a base.** A saint with its own help may leave out `base`; it must then give its five numbers (feast day, least
  and most Divine Favor, least Virtue, base chance), which decide how hard it is to reach. A saint with a base takes the
  base's numbers where it gives none, and its own help replaces the base's entirely: none of the base's conditions come
  with it (a saint on St. Agnes's number needs no able woman unless its help says `able-woman`).
* **Why a saved game still names a game saint.** The `.SAV` is the 1992 game's file and holds only the game's 136 saints.
  Where the game keys something that is running by a saint's number (the Fixed rules' fire protection, which a second
  prayer to the same saint replaces), a new saint uses its base's number, or St. Januarius's (74, whose prayer does nothing)
  without one. So two new saints on one base share one fire protection, as two prayers to one game saint do.
* **A game saint's help.** Without `help`, the saint helps exactly as its base does, under the base's conditions (a saint
  on saint 2 needs an able woman in the party, one on 27 or 30 teaches the other of the two, and one on a saint whose prayer
  differs between the rules presets follows the preset as the base does). Inside a list, `{ "helpOf": "saint:N" }` gives
  the whole help of game saint N, its quirks included. In the Workshop, *Start from St. X's help* writes any game
  saint's help out in blocks, to change.
* **Its own record.** The numbers it does not set are the base's as the game has them: another mod's change to the base
  does not reach it. (A mod cannot set `use`: whom the prayer is for is the base's, or chosen on the sheet without a base.)
* **Its number.** The game numbers new saints from 136 on, in the played mods' load order. A character's known saints are
  160 bits, so all the played mods may add 24 saints; a mod whose saints would pass it is left out whole, with a line in the
  log.
* **Its cards.** `teachSaint` and the `knows` test name it by its id: `{ "teachSaint": "wayside-shrine:travellers-patron" }`,
  `{ "knows": "wayside-shrine:travellers-patron" }`. A card may name another mod's new saint; the mod is then played only
  with that mod before it. An [expression](#expressions)'s `knows(m, saint:N)` takes the game's saints only: use the `knows`
  test for a new saint.
* **Where it is known.** Only where the mods' cards (or a saint's `teach`) teach it: the game's monasteries, hermits,
  libraries and new characters never give one. A member who knows it finds it on the character sheet's Saints scroll after
  the game's saints, and prays to it there, on the prayer screen as for a game saint. Without a mod that adds saints the
  scroll is as the game's.
* **Its name in other languages.** Name, short name and description are texts of the mod:
  `mod-<mod>-saint-<name>-name`, `-short` and `-desc` in the mod's translation; the Workshop's *Copy the cards' text keys* lists them.
* **Saved games.** The `.SAV` never holds a new saint ([Saved games](#saved-games-of-a-modded-game)). What a prayer did is
  the game's own state, as a game saint leaves it: a day's raise is one of the game's timed events (taken back when the day
  ends), healing and standing are numbers, a gift is an item in the pack, money is in the purse. A game saved after the
  prayer and loaded without the mod plays on with those effects; only the member's knowledge of the new saint waits in the
  companion file for the mod to come back.

**The blocks.** [SAINT-HELP.md](modding/SAINT-HELP.md) lists every block with its fields, its limits and the game saints that
use it: raising an attribute or skill for a time (`raise`, `raiseByVirtue`), lowering or halving one (`lower`, `halve`),
`atLeast`, healing (`heal`, `healBy`), standing in a town (`standing`), with the bankers (`bankers`), the travel blessing
(`travelBlessing`), sparing an ambush (`sparedFromAmbush`), the protections (`protect`), mending armour (`mendArmour`),
a gift (`give`), alms (`alms`), Virtue for all (`virtueForAll`), a cost (`lose`), teaching a saint (`teach`), a
condition (`if`) and a game saint's whole help (`helpOf`). A help holds 24 blocks at most, those inside conditions
counted. The mod check refuses a block it does not know, a name or number out of its limits, and a saint without a base
that leaves out one of its five numbers, each with the reason; it notes (without refusing) an empty help, a saint that
teaches itself, and the protections the Original rules give differently or not at all.

**In the Workshop.** With the mod open, the sidebar's **New in this mod › Saints** lists the mod's new saints (of 24);
*New saint…* at the top of the list shows the form that adds one, on the game's saint shown last. The page of a saint has
its name and id, *Remove*, *Pray to it* (it starts the game at a city's church with the first member knowing the saint and
praying to it, on its feast day if asked) and four tabs:

* *The saint*: its name, short name, description and picture in boxes, and its base picked by name, with the notes on
  that base.
* *Help*: *Prays as its base* (the base's help in words) or *Help of its own*. Its own help is a list of blocks, each a
  sentence with its numbers and names in boxes and the limits the check allows beside them; a condition is a frame with
  its *If* and its *Otherwise*, each with its own *Add*. ↑ and ↓ move a block, *If…* puts it in a condition, ✕ removes it;
  *Add help ▾* adds a block of any kind with typical numbers, and *Start from St. X's help* writes a game saint's help out
  in blocks. Beside the list, the help *Read as a player would*, and the check's notes. A number the check would refuse
  is refused there, with its reason under the block.
* *Who can reach it*: the five numbers (empty: the base's, shown beside them with the game's saints' range), and *No
  base*, which a saint with help of its own may tick: the base's numbers are then written in, to change.
* *All fields*: the record as `records/saints.json` writes it, read only.

Every change is one step of *Undo*; *Check* marks a problem on the block or the number it concerns and lists it in the
problems panel, whose click goes there.

### New potions

A mod can add potions of its own, in its `records/formulae.json` beside any changes to the game's formulae. A new potion is on
one of the game's potions, its **base** (items 95 to 116): drunk or thrown in battle, it does what the base does. Its item is
the base's under its own name, short name, value and weight, and it has three formulae of its own, grades 1 to 3. Its id is
the mod's id, a colon and a name of lower-case letters, digits and `-`:

```json
// records/formulae.json of the wayside shrine (the grades shortened here)
{
  "wayside-shrine:pilgrims-draught": { "base": "item:115", "name": "Pilgrim's draught", "shortName": "Draught", "value": 360,
    "grades": [ { "mysticNumber": 71, "risk": 0, "ingredient1Count": 1, "ingredient1Item": 77, "ingredient2Count": 1, "ingredient2Item": 83 },
                { "mysticNumber": 80, "risk": 0, "ingredient1Count": 1, "ingredient1Item": 77 },
                { "mysticNumber": 88, "risk": 0, "ingredient1Count": 1, "ingredient1Item": 83 } ] }
}
```

| field | | |
|---|---|---|
| `base` | required | the game potion whose effect it has and whose item record it takes, `item:95` to `item:116` |
| `name` | required | 20 letters at most |
| `shortName` | | 10 letters at most; without it, the name's first 10 letters |
| `value`, `weight` | | as for an item; without them, the base's |
| `grades` | required | a list of three formulae, grades 1 to 3, as below |

Each grade is a formula, with the numbers of a game formula ([RECORDS.md](modding/RECORDS.md#formulae)): `mysticNumber`
(required), `risk` (0 to 2, required), and up to five ingredients, `ingredient1Count` and `ingredient1Item` to
`ingredient5Count` and `ingredient5Item` (items 72 to 94, the slots filled in order, at least one). It may also give a `name`
(26 letters; without it, the potion's name), a `shortName` (11 letters; without it, the potion's short name) and a
`description` (79 letters, shown at the bench; without it, none).

* **The base's effect.** What it does is the base's: a potion on a drunk potion is drunk from the character sheet, one on a
  thrown potion (95 to 104, not 97) has its own line in the battle's Throw list after the game's and throws the base's
  effect, and one on potion 97 does nothing when used, as the base. Two potions on one base share what the base keeps
  running. Where what the base does differs between the rules presets, the potion follows the preset as the base does. The
  Workshop's Check notes each of these.
* **An item too.** Each new potion is also one of the played mods' [new items](#new-items), numbered after its own mod's
  other new items, and counts against their 55. A card gives, takes and tests it by its id, as a new item.
* **Its formulae.** The game numbers new formulae from 66 on, three to a potion, in the played mods' load order: 20 potions
  in all. A mod whose potions would pass it, or whose items would, is left out whole, with a line in the log. The game's own
  random formulae (alchemists, new characters) never give one.
* **Its cards.** `teachFormula` and the `knowsFormula` test name a new potion by its id and a `grade` 1 to 3:
  `{ "teachFormula": "wayside-shrine:pilgrims-draught", "grade": 1, "to": "best:Alchemy" }`. A game formula is
  `formula:N`, without a grade. A card may name another mod's new potion; the mod is then played only with that mod before
  it. An [expression](#expressions) has no formula test: use `knowsFormula`.
* **Where it is known.** A member knows new formulae in a list of their own, beside the game's: the alchemy bench and the
  character sheet's Formulae scroll list them after the game's, and knowing one counts as knowing alchemy at camp.
* **Its names in other languages.** The potion's name and short name are texts of the mod as a new item's
  (`mod-<mod>-item-<name>-name`, `-short`); each formula's name, short name and description are
  `mod-<mod>-formula-<name>-<grade>-name`, `-short` and `-desc`. The Workshop's *Copy keys* lists them.
* **Saved games.** The `.SAV` never holds a new potion or a new formula ([Saved games](#saved-games-of-a-modded-game)).

**In the Workshop.** With the mod open, the sidebar's **New in this mod › Potions** lists the mod's new potions (of 20;
with its new items they take at most 55 items); the page shows the one chosen with its name and id, its base picked by name, the notes on
its base, its item's fields and its three formulae in boxes (the base's beside each), *Remove*, and *Open the alchemy bench*,
which starts the game at the first member's bench knowing the potion's formulae and carrying a grade's ingredients. *New
potion…* at the top of the list shows the form that adds one, on the potion of the game's formula shown last, its formulae
the base's to start with.

### Conditions (`if`)

An option's `if` and an `if` page ask what the party has. An `if` is an object, whose keys must all hold, or an
[expression](#expressions) in quotes that says yes or no (`"if": "fame >= 100 and skill(leader, Religion) > 30"`;
when it says no, the line is left out):

| key | example | holds when |
|---|---|---|
| `florins`, `groschen`, `pfennigs` | `{ "groschen": 1 }` | the party has that much money (an option is then shown greyed without it) |
| `has` | `{ "has": "item:58" }` | the member carries one (a potion's known formula does not count) |
| `count` | `{ "has": "item:58", "count": 3 }` | ... at least that many, all stacks together |
| `quality` | `{ "has": "item:58", "quality": 30 }` | ... the best of them at least that quality |
| `knows` | `{ "knows": "saint:22" }` | the member knows the saint (a game saint, or a mod's [new saint](#new-saints) by its id) |
| `knowsFormula` | `{ "knowsFormula": "wayside-shrine:pilgrims-draught", "grade": 1 }` | the member knows the formula (a game formula `formula:N`, or a mod's [new potion](#new-potions) by its id with its `grade`) |
| `state` | `{ "state": "blessed" }`, `{ "state": "blessed", "at": "city:7" }` | a flag of the mod's state is yes, or a [city state](#city-states) of the mod is on (here, or at a place: [Mod state](#mod-state)) |
| `not` | `{ "not": { "knows": "saint:22" } }` | the opposite of one test (`has`, `knows`, `knowsFormula` or `state`) |
| `who` | `{ "has": "item:58", "who": "anyone" }` | whose: `"leader"` (default), `"anyone"` (one present member has them all), a member's number 1 to 5, `"best:<skill>"`, `"worst:<skill>"` or `"chosen"` |

### Skill tests

A test asks one member's skill or attribute, as the game's own cards do:

```json
{ "text": "...kneel at the shrine and pray a while.",
  "test": { "skill": "Religion", "who": "best", "chance": "skill(chosen, Religion) + 15" },
  "next": "blessed", "otherwise": "prayer" }
```

| key | |
|---|---|
| `skill` or `attribute` | what is tested: one of the game's skills (`EdgedWeapons`, `ImpactWeapons`, `FlailWeapons`, `Polearms`, `ThrownWeapons`, `Bows`, `MissileDevices`, `Alchemy`, `Religion`, `Virtue`, `SpeakCommon`, `SpeakLatin`, `ReadWrite`, `Healing`, `Artifice`, `Stealth`, `Streetwise`, `Riding`, `Woodwise`) or attributes (`Endurance`, `Strength`, `Agility`, `Perception`, `Intelligence`, `Charisma`, `DivineFavor`) |
| `who` | who is tested: `"best"` (the default: the able member best at it), `"worst"`, `"leader"`, `"chosen"`, a member's number 1 to 5, or `"best:<other>"` (the best at another skill or attribute) |
| `chance` | the chance: a whole number 1 to 99, or an [expression](#expressions) giving a number; default the member's skill or attribute |
| `practice` | a skill only: `false` keeps the test from practising the skill (default `true`) |

* **The member.** `best` and `worst` pick among the able members, as the game's party queries do: the first in the
  party's order wins a tie. The member tested becomes the card's **chosen** member: the text names them `$ChosenOneName`
  (and `$he`, `$his` ...), and a later `who` or expression can say `chosen`. When nobody is able the test fails without
  a roll.
* **The roll.** The chance is kept between 1 and 99, and a roll of 0 to 99 from the game's random numbers passes when it
  is at most the chance: exactly the game's own cards' rule, so a chance of 40 passes 41 times in 100, 1 is never
  hopeless and 99 is sure.
* **Practice.** A skill test practises its skill, passed or failed, as most of the game's tests do: the game's
  learning-by-doing rule at its usual chance (after a success more often than after a failure), under the rules preset's
  practice setting. `"practice": false` leaves it out. An attribute is not practised.
* **Shift.** Holding Shift over an option with a test shows its chance and the member who would be tested, as for the
  game's own cards. Looking draws no random number.

### Expressions

An expression is a short formula in quotes: a test's `chance` (a number) or an `if` (yes or no). It reads the party
and the world through the game's own rules, and changes nothing: it draws no random number.

* Whole numbers, `+ - * /` and `%` (the remainder), brackets, the comparisons `< <= > >= == !=`, and `and`, `or`,
  `not`. Division drops the fraction (`7 / 2` is 3); a division by 0 gives 0.
* At most 400 characters and 64 parts. Every name and every value is checked when the mod loads, with the column of a
  mistake.

| names | gives |
|---|---|
| `skill(m, Religion)`, `attr(m, Strength)`, `attrMax(m, Strength)` | a member's skill, attribute, attribute maximum |
| `able(m)`, `female(m)` | yes or no |
| `has(m, item:58)`, `count(m, item:58)`, `knows(m, saint:22)` | a member carries one, how many, knows the saint (`m` may be `anyone`) |
| `maxSkill(S)`, `minSkill(S)`, `avgSkill(S)`, `maxAttr(A)`, `minAttr(A)`, `avgAttr(A)` | the able members' highest, lowest and average (the game's party queries) |
| `size`, `fame`, `money` | the members present, the party's fame, the purse in pfennigs |
| `lore` | the game's lore rating of the party, 1 to 10, with which its own cards size their bands |
| `hour`, `day`, `month`, `year`, `night`, `difficulty` | the time (`night`: yes or no), and the difficulty 0 (Basic) to 2 (Expert). **`month` counts from 0**: 0 is January, 5 is June, 11 is December, so midsummer is `month == 5 and day == 24`. Only here: an [event's](#events-on-a-date) `"month"` is 1 to 12, as people count |
| `reputation`, `reputation(city:3)` | the party's standing here (on the road: the nearest city) or at a place, -99 to 99 |
| `standingBand`, `standingBand(city:3)` | the game's band of that standing: 0 (51 or more) to 5 (-75 or less) |
| `at(city:12)`, `at(place:128)` | the party is at that city (`city:0` to `city:91`) or at that village or other place (`place:0` to `place:413`), or at a place of a mod's map (`at(northland:isle)`): yes or no. On the road, the nearest city counts, as for `$PlaceName`. On a menu line's `if` it makes the line show in that place only |
| `world(northland)`, `world(home)` | the party is on that [map](#naming-a-land-and-a-place), or in the game's own lands: yes or no |
| `inCity`, `citySize`, `festival`, `hasBuilding(Cathedral)` | the party is in a city (yes or no); its size as the game's city record holds it (the Workshop's Cities, Size), its festival is within 14 days, it has the building (`Fortress`, `Docks`, `Slums`, `Mint`, `TownHall`, `Barracks`, `University`, `Monastery`, `Cathedral`, `Pawnshop`); outside a city 0 or no |
| `companion`, `companion(anna)` | somebody a card of the mod let join is alive and with the party, or the one of the mod's [companions](#companions) named: yes or no |
| `today` | the day, as a whole number that grows by 1 each day (for a date: `today - state.lastVisit >= 7`) |
| `state.visits`, `state.blessed(city:7)` | a value of the mod's own state ([Mod state](#mod-state)) |
| `quest.pilgrimage.active`, `.started`, `.done`, `.failed`, `.expired`; `quest.pilgrimage.daysLeft` | where a quest of the mod stands (yes or no), and the days left before its deadline ([Quests](#quests)) |
| `quest.delivery.atDestination`, `quest.delivery.atGiver` | the party is in the place the quest leads to (or near the spot it leads to), or in the one where it was given: yes or no ([Quest details](#quest-details)) |
| `min(a, b)`, `max(a, b)`, `clamp(low, high, v)`, `abs(v)` | the usual |

A member `m` is `leader`, `chosen`, `member(1)` to `member(5)`, `best(Religion)` or `worst(Agility)`. In an expression
`best(...)` and `worst(...)` only look: they do not make anyone the chosen member.

The game's own place values are only read: an expression never changes them, and the game's own events and its flags
of places are not offered (they hold the game's quests and story).

### Skills, wounds and time

Each runs the game's own rule, under the rules preset being played. The member is named as for items: `"leader"`
(default), `"party"` (every present member, the game's own way), a member's number, `"best:<skill>"`, `"worst:<skill>"`,
or `"chosen"`.

| in `do` | example | |
|---|---|---|
| `addSkill` | `{ "addSkill": "Religion", "by": 2, "to": "chosen" }` | the skill changes by `by` (-99 to 99, not 0), kept in 0 to 99, with the game's notice of the change |
| `addAttribute` | `{ "addAttribute": "DivineFavor", "by": 1, "to": "party" }` | the attribute changes, kept in 1 to 99 and under its maximum |
| `practice` | `{ "practice": "Healing", "who": "best:Healing", "success": true }` | the game's learning by doing, after a success (default) or a failure (`"success": false`) |
| `injure` | `{ "injure": "chosen", "strength": 1, "endurance": 2, "times": 10 }` | the game's wound rule: at least `strength` and `endurance` lost (default 0), more with a larger `times` (1 to 100, default 10) |
| `heal` | `{ "heal": "party", "attribute": "Endurance", "percent": 50 }` | that much (1 to 100) of what the attribute lacks comes back (default Endurance) |
| `days` | `{ "days": 2 }` | whole days pass (1 to 30), as on the game's own cards |
| `until` | `{ "until": 6 }` | hours pass until that hour (0 to 23; the next day's when it has passed) |

### Standing and fame

| in `do` | example | |
|---|---|---|
| `reputation` | `{ "reputation": [1, 3] }`, `{ "reputation": [-1, -2], "at": "city:12" }` | the game's own change of standing: with a chance of 100 minus the present standing (without the sign) in 100, it rises by 1 to 3 (or falls by 1 to 2), kept in -99 to 99 |
| `fame` | `{ "fame": 2 }`, `{ "fame": -1 }` | a prize of the game's sizes 1 to 5 (3, 10, 25, 64 or 200 fame; two thirds at Basic, half again at Expert), or a cost of size 1 to 4 (1, 2, 4 or 15 fame, more for a famous party) |

* **Where.** `reputation` changes the standing where the party is; on the road, at the nearest city, as the game's road
  cards do. `"at"` names a place: `"city:0"` to `"city:91"` or `"place:0"` to `"place:413"` (the Workshop lists them).
  The two numbers have the same sign, the smaller first, at most 50 (the most the game's own cards use).
* **A fame cost under the Original preset.** The game's own fame-cost rule has a bug in the original program: the fame
  becomes the cost minus the fame instead of the fame minus the cost, so a famous party falls far below nothing. A mod's
  `fame` cost runs the same rule, so **under the Original preset the original's bug applies to it**, exactly as to the
  game's own cards; under Fixed and Restored (and most players play Fixed) the cost is simply taken off
  ([ORIGINAL_BUGS.md](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/faithfulness/ORIGINAL_BUGS.md), `FixFameCost`). The Workshop's Check notes every fame cost.

### Mod state

A mod can remember things in a game: how often the party came by, whether something happened at a city, the day of
a visit. It declares each value once, at the top of `mod.json`:

```json
"state": {
  "visits":    { "kind": "counter" },
  "blessed":   { "kind": "flag", "scope": "place" },
  "lastVisit": { "kind": "date" }
}
```

| `kind` | holds | at first |
|---|---|---|
| `flag` | yes or no | no |
| `counter` | a whole number, -999999 to 999999 | 0 |
| `date` | a day, as `today` gives it | 0 (never) |

`scope` is `"game"` (the default: one value for the whole game) or `"place"` (one value for each city or place). A name
is a letter, then letters and digits (at most 32); a mod declares at most 256. Each mod's names are its own: two mods
never share a value.

| in `do` | example | |
|---|---|---|
| `set` | `{ "set": "visits", "to": "state.visits + 1" }`, `{ "set": "seen", "to": true }`, `{ "set": "lastVisit", "to": "today" }` | `to` is `true` or `false` for a flag, a whole number for a counter or a date, or an [expression](#expressions) of the same kind |
| `set` ... `for` | `{ "set": "blessed", "to": true, "for": { "days": 30 } }` | the value is back at its default after that time (`"days"` 1 to 365, or `"hours"` 1 to 8760), without a card running |
| `clear` | `{ "clear": "blessed" }` | back to the default now |
| `at` | `{ "set": "blessed", "to": true, "at": "city:7" }` | for a value per place: where (default here; on the road the nearest city, as for `reputation`); also a place of a [map](#naming-a-land-and-a-place), `"northland:isle"` |

A card reads the values in an [expression](#expressions), `state.visits >= 2`, `state.blessed`, `state.blessed(city:7)`,
`today - state.lastVisit >= 7`, or in an `if` object, `{ "state": "blessed" }`. A name the mod does not declare, a value
of the wrong kind or a place for a value of the whole game is refused when the mod loads.

**Where it is kept.** In the saved game's companion file, `DKSAVE<n>.MODS.JSON`, under the mod's id ([Saved
games](#saved-games-of-a-modded-game)): never in the `.SAV`, and never in the game's own table of 300 events, which stays
the game's. The original game, and this program without the mod, load the save as before.

* **Without the mod.** A game loaded without the mod keeps the mod's state as it was, unused, and writes it again into
  every later save: when the mod is back, so is its state.
* **A new version of the mod.** A value is read back only when its name is still declared with the same kind and scope;
  each one dropped is a line in the log (`wayside-shrine 1.2: "visits" is now a flag, not a counter; its saved value 2 is
  dropped`). A name new in the update starts at its default.
* **A save without its companion file** (deleted, or written by the original game since): every value is at its
  default. The `.SAV` cannot tell that the file was ever there, so no message says so.
* **A new game** starts with every value at its default.

The Workshop's Check lists the declared values and every card that sets or reads them, and notes a value no card sets
(always its default) or none reads.

### Quests

A quest is a task the party takes on, with a title, a journal that follows it, and perhaps a deadline: "pray at three
shrines within forty days". A mod declares its quests once, at the top of `mod.json`, beside `state`:

```json
"quests": {
  "pilgrimage": {
    "title": "A pilgrimage to three shrines",
    "journal": {
      "asked": "The old pilgrim asked you to pray at the wayside shrines before the gates of three other cities, within forty days.",
      "one": "You have prayed at one of the three shrines. Two remain.",
      "done": "You prayed at three shrines in time, and the old pilgrim blessed you for it.",
      "late": "Forty days passed before you had prayed at three shrines."
    }
  }
}
```

A quest's id is a letter, then letters and digits (at most 32); a journal entry's name may also hold `-` and `_`. A quest
has a `title` and at least one journal entry (at most 32); a mod declares at most 32 quests. What the quest needs to
remember besides (which shrines were visited, how many) is the mod's own [state](#mod-state).

| in `do` | example | |
|---|---|---|
| `startQuest` | `{ "startQuest": "pilgrimage", "expires": { "days": 40 }, "entry": "asked" }` | the quest starts now, at its journal entry `entry` (default: the first written), with a deadline `expires` (`"days"` 1 to 365 or `"hours"` 1 to 8760; when left out, the quest's own `expires`, if it has one) |
| `journal` | `{ "journal": "pilgrimage", "entry": "one" }` | the journal moves on to that entry (while the quest is active, or has expired) |
| `endQuest` | `{ "endQuest": "pilgrimage", "outcome": "done", "entry": "done" }` | an active quest ends as `"done"` or `"failed"`, its journal at `entry` if one is given |
| `endQuest` ... `forget` | `{ "endQuest": "pilgrimage", "forget": true }` | the quest goes back to "not started", whatever its status, and nothing of it is kept: it may be started again |

A quest is started **once per game**: starting one that is active or already over does nothing (its deadline and journal
stay as they are). A mod that wants a quest to be taken again ends it with `forget` first.

A card reads where a quest stands in an [expression](#expressions): `quest.pilgrimage.active`, `.done`, `.failed`,
`.expired`, `.started` (it was started, whatever came after) say yes or no, and `quest.pilgrimage.daysLeft` gives the
days left before its deadline, rounded up, while it is active (0 otherwise).

**The deadline.** A quest still active when its deadline comes is **expired** from that hour on: no card has to run, and
nothing in the game's own clock is changed for it (the game reads the deadline when it reads the quest). An expired quest
cannot be ended any more, but its journal may still move on, to say how it ended. A mod sees it the next time one of its
cards runs, with `quest.pilgrimage.expired`, as the pilgrim does when the party comes back too late. A card can also start
by itself when the deadline passes: the `deadline` of an [event](#events-on-a-date).

**Where it is kept.** As the mod's state: in the saved game's companion file, under the mod's id (`"quests"`: each started
quest's status, the hours it started and ends, and its journal entries by name), never in the `.SAV` or the game's own
table of 300 events. What was drawn for a quest with [details](#quest-details) is kept there too, as numbers: its names, places
and amounts, not their words. The player follows it through the cards' pages and, with the Comfort interface, on the quest screen
(Alt-J, [QUESTS.md](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/QUESTS.md)): a started quest is listed with the game's own, its title followed by the mod's name, under
Tasks while active (with the days left when it has a deadline) and under Done once over, its page showing the journal entry
reached and the earlier ones paler; the title and entries are the mod's words, its translation's when the language played has
them. The Workshop shows it (below).

* **A new version of the mod.** A quest no longer declared is dropped, with a line in the log; so is a journal entry the
  quest no longer has. Its other entries, its status and its deadline are kept.
* **Without the mod**, **a save without its companion file** and **a new game**: as for the [state](#mod-state). Without
  the companion file, no quest is started.

**In the Workshop.** The sidebar's **Story › Quests and state** has a form for each quest: its title, who gives it, where it
leads, its reward, its deadline and its journal, with an example of the quest screen's page under it
([the guide's chapter 6](workshop/06-quests-state-ways-in.md)). Then the cards that start, move and end it, and the check's notes
(a quest no card starts, one no card ends, an entry no card reaches, a reward no card pays). Below, the games saved while trying the mod, each with its quests (status, start, deadline, days left, the
journal now and before) and values. **Try a quest** starts the game on one of the mod's cards with a quest where you
choose (not started, active with so many days left, past its deadline, done or failed), its journal at an entry, its
destination drawn or chosen, and the mod's values set, as if earlier cards had set them.

### Quest details

A quest may also say **who gives it**, **where it leads**, **what it promises** and **how long the party has**. All four are
optional, and a quest without them works as it always did:

```json
"quests": {
  "delivery": {
    "title": "A parcel for $deliveryDestination",
    "giver": { "draw": "merchant" },
    "destination": { "random": ["city"], "distance": "near" },
    "reward": { "florins": [5, 10], "item": "item:58", "count": 1, "reputation": [1, 3] },
    "expires": { "days": 30 },
    "journal": {
      "asked": "$deliveryGiver of $deliveryFrom asked us to take a parcel to $deliveryDestination.",
      "done": "The parcel is delivered. We were paid $deliveryReward."
    }
  }
}
```

| in the quest | |
|---|---|
| `giver` | `{ "name": "Brother Anselm" }`: a name of your own (at most 40 letters the game can show, no `$`). Or `{ "draw": "merchant" }`: a name the game draws from its own lists, one of `man`, `woman`, `merchant`, `merchantWoman`, `manFirstName`, `womanFirstName` |
| `destination` | `{ "place": "city:12" }` or `"place:128"`: always that place. Or `{ "random": [ ... ], "distance": "near" }`: a place the game chooses among the kinds listed, of `city`, `village`, `castle`, `monastery`, `miningVillage`, and `ownPlace` (the mod's [new places](#new-places)); the distance is `near`, `medium`, `far` or `any` (when left out). Or an empty spot of the travel map: `{ "square": [152, 410] }` (column, row), or `{ "random": "spot", "distance": "near" }`, one the game chooses ([A spot on the map](#a-quest-to-a-spot-on-the-map)) |
| `reward` | any of `florins` (1 to 1000), `item` (with a `count`), `fame` (a prize of size 1 to 5, as [`fame`](#standing-and-fame)) and `reputation` (1 to 50, in the place where the quest was given). `florins` and `reputation` are a number, or two to draw between. `"hidden": true` keeps the reward off the quest screen until it is paid |
| `expires` | the deadline `startQuest` gives the quest when it names none: `{ "days": 30 }` or `{ "hours": 12 }` |

**Drawn once.** What is left open (a drawn name, a random place, an amount between two) is drawn when the quest starts, with the
game's own dice, and stays the same for that quest, also in a saved game and in another language. The place where the quest
was given is remembered then too; on the road it is the nearest city. A quest forgotten and started again is drawn again.

**How far.** Counted from where the quest starts, by the quickest way and without a stop, `near` is about 2 to 6 days of
walking, `medium` 7 to 15 and `far` 15 to 30. Give the player more days than that, and twice as many if the party must come back.
On a [map of a mod](#a-map-of-your-own) a random place is one of that map; when it has none at the distance, one at the next distance that has.
A quest may lead to **another land**: `{ "place": "northland:isle" }` from home, `{ "place": "city:12" }` from the map. While the party is not there, the texts and the quest screen name the land too: "Isleham (The Northland)".
A random place is never the one the party is in, nor one that is destroyed, closed, held by a dragon or a witch cult, or cannot be reached on foot. If there
is no such place, the quest leads nowhere (the Workshop's form counts the places, for the start you choose).

#### A quest to a spot on the map

`"destination": { "random": "spot", "distance": "near" }` leads the party to an empty spot in the open country, another in each
game; `{ "square": [152, 410] }` leads to the spot you picked. In the texts, `$deliveryDestination` then reads like "a spot in the
forest, two days north of Ulm", in the player's language.

* **Which spots.** Open land the party can walk to from where the quest starts: never water, a river, a bridge, a city or
  another place, nor the ground so near a place that arriving there would come first. The check refuses a picked square that is not such land.
* **When no spot is at the distance**, the game takes among those nearest to it. When the party cannot walk away from where it stands, it
  takes a spot of the mainland. The spot is drawn once, with two throws of the game's dice, and kept in the companion file as
  `{ "square": [x, y] }`; a picked spot takes no throw.
* **Arriving.** `quest.delivery.atDestination` holds on the travel map within three squares of the spot (four rows are as
  far as one column).
* **On a [map of a mod](#a-map-of-your-own)**: `{ "world": "northland", "square": [30, 41] }`.
* **Nothing is there by itself.** Put a card there with a [map event](#map-events) whose `at` is the quest:

```json
"mapEvents": [
  { "id": "handover", "at": { "quest": "delivery" }, "within": 2, "card": 369, "mark": true }
]
```

The check warns when a quest leads to a spot and no map event is there.

**Its $-words.** The quest's id with an ending names each detail: `$deliveryGiver`, `$deliveryFrom` (where it was given),
`$deliveryDestination`, `$deliveryReward` ("7 florins, a candle and a better name in Ulm": the
item with its article, or its number and plural, its name begun small as in a sentence) and `$deliveryDays` (the days left). They work in the texts and
options of the mod's cards, in its [lines on the game's menus](#attachments), and in the titles and journals of its quests; not
in an option's Shift hint. A detail the quest does not have has no word: it shows as written, and the Check says so.
Before the quest starts they say "someone", "a place", "a reward". **A page's own `do` runs after its text is shown**, so
start the quest in the option before the page that names the giver, not on that page.

**Where the party is.** `quest.delivery.atDestination` and `quest.delivery.atGiver` hold while the party is inside that
place: a city, a village, a castle. On the road beside it they do not hold (`at(city:12)` counts the nearest city there); only a
[spot on the map](#a-quest-to-a-spot-on-the-map) is reached on the road. A quest given
on the road counts the nearest city as the giver's place. Both ask only about the place, so ask for
`quest.delivery.active` as well.

**Paying.** Nothing is paid by itself. A card pays the reward:

| in `do` | example | |
|---|---|---|
| `payReward` | `{ "payReward": "delivery" }` | the party gets the whole reward of the quest, **once**, while it is active or done; nothing when it failed, expired or was paid already |

```json
{ "text": "Hand over the parcel.", "if": "quest.delivery.active and quest.delivery.atDestination",
  "do": { "payReward": "delivery" }, "next": "thanks", "ifNoRoom": "full" }
```

The item goes to the leader, or to another member with room. When no one has room, nothing at all is paid and the card goes to
`ifNoRoom`, as for a [`giveItem`](#items-and-saints); the reward can still be paid later. The other actions of the same `do` are
done all the same, so the example ends the quest on its page `thanks` (`"do": { "endQuest": "delivery", "outcome": "done", "entry":
"done" }`): a party without room keeps the quest and may come back. The better standing is sure: unlike `reputation` in a `do`, no
chance is rolled for it.

**On the quest screen** the quest's page says who gave it and where, where it leads, the days left and the reward. A quest done but
not paid yet is listed under *Rewards waiting* (unless the reward is hidden); a paid one says what was paid.

**A quest already running** when the mod gets details keeps going without them: its words stay "someone" and "a place", and it has
nothing to pay. A program older than these keys does not play a mod that uses them: name the version in `engine`.

### Encounters

A mod's card can be **met on the road**: on the travel map, when the game has decided that the party meets something, a
mod's encounter may be what it meets. A mod lists its encounters at the top of `mod.json`, beside `cards`; each starts one
of the mod's own new cards:

```json
"encounters": [
  { "card": 366, "terrain": ["road", "woods"], "when": "day", "weight": 2, "notAgainDays": 7, "if": "fame >= 50" }
]
```

| field | | |
|---|---|---|
| `card` | required | the mod's new card it starts, by its number (366 and up) or its [name](#a-card-by-its-name) |
| `terrain` | required | where: `plains`, `tidalMarsh`, `marsh`, `geest`, `lightGeest`, `woods` (terrains 12 to 17), `road`, or a terrain's number, 0 to 29 |
| `when` | `"any"` | `"day"`, `"night"` or `"any"` |
| `weight` | 1 | how many entries of the terrain's own table it counts as, 1 to 30 |
| `notAgainDays` | none | once met, not met again for so many days (1 to 365) |
| `if` | none | what must hold, as a page's [`if`](#conditions-if) (an expression or a test); no random numbers |
| `placement` | `"road"` | the travel map's roll, the only one for now |

**How it is met.** How often the party meets something on the map stays the game's own; a mod changes only *what* is met.
The game first tries its own quest and night encounters, unchanged. Then each terrain has a table of so many entries:
the road 29, the woods 16, a marsh 17, tidal marsh 9, and so on. When encounters of the played mods apply there (the
terrain named, the time of day right, the `if` holding, not met within their days), the roll counts their weights as that
many more entries: on the road, an encounter of weight 2 is met 2 times in 31. When the roll falls on the game's own
entries, the game rolls its table as it always does, so its own encounters keep their odds between them. When no mod
encounter applies, nothing is asked and the game draws exactly as the original.

**Where the game meets nothing** (the plains, the rivers, fords, bridges, castles and cities), an encounter counts against
an empty table of 20: weight 1 there is met 1 time in 21, and the other 20 times nothing happens, as before. So a mod that
names `29` (a city's square on the map), `28` (a castle's) or `27` (a bridge) can be met right beside a city, a castle or on a bridge; name only the
terrains you mean.

**Back to the map.** While the encounter's cards run, the place nearest the party is "here" (`$PlaceName` names it), as for
the game's own road encounters. When they lead back to the map (`"next": 12`, or `"previous"` from the first card), the
party is put back in the open country, where it was met, as the game's own road cards do. A card that leads elsewhere (into
the nearby city's gate, say) is left alone: the party goes there. The encounter's card should save as the map
(`"savesAs": 12`, as it does without a `savesAs`): a game saved in it and loaded without the mod then wakes on the map where the party
stood; the mod check warns about any other.

**Into a city, a village or a castle.** The game's cards of a place need one: the streets, the houses, the village square, a lord's hall
([modding/CARD-NUMBERS.md](modding/CARD-NUMBERS.md) marks them *from a place*). Where no place is near, the party is in none, and the game does
not start such a card: it goes back to the map and says so in the log. The mod check warns of a way there from an encounter, a map event, an
event on the road or a card laid over one of the game's road cards. Ask for the city first (`"if": "inCity"`), or lead to a card of your own.
On a page that asks so, the `"otherwise"` is the way taken in the open country: it must not lead to a card of a place either.

**Where it is kept.** When an encounter with `notAgainDays` was last met, in the saved game's companion file under the
mod's id (`"encountersMet"`), and whether a game was saved in an encounter's cards (`"encounterUnderWay"`); nothing in the
`.SAV`. River trips, the streets at night and the camp have no mod encounters yet.

**In the Workshop.** The sidebar's **Story › On the road, at gates** (and *Quests and state*) lists each encounter: its card, terrains, time, weight with
its share on each terrain, its days and its `if`, with the check's notes. **Try** starts the game on the encounter's card
as if it had just been met on the map, at day or night as it asks, so the way back to the map can be tried too.

### Map events

A mod's card can **come up at a spot of the travel map**: the party walks near the spot, and the card opens. Where an
[encounter](#encounters) is one of the things that may be met on a kind of land, a map event is at one place, and it is
certain unless you give it a chance. A mod lists its map events at the top of `mod.json`, beside `cards`:

```json
"mapEvents": [
  { "id": "hermit", "at": [152, 410], "within": 2, "card": 368, "when": "day", "repeat": "once", "if": "fame >= 50", "mark": true }
]
```

| field | | |
|---|---|---|
| `id` | required | the event's own name, which a saved game remembers it by: a letter, then letters, digits, `-` and `_` (at most 32) |
| `at` | required | the square of the travel map, `[column, row]`; the Workshop picks it on the map. Or `{ "quest": "delivery" }`: the spot that quest of the mod leads to; or `{ "place": "old-mill:mill" }`: a [new place](#new-places) of the mod, while it is there. On a [map](#naming-a-land-and-a-place): `"northland:isle"`, or `{ "world": "northland", "square": [30, 41] }` |
| `card` | required | the mod's new card it starts, by its number (366 and up) or its [name](#a-card-by-its-name) |
| `within` | 1 | how near the party must come, in squares, 0 (on the very square) to 10; four rows are as far as one column |
| `when` | `"any"` | `"day"`, `"night"` or `"any"` |
| `chance` | 100 | how likely it is, in 100, each time the party comes near; 100 is certain |
| `repeat` | `"once"` | `"once"` in a game, or `{ "days": 30 }`: again after so many days (1 to 365) |
| `if` | none | what must hold, as a page's [`if`](#conditions-if); no random numbers |
| `mark` | `false` | `true`: the travel map shows a small red pennant there. Or a [picture of your own](#a-picture-of-your-own-on-the-map): `"mod:old-mill/pictures/smoke.png"` |

A mod has at most 64.

**When it comes up.** The map asks at each step the party takes, after the places (stepping onto a village still enters the
village) and before the game's own dangers of that step. The first event in the list whose circle the party is in, at its
hour, with its `if` holding, opens its card; another that is due as well comes at a later step. An event whose hour or `if` does
not hold yet stays ready: the party may camp there until night. Once it came up, it does not come again before the party has left the
circle, however soon its days are over, so the way back to the map never starts it twice. A `chance` is thrown once each time
the party comes near; when it fails, the party must leave and come back for another throw. A certain event (100) throws no
dice. Without a map event in the played mods, or with the party outside every circle, the game draws exactly as the original.

**Which squares.** The mod check asks the game's own map, with your mod's moved [places](modding/RECORDS.md#places):
an event the party could never come near is refused (far out at sea, an island without a city). It warns when the square itself is not open
land (a river, a bridge, the ground of a city, the edge of a place, whose arrival comes first) and when it is on an island that the party
reaches only by ship.

**At a quest's spot.** With `"at": { "quest": "delivery" }` the event, and its mark, are there only while that quest is active, at the
spot it [leads to](#a-quest-to-a-spot-on-the-map). When the quest is forgotten and started again, the event may come up again. The check
refuses a quest that does not lead to a spot.

**Back to the map** works as for an encounter: the nearest place is "here" while the cards run, and `"next": 12` puts the party back
in the open country where it stood. The card should save as the map (`"savesAs": 12`); the mod check warns about any other.

**The mark** stands while the event can come up (its `if` holds, it is not met, or its days are over), whatever the hour. It is
drawn over the land and changes nothing of it; picture packs do not replace it yet.

**Where it is kept.** Which events were met and when, and whether the party has left the spot since, in the saved game's companion file
under the mod's id (`"mapEvents"`), by the event's `id`; nothing in the `.SAV`. Keep an event's `id` when you change the rest: under
a new one it is a new event, and comes up again.

**In the Workshop.** The card's settings, *Where the player finds it › + At a spot on the map*: the whole map to click on, with the
circle drawn, and the rest as a sentence. Its **▶** starts the game on the map a few steps beside the spot, at the event's hour. **Story › On the road, at
gates** lists the spots with the check's notes.

### Events on a date

A mod's card can **start by itself when its time comes**: on a day of the year, on a saint's day, around Easter, some days after a
quest was started, when a quest's deadline passes, or some days after a choice in another card. A mod lists its events at the top
of `mod.json`, beside `cards`:

```json
"events": [
  { "id": "midsummer", "on": { "day": 24, "month": 6 }, "card": 368, "where": "city" },
  { "id": "goodFriday", "on": { "easter": -2, "hour": 15 }, "card": 369, "if": "inCity" },
  { "id": "tooLate", "deadline": "pilgrimage", "card": 370 },
  { "id": "debt", "card": 371, "within": { "days": 30 } }
]
```

| field | | |
|---|---|---|
| `id` | required | the event's own name, which a saved game remembers it by: a letter, then letters, digits, `-` and `_` (at most 32) |
| `card` | required | the mod's new card it starts, by its number (366 and up) or its [name](#a-card-by-its-name) |
| `on` | one of these, or none | the day: `{ "day": 24, "month": 6 }` (`month` 1 to 12), `{ "feast": "saint:22" }` (the day the game remembers that saint, a mod's change to it included) or `{ "easter": -2 }` (the days after Easter Sunday, -70 to 70: -2 is Good Friday, 39 Ascension Day). Each may have an `"hour"` (0 to 23; 6 when left out) and a `"year"` (1400 to 1600: only in that one; without it, every year) |
| `after` | | `{ "quest": "delivery", "days": 5 }`: so many days (1 to 365) after that quest of the mod was started |
| `deadline` | | `"pilgrimage"`: when that quest's deadline passes while it is still active |
| *(none of the three)* | | the event waits for a card's `later` |
| `where` | `"anywhere"` | where the party must be: `"road"` (the travel map), `"city"`, `"village"` (a [new](#new-places) village, mining village or town of a mod counts as one) or `"anywhere"` |
| `within` | a week for a yearly day; else however late | how long it may still start when it could not on its day: `{ "days": 3 }` or `{ "hours": 12 }` |
| `if` | none | what must hold, as a page's [`if`](#conditions-if); no random numbers. While it does not hold, the event waits |

A mod has at most 64.

**Some days after a choice.** A card asks for an event that has no `on`, `after` or `deadline` of its own:
`{ "later": "debt", "in": { "days": 14 } }` (days 1 to 365, or hours). Asked again before it came, it is moved to the new day;
`{ "cancelLater": "debt" }` calls it off. The event may be asked for as often as you like.

**When it starts.** Never in the middle of something. The game asks before it shows a place's menu and each time that menu comes back,
in a mod's [new place](#new-places) before the card the place opens with, on the travel map after each step and each rest, and during a stay at an inn or a camp: a stay of two weeks **ends on the day the
event is due**, and the card starts. (The day that was cut short is not paid for, and gives none of its healing or practice.) In a
shop, a battle, a dungeon or another card, the event waits until the party is back at a menu or on the map. When several are due, the
one whose time came first starts first, then the others, one at a time.

**Missed.** A yearly day the party spent at sea or underground still comes for a week, then not before next year; `within` changes
that. A day that was already past when the mod was first played in this game does not come before next year. An event with a `year`,
`after`, `deadline` or `later` waits as long as it takes, unless it has a `within`.

**Back to where the party was.** `"next": "previous"` leads back to the menu the card came before, or to the map; a place with
another menu for the night shows that one if night has fallen. When the event has several cards, `"previous"` in the second one
leads to the first, as always: keep the way back on the card that started. Give the card `"savesAs": 12`, the map, unless the event is only for
one kind of place.

**After a quest** the event comes even if the quest has ended by then: add `"if": "quest.delivery.active"` for one that should not. A
quest's deadline brings its event only if the quest is still active when the time is up; the quest is *expired* when the card shows.

**The calendar.** The game's year always has 365 days, and February 28. Its weekdays are therefore not those of history. Easter is
right by its date, in the calendar of the time (18 April in 1400).

**Where it is kept.** In the saved game's companion file under the mod's id (`"events"`: when each was first known, last shown, and
asked for), and which menu a card came before (`"interrupted"`); nothing in the `.SAV`. Without the mod nothing happens on those
days. No event draws a random number; a game without such a mod asks nothing.

**In the Workshop.** The card's settings, *Where the player finds it › + On a date*: a calendar to click the day on, the saints and the feasts
round Easter by name. The effect *Later › Another card comes some days later…* makes an event and asks for it; a quest's form has *When
it passes* beside the deadline. **▶** starts the game on the day, with the card due. The story map draws a clock on the arrow of a card
that comes later.

### City states

A mod can **change a city or a village for a time**: a siege, a fair, a town making ready for war, or a state of your own, such as a
plague. While it lasts, the game's own cards there may show it, the shops may charge more or be shut, the menus may lose lines and
have another picture and other words, and a card of yours may meet the party on arriving. When it ends, or when the mod is taken
out, the place is as it was. A mod describes its states at the top of `mod.json`, beside `cards`, and a card begins them:

```json
"cityStates": {
  "besieged": {
    "title": "Under siege",
    "conditions": ["siege"],
    "arrival": 367,
    "prices": { "buy": 200 },
    "closedShops": ["foreign-trader", "stable"],
    "menus": [
      { "at": "marketplace", "when": "day", "hide": ["foreignTraders"], "text": "The stalls of $PlaceName are nearly empty." },
      { "at": "citySquare", "picture": "mod:my-mod/pictures/square.png" }
    ]
  }
}
```

| field | | |
|---|---|---|
| the name | required | what the cards call it: a letter, then letters and digits (at most 32), not also a name in [`state`](#mod-state). At most 32 states |
| `title` | the name | its name for people, in the Workshop; the player never sees it |
| `conditions` | none | what the game's own cards should take the place to be (below) |
| `arrival` | the game's | one of the mod's new cards (its number, 366 and up, or its [name](#a-card-by-its-name)), shown when the party comes to the place from the travel map |
| `prices` | the game's | in % of the game's: `buy`, what the party pays (50 to 300), and `sell`, what it is paid (50 to 150) |
| `closedShops` | none | shops shut while it lasts: `blacksmith`, `swordsmith`, `armourer`, `bowyer`, `artificer`, `clothmaker`, `merchant`, `arms-outfitter`, `foreign-trader`, `pawnshop`, `stable`, `herbalist`, `physician`, `alchemist` |
| `menus` | none | changes to the game's menus there (below) |
| `lord` | the game's | with the condition `otherLord`: what the texts call the lord who holds the city now, at most 31 letters. Most of them say "the" before it, so write a title: `"Duke of Brabant"` |
| `dates`, `in` | none | the days the state is on by itself, and the places (below, **By the calendar**) |

**Beginning and ending.** An effect of a card begins a state; the same place may be named again to set a new end:

```json
{ "cityState": "besieged", "at": ["city:12", "city:40"], "for": { "days": 30 } }
{ "endCityState": "besieged", "at": "everywhere" }
```

`at` is `"here"` (when left out; on the road, the nearest city), a city `"city:N"`, any place `"place:N"` (a village), a mod's
[new place](#new-places) by its id (`"old-mill:mill"`), or a list of them; for `endCityState` also `"everywhere"`. `for` is a number of `days` (1 to 365) or `hours`; without it the state
lasts until a card ends it. A condition asks for it by its name: `"if": "state.besieged"` (here), `"state.besieged(city:12)"`,
or `{ "state": "besieged", "at": "city:12" }`.

**By the calendar.** A state can also be on by itself, from one day to another, wherever the party is then. No card begins it:

```json
"cityStates": {
  "summerFair": {
    "conditions": ["fair"],
    "dates": [ { "from": { "day": 1, "month": 5 }, "until": { "day": 24, "month": 9 } } ],
    "in": ["city:12", "city:40"]
  }
}
```

`dates` is a list of spans of days (1 to 16), and `in` the places, as `at` names them (not `"here"`). A day is written as for [events](#events-on-a-date): `{ "day": 1, "month": 5 }`,
`{ "feast": "saint:22" }` or `{ "easter": -2 }`. The state is on from the first hour of the day `from`; **the day `until` is the day it is over, no longer part of it**. In place of `until`, `"days": 3`
says how long it lasts. It comes back every year, also over New Year (from 24 December until 7 January); a `year` in `from` (and in `until`) makes it come once.
With a `year` in both it may last as many years as they say, from 1400 to 1600 at most:

```json
{ "from": { "day": 1, "month": 12, "year": 1410 }, "until": { "day": 1, "month": 3, "year": 1411 } }
{ "from": { "day": 1, "month": 9, "year": 1401 }, "until": { "day": 26, "month": 6, "year": 1404 } }
{ "from": { "easter": -2 }, "days": 4 }
```

A span without a `year` in `until` ends on the first such day after it began, so within a year, and `days` is 365 at most. Conditions (`state.summerFair`) and cards
know such a state as any other: `cityState` begins it on other days too, and `endCityState` ends it for this span of days at the places named, however many years are left of it; it comes back with the next span that begins, also when two of them overlap.

Easter moves between March and April. A span from 1 April until Easter would last nearly a year whenever Easter falls in March, as in 1402: the mod check names such years. Count both
days from Easter, or use `days`.

**Conditions.** They say what the game's own cards show, and only those that already react:

| `conditions` | what the player sees |
|---|---|
| `siege` | the city is besieged: hardly a boat leaves the docks, the notices and the gossip speak of it, goods and lodging are dear, and the streets are closely watched |
| `precautions` | the city prepares for war: the docks are patrolled, the notices and the gossip speak of it, goods are dearer, and the watch looks out. With `siege` too, the siege is what shows |
| `alert` | the guards are on the alert, as after trouble in the city |
| `ban` | the guards want the party, as if it were banished |
| `fair` | the city square and the marketplace show their fair by day, with the player's chance to lose money at it, once a day |
| `otherLord` | the city is held by its other lord, as after a rising in the game: the texts name him by his title, or by the state's `lord`. With `siege` or `precautions` too, the notices on the city square leave out the war, as the game does in a besieged city that has risen |

These are the game's own reactions, prices included; `prices` comes on top of them. The game's own story comes first: an uprising stays the game's, and a village its story has changed keeps that change and takes no
state. The game's texts for war that nothing in it shows stay unseen; write your own with `text`. A village has no fair.

**The other lord.** The game knows a second lord for most cities, whom it shows when a rising has thrown out the first: a bishop's town becomes a free one.
`otherLord` shows him for as long as your state lasts, and changes nothing for good:

```json
"taken": { "conditions": ["otherLord"], "lord": "Duke of Brabant" }
```

Ten cities have no title for a second lord in the game's files: there the mod check asks for a `lord`. In others the title is the same before and after, and the check says so.

The game shows more than the title: the gossip tells of the city what it tells of one that has risen, and the words before the walls speak of the other kind of rule, a free city's instead of a
bishop's, say. In a real uprising the game's own words stay, also where your state has a `lord`. On
[a map of your own](#a-map-of-your-own) a town ruled by its council or a bailiff shows the other kind of rule then; one whose lord you name needs the
other lord's name as well, the `ruler` of its `names`. A town that says neither and is only `like` one of the game's has that one's titles, which may lack a second or have
the same twice: give it a `rule` of `council` or `bailiff`, or your state a `lord`. All the other conditions work in any place there.

**Prices.** `prices` counts for the goods of the shops there, not for a room at the inn. Whatever the numbers, a shop never pays more for
a thing than it asks for the same thing at the same quality.

**Menus.** Each entry changes one menu: `at` is one of the [ways in](#attachments), `when` is `"day"`, `"night"` or `"any"` (when left
out). It needs at least one of:

* `hide`: lines left out, by the names in the table. Lines are the game's own; a mod's [line](#attachments) stays, with its own `if`.
* `text`: words in place of the game's before the lines; `$PlaceName` is the city's name. Printable ASCII.
* `picture`: a picture of the game (as a [card's](#a-card)) or of the mod, with `pictureFallback`, `smallPicture` and `lightText` as
  [for a card](#pictures-picture-of-the-mods-own). One picture has the same three wherever the mod shows it.

Every menu keeps at least one line that leads away at no cost, and from any place the streets lead on to the gate or the wall. A state
that names a line that stays is refused. (A line marked $ is a shop: `closedShops` shows it in grey instead of leaving it out.)

| menu | lines that can be left out | lines that always stay, and why |
|---|---|---|
| `cityGate`, by day | `toll`, `talk`, `sneak`, `potion`, `saint`, `fight` | turn back: it is the way out of this menu |
| `cityGate`, at night | `hail`, `talk`, `bribe`, `potion`, `saint` | turn back: it is the way out of this menu |
| `citySquare`, by day | `notices`, `townHall`, `university`, `church`, `market`, `sideStreet` | the prison: a member of the party may be held there; the main street: it is the way out of this menu |
| `citySquare`, at night | `notices`, `townHall`, `university`, `sideStreet` | the prison: a member of the party may be held there; the main street: it is the way out of this menu |
| `mainStreet` | `square`, `fortress`, `market`, `church`, `crafts`, `inn`, `docks`, `grove` | a side street: it joins the main street and the side streets, and so the rest of the city to the gate; a city gate: it is the way out of the city |
| `inn` | `news`, `meal`, `stay`, `stables` ($), `store`, `party`, `sideStreet` | take back things left here: it gives back what the party left here; the main street: it is the way out of this menu |
| `church`, by day | `mass`, `confession`, `priest`, `alms`, `sanctuary`, `sideStreet` | the main street: it is the way out of this menu |
| `church`, at night | `mass`, `altarBoy`, `sanctuary` | leave the church: it is the way out of this menu |
| `villageSquare` | `headman`, `church`, `smithy` ($), `shelter`, `saint` | go on: it is the way out of this menu |
| `marketplace`, by day | `merchants` ($), `foreignTraders` ($), `herbalist` ($), `fugger`, `medici`, `hanse`, `pawnshop` ($), `sideStreet` | the main street: it is the way out of this menu |
| `marketplace`, at night | `sneak`, `bribe`, `potion`, `saint`, `fight`, `sideStreet` | the main street: it is the way out of this menu |
| `sideStreet` | `square`, `fortress`, `market`, `church`, `crafts`, `docks`, `grove`, `otherPlaces` | the main street: it joins the main street and the side streets, and so the rest of the city to the gate; the city wall: it is the way out of the city |
| `churchDistrict` | `cathedral`, `church`, `monastery`, `university`, `square`, `fortress`, `sideStreet` | the main street: it is the way out of this menu |
| `businessDistrict` | `armsMakers`, `crafts`, `inn`, `physician` ($), `grove`, `slums`, `sideStreet`, `wall`, `gate` | the main street: it is the way out of this menu |
| `militaryQuarter` | `armsOutfitter` ($), `blacksmith` ($), `swordsmith` ($), `armourer` ($), `bowyer` ($), `crafts`, `sideStreet` | the main street: it is the way out of this menu |
| `craftsQuarter` | `physician` ($), `alchemist` ($), `artificer` ($), `clothmaker` ($), `armsMakers`, `sideStreet` | the main street: it is the way out of this menu |
| `docks`, by day | `ships`, `sideStreet` | the main street: it is the way out of this menu |
| `docks`, at night | `ships`, `swim`, `sideStreet` | the main street: it is the way out of this menu |
| `slums` | `rest`, `rumours`, `shanty` | a side street: it is the way out of this menu |
| `grove` | `hour`, `bell`, `night`, `sideStreet` | the main street: it is the way out of this menu |
| `fortress`, by day | `audience`, `service`, `saint`, `sideStreet` | the main street: it is the way out of this menu |
| `fortress`, at night | `sideStreet` | the main street: it is the way out of this menu |
| `townHall` | `audience`, `service`, `saint`, `training`, `sideStreet` | ask about prisoners, visit them: a member of the party may be held there; the city square: it is the way out of this menu |
| `university` | `saints`, `formulas`, `stone`, `materials`, `teacher`, `sideStreet` | the main street: it is the way out of this menu |
| `cityMonastery`, by day | `prayers`, `tutors`, `library`, `healing`, `sanctuary` | leave: it is the way out of this menu |
| `cityMonastery`, at night | `prayers`, `help`, `sanctuary` | go elsewhere: it is the way out of this menu |
| `castle` | `gate`, `farmers`, `saint`, `wait` | leave: it is the way out of this menu |
| `countryMonastery` | `gate`, `fields`, `saint` | leave: it is the way out of this menu |

A line the game does not offer there anyway (a city without docks) stays absent. While the marketplace's merchants are left out or
shut, an errand they pay for waits until they are back.

**On arriving.** The `arrival` card takes the place of the game's own before the city or the village, for an arrival on foot (by boat the
party lands at the docks, as always). It must lead on: give it a choice to the gate (2 by day, 3 at night) or a village's
square (133). For a city that is a page asking the hour, `{ "id": "gate", "if": "night", "next": 3, "otherwise": 2 }`, which the
Workshop makes for you (*Leads to*, **into the city**). Give it `"savesAs": 4`, the city's outskirts, or 133.

**Two states at once** in one place add up: conditions, lines left out, shops shut. For a picture, words, an arrival card or prices, the
state of the mod played last wins; within a mod, the one described last.

**Where it is kept.** In the companion file under the mod's id, with when it ends; nothing in the `.SAV`. Of a state by the calendar only an end before its day is kept. A game without such a mod asks
nothing, and no state draws a random number.

**Translating.** A lord's name has the key `mod:<mod>/city-<state>-lord`. A menu's words have the key `mod:<mod>/city-<state>-<way in>-<n>`, *n* the entry's place in `menus` from 1;
in the translation file that is `mod-<mod>-city-<state>-<way in>-<n>`, in small letters: `mod-walls-city-undersiege-marketplace-1`.

**In the Workshop.** *Story › City states*: ready states to start from, boxes to tick, and the menu as the game draws it. Click a line to
leave it out, drop a picture on it. *Try this menu* and *Try arriving there* start the game with the state on.

### New places

A mod can put **places of its own on the travel map**: a village, a castle, a cave, a hermitage, a ruin, or a town made of the
mod's own cards. The party sees the place, walks onto it, and the mod's card opens. The game's 414 places stay as they are. A mod lists
its places at the top of `mod.json`, by a key of its own:

```json
"places": {
  "mill": { "name": "Old Mill", "kind": "village", "at": [152, 410], "card": 366 },
  "burnt-mill": { "name": "Burnt Mill", "kind": "ruins", "at": [152, 410], "if": { "state": "burnt" } }
}
```

| field | | |
|---|---|---|
| (the key) | required | a small letter, then small letters, digits and `-`. With the mod's id it is the place's **id**, `old-mill:mill`, which the story and saved games know it by: keep it |
| `name` | required | what the player reads, at most 20 letters the game's fonts can show |
| `kind` | required | what it is: `village`, `town`, `castle`, `monastery`, `miningVillage`, `ruins` (a ruined village), `ruinedCastle`, `hermitage`, `shrine`, `cave`, `tomb`, `spring`, `lake`, `altar` |
| `at` | required | its square on the travel map, `[column, row]`; the Workshop picks it on the map |
| `icon` | the kind's | another of the map's pictures of places, by its number (1 to 6, 8, 9, 13, 16 to 26: [the places' `icon`](modding/RECORDS.md#places)). The picture is the player's own game's; a mod holds only the number. Or a [picture of your own](#a-picture-of-your-own-on-the-map): `"mod:old-mill/pictures/mill.png"` |
| `card` | a plain page | the mod's card (its number, 366 and up, or its [name](#a-card-by-its-name)) shown on arrival. Without one, a page says the place's name and leads back to the map |
| `notice` | 0 | from how many squares away its name shows on the travel map, below its icon: 1 to 20 (3 suits most places). Without it, or with 0, the name never shows there, as with the game's own places. Of several named places so near, only the nearest is named |
| `if` | none | what must hold for the place to be there, as a page's [`if`](#conditions-if); no random numbers |

A mod has at most 64.

**A town, not a city.** A `town` is houses on the map and your cards behind them: its streets, inn and shops are what you write. A whole new
city, with the game's own shops and menus, cannot be added to the game's own lands: their 92 cities stay. ([A map of your own](#a-map-of-your-own) has such cities.) A `town` looks like walls and towers on the map (icon 22), the
clearest of the game's icons for it. A `village` keeps the look of the game's own villages: only its roofs show above the land in front of it.

**A place that comes and goes.** With an `if` the place is on the map only while the condition holds: discovered after a talk, gone
when burnt. The game asks when the party comes onto the map and at each hour there. A place that is not there is not drawn and not entered. For
a place that changes, make two on the same square, each with its `if`, as the mill above (which then needs
`"if": { "not": { "state": "burnt" } }`). An `if` that reads the place the party is in takes the nearest city, as on the road.

**Where it may stand.** On open land the party can walk to: not on water, a road's bridge, a city or another place, nor so near one of
the game's places that arriving there would come first. The mod check refuses any other square. Two places of the mod too near each
other are refused too, unless they share a square and each has an `if`. When two mods want the same ground, the later one is not
played, and the message names both.

**What the game does with it.** Nothing by itself: its own quests, errands, dangers and rumours never choose a mod's place, and with one on
the map they go exactly as without it. A dark road is no safer beside it. Your story uses it:

* a [condition](#conditions-if) written as text: `at(old-mill:mill)`;
* a [value per place](#mod-state): `state.visits(old-mill:mill)`, and a place's own reputation, with `reputation` in a `do` there;
* a [quest's destination](#quest-details): `{ "place": "old-mill:mill" }`, or drawn: `{ "random": ["ownPlace"] }` is any new place of
  the mod, and `["village"]` counts the mod's villages with the game's. A place that is not there is not drawn. The quest's `$`-words then name it;
* a [map event](#map-events) near it: `"at": { "place": "old-mill:mill" }`. Arriving on the place itself comes first;
* an [event on a date](#events-on-a-date) that waits for the party to be there: `"if": "at(old-mill:mill)"`;
* a [city state](#city-states) that begins there: `{ "cityState": "fair", "at": "old-mill:mill" }`. Its arrival card, prices, shut shops and
  conditions count there as in a village. Its `menus` show only when a card of yours leads to that menu of the game: the place has none of its own.

On its cards `$PlaceName` is its name. A card that leads to `12` puts the party back on the map, one row below the place; give the arrival card `"savesAs":
12`. On the party information (F6), a mod's town has a dot like the game's towns, and its other places have none, like the game's villages.

**In saved games.** A game already under way gets the places when the mod is ticked. The `.SAV` always holds the game's 414 places and
nothing of the mod's: a party standing in a new place is saved as standing on the map at its square, so the game loads without the mod, and
in the 1992 game, with the party safely in the open country there. The companion file keeps the rest (`"newPlaces"`), by the places' ids:
that the party was there, the place's reputation, marks and values. With the mod back, all of it is back. A mod's new version may move
or rename a place; one it took out is gone from the map, a quest that led there says so once, and its values are kept in case it comes back.

**In the Workshop**: *New in this mod › Places*. Click the map to put the place there, choose its picture among the game's or give it one of your
own, and press **Start a few steps beside it**.

For a programmer: [which code sees them](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/PLACES.md).

### A map of your own

A mod can bring **a whole second map**: another land, with its own coast, roads, cities, villages and castles. The party sails there from a
harbour of the game's own lands and back again, or begins a new game there. The game's own lands stay as they are, and a game that never
leaves them does not change.

A mod names its maps at the top of `mod.json`, each by its id, and has `world` among its `kinds`. The map itself is in a folder of that name:

```text
my-mod/
  mod.json
  world/
    northland/
      world.json      the cities and the places
      terrain.txt     the land
```

```json
"kinds": ["world"],
"maps": {
  "northland": { "newGame": "harbour" }
}
```

| field | |
|---|---|
| (the key) | the map's id: small letters, digits and `-`, the name of its folder; not `home`, `city` or `place`, which name the game's own lands and places. With the mod's id it is the map's name for good, `my-mod:northland`: keep it |
| `newGame` | a city's id: a new game may begin in that city. `true`: in any city of the map, by chance. Without it, no new game begins on the map |
| `gameQuests` | which of the game's own quests the map has: `sabbat`, `robberKnights`, `dragons`, `wildHunt`, `errands`, `mines`, each `true` or `false` ([below](#the-games-quests-on-your-map)). What is left out is on |

**What the player sees.** After *Quickstart* and after *Create characters* the game asks "Where does the adventure begin?". The game's own lands
are the first line, then comes each map with `newGame`. Without such a map nothing is asked. With the **Original** rules nothing is asked
either: they are the game of 1992, which has one map. For the same reason the rules of a game on a mod's map cannot be changed: it keeps those it
began with, whatever is chosen for new games later. A player who chooses the Original rules while the question is on the screen, and then a map, is told so, and
the game begins in its own lands.

**world.json** (comments and trailing commas are allowed):

```json
{
  "id": "northland", "number": 1, "name": "The Northland", "map": "terrain.txt",
  "crossings": [ { "city": "harbour", "homeCity": 0 } ],
  "cities": [
    { "id": "harbour", "name": "Seaham", "x": 20, "y": 12, "exit": [20, 15], "docks": ["isle"],
      "size": 6, "rule": "council", "fair": 5, "buildings": ["townHall", "cathedral", "university", "pawnshop", "slum"],
      "shops": { "blacksmith": 25, "bowyer": 31, "merchant": 39 },
      "description": "Ships from every coast lie here.", "names": { "market": "Fish Market", "inn": "Blue Whale" } },
    { "id": "isle", "name": "Isleham", "x": 35, "y": 30, "exit": [35, 33], "docks": ["harbour"] }
  ],
  "places": [
    { "name": "Thornby", "kind": "village", "x": 14, "y": 26 }
  ]
}
```

| field of the map | | |
|---|---|---|
| `id` | required | the same as the folder's name |
| `number` | required | a whole number from 1; each map of the mod has its own |
| `name` | required | what the player reads, in the list where a new game begins |
| `about` | | a note for yourself |
| `map` | required | the file with the land. At its edge the land is drawn as if the last squares went on; nobody walks there |
| `smallMap` | drawn | a picture of your own for the small map of the party information, F6 ([below](#the-small-map)) |
| `tiles` | the game's | a folder with pictures of your own for the land and the icons of places ([below](#tiles-of-your-own)) |
| `cities` | required | 2 to 92 cities; with fewer the map is not finished, and the mod is not played |
| `places` | | at most 322 other places |
| `crossings` | | the ships to the game's own lands and back, a list: `[{ "city": "harbour", "homeCity": 12 }]`, a city of your map and the number of one of the game's cities, which must have docks ([below](#ships-between-the-lands)) |
| `borders` | | the squares from which the party walks over into another land, a list of at most 16 ([below](#borders-between-the-lands)) |

| field of a city | | |
|---|---|---|
| `id` | required | small letters, digits and `-`. Cities and places share one list: no id twice |
| `name` | required | at most 20 letters |
| `fullName` | the name | its long name, at most 31 letters |
| `x`, `y` | required | its square |
| `exit` | required | `[column, row]`, the square outside its gate. The party comes out **one row below** it: that square must be land |
| `size` | 4 | how large it is, the game's own number: 3 a small town, 4 a town, 5 a large town, 6 a city, 7 a large city, 8 one of the greatest. Tolls, prices and pay go by it |
| `rule` | `"council"` | who rules it, as the texts tell it. `"council"`: a free town, its lord has a mayor's or councillor's title. `"bailiff"`: a lord's town, under his bailiff. `"named"`: the texts call the lord by the `leader` of its `names` |
| `fair` | 0 | the month of its yearly fair, 1 to 12. 0: it has none |
| `buildings` | `["townHall"]` | all it has of these: `townHall`, `fortress`, `cathedral`, `monastery`, `university`, `pawnshop`, `barracks`, `slum`, `mint` ([below](#what-a-town-has)) |
| `shops` | none of the first four | how good each shop is, a number from 1 to 99: `blacksmith`, `swordsmith`, `armourer`, `bowyer`, and `merchant`, `artificer`, `clothmaker` ([below](#what-a-town-has)) |
| `like` | none | the number of one of the game's cities, 0 to 91. Of `size`, `rule`, `fair`, `buildings` and `shops`, your city then has what you leave out from that one, in the player's own copy of the game, and none of its names ([below](#what-a-town-has)) |
| `docks` | none | the cities its ships sail to, by their ids. With the `crossings` from here, at most four. Without either, it has no docks |
| `description` | none | a line of at most 79 letters, read at its gate |
| `names` | plain words | the names of its buildings and lords, at most 31 letters each: `leader`, `ruler`, `square`, `townHall`, `fortress`, `cathedral`, `church`, `market`, `mint`, `slum`, `barracks`, `pawnshop`, `monastery`, `inn`, `university`. For one left out the game says a plain word, such as "market" |
| `changesHands` | `false` | `true`: the city has another lord in waiting, as the game's own that may rise. There a city state may have the condition [`otherLord`](#city-states) |

| field of a place | | |
|---|---|---|
| `name` | required | at most 20 letters |
| `kind` | required | `castle`, `robber-castle`, `monastery`, `devils-stone`, `cave`, `mine`, `village`, `tomb`, `dragon-lair`, `spring`, `lake`, `shrine`, `hermit-cave`, `pagan-altar`, `sabbat-site`, `templar-fortress` or `last-castle` (the last three for the game's [main story](#the-games-quests-on-your-map)). The place then does what the game's places of that kind do |
| `x`, `y` | required | its square |
| `id` | | a name for your stories |
| `size` | as the game's | the game's own number, 1 to 8 |

#### What a town has

A town says itself what it has; the Workshop has a tick for each. Every town has a market, a square, a church and an inn, so you need not name them, and a
harbour when a ship sails from it (`docks`, or a crossing). What the others give the player:

| building | |
|---|---|
| `townHall` | the lord receives the party here, and gives it errands |
| `fortress` | the same in a town without a town hall. A town needs one of the two |
| `cathedral` | Mass, a priest, and a place to give a relic |
| `monastery` | the monks pray, heal, find teachers, and have a library of saints |
| `university` | teachers, saints, formulas and rare materials |
| `pawnshop` | a shop at the market that deals in nearly everything |
| `barracks` | one more kind of work for a party that stays to earn money. No menu leads inside |
| `slum` | the poor quarter: rumours, and a cheap room |
| `mint` | nothing in the game itself. Your cards can ask for it, as for any building: `hasBuilding(Mint)` |

A `blacksmith`, a `swordsmith`, an `armourer` and a `bowyer` are there when `shops` names them. The `merchant`, the `artificer` and the `clothmaker` are in every town, because the
game's menus offer them without asking: one you do not name is as good as 25. So are foreign traders, the pharmacists, the banks of the Fugger and the Medici and
the Hansa's hall, and, though not always in a smaller town, a physician and an alchemist; these have no word here. The number is how good the shop is: a better one has better goods and asks more.
17 is poor, 25 ordinary, 31 good, 39 very good, 49 superb; the game's own are between 13 and 53. No menu of the game leads to a gunsmith or a jeweller, so a map has no word for them.

With `like`, a town begins as one of the game's and each field you write takes the place of that town's. `buildings` and `shops` are whole lists then too: what yours
do not name is not there. A file with `like` and none of these fields works as it always has.

**The land** is a text file: one letter for each square, one line for each row, all lines of the same length. It has at least 24 columns and
60 rows, and at most 2000 rows. It can be 1470 columns wide at most, and less where the land changes often (the last point below). Squares are counted from 0: `[0, 0]` is the first letter of the first line.

| letter | land | letter | land | letter | land |
|---|---|---|---|---|---|
| `_` | plain | `.` `;` | fields | `r` `R` `c` `C` | rock |
| `~` | sea, lake | `,` `:` | fields and woods | `a` `A` | high mountains |
| `=` | great river | `s` `S` | light woods | `+` | road |
| `-` | small river | `t` `T` | woods | `f` | ford |
| `m` `%` | tidal marsh, marsh | `w` `W` | other woods | `H` | bridge |
| `g` `l` | heath, light heath | | | `*` | a city's ground |

* **A city is entered from its ground.** Draw `*` on its square and around it, in the shape you like; without a `*` beside it, nobody gets in.
* **The sea and great rivers cannot be crossed on foot**, but at a ford or a bridge.
* **Keep cities and villages five squares or more from other places.** A step into a city or a village looks four squares around and enters the first
  place it finds, in the order of your file, the cities before the places.
* **The files are the mod's own**, each at most 4 MB, more than the largest map needs. A link to a file or a folder elsewhere is refused: the game
  never follows one.
* **A row may change from one land to another at most about 210 times.** The game has no room for more. A stretch of the same land counts once for
  every 7 squares, so even a row of open sea ends at 1470. Only a very wide map comes near it.

**In the Workshop.** The sidebar's **New in this mod › Maps** makes a new map, which begins empty (sea or grassland, to be painted) or ready made with a coast,
two towns and a road, or brings one you have into the mod, and shows it whole and close up with what the check finds at each place. Towns, places, gates, ships and borders are put down, dragged and taken out on it, with their names and the rest in a panel; the page writes
only what you change into `world.json` and the land's file. It starts the game on the map too ([the guide's chapter](workshop/14-maps.md)). The land itself
is painted there with brushes, or drawn in a text editor: the brushes change nothing in its file but the letters they paint.

#### Ships between the lands

Each entry of `crossings` is a passage both ways, at the docks by day. The docks of the game's city name your port with its land, "Harbour
(Northland)"; on your map the way back reads "Groningen (Germany)". Fare, days, waiting and dangers are those of any passage of the game: a few
pfennigs a head, every third day a ship, two to four days at sea.

* **Who can sail:** any party with the Fixed or the Restored rules, also one whose game began without the mod. With the Original rules, the game
  of 1992, no ship sails there.
* **Which cities of the game:** 79 of the 92 have docks. These have none, and the check refuses them: 14, 17, 20, 24, 27, 28, 33, 45, 47,
  55, 61, 63 and 75.
* **Room at the docks:** the card has room for five ships. Twelve harbours (9, 10, 12, 23, 31, 32, 37, 38, 60, 67, 70 and 85) sail to four ports
  already, so only one crossing finds room there; the others have two or more free. Two mods may want the same place: the one played first has it, and
  the other is named in the log and in the list of mods.
* **Give the party a second way out.** A party that is hunted in its only harbour cannot easily leave. A crossing from another city, or a city whose
  `docks` lead to that harbour, helps; the check says so.
* **If the map cannot be made** (a file that is gone, say), the docks leave its line out: the player sees no ship to it, and only the log says why. When
  it fails later, as the party asks for the passage, the card says that no ship sails. The party stays and pays nothing, and the log says why.
* **A map needs a way in:** a crossing, a [border](#borders-between-the-lands) with a land the party can come to, a `newGame`, or a card that [sails](#a-voyage-a-card-orders) there. With `newGame` alone it is a world of its own, and no ship leads home.

#### Borders between the lands

A border is a pair of squares, one on each of two lands. The party that walks onto one is asked whether it crosses, and comes out on foot beside the other. It works both ways.

```json
"borders": [
  { "at": [40, 31], "to": [152, 410] },
  { "at": [12, 60], "to": { "world": "southland", "square": [71, 12] },
    "mark": "mod:my-mod/pictures/stone.png",
    "card": { "text": "The road climbs to a pass. Beyond it lies $land.", "cross": "...go over the pass.", "stay": "...turn back." },
    "cardBack": { "text": "Snow lies on the pass to $land." } }
]
```

| field | | |
|---|---|---|
| `at` | required | the square on this map, column and row |
| `to` | required | the square on the other side. `[152, 410]` is one of the game's own lands; `{ "world": "southland", "square": [71, 12] }` is one of another map of the mod, and `"world": "other-mod:land"` of a mod in [`requires`](#modjson) |
| `mark` | the red pennant | what the player sees on both squares: `false` for nothing, or a picture of the mod's own, as for a [map event](#map-events) |
| `card` | the game's words | what the player is asked on this map's side: `text`, `cross`, `stay`, `picture` and `lightText`, each only if you want it |
| `cardBack` | the game's words | the same on the other side |

Write a border once. One with the game's own lands stands in your map's file, one between two of your maps in either of the two.

* **The question.** Without words of yours the card says "You have come to a border. Beyond it lies (the land).", with the lines "...cross the border." and "...stay on this side.",
  over mountains far off by day and a dark wood by night. `$land` in your words is the name of the land beyond.
* **Who stays** stands where the party came from, and may then walk over the square freely. The card comes again once the party has left the square and steps on it anew.
* **Where the party comes out:** on the nearest free land beside the other square, at most three steps from it, on a road if there is one. It is never another border, water or the ground of a
  town or place, so the party is not sent straight back.
* **What goes with the party** is what goes with it by ship: quests, companions, standing and the days. Crossing takes no time but the step itself.
* **A place or a [map event](#map-events) on the same square comes first.** After its card the border asks at the next step onto the square. Two mods may want the same square: the one played first has it while its border is open, and the other is named in the log and in the list of mods.
* **For your story** a [passage](#passages-that-open) closes the border too: until its `if` holds, the square is plain land without a mark.
* **With the Original rules** there are no borders, as there are no ships. When the other map cannot be made, the border is plain land and the log says why.

The check refuses a border in water, at the rim of the map, on the ground of a town or place, one neither of whose squares can be walked to from a town, one with no free land beside it, and two borders on one square. It warns
when no town can be reached on foot on one of the two sides.

#### Naming a land and a place

Your cards, events and quests can speak of a map and of a place on it, wherever the party is.

| words | |
|---|---|
| `world(northland)`, `world(home)` | in an `if`: the party is on that map of the mod, or in the game's own lands |
| `northland:isle` | the city or place with the `id` `isle` on the map `northland` of the same mod. A place without an `id` cannot be named |
| `other-mod:northland:isle`, `world(other-mod:northland)` | the same on a map of another mod, which must be in [`requires`](#modjson) |
| `city:12`, `place:128` | as always, a place of the game's own lands, also while the party is on a map |

A place of a map can stand in `at(...)`, `reputation(...)`, `standingBand(...)` and `state.blessed(...)`; as the `at` of `set`, `clear`, `cityState`, `endCityState`, a
[map event](#map-events) and an [arrival](#arrivals); as the `in` of a [city state](#city-states); and as the `destination` of a [quest](#quest-details).

About a place of **another land** than the one the party is in:

* `at(...)` is no. The standing is the one the party left there, and 0 where it has never been.
* A value of the mod's own (`state`, `set`, `clear`) and a city state are read and changed as if the party were there. For a map it has not seen yet they are kept, and are there when it first
  steps ashore.
* `reputation` in a `do` changes nothing there: the game rolls it for the place the party is in. The mod check says so of a place of a map, and of a place of the game's own
  lands in a card that can come up on a map.

**What of your mod counts on a map.** A shrine by the Rhine should not turn up in another land. So:

| of your mod | on a map |
|---|---|
| [attachments](#attachments), [encounters](#encounters), [events on a date](#events-on-a-date) | only those whose `if` asks for the land with `world(...)`. Every other one counts in the game's own lands only |
| [map events](#map-events) | those whose `at` is on the map: `"at": "northland:isle"`, or `"at": { "world": "northland", "square": [30, 41] }`. One at a quest's spot is where the quest leads |
| [city states](#city-states) | where a card or a date begins them; `"here"` too |
| cards, items, enemies, saints, potions, companions, quests | everywhere |
| [new places](#new-places), and [changes](modding/RECORDS.md) to the game's cities and places | never: a map has its own |

`"if": "world(northland) or world(home)"` counts in both. The mod check names the entries that count at home only when a mod has a map.

#### Arrivals

A card of yours can meet the party as it comes to a place of a map, from the road or by ship:

```json
"arrivals": [ { "at": "northland:isle", "card": 366, "if": "not state.crowned" } ]
```

The first entry whose `if` holds shows its card instead of the place's own, however the party comes: on foot, by a passage it paid or a voyage your card ordered, or by
sailing on from another town's wharf. In that card `"next": "arrival"` leads on to what the place itself would have shown: its gate, or the wharf when the party came by ship. The game's river
pirates, who find a riverboat at night one time in five, come before your card, while the ship is still on its way; once your card has been shown nobody comes to the wharf
any more. A village that is burnt and a place the game's own story holds keep their own card; a city state's `arrival` comes after yours. For a place at home use a [city state](#city-states) with an `arrival`. A mod has at most 64 arrivals.

#### Passages that open

Without more words the ships of your `crossings` sail, and your [borders](#borders-between-the-lands) are open, from the first day. With a passage they wait for your story:

```json
"passages": [ { "to": "northland", "if": "quest.letter.active" } ]
```

Until the `if` holds, the docks have no line for that map, and the player sees no ship he cannot take; a border to it is plain land without a mark. With several entries for one map, one that holds is enough. **A map the party has been to stays open**, whatever the `if` says later,
and the way home is never closed. Another mod may have passages too: `"to": "other-mod:northland"`.

#### A voyage a card orders

```json
{ "text": "Go aboard.", "do": { "sail": "northland" }, "otherwise": 12 }
{ "text": "Sail home.", "do": { "sail": "home" }, "next": "arrival", "otherwise": 12 }
```

`sail` takes the party over the sea at once: no fare, no waiting, two to four days at sea.

* **Where it lands.** Where `"to"` says: `{ "sail": "northland", "to": "isle" }`, or `{ "sail": "home", "to": "city:9" }`. Without a `to`:
  * on a map, in the town the crossing from here leads to; if there is none from here, in the town of the map's first crossing. A map without a crossing needs a `to`;
  * at home, in the harbour the crossing from here leads to; if there is none from here, in the harbour the party left from. A game that began on a map has left none: then
    it is the harbour of that map's first crossing (or, if that map has none, the city the game would have begun in at home).
* **It is the last thing the card does**: nothing after it in a `do` list. `next` may name a card, which is shown in the land the party comes to; without it, or with `"arrival"`, the town's wharf opens (its gate, where it has no docks), or your [arrival](#arrivals) there.
  A page of the same card cannot be named: the card belongs to the land that was left.
* **`otherwise` is for when no ship sails**: with the Original rules, or when the map cannot be made. The mod check asks for it. If the card has none, it ends at the place's own card.

Give a map that a card sails to a way back too: a crossing, or a card that sails home. The mod check warns when there is none.

#### The small map

F6 shows your land as the game shows its own: drawn from your terrain, in the game's frame, a dot for each city (with a ring round those of size 6 and more) and the party's marker. Point at a dot, or press Tab, to read the town's name.
You have nothing to do for it. If you like, put a picture of your own in the map's folder and name it in world.json:

```json
"smallMap": "land.png"
```

* A PNG, at most 960 by 960 pixels. **Its edges are the edges of your land**, so it needs the same proportions: on the travel map a square is about as wide as three rows are high. The mod check gives a good size for your map.
* The dots, the rings, the marker and the names are still the program's, at the places your file gives. Draw no towns.
* Whatever is wrong with the picture, the mod is played: the check says what it is, and the program draws the land itself.
* Draw it yourself; do not copy the game's map.

#### Tiles of your own

Your land may have a look of its own: a desert, a moor, a country under snow. Put your pictures in a folder beside `world.json` and name the folder:

```json
"tiles": "tiles"
```

They are seen on this map only. **Draw as many as you like and leave out the rest**: wherever you have no picture, the game's own is drawn, from the player's
copy. Nothing about the land changes but its look, so your map plays the same with them and without.

The files are named as in a [picture pack](PACKS.md#the-travel-map), and a pack's folder can be put here as it is. The Workshop has
[a page for them](workshop/14-maps.md#tiles-of-your-own): it shows how your pictures join, and gives them their names.

```text
world/northland/tiles/PICS/MAPICONS.PIC#r14c15.png          woods, with woods on all four sides
world/northland/tiles/PICS/MAPICONS.PIC#r14c15.winter.png   the same from December to March
world/northland/tiles/PICS/MAPICON2.PIC#r12c5.png           a mine
```

After `r` comes the kind of land:

| `MAPICONS.PIC` | | | | `MAPICON2.PIC` | | | |
|---|---|---|---|---|---|---|---|
| `r0` | plain `_` | `r8` | fields `.` | `r0` | other woods `w` | `r8` | road `+` |
| `r1` | sea, lake `~` | `r9` | fields `;` | `r1` | other woods `W` | `r9` | ford `f` |
| `r2` | great river `=` | `r10` | fields and woods `,` | `r2` | rock `r` | `r11` | bridge `H` |
| `r3` | small river `-` | `r11` | fields and woods `:` | `r3` | rock `R` | `r12` | the icons of places |
| `r4` | tidal marsh `m` | `r12` | light woods `s` | `r4` | rock `c` | `r13` | a city's ground `*`, a village |
| `r5` | marsh `%` | `r13` | light woods `S` | `r5` | rock `C` | | |
| `r6` | heath `g` | `r14` | woods `t` | `r6` | high mountains `a` | | |
| `r7` | light heath `l` | `r15` | woods `T` | `r7` | high mountains `A` | | |

After `c` comes how the land goes on around the square: add 1 when the square up and to the left is of the same kind, 2 for up and to the right, 4 for down and to
the left, 8 for down and to the right. `c0` stands alone, `c15` is in the middle of its kind. (The sea, the rivers, fords and bridges go on in one another; so do the marshes and heaths; a road goes on in roads, fords, bridges,
towns and places.) In the row of the icons the number is the place's:

| | | | | | |
|---|---|---|---|---|---|
| `c0` | castle, robber castle | `c5` | mine | `c10` | pagan altar |
| `c1` | monastery | `c6` | cave, hermit's cave, dragon's lair | `c11` | sabbat site |
| `c3` | shrine | `c7` | devil's stone, tomb | `c13` | Templar fortress |
| `c4` | spring | `c9` | lake | `c14` | the last castle |

* **The size**: a tile is four wide to three high, 16 by 12 at the least and 512 a side at the most. 64 by 48 is good. The program makes the small picture for the 1992 look
  itself. A tile larger than the square is not laid over its neighbours: it is shown in its square. How large the squares are is the player's choice.
* **The ground** is a diamond at the foot of the picture, not in its middle. Of a tile of 16 by 12 the game's own fills the rows 5 to 11, counted from 0 at the top: row 8 is as wide
  as the picture, and each row above and below it is four pixels narrower. In a larger picture it is the same, larger. The five rows above are for what stands on the ground, a tree
  or a roof. Yours joins the game's tiles when its ground lies there too; the Workshop's *A sheet to draw on…* has its outline.
* **See-through** pixels show what is beneath, as at the ragged edge of a wood: the rows further down lie over those further up.
* **A whole sheet** may be one picture, `PICS/MAPICONS.PIC.png` or `PICS/MAPICON2.PIC.png`: sixteen tiles across and sixteen down, 256 by 192 pixels, or two, three and up to sixteen
  times as large. Leave a tile wholly see-through to have the game's there. A single picture comes before the same tile of the sheet. On a sheet for a season
  (`PICS/MAPICONS.PIC.winter.png`) a see-through tile gives your own picture for all the year, and the game's only where you have none.
* **The plain** has no picture in the game, only its colour, which turns with the seasons. Give one, and it is drawn: `r0c15` is enough and stands wherever another of its
  sixteen is missing. No other kind of land has such a one: where one of its sixteen is missing, the game's own is drawn. Mind this when you put a
  pack's folder here: a row 0 in its pictures, which the game never shows in a pack, is drawn as your plain.
* **The seasons** have files of their own by the endings of a picture pack (`.winter`, `.spring`, `.autumn` and the steps of the autumn). Without them your picture is the same all year.
  Or let your colours turn with the game's: a `pack.json` in the folder that says `{ "map": { "seasons": "palette" } }`. That suits tiles in the game's own colours.
* **The names** know no capitals, but the files a `pack.json` names, the folder in `"tiles"` and `pack.json` itself do on Linux: write them as they are called.
  A link to a file or folder elsewhere is passed over. The check says both.
* **A player's picture pack** does not lie over your tiles. Where you have none, the pack's are seen.
* **The party's figure** and the small map (F6) stay as they are.
* **Whatever is wrong with a picture, the mod is played**: the check says what it is, and the game's own tile is drawn.
* Draw them yourself; do not copy the game's tiles or another pack's without its maker's leave.

**What travels and what stays.** The party takes along everything it carries, its money, its fame, its potions at work. What
belongs to a land waits there: its towns' opinion of the party, its quests and errands, things and friends left behind. **Time passes in both.** A deadline at
home runs out while the party is abroad. But nothing new begins in a land the party is not in: no dragon comes, no mine is lost. Only the robber
knights build their castles up again.

**Saved games.** The party can be saved on your map as anywhere. Without the mod, and in the 1992 game, the same saved game has the party in the
harbour it sailed from, with everything it carries, and a notice says so. With the mod switched on again, that saved game goes on where it was, on
your map. A game played on at home and saved there meanwhile goes on at home; your map waits as the party left it, with everybody who was left there, until a ship sails to it. When you change your map, saved games
follow the `id` of each city and place (a place without one goes by its kind and square): keep the ids, and never give an old id to another place. If the
place the party stood in is gone, the party is moved to the nearest city, and the player is told.

**The mod check** (`--check-mod`) walks over the finished map. It refuses a city that cannot be entered or left, a square in the sea or off the
map, a map nobody can come to, a crossing to a city without docks, and a `newGame` city from which the party comes to no other city. It warns about what may be meant: a place the party can never reach or never enter, a ship
that sails one way only, a kind of place that is missing. A place that is still hidden, such as a dragon's lair, is asked as it will be once it is open; the check
also names the places a lair will stand in the way of.

#### The game's quests on your map

They run on your map wherever they find their kind of place. A quest whose kind is missing does not start: without a
`dragon-lair` no dragon comes, without a `mine` there is no trouble in one, without a `robber-castle` the robber knights stay away.

**The villages your story needs** are not lost to the game's own dangers. Those are the villages any part of a played mod names (`northland:mill`, in `arrivals`,
a quest's `destination`, a condition `at(...)` and so on), and, while a quest of a mod runs, the one it leads to by chance and the one it was given in, this one also until
its reward is paid. All others can be lost as in the game's own lands.

* **The dragon** burns other villages round its lair, never one of these.
* **A brew that explodes** at the inn does not burn one down: there it is always the game's smaller accident, a stink, and the party has to be gone by dawn.
* **The witch cult** never holds one: its people are honest folk for as long as your story needs it, and for years after if the party was there meanwhile. A village the cult had taken before stays lost.

`gameQuests` in `mod.json` switches one off although its places are there: `"gameQuests": { "dragons": false }`. Then it does not begin on your map. What the party brings along goes on, a Wild Hunt at its heels, say, and so
does a quest that had begun before a new version of the mod switched it off. `errands` are the tasks of merchants, bankers, lords and others; without them these people have nothing to give.

**The game's main story** runs on your map when it has a `sabbat-site`, a `templar-fortress` and a `last-castle`, one of each at least. With one of them missing, or with `"sabbat": false`, all three stay hidden, and no card names a
night or a place. When the story runs, the fortress and the castle afterwards move to a `devils-stone`, one of them by chance; without any they do not come back. One or two are enough, and hidden until then.

Each land has a main story of its own. To win it in one changes nothing in the other. What the party carries goes with it, though: things found in one land, the
six keys among them, count in both. The first sabbat on your map is always on a day still to come.

**Some of the game's own texts speak of the Empire**, whatever the land:
the cards 0, 21, 27, 43, 67, 102, 109, 110, 134, 144, 174, 177, 179, 195, 229, 240, 243, 254, 259, 260, 268 to 272, 281, 337, 346, 355 and 359 name Germany, the Emperor, Bohemia, the Hussites, the Alps or the Danube. No text names one of the game's cities by itself. An [override](#how-cards-are-found) can replace such a card, but it does so at home too.

**To try it** without the ships: the headless host's step `map:my-mod:northland:isle` begins there, in any city and on a map
without `newGame` too; a scenario file has a field `"map": "my-mod:northland"`. Both need the Fixed or the Restored rules.

All names on the map can be [translated](#translating-a-mod): the map's own, and those of its cities, places and buildings. Everything on the map must be your own: do not copy
the game's map, its places or its texts.

### A picture of your own on the map

A [new place](#new-places) and the mark of a [map event](#map-events) may be drawn with a PNG picture of the mod's own:

```json
"places": { "mill": { "name": "Old Mill", "kind": "village", "at": [152, 410], "icon": "mod:old-mill/pictures/mill.png" } },
"mapEvents": [ { "id": "hermit", "at": [160, 420], "card": 368, "mark": "mod:old-mill/pictures/smoke.png" } ]
```

* **Size.** One square of the map: **16 by 12 pixels** is the advised size, and a picture of that size or smaller is drawn pixel for pixel. A larger
  one is made smaller to fit, its shape kept; 32x24 or 64x48 keep the shape of the square. A file larger than 512x512, or so
  thin that nothing of it could be seen, is refused.
* **Transparent background.** Where the picture is see-through, the land shows. One with no transparent pixel covers its square as a
  block; the mod check says so.
* **How to draw one.** Start with an empty 16x12 picture in any program that keeps transparency. Draw one plain shape that fills most of it: a tower, a
  gate, two roofs. Stand it on the bottom edge, use strong colours (the land is green, and white in winter), and a dark line under or beside it.
  Look at the preview in the Workshop: it is the real map. Draw it yourself; do not copy the game's pictures into a mod.
* **It is always whole.** The game draws its own places row by row, so the land in front covers the foot of them. Your picture is drawn on top of the
  land. The party is drawn in front of it when it stands on its row or below, and behind it when above.
* **On the plain** nothing is beneath it but the ground, not the game's icon of the kind. So a road beside it ends at its square and does not run into it, as
  it does beside a place with an icon of the game's. If a road should lead up to it, draw the end of the road into your picture.
* **Its colours.** The map has 256 colours, and some change with the season. Your picture takes the nearest of those that never change, so it
  looks the same all year; no colour of the map changes for it.
* **The large picture.** With *Mod pictures: Full* ([SETTINGS.md](SETTINGS.md)) a picture larger than 16x12 is also drawn over the small one from its
  file, sharper in a large window. With a [picture pack](PACKS.md) whose map squares are bigger, yours grows with them.
* **When it cannot be shown.** A file that is not there or cannot be used is said once in the log; the map then shows the game's icon of the place's kind, or the
  red pennant. The mod is still played. The mod check calls it a mistake.
* **Only a look.** The place is entered, seen and passed as one of its kind. The picture is not in saved games.

### Attachments

A mod can **add a line to a game card's menu**: at the city gate, say, "...stop at the old pilgrim's shrine by the road."
leads to one of the mod's own cards, while the gate's own lines stay as they are. The places a line can be added are called
*ways in*; a mod lists its lines at the top of `mod.json`, beside `cards`:

```json
"attachments": [
  { "at": "cityGate", "when": "day", "card": 366, "text": "...stop at the old pilgrim's shrine by the road.", "if": "fame >= 0" }
]
```

| field | | |
|---|---|---|
| `at` | required | the way in, from the table below |
| `card` | required | the mod's new card the line leads to: its number (366 and up) or its [name](#a-card-by-its-name) |
| `text` | required | the line's words: one line of printable ASCII, up to 120 characters; `$Names` are filled in as in a page's text |
| `when` | `"any"` | `"day"`, `"night"` or `"any"` (both): the line is on the way in's day card, its night card or both; at a place with one card, it asks the hour |
| `if` | none | the line is shown only while this holds, as a page's [`if`](#conditions-if); no random numbers. A line whose `if` does not hold is not shown at all. `"if": "at(city:12)"` shows it in one city only; without it the line shows in every city |
| `hint` | "Success is assured." | what Shift over the line says |

| way in | day card | night card |
|---|---|---|
| `cityGate` | 2, the city gate | 3, the gate at night |
| `citySquare` | 18 (0x12), the city square | 25 (0x19), the square at night |
| `mainStreet` | 6, the main street | 8, the main street at night |
| `inn` | 29 (0x1D), the inn | 30 (0x1E), the inn at night |
| `church` | 52 (0x34), the city's church | 53 (0x35), the church at night |
| `marketplace` | 21 (0x15), the market | 22 (0x16), the market shut and watched: the line stands among ways to sneak in |
| `sideStreet` | 9, the side street | 10 (0x0A), the side street at night |
| `churchDistrict` | 19 (0x13), by day and night | the same |
| `businessDistrict` | 20 (0x14), by day and night | the same |
| `militaryQuarter` | 23 (0x17), the arms makers' streets, by day and night | the same |
| `craftsQuarter` | 26 (0x1A), the other crafts' streets, by day and night | the same |
| `grove` | 33 (0x21), the city's grove | 34 (0x22), the grove at night |
| `docks` * | 31 (0x1F), the docks (an hour passes each time the party comes back to the menu) | 32 (0x20), the docks at night |
| `fortress` * | 27 (0x1B), the city's fortress | 28 (0x1C), the fortress at night |
| `townHall` * | 43 (0x2B), the town hall | none: it is shut at night, and `"night"` is refused |
| `university` * | 49 (0x31), by day and night | the same |
| `cityMonastery` * | 54 (0x36), the monastery in a city | 56 (0x38), the monastery at night (the monks may turn the party away before the menu) |
| `slums` * | 35 (0x23), by day and night | the same |
| `villageSquare` | 133 (0x85), a village's square, by day and night | none: the line shows at every hour, and `"night"` is refused |
| `castle` | 242 (0xF2), the gate of any castle on the map, by day and night | the same |
| `countryMonastery` | 245 (0xF5), the gate of any monastery outside the cities, by day and night | the same |

\* Only some cities have one. The shops and guilds are no ways in: by day the game opens their trade at once, so their
menus are hardly ever seen; use the quarter they are in. The text of a castle and of a country monastery changes as the
talk goes on; the line shows at every stage.

**How it is shown.** The line comes after the card's own lines, in their colour and as far apart as they are while there is room, and Shift and the mouse treat it as one of
them. Several mods' lines go in the order the mods are played, and **every line whose `if` holds is shown**: there is no
limit. When the lines run past the foot of the card's window (the main street at night is nearly full, and a translation
makes any card longer), the card is shown in pages, as a long translation is: its text on the first page, the lines on the
last. When the lines alone are more than a page holds, they are shown in pages of choices, each ending with a line
"(more choices ...)" that turns to the next page, and from the last one back to the first. A few lines with good
conditions are kinder to the player than many. With no mod line shown, the card is drawn and played exactly as the
original.

**Choosing it** moves on to the mod's card; no time passes and the line itself rolls nothing (the mod's card passes its own
hours). The game's own rolls of the place stay, though, and some come after any choice, a mod's too:

* **A city in unrest.** At `mainStreet`, `citySquare`, `churchDistrict`, `sideStreet` by day and `marketplace` by day, a
  city whose politics are in a ferment may send the party to one of the game's own events instead of to the mod's card.
  The line is there again when the party comes back.
* **Thieves.** At `sideStreet` by night thieves may stop the party first; the mod's card follows them.

So a story should not count on the way to a card being taken at the first try: let the card itself move the quest on.
The way back is `"previous"` (or the way in's card number): the game's card runs again from its start, as after its own
sub-cards (the inn's stables, the square's notices), so its entry happens again: the inn plays its music, the square's
watch may stop the party, the main street may show a notice.

**Saved games.** A card reached from a way in should save as one of the way in's cards (`"savesAs": 2` for the gate): a
game saved in it and loaded without the mod wakes there. The game's day cards stay day cards when loaded at night (the gate
by day still asks its toll), so a line shown at night is best saved as the night card; the mod check warns about a card
whose `savesAs` is anything else. Without a `savesAs` the party wakes on the travel map, outside the city.

**Translating.** A line's words have the key `mod:<mod>/attach-<way in>-<card>` (a second line of the mod at the same way
in to the same card adds `-2`), its hint the key with `-hint`, translated as the [mod's texts](#translating-a-mod) are: in the
translation file `mod-wayside-shrine-attach-citygate-366`.

**An override or an attachment.** An [override](#how-cards-are-found) replaces a game card for everyone who plays the
mod; a line on a way in only adds a choice and leaves the card as it was, so it sits well beside other mods. A mod that
only adds a place to go is best written as an attachment.

### Texts

Printable ASCII and line breaks (`\n` in JSON). The game's text names work as in its own cards: `$PlaceName` (the town
or place), `$Money1`, `$ChosenOneName`, `$he` / `$his` and the others of `src/Darklands.Cards/TextVariables.cs`; a `$`
always starts a name, so a plain `$` cannot be shown. The first letter of a text gets the game's drop capital. Keep
texts short enough to fit the card window: a few lines as in the game's own cards.

### Translating a mod

Every text of a mod's card has a key, made from the mod's id, the card's number and the page's `id`: a page's text
`mod-<id>-card-<number>-<page id>` and each of its option lines `…-option-<n>` (from 1), as in
`mod-wayside-shrine-card-366-shrine` and `mod-wayside-shrine-card-366-shrine-option-2`. Keys follow the pages' ids, so
moving pages about keeps them; give a page with text an id of letters, digits, `-` and `_` (an id with a space cannot be
translated). The text written in `mod.json` stays the mod's own words. A [quest](#quests)'s title is
`mod-<id>-quest-<quest>-title`, each journal entry `mod-<id>-quest-<quest>-journal-<entry>` and a giver's name of your own
`mod-<id>-quest-<quest>-giver`; [a map](#a-map-of-your-own)'s name is `mod-<id>-map-<map>-name`, a city's or place's on it
`mod-<id>-map-<map>-<place>-name`, with `-description` and the words of its `names` (`-market`, `-inn`, `-townhall`) for a city. `<place>` is its `id`; a place without one goes by its kind and square, `cave-120-44`. The mod check
lists the keys. A building without a name of its own has a plain word, which follows the language by itself. The names the game draws, places and items follow the language played by themselves.

A translation is a [Fluent](LOCALISATION.md) file with those keys, in the written form of a card text
(`<br>` a line break), in either of two places:

* the mod's own folder: `text/<language>/*.ftl` (`text/de/cards.ftl`), shipped with the mod;
* a [language pack](LOCALISATION.md): any of its `.ftl` files. Where both translate a key, the language pack wins, so a
  translator can correct a mod.

**Keys are written in small letters**, whatever the names in `mod.json` (`craftsQuarter` becomes `craftsquarter`): a key with a capital is
never found. A mod with a `text/` folder also names it in its mod.json (`"kinds": ["cards", "text"]`), or the whole mod is not played.

They are read for the language pack in use; without one the mod's own words show. A page's translation keeps the mod's
option lines and `$Names` (the same check as for the game's own card texts); one that does not, or that uses a letter
the fonts lack, is not used: the mod's own text shows and the log says so once. An option line not translated keeps the
mod's own words. The Workshop's *…* menu has **Copy the cards' text keys**: it copies every text of the mod as such a file,
in English, ready to paste into `text/<language>/cards.ftl` and translate; its Check lists, for each language folder of the
mod, the texts not yet translated and the keys no page has any more. Translations are only shown: they are not in saved
games.

## When a mod is not played

A mod is played whole or not at all. Any problem leaves the whole mod out, with a line naming the mod and the field, and
the game starts without it:

* a value of the wrong type (`"number": "400"` instead of `400`, `"hours": "1"`), JSON that cannot be read;
* an item or saint id outside the game's lists (`"item:200"`, `"saint:136"`), a `count` of 0 or above 255, a `quality` of 0
  or above 99, a `who` that does not fit the action, an unknown key in a `do` or an `if`;
* a skill or attribute the game does not have, a test without `otherwise`, a chance outside 1 to 99, an expression that
  cannot be read or gives the wrong kind of value (named with its column), `chosen` on a card that never picks a member, a
  `reputation` or `fame` outside its range;
* a page that leads nowhere, a missing `next`, a character the game's font lacks;
* a card the rules above refuse (a `savesAs` that is no card of the game, a game number without `"overrides": true` ...);
* a `music` that is not a text, names a file outside the mod's folder, or is not `.ogg`, `.wav` or `.mid` (a file that is simply
  not there only gives a line and the game's own music: the sound is not part of the mod's rules);
* two cards of the mod with the same `name` (compared without regard to case);
* a card `name` that is one of the game's message files (also the game's spare texts that no card uses);
* a link to a card number that no card of the game and no played mod defines, or that several other mods have and the mod does not say
  whose it means (`"other-mod:366"`), or to a name that no page of the card and no card has (a mod that leads to another mod's card is
  played only with that mod, and only when that mod is played);
* a mistake in its `records` files (an unknown file or field, a value out of range, a record the game does not have:
  [modding/RECORDS.md](modding/RECORDS.md#changing-records-with-a-mod));
* no cards, no city state by the calendar and no record changes: nothing to play;
* a spec-1 `mod.json` without its required fields, an id that is not the folder's name, a kind it holds but does not name,
  a kind not read yet (`rules`; of `world` only the [new places](#new-places) are), a `mod.json` larger than 4 MB, a mod larger than 2 GB;
* the order: a program outside its `engine`, a mod it `requires` not played or not at a version it accepts, a conflict, a
  cycle, the same mod named twice ([The order of mods](#the-order-of-mods));
* a card or a record field another mod changes before it, when it does not name that mod
  ([Two mods on one card or one field](#two-mods-on-one-card-or-one-field)).

So a game with mods never reaches a card number that nothing defines.

### The order of mods

Mods are played in the order given (the settings file's `"mods"`, or the `--mod` options), corrected so that each mod
comes after the mods it `requires` and after those of its `loadAfter` that are played too. Mods that say nothing of each
other keep their order. When the order changes, a line says the order played. A mod is left out, with a line that says
why, when:

* the program's version is outside its `engine` range;
* a mod it `requires` is not played, or not at a version in the range;
* it conflicts with a mod played before it (its own `conflicts`, or the other's naming it);
* it is in a cycle (two mods that each want to come after the other);
* it is named twice (the first is played).

Leaving a mod out can leave out a mod that requires it, and the line says so.

### Two mods on one card or one field

The game's cards and records are the bottom layer; each mod lays over the ones played before it
([mod spec §6.2](modding/SPEC-DRAFT.md)):

* Two mods that override the same game card, or change the same field of the same record, **conflict**: the later one is
  not played, with a line naming both, unless it names the earlier one in its `loadAfter` or `requires`. Then its card or
  value is laid over the earlier's, and a line says so.
* An override's `"next": "original"` goes to the card under it: the earlier mod's card when it lays over one, else the
  game's. A game saved there goes on there: what the override did before is not done again.
* New cards never conflict: each mod's numbers are its own.
* Different fields of the same record from two mods both apply.

With one mod nothing of this changes anything.

### Packs as mods

A folder of pictures, sound, a translation or fonts as 1.2 made them ([PACKS.md](PACKS.md)), without a `mod.json`, is a
**cosmetic** mod since 1.3: put it in a `mods` folder and tick it on the launcher's Mods tab, or name it as any mod
(`--mod my-pictures`). Its folder's name is its id and its `pack.json`'s `"name"` its name. A spec-1 mod's `pictures/` and
`sound/` folders are read the same way, as the same kind of pack (a file in `sound/` named after no cue of the game is one of
the mod's own sounds, which its cards play).

* **Pictures and sound stack.** The pack the settings choose (`display.hdPack`, `sound.audioPack`) is at the bottom; each
  played mod lays its pictures and sound over it, in the play order, the later one winning an asset or a cue. A mod's own
  card pictures (`mod:` names) are not touched by this: the pictures of a pack still win over them by the same name.
* **One language and one set of fonts at a time.** The language pack and the font pack the settings choose
  (`text.languagePack`, `text.fontPack`) are played; when the settings choose none, the last mod in the order that is a
  translation (a `pack.json` naming its `language`) or a font pack (`"fonts": true`) gives it. Any other such mod is not
  played; the Mods tab and the mod check say why ("only one language plays at a time in 1.3, and ... gives it"). A mod's
  own translations of its cards (`text/<language>/` beside its cards, [Translating a mod](#translating-a-mod)) are not a
  language: they are read for the language in use, whichever gives it.
* A cosmetic mod never marks a saved game, and the game plays the same with it or without it.
* A picture pack may also carry **travel art** (taller terrain pictures and a smoothly walking traveller on the travel map):
  an optional extra of the renderer, described in [PACKS.md](PACKS.md#travel-art-optional). It is not part of the mod
  spec: no field of `mod.json` or `pack.json` names it, and a build without it plays such a pack with its standard pictures.

Laying one translation over another key by key, or one font pack over another slot by slot, is a later possibility.

### Zipped mods

A mod is shared as a zip named `<id>-<version>.zip` (`wayside-shrine-1.3.0.zip`) holding one folder, `<id>/`, with the mod
in it. Put the zip in a `mods` folder and name the mod as usual (`--mod wayside-shrine`), or name the zip itself. The
program checks it (one folder named as the id, every path inside it, at most 2 GB, and the files its `CONTENTS.sha256`
lists, when it has one), unpacks it once into `mods/.unpacked/<id>-<version>-<start of its checksum>/` and plays it from
there. A changed zip is unpacked again into a new folder; the game never deletes the old ones (the launcher's Mods tab
offers to: **Remove old copies**). When the `mods` folder
cannot be written, the copy goes to `%LOCALAPPDATA%\Walpurgis\unpacked-mods` instead. A folder of the same mod
wins over its zip, with a line in the log. When several versions of a zip are there, the highest is played.

### The mod check

`Walpurgis --check-mod <folder, name or zip>` reads and checks a mod as the game would, without starting it, then says
whether it would be played and why not, its kinds, whether it is gameplay or cosmetic, its content hash, and warnings for
its author (an older mod.json, a kind named with nothing behind it, files the game does not read). Name several with one
`--check-mod` each to check them together, in that order (their order, conflicts and shared cards included); when the game
would play them in another order (a mod after the mods it requires or loads after), a first line says that order. Add `--json`
for the form tools read. The exit code is 0 when every mod would be played. The game's files are found as for playing;
without them the record changes and the cards' names are not checked.

```text
mod "The wayside shrine" 1.3.0 (wayside-shrine): would be played
  spec 1; kinds: pictures, sound, cards, records; gameplay; content hash ddf5ea3c...
```

## Example: the wayside shrine

`docs/mods/wayside-shrine/mod.json` (in a release: the Workshop's `Workshop/examples/example-mod-wayside-shrine`) adds one small encounter, written for this
guide. Sometimes, before a city's gate by day, an old pilgrim keeps a shrine by the road.

A larger example, **The Grey Keep** (`docs/mods/grey-keep/mod.json`; in a release: the Workshop's
`Workshop/examples/example-mod-grey-keep`), is a whole small storyline: quests, a place, a siege, a spot on the map, a date and a
dungeon.

**1. A new card.** Card 366 shows the mod's own picture of the shrine by the road (`pictures/shrine.png`, 1280x800,
painted for this guide, art: Arkana Mechanika Studios; the city gate's picture, 4, if it cannot be shown), a
text and four options: give a groschen (only with a groschen in the purse; the pilgrim gives a candle in return, the
game's `item:58`, named by `$ItemName`), pray an hour (the shrine's bell rings, `sound/bell.wav`, made by
`tools/samples/wayside_shrine_bell.py`; then a Religion test by the member best at it, at their Religion plus 15: on a
pass the pilgrim blesses the party and the city's view of it may rise by 1 to 3), light a candle (shown only while someone in the party carries one: it is
taken, and the leader learns the shrine's own saint, St. Wayfarer (`wayside-shrine:travellers-patron`, a [new saint](#new-saints) with help of its own), the first time; after that it is an
hour's vigil), or walk on (one time in three into robbers, part 4). Each leads to a short text, then back where the party came from (`"previous"`: card 2, the
gate). A game saved on this card names card 2, the gate, in its saved game (`"savesAs": 2`).

The pilgrim remembers the party ([Mod state](#mod-state)): the mod counts the meetings (`visits`, for the whole game),
and from the second one on he greets the party first, at whichever gate. After a blessing, the city remembers it for 30
days (`blessed`, a flag per place): until then the prayer there is an hour's prayer without a test, and he asks the party
to come back in a month. Both are kept in the save's companion file.

```json
{
  "number": 366,
  "name": "$Shrin00",
  "savesAs": 2,
  "picture": "mod:wayside-shrine/pictures/shrine.png",
  "pictureFallback": 4,
  "pages": [
    { "id": "visit", "if": "state.visits >= 1", "next": "known", "otherwise": "shrine" },
    { "id": "known", "if": "state.rescued", "next": "friend", "otherwise": "cool" },
    { "id": "cool", "if": "state.abandoned", "next": "cold", "otherwise": "again" },
    {
      "id": "shrine",
      "text": "A stone's throw from the gate of $PlaceName stands a weathered wooden shrine ... \nWhat will you do?",
      "do": { "set": "visits", "to": "state.visits + 1" },
      "options": [
        { "text": "...drop a groschen into the pilgrim's bowl.", "if": { "groschen": 1 },
          "do": { "groschen": -1, "giveItem": "item:58" }, "next": "gift", "ifNoRoom": "no-room" },
        { "text": "...kneel at the shrine and pray a while.", "if": { "not": { "state": "blessed" } },
          "do": { "hours": 1, "sound": "mod:wayside-shrine/sound/bell.wav" },
          "test": { "skill": "Religion", "who": "best", "chance": "skill(chosen, Religion) + 15" }, "next": "blessed", "otherwise": "prayer" },
        { "text": "...kneel at the shrine and pray a while.", "if": { "state": "blessed" },
          "do": { "hours": 1, "sound": "mod:wayside-shrine/sound/bell.wav" }, "next": "heard" },
        { "text": "...light a candle at the shrine.", "if": { "has": "item:58", "who": "anyone" },
          "do": { "takeItem": "item:58", "from": "anyone" }, "next": "light" },
        { "text": "...nod back and walk on to the gate.", "next": "road" }
      ]
    },
    { "id": "road", "chance": 33, "next": 367, "otherwise": "previous" },
    { "id": "gift", "text": "The coin rings in the bowl ... a gift for the road: $ItemName ...", "next": "previous" },
    { "id": "no-room", "text": "... your packs are full to the brim ...", "next": "previous" },
    { "id": "light", "if": { "not": { "knows": "wayside-shrine:travellers-patron" } }, "next": "saint", "otherwise": "vigil" },
    { "id": "saint", "text": "You set the candle before the little carved figure ...", "do": { "teachSaint": "wayside-shrine:travellers-patron" }, "next": "previous" },
    { "id": "vigil", "text": "... keep a short vigil while it burns down ...", "do": { "hours": 1 }, "next": "previous" },
    { "id": "prayer", "text": "You kneel on the worn stones ...", "next": "previous" },
    { "id": "blessed", "text": "$ChosenOneName prays with the old pilgrim ... blesses the party in a loud voice ...",
      "do": [ { "reputation": [1, 3] }, { "set": "blessed", "to": true, "for": { "days": 30 } } ], "next": "previous" },
    { "id": "again", "text": "The old pilgrim is sitting by his shrine again ...", "next": "shrine" },
    { "id": "heard", "text": "... \"The saints heard you not long ago ... Come back in a month and pray with me again.\"", "next": "previous" }
  ]
}
```

with, at the top of the file:

```json
"state": {
  "visits": { "kind": "counter" },
  "blessed": { "kind": "flag", "scope": "place" },
  "rescued": { "kind": "flag" },
  "abandoned": { "kind": "flag" }
}
```

**2. A way in.** Nothing leads to a new number until a card returns it. The mod adds a line to the gate's menu by day
(an [attachment](#attachments) on the `cityGate`), after the gate's own lines; the gate itself is left as it is. Once the
pilgrimage is past its deadline (part 5), a second line takes its place until the pilgrim has said so. The shrine's ways
out lead back with `"previous"`: the gate's card runs again. (Card 367, below, goes back to the gate with `"next": 2`.)

```json
"attachments": [
  { "at": "cityGate", "when": "day", "card": 366, "text": "...stop at the old pilgrim's shrine by the road.",
    "if": "state.toldLate or not quest.pilgrimage.expired" },
  { "at": "cityGate", "when": "day", "card": 366, "text": "...go to the old pilgrim, who is waving to you.",
    "if": "quest.pilgrimage.expired and not state.toldLate" }
]
```

An earlier version of the example [overrode](#how-cards-are-found) card 2 instead, and sent the party to the shrine one
time in four. A line on the menu leaves the choice to the player and sits well beside other mods; an override is for
changing what a game card itself does.

**3. Try it.** Copy the folder into `mods` next to the program as `mods/wayside-shrine`, start with `--mod wayside-shrine` and come to a city by day (a Quickstart party starting in a city
leaves it and comes back). To see the card at once with the headless host:

```text
Darklands.Host.Headless <game folder> <output folder> mod:docs/mods/wayside-shrine card:16E key:q wait:300 shot:shrine
```

(`card:16E` starts a Quickstart game on card 366.) Save there with Alt-S: the saves folder gets `DKSAVE<n>.SAV` and
`DKSAVE<n>.MODS.JSON`.

**4. Robbers on the road.** Walking on from the shrine, one time in three, the party hears shouting behind it: card 367
(the game's picture 145, a band of men on a road). Robbers have pulled the pilgrim away from his shrine. The party can
fight them or hurry on. The fight is a [battle page](#battles): 3 to 5 road robbers on the road, of a quality that grows
with the party's lore. The robbers are the mod's own [enemy type](#new-enemy-types), `wayside-shrine:road-robbers`, built
on the Bandit (`enemy:7`) with sheets of their own: a mod that changes the Bandit, such as the tougher band, leaves them
as they are.

```json
{ "id": "fight",
  "battle": { "field": "road", "foes": [ { "enemy": "wayside-shrine:road-robbers", "count": { "from": 3, "to": 5 }, "quality": "lore / 4 + 1" } ] },
  "won": "won", "fled": "fled", "beaten": "beaten", "surrendered": "surrendered" },
{ "id": "won", "text": "The last of the robbers runs off into the trees ...",
  "do": [ { "rejoin": true }, { "set": "rescued", "to": true }, { "set": "abandoned", "to": false } ], "next": 2 },
{ "id": "fled", "text": "You break away and run for the gate ...", "do": { "rejoin": true }, "next": 2 },
{ "id": "beaten", "text": "You wake in the ditch beside the road ...", "do": [ { "dropAway": true }, { "florins": -1 } ], "next": 2 },
{ "id": "surrendered", "text": "You throw down your weapons ...", "do": [ { "rejoin": true }, { "florins": -3 } ], "next": 2 }
```

The pilgrim remembers this too (two more flags, `rescued` and `abandoned`): at the next shrine, he embraces his
rescuers, or looks away from the party that left him to the robbers. To fight them at once with the headless host,
`card:16F` starts on card 367; the Workshop's page of enemy 7 (its tab *In the mod's cards*) has a *Play card 367* button.

**5. A pilgrimage.** A party the pilgrim has met before may ask where his road leads. He asks it to pray at the shrines
before the gates of three other cities within forty days: a [quest](#quests), `pilgrimage`, with five journal entries
(asked, one, two, done, late). Promising starts it, with its deadline, and marks the city where he asked as one the party
cannot pray at again (`prayed`, a flag per place). The shrine is at every city gate by day, with one more line, "pray at this shrine, as the pilgrim asked", at a shrine not prayed at yet:
an hour passes, `shrines` counts it, and the journal moves on. The third ends the quest as done; the pilgrim blesses the
party, and the city's view of it and the party's fame rise.

```json
{ "text": "...pray at this shrine, as the pilgrim asked.",
  "if": "quest.pilgrimage.active and not state.prayed",
  "do": [ { "hours": 1 }, { "set": "prayed", "to": true }, { "set": "shrines", "to": "state.shrines + 1" } ],
  "next": "counted" },
...
{ "id": "counted", "if": "state.shrines >= 3", "next": "fulfilled", "otherwise": "count" },
{ "id": "fulfilled", "text": "At the third shrine, before the gate of $PlaceName, the old pilgrim weeps for joy ...",
  "do": [ { "endQuest": "pilgrimage", "outcome": "done", "entry": "done" }, { "reputation": [2, 4] }, { "fame": 2 },
          { "giveItem": "wayside-shrine:pilgrim-badge" } ],
  "next": "badge", "ifNoRoom": "badge-no-room" }
```

After forty days the quest reads as expired. At the next gate by day the pilgrim is waving (the gate's second line), and
says it is too late: the journal moves to "late", and a flag (`toldLate`) keeps him from saying it again. The quest stays
expired; it is taken once per game. The Workshop's **Quests and state** shows the quest as the saved games of a Try hold
it, and **Try a quest** starts card 366 with the quest active, past its deadline or done.

**6. The pilgrim's badge.** At the third shrine the pilgrim also gives the party a pilgrim's badge, the mod's
[new item](#new-items) (`records/items.json`): a trinket (a saved game holds the game's iron spike in its place), under its
own name, worth 8 and never traded. With full packs the pilgrim keeps it (`badge-no-room`). From then on, a party carrying the badge
is greeted as fellow pilgrims (a branch page, `badge-seen`, before the usual greeting), and the shrine has one more line,
"show the pilgrim your badge" (`"if": { "has": "wayside-shrine:pilgrim-badge", "who": "anyone" }`). Save a game with the
badge and load it without the mod: the badge is an iron spike; load it with the mod again: the badge is back.

**7. The pilgrim's staff.** The mod's second new item is a weapon, a polearm with fighting numbers of its own (two hands, a
quick blow, little damage), drawn in a battle as the game's quarterstaff. No card gives it: the artificers' guilds and the
monasteries' clerks sell it by chance, by the game's own chance for its rarity, 7: about two artificers' guilds in five have
it in a middling city, most in a large one, few in a small one, and a monastery's clerk only now and then. The answer is the
same on every visit of a game.

## Developer mode

For making mods (since 1.3): the box **Developer mode (for making mods)** under the launcher's Mods tab, `dev.mode` in the
settings file, or `--dev` ([SETTINGS.md](SETTINGS.md#developer-mode-sdl-host)). With it on:

* hold **F9** in the game to see what drew the pixel under the pointer: the picture's asset name (the name a pack or a mod's
  `pictures/` file takes to replace it), the text's key and the card's text block; **Ctrl+F9** keeps the box and copies its lines;
* type `reload` in the console (F11) after changing a cosmetic mod's pictures, sound, translation or fonts: they are read again
  without restarting (a gameplay mod's cards and records need a restart);
* type `rule <switch id> on|off` to try a gameplay switch in the game being played: the game becomes **Custom** and its saves say
  so. Rules mods are not part of spec 1; this is how to try a rule by hand.

Off, the game is as players have it.

## Saved games of a modded game

A saved game stays in the original format, so the original game (and this program without the mod) loads every one:

* No card number above 365 goes into a `.SAV`. Where the game stands on a new card (or remembers one), the `.SAV` holds
  the card's `savesAs` instead (any other number above 365, which a played mod cannot reach, as the map, 12).
* Beside it, `DKSAVE<n>.MODS.JSON` (the companion file) records the mods loaded when it was saved, every mod the game was
  ever played with (each with its version and, since 1.3, its *content hash*: a checksum of its files), the real cards (a mod's new card as `"wayside-shrine:366"`), the kinds of record each mod changes (`"records"`), and each mod's own state
  (`"state"`: its values that are not at their defaults and its started [quests](#quests), under the mod's id; [Mod state](#mod-state); and since 1.3 the [events](#events-on-a-date) shown or asked for and the
  [city states](#city-states) that are on, with their ends). It carries the SHA-256 of its `.SAV`: if the `.SAV` was replaced since
  (loaded in the original game and saved again there, or deleted and saved anew), the file is ignored. Deleting a save in the load screen deletes it too.
* **Saved over by the 1992 game**, the saved game keeps the party and what it carries, but loses what the mods remembered: quests, values, new items (their
  save items stay), and a [map of a mod's own](#a-map-of-your-own) with all that happened there; the party is in the harbour it sailed from. The game says so when it is loaded, and names the
  mods. Tell your players: a game that is to go on in the 1992 game should be saved there under another name.
* Loaded **with** its mods, the game goes on where it was, on the mod's card, at the page it was saved on (`"cardPage"`), with the member chosen
  there. What the earlier pages did is not done again. If the mod's new version has no such page, the card begins at its first.
* Loaded with a mod at another version, or whose files changed since (another content hash), a message names it with
  both versions ("The wayside shrine 1.3, now 1.3.0", or "..., changed" when only its files differ) and the game goes on
  with the mod as it is now.
* Loaded **without** them, a message names the missing mods and the game goes on from the cards the `.SAV` names (for the
  example, the gate). Nothing breaks. Their state is kept, unused, in every later save, for when they come back.
* A game once played with a mod stays marked: its later saves get a companion file even after the mod is gone.
* The load screen marks such a saved game with a `*` at the right end of its first line, when the screens are drawn clean
  (the Clean drawing setting, `display.cleanDrawing`, [SETTINGS.md](SETTINGS.md); off by default, whatever the rules preset).
  Without it the load screen is drawn as the 1992 game, without the mark. Only a
  companion file that belongs to its `.SAV` marks it.

Without mods, and for a game never played with one, no companion file is written: the saves are the same as before.

A mod's items and saints need nothing new in a saved game: an item given is a stack in the member's pack and a saint
learned is the member's bit, as the game's own cards leave them, so the original game loads them. Without the mod, a
candle given stays a candle. The same holds for skills, attributes, wounds, the time, fame and standing changed by a
mod's card: they are in the `.SAV` as the game's own cards leave them.

A stack of an item in a pack keeps copies of the item's type and weight in the `.SAV`. Loaded with a mod that changes
them, the stacks of those items take the mod's values (the console says how many); loaded without it, they keep the values
saved. The other items' stacks are never touched.

A mod's [new item](#new-items) is never written into a `.SAV`: where it is (a member's pack, a city's store, a battle's
loot), the `.SAV` holds its save item (its kind's plain item, or an older mod's stand-in), with that item's type and
weight, and the companion file lists each place (`"items"`: where, the new item's id, the save item's number). An equipped
slot holds the save item's type and quality, as the game keeps it, and the companion file lists it too (`"in": "equipped"`).
Loaded with the mod, each new item is back in its place, with its own type and weight, and equipped again where it was; a
place where the save item is no longer found is left as it is, with a line in the log. A new version of the mod that made
an item another kind brings it back from the item it was saved as (the log says so). Loaded without the mod, the save items
stay: the original game, and this program without the mod, see the iron spike. A game loaded without the mod and saved again
still remembers which of them were the mod's (`"count"`: how many of the stack), wherever a member, a store or the last
battlefield holds them, and those come back with the mod. What was sold or used meanwhile is gone, and a spike the party
bought itself stays a spike: when some of a mixed stack are given away, the mod's count as gone first. Saved by the original
game, the save items stay for good.

A mod's [dungeon](#dungeons) is in the `.BSV` file (the battle's) while the party is in it, in the original's format, with
the game's enemies and items in the place of the mod's new ones. The companion file says which card sent the party there
(`"dungeon"`) and keeps every dungeon the party has been in as it left it (`"dungeons"` in the mod's `"state"`).

A mod's [new saint](#new-saints) is never in a `.SAV` either: when the game is saved, the played mods' saints are taken out of
each character's known saints, and the companion file lists who knows which (`"saints"`: the character's record and the
saint's id). A character's saint bits past saint 135, which the original can set by itself (a card's formula overflow), are
kept as they were, apart from the mods' saints: those read from the `.SAV` and those the card sets during play are written back
as the original leaves them, and never read as a mod's saint. Loaded
with the mod, each member knows the saint again (by its number in this game, whatever the load order); loaded without it,
the member does not know it, the log says so, and later saves keep the list, so the saint is known again once the mod is
back.

A mod's changes to the game's places (`records/places.json`, [modding/RECORDS.md](modding/RECORDS.md#places)) reach new
games only: the `.SAV` holds all 414 places, and a saved game keeps its own. The companion file names the places mods the
game was started with (`"placesFrom"`). A game started without such a mod and loaded with it keeps the game's places, and
a message says so once ("This game was started without the places of this mod"); a game started with it keeps the mod's
places when loaded without it (a moved village stays where it moved). A place leading to one of the mod's own cards holds
the card's `savesAs` in the `.SAV`, and the companion file the mod's number (`"placeCards"`: by place, `arrivalCard` or
`encounterCard`), which comes back when the game is loaded with the mod; without it, the place shows the `savesAs` card,
with a line in the log. A game card that later changes the place's card (a village burnt down) wins: the companion file
no longer lists it.

A mod's [new place](#new-places) is never in a `.SAV`: a party standing in one is saved on the map at its square, and a character left
there is in the nearest city. The companion file (`"newPlaces"`) keeps where they were and each place's own values, by the place's id, and the
things left there: they are nowhere to be found while the game is played without the mod, and lie there again with it. The
character is there again too, unless meanwhile taken along or left somewhere else.

A mod's [new potion](#new-potions) is in a `.SAV` as its base, as a new item is as its stand-in. Its formulae are never in a
`.SAV`: the companion file lists who knows which (`"formulae"`: the character's record, the potion's id and the grade), and
a brew under way of a new potion is written as its base's formula of the same grade, the companion file noting it
(`"brews"`, also for a brew begun in a mod's new place, there with the place). Loaded with the mod, each member knows the formulae again and the brew makes the new potion; loaded without
it, the member does not know them (later saves keep the list), and the brew ends as the base potion, with its chance and
risk, a line in the log saying so.

## Cards in C#

The game's own cards are C# classes (`src/Darklands.Cards/Scripts`, one per card, subclasses of `Card`); a data card
runs on the same card screen through the same calls. To add a card in code in your own build, write a `Card` subclass
and register it before the game starts:

```csharp
var mods = ModSet.None();
mods.Cards.Register(new MyCard(), new CardSource("my-mod", "My mod", "1"), savesAs: 2);
game.Mods = mods;
```

`CardRegistry` (`src/Darklands.Simulation/CardRegistry.cs`) applies the same rules as for `mod.json`. A `Card` gets the
whole `CardContext`: the party, the events, the battles, the screens. Such a card's texts are a `MessageFile` added with
`GameAssets.AddMessages`. The program does not load compiled code from mod folders.

## Not yet

On [a map of your own](#a-map-of-your-own) a card cannot change the party's standing in a land the party is not in, an arrival cannot be set at a place of the game's own lands, and a text of the game cannot be changed for one land only.

The game's own war, which would besiege cities by itself, is not something a mod switches on: bringing it back belongs to the
[Restored](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/RESTORED.md) rules. A mod sets its own sieges, city by city, with [city states](#city-states).

Data cards cannot yet send the party into a [dungeon](#dungeons) drawn by hand, or into the game's own castle of a place on the map, be met on a river trip, in a street at night or in camp (only on the travel map: [encounters](#encounters) and [map events](#map-events); a card can come [on a date](#events-on-a-date)), add a line on the travel map or in camp (only on the [ways in](#attachments)), or
change the game's own events and place flags, add a whole city to the game's own lands (it adds other [places](#new-places)), and add items only as [new items](#new-items) of a kind (a new item
cannot be drawn by loot, nor named in an expression); expressions have no random numbers. A mod's own pictures are pictures of cards and
[battle figures drawn over the game's animations](modding/FIGURES.md); animations with frames, steps or sizes of their own,
and the party's figures, come later.
