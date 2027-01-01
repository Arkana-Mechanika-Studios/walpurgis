Walpurgis 1.3 opens the game to mods. A mod can now add cards, change the game's items, cities, places, enemies,
formulae and saints, add new places, items, enemy types, saints and potions, tell a whole storyline with quests, bring
a second map to sail to, and redraw enemies for the battles; the launcher's new **Mods** tab ticks and orders them. Picture packs can redraw the travel
map, its tiles and the traveller. 1.3 fixes **28 more of the 1992 game's bugs**, almost all of them in battles: 21 in
the **Fixed** rules, and 7 that damage a game or stop it in every rule set; mistakes of our own program are mended
too. And the program has a new name: **Walpurgis, a
native engine for Darklands** (below, "A new name").

**Your saved games work at once.** They stay in the game's own `SAVES` folder (in your GOG or Steam Darklands folder),
which every version shares, so 1.3 finds them wherever you unzip it, and a game saved with 1.2 loads with the rules it
was saved with. **Your settings carry over** when you unzip 1.3 over your 1.2 folder; in a new folder 1.3 starts with
its defaults. The only thing copied is the old program's folder in AppData, where it kept the settings when its own
folder could not be written and the saves when the game folder could not be; nothing is moved or deleted (below).

**Mods are new, and their format is in beta.** The mod format of 1.3 (the "spec 1") is provisional: a mod made now may
need a change before the format is final. A game played with a gameplay mod is a *modded* game: its saved games are
marked and stay loadable without the mod and by the 1992 game. Without a mod, nothing of this is used and the game plays
as before.

**You need your own copy of Darklands** (for example the GOG or Steam release, the English version 483.07). Nothing from
the game is included.

## What's new

### Mods

- **The launcher's Mods tab** lists every mod in the `mods` folders, the ticked ones first in the order they are played.
  Tick a mod with a click, Enter or Space; move it with its small arrows or Alt+↑ / Alt+↓. Each line says whether the mod
  is **gameplay** (it changes how the game plays) or **cosmetic** (only pictures, sound or text), and in red why the game
  would not play it. **Drop a mod's zip on the launcher**: it is checked, copied into `mods` and ticked. **Open mods
  folder…** and **Remove old copies** are under the list. Command line: `--mod <name>` (once per mod), `--no-mods`.
- **What a mod can do** (the guides: `docs/MODS.md` beside the program, and the modding guides in `Workshop/docs/modding`):
  - add new cards and replace the game's own, with their own pictures (any size, sharp at the window's size), music and
    sounds;
  - change fields of the game's **items, cities, places, enemies, formulae and saints** (a price, a shop's wares, an
    enemy's strength), without writing a card;
  - add **new items, enemy types, saints and potions** (a new saint may have help of its own, built from the game
    saints' blocks with its own numbers and conditions), give a card skill tests, standing and fame, keep its own state
    (flags, counters, dates) in the saved game, and run **quests**, each with a giver, a
    destination (one place, an empty spot on the map, or a random one that is near, medium or far), a reward and a deadline if the mod wants them;
    a new item says what it is (a trinket, a weapon of a
    category, armour …), a new weapon or armour fights with numbers of its own, and shops can sell new items, the same
    on every visit of a game, without changing the game's own stock; when every pack is full, a card can lead to a page that says
    so instead of losing the gift;
  - meet the party with its own **encounters** on the road and add lines to the game's menus (21 places, from the city
    gate and the market to the castles; as many lines as hold, in pages when they are many), in every city or in one only;
  - put **new places** on the travel map: a village, a castle, a cave, a ruin or a town made of the mod's cards, which may come and go with
    the story. Games already under way get them too; the 92 cities stay as they are, and the game's own quests never lead to a mod's place;
  - bring a card up at a spot of the travel map, once or again after some days, with a mark on the map if the mod wants one, also at the spot a quest leads to;
  - start a card by itself on a day of the year, a saint's day or around Easter, some days after a choice or a quest's start, or
    when a quest's deadline passes; a stay at an inn ends on that day;
  - change a **city or a village for a time** (a siege, a fair, a plague of its own): what the game's cards see there, prices, closed
    shops, menus with lines left out and other words or pictures, and a card on arriving; all is as before when it ends;
  - let **somebody join the party for a time**, with a name, a figure and abilities of the mod's choice, and ask whether he or she is still there;
  - give the party **a saint's help** without a prayer, a game saint's or one of its own making;
  - have a city's state come **by the calendar**, from one day to another, every year, or once and then for several years if wanted;
  - put a city under **its other lord**, as after a rising, or under one the mod names;
  - bring **a second map**: a land of its own with cities, villages, castles and a coast, to which the party sails from a harbour of the game or walks over a border, or where a
    new game begins. The game's quests and its main story can run there too, each land with a story of its own; the mod's cards name both lands,
    open a passage when their story wants it, take the party over the sea, and meet it as it comes ashore. A village there that a mod's story
    needs is not lost: the dragon does not burn it, nor does a brew that explodes at its inn, and no witch cult holds it. F6 shows the land the party is in. At its edge the
    land is drawn as if it went on, so that a sea does not end in a strip of meadow. It may have a look of its own, with tiles by the mod for as many kinds of land
    as its author draws, the seasons too; the rest is the game's. The game's own lands stay as they are, and a saved game loaded without the mod has the party in the harbour it sailed from.
    When the 1992 game has saved over a game played with mods, a notice says that what the mods remembered is lost;
  - remember **up to 256 values** of its own in a game;
  - send the party into **castles and mines of its own**, built by the game's own builders, with the mod's foes, leader, treasure
    and an object to find; what the party did there stays done, and the game can be saved inside whenever no fight is going on
    (the game's own castles keep the original's rule);
  - fight **battles** from its cards, and **draw enemy types anew** for the battles over the game's animations;
  - be translated: a mod's texts have their own keys, and a language pack can carry them.
- **Mods together.** A mod can require another or load after it; two mods that change the same card or field conflict,
  and the later one is not played unless it names the earlier. The launcher, the Workshop and `--check-mod` give the same
  check before the game starts. Two mods made separately whose new cards have the same numbers play together.
  A mod may also name a card by its name instead of its number, another mod's card too (`"wayside-shrine:$Shrin00"`), and a new card no
  longer has to say which of the game's cards a saved game names in its place: without one, it is the travel map (suggested by senner007,
  [issue 21](https://github.com/Arkana-Mechanika-Studios/walpurgis/issues/21)).
- **Packs as mods.** A picture or sound pack put in `mods` is a cosmetic mod: ticked and ordered on the Mods tab, several
  at once, the later one winning a picture or a sound. Only one language and one set of fonts play at a time.
- **Zipped mods** (`<id>-<version>.zip`) play as they are: they are checked and unpacked once.
- **Saved games of a modded game** stay in the original format. A companion file beside the `.SAV` names the mods, their
  versions and what they changed; loaded without a mod, the game says which one is missing and goes on from the game's
  own cards. With the mod back, its items and the brews of its potions are back too. A modded save is marked in the load screen when the screens are drawn clean.
- **Mod pictures: Full or Matched** (launcher, Advanced tab; `display.modPictures`): a mod's large card pictures drawn
  sharp at the window's size (Full, the default), or only the 320x200 picture in the game's own look (Matched).
- **Developer mode, for making mods** (the box on the Mods tab, `dev.mode` or `--dev`; off by default): the inspector
  (hold F9) shows what drew the pixel under the pointer, `reload` in the console (F11) reads a cosmetic mod's files again
  without a restart, and `rule <switch> on|off` sets one rule by hand. A game with a rule set by hand plays as
  **Custom** ("Custom (Fixed, 1 switch set by hand)"), and its saves remember it.
- **The new storyline parts are fresh.** Quest details, cards at a spot on the map or on a date, city states, new places,
  dungeons, companions and second maps were tested automatically, and hardly by hand yet. If you make or play a mod with them, please tell us how it went.
- **Six example mods** come with the Workshop, in `Workshop/examples`: **the Grey Keep** (a small storyline from the first
  card to the last, begun by a clerk in the crafts quarter of Ulm: a letter to deliver, a forester to find, two cities under siege and a
  robber captain in his castle), **the wayside shrine** (an old pilgrim's shrine
  on the road before a city's gate: new cards with their own picture and sound, a saint of the roads with help of his own,
  and a pilgrim's staff that some shops sell by chance), **dearer roads** (travelling gear costs
  more, and one city's merchant and tinker keep better wares), **a tougher band** (the road's bandits and seven foes like
  them are tougher), **a cheaper brew and St. Edward's day** (a formula and a saint's feast day changed) and **the moved
  village** (a village moved three squares east, for new games). Open one on the Workshop's start page: it makes a copy in your
  `mods` folder. If you copy one by hand, name its folder after the mod's id: `example-mod-grey-keep` becomes `mods/grey-keep`.

### The travel map in picture packs

- **A picture pack can redraw the travel map:** its terrain tiles, the place icons, the party, the strip above the map
  and the clock, at a tile size of its own (from 8x6 up to 260x184 instead of the original 16x12), with season pictures
  (winter, spring, the autumn steps) or the original's season colours. Travel, encounters and saved games are the same
  with any pack: only the picture changes. Details: `docs/PACKS.md`, "The travel map".
- **Travel art** (optional, with a pack that carries it): taller terrain pictures that rise from their cells, a traveller
  that moves smoothly over the map, and a soft shadow under it. Three settings turn each off (`display.naturalTerrain`,
  `display.smoothTravel`, `display.travellerShadow`; `--no-natural-terrain`, `--no-smooth-travel`,
  `--no-traveller-shadow`). They change only the window: the game plays the same. The format is in `docs/PACKS.md`
  ("Travel art"); a small example pack is in the project's repository (`docs/travel-art-example`), not in the release.
- **Terrain layering** (optional, off by default: `display.terrainLayering`, `--terrain-layering`): with a pack whose
  taller pictures also carry foreground masks, the traveller walks *behind* a tree, a ridge or a roof instead of over it.
  A resting party fades into full view after a moment, so it is never lost on the map. It needs the taller terrain and the
  smooth traveller, changes only the window, and draws exactly as before without such a pack. The mask format is in
  `docs/PACKS.md` ("Terrain layering").

### Fixed: what changed

Fixed now mends **92 places** where the 1992 game does not do what its own texts, the manual or the clue book say: **20
more** than in 1.2 (21 bugs: one of them mends two), in **19 new entries** of [the list of fixes](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/FIXED.md).
Each entry says what the 1992 game does, why that is wrong, what happens now and where
to see it. Original keeps the 1992 behaviour for all of these.

**Battles (17 new entries, 24 in all)**
- Heavy blows in quick succession no longer heal, and a lock is picked with the best lock picks the picker carries.
- **Dissolve Lock** needs the Eater-Water, and works on the member's own lock.
- No more "rapid fire" with Flee: a shooter told to flee in the middle of aiming no longer fires his missiles at his hand
  weapon's rate.
- Doors no longer open by themselves in a fight, and a door the party opened or shut stays so while the enemies plan
  their way; an enemy caster throws his spells only at those he sees.
- A member on another floor no longer wakes hidden enemies, a member rejoining the party no longer makes its foes
  vanish, and a fallen leader no longer goes down the stairs by himself.
- Group and Single file come back after a member has left by the way out; a party moving in group mode lines up facing
  where it went; a fighter who finds a new way takes it from its first step.
- The relics of the Templars' monastery and of the mines are as good as the relics themselves; a castle corridor's wall
  decoration is on the corridor; throwing the last javelin trains Thrown Weapons, not Edged Weapons.

**Potions and saints (1 new entry)**
- Strongedge and Great Power no longer blunt a sharp weapon: the potion's penetration adds to the weapon's.

**The load screen**
- **Esc on the load screen in a battle** goes back to the battle. From 1.2.0 to 1.3.0-rc2 the party stood before the battle again and the
  game had lost its tasks, rewards, brews and closed gates for good, by a mistake of ours. A game saved after that cannot be
  mended: go back to one saved before.

**Party creation (1 new entry)**
- No more free starting kits: on the party creation menu the character sheet no longer gives items to another member, so a
  member can no longer give their kit away, leave the party and come back with it again. After Begin the Adventure giving
  works as always.

### In every rule set: saved games and the program

These mend bugs that damage a game, lose items or stop it, and our own mistakes. They are fixed in every rule set,
Original included. The testers' exact mode keeps only the 1992 game's own bugs.

- **A wave of reinforcements arrives on the party's level**, not on another member's floor, where an enemy could land
  inside a wall and the battle never end.
- **More than 255 equal items in a loot pile** are kept: the count no longer wraps round and loses arrows or bolts.
- **A castle attack that froze the game** now begins in the gate room.
- **Greeting a robber knight's men** after losing a battle to the knight at his castle no longer ends the program.
- **Spare armour** sharing a line with the piece being worn keeps its quality, and is no longer thrown away with it (two bugs).
- **A battle saved after its master fell** still ends with the victory when it is loaded.
- **A window larger than the screen** opens at the largest scale that fits, whole and centred; the setting is kept.
- **A mod's place with a picture of its own on the plain** showed the game's icon of its kind behind the picture wherever that was see-through.
  Now the ground shows there.
- **A burnt village on the map:** the travel map shows a place as it is now each time the party comes back to it (a
  burnt village, a closed mine), as the 1992 game does. Our program laid the icons only once per start. Wrong since 0.9.0.
- **Quests moved to Done by a battle** (rc2): saving in a battle, or opening the quest screen there, put every open quest
  under Done in the journal. The quests themselves went on. Such a saved game is put right when you load it.
- **A quest that came again stayed under Done** (rc2): a second dragon in the same lair, or the same patron's new task about the
  same castle, is open in the journal again when the party hears of it.
- **The witches' altar in the dragon's land:** if the witches near the dragon's lair had carried the party off to be sacrificed,
  breaking their altar, or a saint's lightning there, ended the program with an error. Now the game goes on. Wrong since 0.9.0.
- **The date in the Comfort list of saved games** is whole: the last digit of a wide one was cut. Wrong since 1.1.0.
- **The load screen opened in a battle** shows the pointer, as in the 1992 game. It had none since 0.9.0.
- **With mods, a game saved in a battle** (the first two release candidates) lost what had happened at a mod's new places, and wrote a brew of a mod's
  potion with a number the 1992 game does not know. Both are kept now.
- **With mods, a game saved on a later page of a card**, after a battle for example, opens at that page again, and what the card did before is not
  done twice. The first two release candidates began the card anew.
- **With mods, a card met on the road that led into a town** ended the program when no town was near (the first two release candidates). Now the party
  goes back to the map, and the check of the mod tells its author.

### Restored

- **A prayer on the saint's own day** gives back half of the Divine Favor offered, as the manual and the clue book
  promise; the 1992 game never did ([how to see it](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/restored/saint-day-refund.md)).
  Restored now holds **5** things of the **96** the restoration register lists (5 built, 14 candidates, 61 need research,
  4 wait for something, 9 rejected for now, 3 fixed elsewhere). Original and Fixed are unchanged.

### The quest screen

- **Quests** (Comfort interface): Alt-J, or the last line of the Party menu, opens the party's journal, drawn as an open
  book: the tasks, rumours, waiting rewards and finished quests the party has heard of on the left page, and the chosen one's
  tellings on the right, in the cards' own words with where and when they were heard. It
  shows only what the party was told, moves a quest on as the game's records do, keeps its words through a change of language,
  and lists the mods' quests with the mod's name. Games saved before 1.3 have their tasks and waiting rewards told again from
  their offers. It changes nothing the game does ([how it works](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/QUESTS.md)).
- **For translators:** its texts have ids `id:rw.quests.*`.

### The launcher and the program

- **One program to start:** `Walpurgis Launcher.exe` is gone, as antivirus programs could take it for a threat: it was a
  tiny program that only started another one. `Walpurgis.exe` now opens the launcher itself, with the same settings, and Play starts
  the game. Tick **Skip this screen next time** to go straight to the game; hold **Shift** as the program starts to see
  the launcher again. On Linux, `Walpurgis` does the same, and the `Walpurgis-Launcher` script stays.
- **Music and Sound effects volumes**, as a player asked on the Discord: on the settings screen in the game (Alt-T, the
  row Sound volumes), two bars from 0 to 100 %, saved with the settings. The game and its sound stand still while the
  screen is open, so you hear the new volumes as it closes. Music is the game's pieces; sound effects are the battle's
  sounds, the opening's sounds and the ending's speech (an audio pack's and the mods' sounds follow them too). They change
  only what you hear: the game, its timing and its replays are the same, and at 100 % the sound is exactly as before.
- **For translators:** the row Sound volumes and its page are translatable. Their texts have ids `id:rw.settings.row.volumes`,
  `id:rw.settings.volumes.*` and `id:rw.settings.back`; `$music`, `$effects` and `$percent` are whole numbers from 0 to
  100, written without the % sign. The pack check and the Workshop's width bar measure them too.
- **The Advanced tab** has the **Mod pictures** row; the third tab is **Mods** (above).
- **Problem reports and logs** are named `walpurgis-report-…zip` and `walpurgis-…log`; those of 1.2 are kept and pruned
  with them.
- **Linux is tested;** the Steam Deck still needs testers.
- **The party creation menu is sharp with a font pack:** its labels, and those of the character generator and the inn's
  roster, were blocky pixels with TrueType fonts (HD fonts or a translation's own) ([GitHub issue 20](https://github.com/Arkana-Mechanika-Studios/walpurgis/issues/20), reported by Luger-git).
- **Letters no longer vanish beside the pointer with a font pack:** a letter the pointer only partly covered could disappear
  completely with TrueType fonts ([GitHub issue 20](https://github.com/Arkana-Mechanika-Studios/walpurgis/issues/20), reported by Luger-git).
- **No faint menu lines over a card's picture with a font pack:** with TrueType fonts, letters of the menu could be seen over some
  pictures before the picture darkens ([GitHub issue 20](https://github.com/Arkana-Mechanika-Studios/walpurgis/issues/20), reported by Luger-git).
- **A drop shadow for a font pack's letters**, off by default: the launcher's Text shadow row (Advanced tab) puts a soft
  shadow under them, for text over a busy picture ([GitHub issue 20](https://github.com/Arkana-Mechanika-Studios/walpurgis/issues/20), asked for by Luger-git).
- **For translators:** the pack check warns when card texts with an amount (`$Money`) are translated but the money words
  (`id:rw.money.*`) are not, which left the coins in English ([GitHub issue 20](https://github.com/Arkana-Mechanika-Studios/walpurgis/issues/20), reported by Luger-git).
- **The hot keys work with any keyboard layout:** with a Russian or Greek layout a letter or digit key now gives the menu's
  English letter or digit of its place, Alt keys too; before, such keys did nothing ([GitHub issue 20](https://github.com/Arkana-Mechanika-Studios/walpurgis/issues/20), reported by Luger-git).
- **For translators: the four Quickstart members' names are translated** from the keys the translator's template already
  offered, while a member still has the English name; a name the player typed never is ([GitHub issue 20](https://github.com/Arkana-Mechanika-Studios/walpurgis/issues/20), reported by Luger-git).
- **Names in your own alphabet:** with a translation pack, the character generator takes a name typed in Cyrillic (or any
  letters the pack's fonts draw) and the game shows it everywhere. The saved game keeps a Latin spelling (Ivan Petrov) for the
  1992 game and older versions, and the name as typed beside it ([GitHub issue 20](https://github.com/Arkana-Mechanika-Studios/walpurgis/issues/20), reported by Luger-git).

## A new name: Walpurgis

From 1.3 the program is called **Walpurgis, a native engine for Darklands**, and the modding and translation tool is
**Walpurgis Workshop**. It is the same program, made by the same people, and it plays the same game: your saved games,
your settings, your packs and your mods carry over. The name **the Darklands Restoration Project** stays with the
research around the game: the FAQ, the file formats, Bugs & Oddities and the history series.

**What has a new name**

| Before (1.2) | Now (1.3) |
|---|---|
| `DarklandsRP.exe` and `DarklandsRP Launcher.exe` (Linux `DarklandsRP`, `DarklandsRP-Launcher`) | `Walpurgis.exe`, one program for both (Linux `Walpurgis`, `Walpurgis-Launcher`) |
| `DarklandsWorkshop.exe` (in the `Workshop` folder) | `WalpurgisWorkshop.exe` |
| the downloads `DarklandsRP-1.2.0-win-x64.zip`, `DarklandsWorkshop-…` | `Walpurgis-1.3.0-win-x64.zip`, `WalpurgisWorkshop-1.3.0-beta.3-win-x64.zip` (and the Linux `.tar.gz`) |
| the settings file `darklands.settings.json` | `walpurgis.settings.json` |
| your folder `%APPDATA%\DarklandsRestoration` (Linux `~/.config/DarklandsRestoration`) | `%APPDATA%\Walpurgis` (Linux `~/.config/Walpurgis`) |
| the Workshop's folder `DarklandsWorkshop` | `WalpurgisWorkshop` |
| the window title "Darklands Restoration Project 1.2.0" | "Walpurgis 1.3.0" |

**What moves by itself, on the first start of 1.3**

- **A settings file next to the program** (the usual case: you unpacked 1.3 over your 1.2 folder) is **renamed** from
  `darklands.settings.json` to `walpurgis.settings.json`. If both are there, the new one is used and the old one is left
  alone.
- **Your folder in AppData** (`%APPDATA%\DarklandsRestoration`: the settings file when the program's folder could not be
  written, the saves when the game folder could not be written, the problem reports and the logs) is **copied** to
  `%APPDATA%\Walpurgis`, the settings file under its new name. It is only copied, never moved or deleted: the old folder
  stays exactly as it was. Nothing is ever written over: if `%APPDATA%\Walpurgis` already holds something, nothing is
  copied.
- **The Workshop's data** is copied the same way, from `DarklandsWorkshop` to `WalpurgisWorkshop`; its `workshop-data`
  folder next to the program keeps its name.
- Each of these says so in one line, in the console and in the session log (`logs` beside the settings file).

**What stays as it was**

- Your **saved games** in the game folder's `SAVES`: the same files, in the same place, shared with the 1992 game as
  before.
- Your **packs** (`packs`), **mods** (`mods`), **MT-32 ROMs** and **SoundFonts**: nothing in them names the program.
- The **environment variables** (`DARKLANDS_DIR`, `DARKLANDS_AUDIO_PACK` and the others) and the file formats keep their
  names.
- The icon, the website's address and the Discord.

**Good to know**

- If you unpack 1.3 over your 1.2 folder, the 1.2 program files (`DarklandsRP.exe`, `DarklandsRP Launcher.exe`, and in
  `Workshop` the old `DarklandsWorkshop.exe`) stay beside the new ones. Start `Walpurgis.exe`; you can delete the old
  files. The same goes for the `Walpurgis Launcher.exe` of the first two release
  candidates of 1.3.0.
- **Going back to 1.2 in the same folder** starts 1.2 with its **default settings**: 1.2 looks only for
  `darklands.settings.json`, which 1.3 renamed. Your saved games are not affected. (A 1.2 that keeps its settings in
  `%APPDATA%\DarklandsRestoration` still finds them there, since that folder is left as it was.)
- On Linux, run `./install-desktop-entries` again: it replaces the 1.2 menu entries with the Walpurgis ones.
- Old links to the GitHub repository keep working.

## The Walpurgis Workshop (beta)

Version **1.3.0-beta.3**, in this release's files (below). It stays in beta. It plays with the game 1.3.0 or later: its
**Try in the game** starts the game with options a 1.2 game does not know. With an older game beside it, it says so and
why, and which release to download, instead of starting a game that would quit at once. It cannot tell
the release candidates of 1.3.0 apart: take the Workshop and the game of the same release together.

- **One window for a mod.** The start page has two doors, **Make a mod** and **Translate the game**. **New mod…** asks
  the mod's name and makes its folder in the game's `mods` folder; **About** edits its name, version, description, authors
  and licence. A mod opens in one window with a sidebar of its parts (its cards, quests, encounters and city states; its new places,
  items, saints, enemy types and potions; its changes to the game; its pictures and sounds), fields under plain labels with their
  help on hover, **Undo** (Ctrl+Z, Ctrl+Y) and a problems panel at the bottom. It asks before changes not saved are lost
  (1.3.0-beta.1 did not).
- **Cards without writing a file.** *Story › Cards* opens on a **story map** of the whole mod: every card, and the ways
  the player comes to it (a line on a menu, an encounter on the road, a spot on the map, a date). Each card is a **storyboard**: a box per page,
  linked by dragging, with a drawer to write the page, its choices, tests and battles as plain phrases, and a picture
  picker. A new card can copy the shape of one of the game's cards, with placeholder words to write: the game's own words
  are never copied.
- **Quests on a form**: who gives it, where it leads, what it promises, how long the party has and what the journal says,
  with an example of the page the player will read on the quest screen. A name, a place or a reward the game chooses can be
  named in the mod's texts, and a card pays the reward.
- **Storylines on forms:** city states with their menus drawn as the game draws them, new places and spots picked on the whole
  travel map, dates from a calendar, and castles and mines with an example of every floor.
- **The game's records** (items, cities, places, enemy types, formulae, saints) under readable names: change one, or a
  field of many by a percentage with a preview first, and add **new items, enemy types, saints and potions**; a **new place** is put on the
  travel map with a click. A new item
  has its kind, a new weapon or armour its own fighting numbers, and you choose the shops that sell it; a new saint's help
  is built block by block.
- **What a number means**, beside an item's quality and rarity: the usual quality, and how often shops have an item of a given
  rarity, from the game's own shop table.
- **Maps**: *New in this mod › Maps* brings a second map into the mod and shows it, the whole land or close up as the player sees it. Towns, villages,
  castles and the rest are put down, dragged and taken out on it, ships are drawn from town to town, and a panel has their names and what they are like.
  A border with another land is put down with two clicks, one on each map: the party walks over it once the player says so on a small card, whose words you may change.
  What the check finds is marked at its place, and the game starts at any town, place or square of it.
  The cards name its places like the game's own: wherever the card editor asks for a place, you choose the land and then the name, or click it on that land's map.
  Its panel says who can come and which of the game's quests run there, and every *Try* can start on it.
  *Make a new map…* begins one with an empty sea or grassland that you paint yourself, or ready made, with two towns and a road that the party can walk on
  at once. In a town's panel you choose its size and its fair, and tick its buildings and shops. *Paint the land* puts sea,
  woods, hills, rivers and roads on it with a brush, a line or a fill, and *Tiles…* gives it a look of its own from your pictures.
- **Companions on a form**: who joins the party, the figure in battle, the age, the attributes and the skills.
- **Your work is kept.** Changes made to the mod's files in a text editor are read again and never written over without asking; if the Workshop meets a
  mistake of its own, it puts the mod aside with the changes not saved; and nothing is taken out of a mod while something still names it.
- **Check** gives the game's own messages and marks them on the record, the card or the page; **Try in the game** starts
  the game with the mod at a shop, a card, a page, a battle or a saved game; **Pack to share…** makes the mod's zip, and
  asks first when a text is still a placeholder. The … menu copies the cards' text keys for the mod's translators.
- **Pictures and sounds**: a mod's own card pictures as the game will draw them and its sounds, with import and a check.
  An enemy type's form shows its battle figures and writes the game's frames as templates.
- **A guide for modders**, in 14 chapters with pictures, from a first mod in 15 minutes to sharing it:
  [the Workshop guide](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/workshop/README.md). The
  … menu's **Modding guide** and the card editor's **Show me how** open it online; the guide also comes with the Workshop,
  in `Workshop/docs/workshop`.
- **The Workshop is portable, as the game is:** its settings, card database and test copies live in `workshop-data`
  next to it (or in `%LOCALAPPDATA%\WalpurgisWorkshop` when that cannot be written); a 1.2 Workshop's data is copied over
  once.
- **An empty folder on the command line** no longer stops the Workshop at its start.
- What changed, in full: the Workshop's notes of [1.3.0-beta.1](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/workshop-releases/1.3.0-beta.1.md),
  [1.3.0-beta.2](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/workshop-releases/1.3.0-beta.2.md)
  and [1.3.0-beta.3](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/workshop-releases/1.3.0-beta.3.md).

## Faithfulness

The testers' exact mode still plays exactly as the original. All 1057 recorded battles and whole-game sessions were
replayed against this build and agree with the original. A test replay also shows
that the travel art and the travel-map packs change nothing the game does.

## Reporting a problem

If you find a crash, something that looks or sounds wrong, or anything that plays differently from the Darklands you
remember, report it. In the game, **Ctrl+F12** (or "make a problem report" in the launcher) packs the logs and your last
saved game into a zip and opens the GitHub issue form. Nothing is sent by itself. With a mod, say which one. Ideas and
impressions are welcome on the Discord (https://discord.gg/HjzWvmHhqZ).

## Thanks

Thanks to the players of the Darklands mailing list whose reports, some of them twenty years old, the new fixes answer
and credit: Chris Fincham and bemaddog (the relics), tiny2884 (Trevor Young) and tristan_list ("rapid fire" with Flee),
Sami R and merle (the javelin's training), Harry and merle (the spare armour), and, in fixes of 1.2 whose entries now
credit them, nech_neb, Carl H Howard, cjarvis and Opher Lubzens (the dwarf king's iron door), diogopdias, Matt Wirkkala
and thsimons (St. Polycarp) and Mary-Lou Quick (the D key). Each entry in
[the list of fixes](https://github.com/Arkana-Mechanika-Studios/walpurgis/blob/master/docs/FIXED.md) links
their messages. Thanks also to Luger-git, whose [GitHub issue 20](https://github.com/Arkana-Mechanika-Studios/walpurgis/issues/20)
about a Russian translation brought the eight changes above that name it, to senner007, whose
[issue 21](https://github.com/Arkana-Mechanika-Studios/walpurgis/issues/21) let mods name a card by its name, and to TeacherDrake,
whose wishes in [issue 22](https://github.com/Arkana-Mechanika-Studios/walpurgis/issues/22) and
[issue 23](https://github.com/Arkana-Mechanika-Studios/walpurgis/issues/23) shaped the second maps, the companions, a saint's help by a card
and the city states by the calendar.

## Getting started

1. Download `Walpurgis-1.3.0-win-x64.zip` (Windows) or `Walpurgis-1.3.0-linux-x64.tar.gz` (Linux and Steam Deck) and
   unpack it into a folder of its own, or over your 1.2, 1.1.x or 1.0 folder. On Linux, unpack with `tar` so `Walpurgis`
   stays executable.
2. Start `Walpurgis.exe` (Windows) or `./Walpurgis` (Linux), choose the game folder and the settings, then press Play.
3. For MT-32 music, put your MT-32 or CM-32L ROM files in the `MT32_ROMS` folder.

To play with mods: put them in the `mods` folder and tick them on the launcher's **Mods** tab. To translate or make mods:
download the Workshop (`WalpurgisWorkshop-1.3.0-beta.3-win-x64.zip` or `WalpurgisWorkshop-1.3.0-beta.3-linux-x64.tar.gz`,
below) and unzip it into the same folder.

## Files

| File | |
|---|---|
| `Walpurgis-1.3.0-win-x64.zip` | Windows x64: the game, the launcher, the guides (`docs/`), the HD fonts pack (`packs/fonts`), and empty `mods`, `packs/languages` and `packs/audio` folders |
| `Walpurgis-1.3.0-linux-x64.tar.gz` | Linux x64: the same |
| `WalpurgisWorkshop-1.3.0-beta.3-win-x64.zip` | the Walpurgis Workshop (beta), Windows x64, with six example mods, the guide for modders and the format guides: unzip it into the game's folder |
| `WalpurgisWorkshop-1.3.0-beta.3-linux-x64.tar.gz` | the Workshop (beta), Linux x64 |
| `*.sha256` | the SHA-256 checksum of each package |
