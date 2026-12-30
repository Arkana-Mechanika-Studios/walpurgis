# The mod window

When a mod is open, the Workshop is one window with the same four places, whatever you are making. Learn them once and
the rest of the guide is easy.

![The mod window: header, sidebar, page and problems panel](images/02-mod-window.png)

## The header

The top row shows, from the left:

* the program's name and a **Beta** mark;
* the **breadcrumb**, where you are (*Mods › My little shrine*);
* a gold **unsaved pill** while the mod holds changes that are not saved ([below](#leaving-a-mod));
* the **toolbar**.

### The toolbar

| Button | What it does |
|---|---|
| **Save** (Ctrl+S) | Writes your work to the mod's folder. |
| **Undo** (Ctrl+Z) | Takes back the last change. Every change is one step. Hover to read which one. |
| **Check** | Saves, then reads the mod the way the game will, and lists what is wrong. A pill beside it counts the mistakes. |
| **Try in the game ▾** | Saves, checks and starts the game with your mod at the place the page you are on tries. Greyed, with a reason on hover, when the page has nothing to try. See [chapter 10](10-trying.md). |
| **Pack to share…** | Saves, checks, and makes the zip a friend can play. See [chapter 11](11-check-pack-share.md). |
| **…** | The rest, below. |

Check, Try and Pack all save for you first. Nothing is lost by trying: Undo goes back step by step, and Redo (in the **…**
menu, or Ctrl+Y) goes forward again.

### The … menu

* **New mod…** and **Open a mod…**: as on the start page.
* **Redo**.
* **About this mod**: the mod's name, version, description, authors and licence.
* **Copy the cards' text keys**: for people who translate a mod's texts ([chapter 12](12-translating.md)).
* **Show file names**: shows, under every label, the name the field has in the mod's files. For people who edit those by
  hand. Click again to hide them.
* **Developer mode**: shows the research details of the game's cards (numbers in hex, source places), a map of them, and pages as
  they are written. Plain words are the default.
* **The game's cards, a list to search**: every card of the game, read only. The same page as on the start page; here it also has
  **Copy into my mod** ([chapter 4](04-story-map.md#the-games-own-cards)). In Developer mode it is called **The game's cards, a
  list and a map**.
* **Modding guide**: opens this guide in your web browser.
* **Report a problem…**: gathers what is needed to report a problem into one zip, for you to attach to a report form.
  Nothing is sent by itself.
* **Back to the start page**: closes the mod. If it has changes not saved, the Workshop asks about them first.

### Leaving a mod

You cannot lose your work by closing too fast. When a mod has changes not saved and you leave it, the Workshop asks **Save the
changes to …?** It asks when you close the window, open or make another mod, open a translation, choose another game folder, go back to the start
page, or shut the computer down. Words you are still typing count as changes too.

* **Save** (or Enter) writes the changes, then goes on. If the files cannot be written, you stay in the mod and the question says why.
* **Don't save** goes on without them: the changes since the last save are lost.
* **Cancel** (or Esc) stays in the mod, with nothing saved and nothing lost.

The question stops the computer from shutting down. Once you have answered, shut it down again.

### When something goes wrong

The Workshop itself may meet a mistake it does not expect. Then it first puts the mod aside, with the changes you had not saved, and
tells you so in a small window. Your mod's own files are not touched.

* **Go on** closes the window. Look whether all is as you want it, and save.
* **Close the Workshop** closes it without a question. At the next start, the start page offers to open the mod with what was put aside.
  Nothing is written until you save, and **Undo** takes it back. It offers this at every start until you take it or choose **Not now**.
  What you wrote into the mod's files by hand meanwhile stays; where it is about the same thing, the Workshop asks which to keep.

The copies are in the folder `put-aside` of the Workshop's own folder ([where that is](../TRANSLATING.md#where-the-workshop-keeps-its-things)),
each in a folder named by the day and the time. The newest ten are kept. Each holds your mod's files, without its pictures and sounds, which are in the
mod still, and `what-happened.txt`, which you may add to a report: the path to your own folder, with your name, stands in it as `%USERPROFILE%`. Beside
them, `as last read` has the mod as its files said it before your last changes. Nothing is sent by itself.

## The sidebar

At the left, the parts of your mod, in five groups (their names are in capitals on screen). Click one and the page at the
right changes. A small number beside a part says how much of it your mod holds; a gold mark says something there is
changed and not saved.

| Group | Parts | What they are for |
|---|---|---|
| (top) | **Overview** | What the mod holds, what is left to do, its name and description. |
| **Story** | **Cards**, **Quests and state**, **On the road, at gates**, **City states** | Your own scenes, where the player meets them, and what changes in a city for a time. Chapters [4](04-story-map.md), [5](05-storyboard.md), [6](06-quests-state-ways-in.md). |
| **New in this mod** | **Places**, **Maps**, **Items**, **Saints**, **Enemy types**, **Potions** | Things that did not exist in the game. [Chapter 7](07-new-things.md), and [chapter 14](14-maps.md) for maps. |
| **Changes to the game** | one part for each kind of record the game has | Change what already exists: prices, bands of enemies and more. A count says how many you changed. [Chapter 8](08-changes.md). |
| **Pictures and sounds** | **Pictures**, **Sounds** | The mod's own files. [Chapter 9](09-pictures-sounds.md). |

## The Overview

The Overview is the page a mod opens on. It has four blocks.

* **What the mod holds**: a count of cards, items, saints, changes and so on.
* **To do before sharing**: what is missing. A new mod is told to add something (the game plays a mod only when it has a
  card or changes a record) and to write its description and author.
* **About this mod**: **Name**, **Version**, **Description**, **Authors** (separated by commas) and **Licence**. Press
  **Save these now** to write them. They are saved at once, not with Ctrl+S, and Undo does not take them back; the page
  says so beside the button. The mod's other changes keep their own **Save**.
* **What the check read**: how the last Check found the mod.

Change **Version** each time you share a new copy of a mod: the zip is named after it.

## The problems panel

Press **Check** and a panel opens along the bottom, or press **F8** to open and close it. Each line says what is wrong, and
where, in plain words, and has a colour:

* **Mistake** (red): the game would not play the mod. Pack refuses until you fix it.
* **Warning**: the game would play it, but a player would notice, for example a text still holding the editor's
  placeholder words.
* **Note**: something to know.
* **Done** (green): all well.

A click on a line goes to the place: the card and its page, the record, the item. The panel also says when Check last ran
and whether the mod changed since.

![The problems panel with a mistake and a warning](images/02-problems.png)

## The status bar

At the very bottom, one line says what the last thing you did did, such as *Saved*, or what was refused and why.

## Two habits that help

* **Hover.** Almost every button, box and chip has a tip that says what it does and why.
* **Boxes keep what you typed when you leave them** (click somewhere else) **or press Enter**. A number box shows a small
  **↵ Enter** inside it while what you typed is not kept yet.

Next: [Your first mod in 15 minutes](03-first-mod.md).
