# Saved games

The game saves and loads the original's own files: `SAVES\DKSAVEn.SAV` with its battle file
`DKSAVEn.BSV`. A save of the original DOS game loads here, and a save made here loads in the
original. `Darklands.Persistence` is the only code that knows the layout:

| Type | Role |
|---|---|
| `SaveFile` | the sections of a .SAV as bytes (parse / write back byte for byte) |
| `OriginalSaves` | .SAV (+ .BSV) ↔ `GameState`; `Read`, `Write`, `Saved`, `FileNameOf` |
| `CharacterRecords`, `LocationRecords`, `EventRecords`, `CacheFile` | the records ↔ the domain |
| `BattleSaveFile`, `Implode`, `Explode` | the .BSV container and its PKWARE DCL 1.02 blocks (implode and explode ported from the library's assembly in record 3) |
| `SaveFolder` | the SAVES folder: list, summaries, next free name, save, load, delete |

The screens are `LoadGameScreen` (R037 1c7d: `LOADSCRN.PIC`, nine rows, arrows/Home/End/click,
`L` load, `D` delete, `R` and Esc back) and `SaveGameDialog` (R037 2a68/2ace: "Save Game
Comment:", up to 23 letters, "Darklands" offered, then "Saving Game" while it writes; Esc saves
nothing). The start screen's third button and Alt-L open the load screen; Alt-L first asks
"Loading is irreversable. Proceed?".

The folder is the game folder's `SAVES`, as the original uses it, so saved games are shared with the
original (`DarklandsGame.SaveDirectory`). The settings file's `savesFolder`, `DARKLANDS_SAVES` or
`--saves <folder>` put them elsewhere. When none of them is set and the game folder's `SAVES` cannot be
written (a game under Program Files, such as GOG Galaxy's `C:\Program Files (x86)\GOG Galaxy\Games\Darklands`:
Windows gives a .NET program no VirtualStore there), the SDL host uses `%APPDATA%\Walpurgis\SAVES`
instead (beside the per-user settings file), creates it and says so in one line on the error output
(`Darklands.Platform.SaveLocation`: a probe file is created and deleted to test the folder). The load screen
then lists only that folder; to go on with saves of the original, copy its `DKSAVEn.SAV` and `DKSAVEn.BSV`
files there (and back, for the original to load saves made here). The headless host writes beside itself unless given `saves:<folder>`,
so scripted runs never touch the game folder.

## What is kept, and how

* Every field the model names is read into the state and written from it.
* Bytes the model does not name stay with the state and are written back as they were:
  `Character.OriginalRecord` (0x22A), `Location.OriginalRecord` (0x3A; for a new game the bytes
  of DARKLAND.LOC) and `GameState.OriginalSave` (the header, the slot images and colours, the
  cache file, the battle file).
* Values the original recomputes when it saves are written as read while what they are computed
  from is unchanged: `party-headcount` (from the slots), `DS:A67C` (hirelings, from the 0x43 events),
  the header's place name (from `location-now`), CACHE.TMP (from the item stores). DKSAVE40 (party
  size 6 for four members, year 1447) and DKSAVE0/1 (place names that are not `location-now`'s)
  show that the player's folder holds files the formula would not reproduce.
* Texts (names, comment, place) are kept byte for byte while they read the same; a new text is
  followed by zeros (the original leaves stack bytes after it).

Result: every save of the player's folder (19 .SAV files and SAVES\DEFAULT) is read and written
back byte for byte, and each of the 18 .BSV files with its .SAV.

A save this program writes for a game whose rules are not Original holds two things the original's does not, both in the
header's spare words, which the original game reads and throws away (its own save writes zeros there): a Fixed game's bank
standings and the game's rules record ([below](#the-rules-record)). The original game loads such a save unchanged; saved again
by the original, those words are zeros and the game loads here as Original.

## The .SAV file

| Offset | Size | Original | Model | Status |
|---|---|---|---|---|
| 0x000 | 0x15 | place name | `Locations[CurrentLocation].Name` or "Wilderness" | derived, kept as read while the place is unchanged |
| 0x015 | 0x4F | comment | `LoadedGame.Comment`; the save dialog's text | named |
| 0x064 | 2 | `party-random-seed` | `Party.Seed` | named |
| 0x066 | 2 | 7 | — | constant (the loader skips it) |
| 0x068 | 8 | year, month, day, hour | `Date` | named |
| 0x070 | 6 | purse fl/gr/pf | `Party.Purse` | named |
| 0x076 | 4 | zero long | — | constant |
| 0x07A | 2 | `party-renown` | `Party.Fame` | named |
| 0x07C | 2 | `location-now` | `CurrentLocation` | named |
| 0x07E | 4 | `party-map-column`, `party-map-row` | `MapPosition` | named |
| 0x082 | 2 | `DS:A772` (card) | `CurrentCard` | named |
| 0x084 | 2 | `DS:E898` (card text state) | — | raw |
| 0x086 | 2 | `remembered-card` | `SavedCard` | named |
| 0x088 | 2 | `remembered-card-second` | `SavedCard2` | named |
| 0x08A | 2 | `earlier-screen` | `PreviousCard` | named |
| 0x08C | 6 | `DS:9072..9076` bank notes | `Party.BankNotes` | named |
| 0x092 | 2 | `DS:9078` philosopher's stone | `Party.PhilosophersStone` | named |
| 0x094 | 2 | `DS:A67C` hirelings | count of 0x43 events | derived, kept as read while the count is unchanged |
| 0x096 | 1 | `difficulty-setting` (bit 7: saved in a battle) | `Difficulty`, `ResumeBattle` | named; bit 7 set by a save in a battle, read as DS:9081 bit 0 |
| 0x097 | 2 | `DS:DB27` last battle place | `Battlefield.LastLocation` | named |
| 0x099 | 2 | `DS:DA34` cleared levels | `Battlefield.ClearedLevels` | named (the .BSV's copy wins on load, as in the original) |
| 0x09B | 6 | marching order (DS:C624) | `BattleFile` variables +0x1573 | written from the battle file's copy (one global) |
| 0x0A1 | 1 | `leader` | `Party.LeaderIndex` | named |
| 0x0A2 | 2 | `music-setting`, `sound-setting` | `LoadedGame.Music/SoundEffects` → `GameOptions` | named |
| 0x0A4 | 2 | `DS:A891` | `MapLeaveMode` | named |
| 0x0A6 | 1 | zero byte | — | constant |
| 0x0A7 | 8 | spare words (read and discarded) | not in the original: a Fixed game's bank standings, the marker "BK" and the Fugger's, the Medici's and the Hanse's (`SavedStandings`, FixBankStandingsSaved) | zeros in the original's saves and an Original game's |
| 0x0AF | 0x40 | spare words (read and discarded) | not in the original: the rules record of a game that is not Original ([below](#the-rules-record), `RulesRecord`) | zeros in the original's saves and an Original game's |
| 0x0EF | 2 | `party-headcount` | — | derived, kept as read while the slots are unchanged |
| 0x0F1 | 2 | character count | `Roster.Characters.Count` | named |
| 0x0F3 | 10 | party slots | `Roster.PartySlots` | named |
| 0x0FD | 20 | `member-shield-picture` (figure image per slot) | `Character.Image` of the slot | named; empty slots raw |
| 0x111 | 0x78 | `member-colours` per slot | `Character.ImagePalette` of the slot | named; empty slots raw |
| 0x189 | n × 0x22A | the roster's records | `Roster.Characters` (party slots: the same objects as `Party.Slots`) | see below |
| … | 2 + m × 0x30 | the events in slot order | `Events` (loaded into slots 0..m−1) | all 24 words named |
| … | 2 + 414 × 0x3A | the places | `Locations` | see below |
| … | rest | CACHE.TMP | `ItemStores` | the file's bytes, read and written as the original's stash-load / stash-store do |

Not in the file (as in the original): the random generator's state, the bankers' standings
(`DS:4BB6..4BBA`), the saintly-changes option, `city-record` and `city-description` (reread from
DARKLAND.CTY / DARKLAND.DSC at `location-now`). A load from inside a game carries them over from the
running game, as the original keeps its memory.

### The rules record

New in 1.2 (no original): the rules a game plays with (rules.preset, [SETTINGS.md](SETTINGS.md#the-rules-preset)) are kept in
the .SAV itself, at +0xAF, so a game without mods is one file and its rules travel with it (a copied file, a file a save
editor such as DKED changed: it leaves these bytes alone). `RulesRecord` writes and reads it:

| Offset | Size | Field |
|---|---|---|
| +0xAF | 2 | the marker "RL" |
| +0xB1 | 1 | the format, 1 |
| +0xB2 | 1 | the preset: 1 Original, 2 Fixed, 3 Restored, 4 Faithful (fixed numbers, not an order) |
| +0xB3 | 1 | n, the number of switch bits recorded (one more than the highest; 110 in 1.2) |
| +0xB4 | (n + 7) / 8 | the switches' states, on or off, each at its permanent bit (switches.csv's `bit`, [SWITCHES.md](faithfulness/SWITCHES.md)): bit b in byte b / 8, mask 1 << (b % 8) |
| then | 1 | the check byte: the low byte of the sum of the record's bytes before it |
| then | 1 | a Custom game only (since 1.3): the marker "H" of the switches set by hand |
| then | 1 | n again |
| then | (n + 7) / 8 | the switches set by hand (developer mode's `rule`, [SETTINGS.md](SETTINGS.md#developer-mode-sdl-host)), one bit each as above |
| then | 1 | its own check byte: the low byte of the sum of the bytes from "H" on |

The rest of the 64 bytes stays zero, but for the last two (+0xED) of a game on [a mod's map](#a-second-map). The list of switches set by hand comes after the record's check byte, which 1.2 reads as the
end of the record, so 1.2 loads a Custom game with its switches as played and shows its preset. A list that cannot be read (a
damaged byte) leaves the switches as recorded and the game shows its preset, with a notice. The record holds every switch's state as played, not its difference from the preset,
so a later version that changes what a preset turns on still plays the game as it was saved; a switch newer than the record
takes its preset's state, and a switch the record turns on that this version does not have is left out, and a notice says
the game goes on without it. A record holds at most 255 switch bits (n is one byte); past that a new format is needed, and
the program refuses to write a record that does not fit.

Loading: no marker (the original's save, one an earlier version wrote, a slot the original game saved over, an Original
game's): the game plays Original (and, with another preset chosen now and the settings screen there, a notice says where to switch it). A marker and a whole record: the recorded rules, whatever preset is chosen now
(a notice says so when they differ). A marker and a record that cannot be read (a damaged byte, a format or preset this
version does not know): the game plays Original, and a notice says the rules could not be read. Only the player's game
records its rules; the testers' faithful game (the replays, the headless host) writes zeros there as the original does.

A game with switches set by hand plays as **Custom** (shown as "Custom (Fixed, 2 switches set by hand)"): its preset and every switch as
played are recorded as for any game, so a later version's new switches reach it as they reach its preset, and the switches set by
hand keep their state.

A game's rules can be switched while it is played (the settings screen's row "Rules for this game", [ORIGINAL-VS-FIXED.md](ORIGINAL-VS-FIXED.md#changing-the-rules-of-a-game-you-are-playing)):
the game is converted (`RulesConversion`) and written again as a new save with the new record, and before that a copy of the game as it was
(`SaveFolder.SaveCopy`: the .SAV, the .BSV and, for a game with mods, the companion file) goes to the folder `rules-copies` inside the saves
folder, named `<slot>-<date>-<time>.SAV`. The game's list reads only the `.sav` files of the saves folder itself, as the original's search
does, so that folder is never listed and holds nothing the game loads by itself.

### Character record (0x22A)

Named: roster location +0x00 (the place the character was left), age +0x12, status +0x14, shield
letter +0x15, sex +0x17, missile type +0x22, Firewall strength (`CharmStrength`) +0x24, name
+0x25 (25), nickname +0x3E (to the weapon-potion byte), weapon potions +0x48, encumbrance +0x49,
armour types/qualities +0x4B/+0x4C/+0x4F/+0x50, weapon +0x51/+0x58, armour potions
(`BattleCharms`) +0x55, missile quality +0x5A, shield +0x5B/+0x5C, attributes +0x5D, maxima
+0x64, skills +0x6B, pack count +0x7E, saints +0x80 (bit `0x80 >> (s & 7)`), formulas +0x94
(bits 0..2 of the potion's byte), pack +0xAA (64 × {code, type, quality, count, weight}).

Raw (kept as read; zeros for characters made here): +0x02..+0x11 (battle position, destination,
range, orders), +0x16, +0x18..+0x21, +0x23, +0x4A, +0x4D/+0x4E, +0x52..+0x54, +0x56/+0x57,
+0x59, the top five bits of each formula byte, the pack entries past the count.

### Place record (0x3A)

Named: icon +0x00, x/y +0x04/+0x06, notice range +0x08, danger +0x0A, arrival and encounter cards
+0x0C/+0x0E, size +0x11, reputation +0x12, flags +0x14, local values +0x15..+0x17, cache handle
+0x18, mark +0x1A, recorded words +0x1C..+0x21, name +0x26 (20). Raw: +0x02, +0x10,
+0x22..+0x25 and the name's tail.

### CACHE.TMP

Byte 0 = 0x63, byte 1 = number of stores, the store h's offset at 2h, stores of a count byte and
{item word, quality, count}. Written as `stash-store(-1)` builds it: the 198-byte header of the
empty file, then the stores in handle order. The original has no limit: the 99th store's offset
overwrites store 1's first bytes, and its rewrite of a known store garbles any table of 128 bytes or more.

The game the player runs (`FixCacheStoreLimit`, `FixInnCacheRewrite`) writes the compact layout
instead, which the original reads, appends and rewrites with no loss: byte 0 = 124, byte 1 = the live
store count (at most 62), offsets (16-bit little-endian) at 2h, a 126-byte table, store 1 at 126,
the stores packed in handle order with nothing after the last, at most 127 entries a store, under
64 KiB. Stores no place refers to are dropped and the places' cache handles (+0x18) renumbered.

## The .BSV file

A 0x2A-byte header of block sizes, then PKWARE DCL imploded blocks: the battle variables
(0x1978 bytes, in `battle-store`'s order: `DS:907A`, `fighter-path-table`, … `column-order` at +0x1573,
`DS:D661` level count at +0x16E4, `DS:DA34` at +0x16F3 …), per level the floor image (0x33FC,
object functions as numbers 0..8), the .atv and the .enm data, then the work files `DS:1164` and
`DS:1162`. `BattleSaveFile` explodes and splits it; the levels' floors are `BattlefieldLevel`s.
The program holds it as `GameState.BattleFile` (Core, `BattleFile` / `BattleVariables`): a load
replaces it (a saved game without one keeps the running game's, as the restore returns at once), a
battle fought here writes it at its end (`TacticalBattle.WriteBattleFile`: variables, levels with
their object functions as numbers, activations, enemy kinds, terrain.fil, the loot file), and every
save writes it as the .BSV through the ported implode (the compressor's work area carries over from
save to save, as the original's buffer; the header words of blocks not written keep their values).
A program that has had no battle and no battle file writes zero variables.

Each of the 18 .BSV files of the player's folder is written back byte for byte by the reader and
writer (`EveryBattleFileIsWrittenBackByteForByte`); read into a game and saved again, a work file
that was saved empty comes back as missing (raw size -1), because the restore removes it.

### Saving and resuming in a battle

Save Game (Alt-S, the Game menu) is offered while DS:9920 is 1: a persistent battlefield (the main
loop's battles), not the keep's tile set, outside real combat. The save ends the members' running
modifiers, writes the battle file from the battle (DS:907A = 1), the .SAV with bit 7 of the
difficulty and the members' combatant records (position, destination, animation, attributes,
pack), then switches to the shown level again. A game saved in a battle is taken up inside it: the
main loop skips its card, the battle starts from the battle file (levels, activations, kinds, loot,
doors, the variables) with the party where it stood and the timers running; the orders are dropped,
the weapons readied again and the enemies of the fight saved are gone (records 5..12 are not in the
file, as in the original). Load Saved Game works in a battle and leaves it.

## Divergences

* Bytes the original's battle file holds from earlier activity of the session (the level
  loader's buffer in .enm records, per-combatant table bytes of earlier battles, the pointer shape,
  the cursor keys' state) are zeros for a battle fought here; the files of the player's folder keep
  theirs. The compressor's work area starts as zeros (the original's holds what other loads left);
  it only matters when a repetition search runs past the end of a block.
* A damaged battle file fails the load with the original's message ("EOF-..", "Corrupt file-..");
  the original returns to DOS.
* The "Saving Game" box of a save in a battle is drawn in the box's own colour (the original: 9).
* A party slot whose record has status 0 (DKSAVE40) is written; the original skips it, copies the
  following roster records one place late and leaves the file a record short.
* New texts are padded with zeros; the original writes stack bytes after them.
* The folder lists in name order (DOS: directory order); the pointer stays visible on an empty
  load screen (the original leaves it hidden); after "no" to Alt-Q on the load screen the button
  picture still draws (the original has freed it).
* From the start screen there is no city record before the load; a load outside a city past the
  cities' range uses the lazy city 0 where the original keeps the start-up city's record.

Reproduced on purpose: Alt-L empties the party slots and the events before the load screen, and
Esc there goes on with that game, in a battle at the card that led to it (`OriginalBehaviour.FixLoadScreenEscape`
fixes it: back to the game as it was, in a battle back to the battle, whose end alone reads the game's events back); a game
saved in this session is named in lower case (`DS:A680`) and can be deleted from the list (the
original compares the names case-sensitively); the wilderness `city-record` after a load is the
first 0x26E bytes of DARKLAND.CTY; the delete label is redrawn a pixel lower; stale row names
serve a delete on an empty list.

## The JSON snapshot

Removed. The original's format holds every part of the game the original keeps; the snapshot's
extra content (random generator state, bankers' standings, the working city record) is exactly
what the original does not save, and keeping a second format would mean keeping two mappings
in step. Saved games are inspected with `SaveFile` / `OriginalSaves` in tests.

## Modded games: the companion file

A game played with mods ([MODS.md](MODS.md)) is saved in the same format: a mod's new card (a number above 365) is never
written into the header; its `savesAs`, one of the game's cards, takes its place (`OriginalSaves.Write`, `savedCardOf`; any
other number above 365 becomes the map, 12), so the original game loads the file. Without mods every word is written as it is. `ModdedSaves` writes `DKSAVEn.MODS.JSON` beside it: the mods, the real card numbers of
+82, +86, +88, +8A and the SHA-256 of the .SAV (a companion file whose .SAV was replaced is ignored). One with a damaged part (cut
short, or a value of the wrong kind) is not used at all: the game loads as the plain saved game, and a line in the log names the part. Loaded without its
mods, the game goes on from the header's cards after a message naming them. Since 1.3 the companion file also holds the
game's quest journal (`journal`: the tellings the party heard, [QUESTS.md](QUESTS.md)), so a game played without mods writes one
too once its journal has an entry; such a file has no mods and does not mark the game as modded on the load screen. A game with
neither mods nor a journal writes no companion file, and the .SAV is the same either way.

A game saved while a later page of a mod's card waits for the player (any page but the first, and the first too after a battle) has `cardPage`: `mod` (whose
card it is), `card`, `page` (its id), `fought` (whether the card has fought: members who left the field come back at its end), `chosen` (the slot of the member chosen) and `item` (the
item last named). The card opens at that page again (`ModStates.PageShown`, `DataCard`); a page that is gone, or a card that is not the one the game is on, leaves the first.
When a mod's card has handed on to the card under it (`"next": "original"`), the entry speaks of that one, from its first page on: `mod` is the mod whose page waits,
the lower of two that change one card of the game, or `""` with an empty `page` for the game's own card. Loaded, the game goes on in that card at once, and what the
card above it did is not done again. If that mod is not played any more, or has no such card, the card on top opens at its first page.

### A second map

The original format has one world, so a game on [a map of a mod's own](MODS.md#a-map-of-your-own) is written in two halves. **The .SAV holds the game's own
lands**, as the party left them, with the party in the harbour it sailed from, on the date of today and with everything it carries
(`AsAtHome` shows the game so to the writer, and puts it back afterwards). Any program that reads the format reads an ordinary game. **The
companion file holds the maps** (`maps`, written by `MapSaves`), and the last two bytes of the header's spare room (+0xED) are "MP", so that
the .SAV alone can say that a file belongs to it. Whenever the companion file holds maps, also
for a game that is back at home, the .SAV is written last, after the .BSV and the companion file: if the disk is full by then, there is no saved game in the
list whose maps are missing. If it fills during the .SAV itself, a .SAV cut short can stay in the list; the companion file does not belong to
that one (its checksum differs), so it is refused as damaged or loads without its maps, and says so. (A game without maps is written as always, the .SAV first.)

| In `maps` | |
|---|---|
| `on` | where the party is: `map` (the full name), `name` and `place` for the load screen, `card`, `homeLeftOn`; `byShip` while the cards of a mod's arrival by ship run, `arrivalToCome` while the river pirates' card comes before them; in a battle also `battle` |
| `lands` | each map the party has been to, by its full name: `party` (where it stands or stood), `harbour` and `leftOn` (for the map the party is on: the harbour where the .SAV has it, and today), `places`, `events`, `characters`, `values` (the mods' own), `journal`, the last dungeon and castle, `field` (the last battle's level) |
| `moreEvents`, `moreBrews` | events of the party that found no room among the 300 of the log |

Two more things of the mods' own part speak of a map. A mod's `ahead` holds what its cards set for places of a map the party **has not been to yet**, by map, place and name, with `until` where it ends; the first step ashore takes it over.
A quest's destination on a map is written with its `map` and the place's `id` or the `square`, so a new version of the map does not move it. The place gone, the quest stays without a destination, and the log says so.

* **Only what differs from the mod's own files is written**, and every place goes by its `id` (one without by its kind and square, `mine@61,80`), so that a new
  version of the mod may add, move and reorder places. What belonged to a place that is gone is kept as it is for a version that has it again; if
  the party stood there it is put into the nearest city, and a notice says so. A place that has kept its `id` but is of another kind now is another place:
  what is known of the older kinds stays in its entry, in the list `was`.
* The file's `format` is 2 when it has `maps`, else 1 as before. An older Walpurgis does not use a file of format 2 and plays the .SAV.
* **Characters left on a map** are in the .SAV in the harbour the party last used for that map; the companion file knows where they wait.

A game that is marked but cannot go on there is played at home, and one notice says why: no companion file, a damaged one, one of a newer
version, one that belongs to another .SAV (files copied by hand), the mod not switched on, the map gone from the mod, the map not usable (also when the mod is
switched on but was refused; the log says why), or rules that cannot be read (`LeftAbroad`; the texts are `id:rw.save.map.…`). When the 1992 game has saved
over the file, the mark is gone, as that game writes zeros there: the save is then an ordinary game at home. The log says that the
companion file belongs to an earlier game, and a notice (`id:rw.save.saved-over`) that what the mods remembered is lost, and of which mods. It comes for any game
whose companion file held something only that file has (`ModdedLoad.SavedOver`), with a map or without. `maps` stays in every later save of that game, so the map comes back with the mod.
A battle on a map is not in the .SAV: its .BSV is the last one fought at home.

A mod's [new places](MODS.md#new-places) (numbered from 414 while the game runs) are never in the .SAV, which always holds the 414. A party
in one is written as standing on the map at its square (location −1, card 12), a character left there as in the nearest city. The companion file's
`newPlaces` says where the party stood and keeps each place's reputation, marks and events, by the place's id ([PLACES.md](PLACES.md));
a brew of a mod's potion begun there is among the events as its base's, and named beside them by the potion's id (`brews`), whatever number the
potion has when the game is loaded.
The things left there are in the `.SAV`'s item stores under a number no place of the game names, so the game without the mod never
shows them and drops that store when it next writes the stores. `newPlaces` therefore lists them too (`store`: each thing's `code`,
`quality` and `count`; for a mod's new item its id, `item`, and how many of them it is, `items`, when not all). Loaded with the mod, the
place takes its store (`cacheHandle`) back if it is still the same and nobody else's; otherwise the listed things go into a new one. A character left there (`characters`) is named by the roster's number, the city the `.SAV`
has them in and both names, and goes back only if still that person, still in that city and not in the party.
When a mod's event on a date runs there, `interrupted` has `"arrival": true`: the card to go back to is the one the place opens with, whatever
its number is when the game is loaded.

A game with mods that has been in a mod's dungeon ([MODS.md](MODS.md#dungeons)) also keeps there each such dungeon as the party left
it (`dungeons` in the mod's state: the battle file's parts, packed) and, when saved inside one, which card sent the party there
(`dungeon`). `DungeonSaves` writes them; the `.BSV` then names only the game's own enemies and items, so that the game loads it
without the mod: the party plays on and comes out at the card's `savesAs`.

A mod's [companions](MODS.md#companions) are hired members of the game: the `.SAV` holds the character and the event that ends the time (0x43), as for the village's headman. The game writes a
7 or a 9 into that event, by which it knows its own men again; a mod's companions have numbers from 100 up, each its own (a lower one in the companion file is not read). When the time is up the number goes into
a spare word of the event of the goodbye (0x47), where the game writes 0 for its own men. The mod's part of the companion file says whose is which
(`companions`), by the id in mod.json or the full name:

```
"companions": { "anna": 100, "Dietmar of Ulm": 101 },
"endedStates": { "summerFair": { "12": 12356198, "old-mill:mill": 12356198 } }
```

So a game goes on without the mod with a hired member whose time runs out, and the mod knows him or her again when it is back. A number that a mod left out of this game remembers is given to nobody else.
`endedStates` is for [city states by the calendar](MODS.md#city-states): where a card ended one before its day, and the hour it did, counted from the year 0 (here
14:00 on 10 July 1410). The span of days begun by then is over there, a later one is not. An entry is kept for good, as a span may last several years. Everything else of such a state follows from the date and is not saved.

Since 1.3.0-rc2 it also holds the **names the player typed** with a translation pack on (`names`; GitHub issue 20,
[LOCALISATION.md](LOCALISATION.md#party-names-and-typing)): a name with letters the record cannot hold (a Cyrillic name) is
saved in the .SAV as its Latin stand-in, a readable transliteration cut to the original name box's 23 letters (9 for the
short name), and the companion file keeps it as typed:

```
"names": [ { "savedAs": "Ivan Petrov", "shortSavedAs": "Vanya", "name": "Иван Петров", "short": "Ваня" } ]
```

`savedAs` and `shortSavedAs` are the names the character's record in the .SAV holds, `name` and `short` the names as typed (either
left out when it was not typed). A typed Latin name is kept too, so the game knows not to translate it. On load an entry goes to the
characters whose record still holds both saved names, and each typed name only while the record still holds it or its stand-in: a
save the 1992 game wrote again is another file (its SHA-256), so the companion file is ignored and the .SAV's names are shown. Like a
journal, `names` makes a game without mods write a companion file that does not mark it as modded. The .SAV is byte for byte the
same as without the typed names, so the 1992 game and an older Walpurgis load it and show the stand-ins. Only the player's game
keeps typed names (`GameUi.TypedNames`): the headless host (unless its step `typednames`), the oracles and the tests do not, as
with the journal. The companion holds no rules: a modded game's rules are in its .SAV like any other's ([the rules
record](#the-rules-record)). A development build before 1.2 wrote a `rules` object into it for a while; no release ever
shipped a companion file with `rules`, so a stale one is ignored: it is not read, and the game's rules come from its .SAV.

## Tests

* `RulesRecordTests` and `BankStandingsSaveTests` (Persistence.Tests): a Fixed and a Restored game round trip with their
  rules in the .SAV and no companion file; the record's bytes; an Original game's zeros; the original's format reads the
  save unchanged and saves it back with zeros; a slot the original saved over, a broken record (a bit, the check byte, a
  preset, a format), a save editor's change elsewhere, a switch newer than the record and one this version lacks; the
  standings before the record. `RcPlayTests` (Battles.Tests): the record through the player's game loop, and the notice of
  an unreadable record.
* `MapSaveTests` (Cards.Tests): a game on a mod's map there and back, in a battle too; the .SAV read as a plain game; every reason to be at home instead; a map
  its author has changed; a hundred random journeys. `ModMapPlayTests` (Battles.Tests): the same in the program itself.
* `ModCardTests` (Cards.Tests): the companion file written, read back with and without the mod, ignored when stale or
  broken, deleted with its save; no card above 365 in a modded .SAV; a Classic save unchanged.
* `TypedNameSaveTests` (Persistence.Tests): the stand-ins; typed names in the companion file's `names` with the .SAV the same
  as without them, back on load; a record renamed since keeps its own name; a broken entry left out.
* `OriginalSaveTests` (Persistence.Tests): every .SAV of the player's folder (copied to a
  temporary folder) through `SaveFile` and through `OriginalSaves.Read`/`Write` byte for byte,
  with its .BSV; every .BSV explodes and agrees with its header; header fields of DKSAVE12; a
  record's fields and its kept bytes; event words; the cache layout; a new game in the original's
  layout and back; a character left at an inn; a saved game without a battle file keeps the program's; every battle file written back byte for byte;
  the wilderness and village city records.
* `LoadScreenTests` (Battles.Tests, on the game files): the EXE's button texts; down, delete and
  load pick the right files; the game being played cannot be deleted; the save dialog's next free
  name, comment and battle file; Esc saves nothing.
* `OriginalSaveGameTests` (Cards.Tests): DKSAVE12, DKSAVE18 and Dksave21 load, their card runs
  through the card dispatcher, and the game saves and loads again.
* `BattleSaveTests` (Battles.Tests): battles on a city, a mine and the Templar fortress are saved
  inside (Alt-S's steps), read back and taken up: the battle stands as saved and, saved again, writes
  the same battle file but for the orders and the two timers the start sets; the castles' keep tiles
  never offer the save; every level of the player's battle files goes through the .enm and object
  conversions unchanged. `ImplodeOracleTests` (Oracle.Tests): the compressor and decompressor
  against the original's code (Corpus/implode.json, tools/oracle/build_implode_corpus.py).

Tests that need the player's files pass vacuously without them (DARKLANDS_DIR, or the "game"
key of the git-ignored local/paths.json).
