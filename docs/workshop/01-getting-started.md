# Getting started

This chapter gets the Workshop running and shows you its front door. It takes five minutes. When you are done you can
open a mod, make a new one, or open the example that comes with the Workshop.

## What you need

* **Your own copy of Darklands**, the English version (GOG or Steam). The Workshop never contains the game. It reads
  your copy, so you see the game's own cards, items and pictures while you work.
* **Walpurgis, the game's program, 1.3 or later.** It plays your mods. (The Workshop checks this when it starts and says
  so on its start page if your game is older.)
* **The Walpurgis Workshop**, its own download.

## Installing the Workshop

1. Unzip the Workshop's download into your `Walpurgis` folder (the folder the game's program is in). It makes a
   `Workshop` folder there.
2. Start `WalpurgisWorkshop` from that folder.
3. The first time, the Workshop looks for your game the way the launcher does. If it cannot find it, press **Choose the
   game folder…** and pick the folder that holds `DARKLAND.EXE`.

The Workshop is portable, as the game is. It keeps its own settings, and the test copies of the games you try, in a
`workshop-data` folder beside the program. Where exactly, and what to do when that folder cannot be written, is in
[the translator's guide](../TRANSLATING.md#where-the-workshop-keeps-its-things).

Until the Workshop knows your game, its buttons are grey, and a hover on a grey button says why.

![The start page when the game folder is not known yet](images/01-no-game.png)

If the game next to the Workshop is older than the Workshop needs, a line on the start page says so. You can still edit
and check; only playing waits. Download the newer game and unzip it over the old one: your saved games and settings
stay.

## The start page

The start page has a banner, and below it **two doors** (in a narrow window the second stands under the first).

![The start page with its two doors](images/01-start-page.png)

### Make a mod

This is the door for this guide. It holds:

* **New mod…**: makes a new, empty mod and opens it (below).
* **New map…**: makes a new mod in the same way, then goes straight to making [a land of your own](14-maps.md) in it.
* **Open a mod…**: opens a mod you have already, from its folder (the folder that holds a `mod.json`).
* **The mods you made or opened lately**, newest first. Each line shows the mod's name, its folder and version, and when it
  last changed. One click opens it.
* **Learn from an example (opened as a copy, yours to change):** a button for each example that comes with the
  Workshop. There are six. An example opens as a **copy**, in your `mods` folder, so you can change it and
  break it without harm. Two of them tell a story:
  * **The wayside shrine** is the bigger version of what you build in [chapter 3](03-first-mod.md). Open it now and look at its
    **Story map**.
  * **The Grey Keep** is a whole storyline, from the first card to the last: three quests, a castle of its own on the map, a
    dungeon and two besieged cities. [Chapter 6](06-quests-state-ways-in.md#a-whole-storyline-the-grey-keep) says what to look at in it.

  The other four are small, and each shows one thing: enemies, prices, potions, and a village that moved.

### Translate the game

The other door makes a translation of the game into your language: **New language pack…**, **Open a pack…**, and a shelf
of **Samples** to play or to start from. It has its own guide, and [chapter 12](12-translating.md) points to it.

### Look around the game

Under the two doors, **Look around the game** has two buttons that work without any mod open, and change nothing:

* **The game's cards, a list to search**: a list of every card of the game, with a search. Click a card to read what it is, where the game
  shows it, where it leads, and its texts from your own copy. It is the best way to learn how the game's story is wired before
  you add to it. (In Developer mode there is a map of them too, and the button says so: [chapter 4](04-story-map.md#the-games-own-cards).)
* **The game's records (read only)**: the game's items, cities, places, formulae, saints and enemy types, as lists.

## Making your first mod

Press **New mod…** in the **Make a mod** door. A small form asks for three things.

![The New mod form, filled in](images/01-new-mod-form.png)

* **Name**: how players see the mod, in the launcher's Mods tab. You can change it later (**…** menu › **About this
  mod**, or on the Overview).
* **Id (the name of the mod's folder)**: three to forty lowercase letters, digits or `-`. The Workshop proposes it from the
  name (an apostrophe is simply left out). Cards and saved games know the mod by its id, so once you have shared a mod,
  never change its id.
* **Made in**: the folder the mod's folder goes into. It is the game's `mods` folder already; leave it.

The form says in grey which folder it will make. If something is wrong (an id that is too short, a folder that is not
empty) a red line says why, and **Make the mod** stays grey. Press **Make the mod** and the mod window opens.

The mod window is the subject of the next chapter. If you would rather learn by doing, jump to
[chapter 3](03-first-mod.md) and build the shrine.

## Where mods live

A mod is a folder in a `mods` folder, named by its id, holding a `mod.json` and whatever the mod adds. The Workshop writes
all of it for you. You never need to open `mod.json`, but you may: its format is described in
[MODS.md](../MODS.md#modjson).

You may change `mod.json` and the files in `records` in a text editor while the mod is open in the Workshop. Your comments in them stay. When you come back to the
Workshop's window it reads what you changed, and says so. If you had changed the same thing in the Workshop too, a bar above the page asks
which to keep: **Keep mine** or **Take the files'**. Nothing is saved until you choose. Mostly that is one card, one place or one field; where
only a whole list can be kept or taken (the encounters have no names to tell them by), the bar says what is in yours and what in the files'.
The same goes for a file that has a mistake in it: it is written over only when you say so.
**Undo** never takes away what was written by hand. When you undo your own change to such a thing, you get what the file says, and the status bar says
so; **Redo** brings yours back. Encounters and lines on the game's menus have no names of their own: when an Undo brings one back beside another version of
it that you wrote by hand meanwhile, both stand there, and the status bar says so. Take out the one you do not want.

What the file has in an order is shown and written in that order: the city states, a quest's journal, the new places. One that you took out and brought
back with Undo stands where it stood.

Next: [The mod window](02-mod-window.md).
