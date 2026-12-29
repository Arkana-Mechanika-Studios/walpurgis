# The quest screen

Darklands gives its tasks in the cards' words and keeps no list of them: a player who forgets who asked for what has to
remember, or to write it down. Since 1.3 the **Comfort** interface ([SETTINGS.md](SETTINGS.md), "The Interface switch") has a
quest screen that keeps those words for you: the party's journal, drawn as an open book. It holds what the party has heard, in
the words the cards used, and it never changes what the game does.

## Opening it

* **Alt-J**, wherever Alt-T opens the settings screen: on the map, in a city, at a card, in a battle.
* **Quests**, the last line of the **Party** menu.

The game stands still while the screen is open (its clock, its sound), as for the settings screen. With the **Classic**
interface the Party menu is the 1992 one and Alt-J does nothing.

## What it shows

The book covers the whole screen. Its left page lists the quests in four groups, the newest first in each:

* **Tasks**: what someone asked of the party and still waits for: a robber knight to deal with, an item to find, the Wild Hunt
  once it has begun.
* **Rumours**: what the party has heard of but nobody asked for: a dragon, trouble at a mine, unrest in a city, a witches'
  sabbat.
* **Rewards waiting**: a task done whose reward the giver still holds.
* **Done**: what is over, by the party's hand or the game's.

A long name wraps onto a second line; a red ribbon in the margin marks the quest chosen. A quest the game let lapse is in
grey in Done, with the word *lapsed* after it.

Choose a quest with ↑ / ↓ or a click on it, and the right page shows its name and what the party was told of it, the newest
first, each under where it was heard ("Heard in Erfurt") with the date after it, smaller and in grey. The first telling opens
with the cards' illuminated capital, as a card's text does. Page Up / Page Down turn a long page (or a click on the red **^** at
its head or **v** at its foot); Tab, or a click on the page, gives ↑ / ↓ to the page, a line at a time, and back (the ribbon moves
beside the page); Home / End go to the first or last. Esc, Alt-J or a click on **Close** closes the screen. The keys are written at
the foot of the left page.

A few things on purpose:

* **Nothing the party has not heard.** The screen names no place, no knight and no night the cards did not name, and it never
  shows a time limit the game keeps to itself.
* **A quest moves on by itself, as the game's own records do.** When a task is done its reward appears under Rewards waiting;
  when the reward is collected it moves to Done. When the game lets a task or a reward lapse, the entry moves to Done with a
  plain line ("This task has lapsed."); a sabbat moves to Done after its night.
* **Hearing it again adds to it.** A card that tells of a quest again adds its words to that quest's page; the same words twice
  in a row are kept once. When a quest that is over comes again (a new robber knight in the same castle for the same patron, a second
  dragon in the same lair, new trouble at the same mine) and the party hears of it, its page is opened again, the old words before the new.
* **Two givers, two entries.** When two people ask the party about the same robber knight, each task is its own entry.
* **Town trouble is not a quest**, and a city's unrest is listed only from the travellers' news.

## Another language

The words are kept with what is needed to tell them again: the card and its text, the passages it showed, and the names and
places it filled in. After a switch to another language pack the pages are drawn again in that language, the names and places
as the pack writes them. When that cannot be done (the pack has no such text, or a name no longer reads), the words stay as they
were read.

## Saved games

The journal is kept beside the saved game, in its companion file (`DKSAVEn.MODS.JSON`, [SAVES.md](SAVES.md)); the `.SAV` itself is
the original's format and does not change. The journal is recorded in every game you play, Classic too, so switching to Comfort
later shows what the party heard before. A companion file that holds only a journal does not mark the game as modded on the load
screen.

**A game saved before 1.3** (or one whose companion file was lost) has no journal. When the quest screen opens, the tasks and
waiting rewards the game's own records hold are told again from their offers, on a copy of the game, and marked **Recovered from
the saved game**. A waiting reward whose offer cannot be told again in full gets a plain line instead ("The ring was found; the
reward waits in Erfurt."). Rumours are not recovered: they appear once the party hears them again.

**A game saved in a battle by 1.3.0-rc2** has all its quests under Done, by a mistake of that version. Loading it opens
each one again whose record is still in the game ([FIXED.md](FIXED.md#quests-moved-to-done-by-a-battle)).

## Mods

A mod's quests ([MODS.md](MODS.md)) are listed in the same groups, with the mod's name after the title: active ones under
Tasks with the days left when they have a deadline, the others under Done with how they ended. Their pages show the journal entry
reached, and the earlier ones in a paler ink. A mod not loaded now is not listed.

When the mod gives its quest [details](MODS.md#quest-details), the page also says who gave it and where, where it leads and the
promised reward (a mod may keep the reward off the page until it is paid). Such a quest, done but with its reward still to be
fetched, is listed under Rewards waiting; once a card has paid it, the page says what was paid.

## For translators

The screen's own words have ids `id:rw.quests.*` (title, groups, headings, the lapsed lines, the mod quest lines). A heading
names the place only (`id:rw.quests.heard-in`, `$place`); the date is shown after it, apart, written by `id:rw.quests.date` from
`$day`, `$month` (the month's name) and `$year`. `id:rw.quests.lapsed` is one short word after a lapsed quest's name in the list
(the line is narrow). `$count` in `id:rw.quests.mod.days-left` is a whole number. The ids `id:rw.quests.word.*` are the words a mod's
quest puts into a card's text (`someone`, `a place`, `the road near Ulm`, the parts of a reward, a spot on the map: `word.spot*`, with the way it lies in `word.way-*`): short, and able to stand in the
middle of a sentence. A reward is told as "3 florins, two lanterns and a better name in Ulm": one thing by `word.item`, several by
`word.items` (an alchemist's stuffs by `word.measure` and `word.measures`), the parts joined by `word.list` and the last by `word.and`. The keys' line (`id:rw.quests.keys`) has two
lines at the left page's foot. A quest's own words are the cards' and the mods', translated with them.

## Faithfulness

The screen and the journal only read: the game's state, its random numbers and its saved games are the same with or without
them. The tests compare a played offer with recording on and off byte for byte, and every replay of the original's recordings
was played with the journal recorded and agreed with the original.
