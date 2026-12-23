# Check, Pack and share

When your mod works for you, you make sure it is clean, put it in one file, and give that file to others. This chapter is
those three steps, and what the player does with the file.

## Check

**Check** (toolbar) saves the mod and reads it the way the game will, without starting the game. The result is in the
**problems panel** and on the toolbar: a pill beside **Check** counts the mistakes. Press **F8** to open and close the panel.

![The problems panel after a Check](images/11-check.png)

A line has one of four levels:

* **Mistake**: the game would not play the mod. **Pack to share…** refuses until it is fixed. Typical ones: a card whose
  page leads to a page that does not exist, a text the game cannot show, a number the game would refuse, a picture or sound
  that cannot be read when a card uses it.
* **Warning**: the game would play the mod, but something is probably not what you meant. These are checked for you:
  * a **text still the editor's placeholder**: *Write what the party sees here.*, a choice's *...write the choice here.*, a
    line's *...write the line here.*, or the words a copy of one of the game's cards starts with. Players would read them. A
    click goes to the page to write it, or, for a line on a menu, to the card's settings at **Where the player finds
    it**;
  * a **quest title or journal entry** still holding the editor's words, and an **encounter with no terrain** chosen;
  * a **"Give an item" or "Take an item" with no item chosen** yet;
  * a **page title with a space or another sign**, which a translation cannot use (the page's drawer has **Make it safe**).
* **Note**: something to know, for example a value no card reads, a quest that is never ended, a picture that is not the
  advised size, or a sound that no card plays.
* **Done**: the check found nothing, and the game plays the mod.

A click on a line goes to the place: the card and page, the record, the picture. The panel says when Check last ran and
whether the mod changed since; **Check again** after a change.

If the mod holds nothing yet, the panel says so instead of listing what is missing: the Overview tells you to add something first.

The same check, as the game runs it, is the program's `--check-mod` ([MODS.md, The mod check](../MODS.md#the-mod-check)).

## Pack to share…

**Pack to share…** saves, checks and, if there are no mistakes, writes the file to give away.

![The Packed panel](images/11-packed.png)

1. If a text is still a placeholder, a panel first says **Some texts are still placeholders** and lists the first few. **Show
   me** closes it and runs **Check**, so each one is a line to click; **Pack anyway** packs as it is; **Cancel** closes it.
2. If the check finds a mistake, nothing is packed, and the problems panel says why.
3. Otherwise a panel called **Packed** says the zip's size and path (selectable, to copy) and offers **Show in folder** and
   **Close**.

The zip is named `<id>-<version>.zip` (for example `my-little-shrine-1.0.0.zip`) and made in the same folder as your mod's
folder, normally the game's `mods` folder. Inside is one folder named by the id, a **README.txt** (how to play it: drop the zip
on the launcher's window, tick the mod in its Mods tab) and **CONTENTS.sha256**, which lets the game check the copy arrived
whole.

**Before you pack:**

* Write the **description**, the **authors** and the **licence** on the Overview (**Save these now**).
* Raise the **Version** if this is a new copy of a mod you already shared. The version is part of the zip's name; players
  with the old version keep it until they take the new.
* **Never change the id** after sharing a mod: cards and saved games know the mod by it.
* Look at the game once as a player (the whole way from the way in, [chapter 10](10-trying.md)).
* Keep a zip of everything you make: removing the game's folder removes its `mods` folder.

## What the player does

Give them the zip. They:

1. Drop the zip on the **launcher's window**. The launcher checks it, copies it into the `mods` folder and ticks it. (Or put it
   in the `mods` folder yourself.)
2. Press **Play**.

Or, by hand, with the program: `Walpurgis --mod <id>`.

The launcher's third tab, **Mods**, lists every mod in the `mods` folders: the ticked ones first, in the order they are
played, with each mod's name and version and whether it changes how the game plays (**gameplay**) or only its pictures,
sound or text (**cosmetic**). A click, or Enter or Space, ticks or unticks a mod. Under a mod, in red, the reason the game
would not play it. Details: [The launcher's Mods tab](../MODS.md#the-launchers-mods-tab) and
[Playing with a mod](../MODS.md#playing-with-a-mod).

### The order of mods

Mods are played in the order they are ticked; a mod is played after the mods it needs. Two mods that change the same card or
the same field of a record may conflict, and a mod may say it will not play with another; the launcher says why a mod is left out.
Move a ticked mod earlier or later with the small arrows on its line, or **Alt+↑** and **Alt+↓**. The rules, and what a
mod may say about its neighbours (`requires`, `loadAfter`, `conflicts`), are in
[The order of mods](../MODS.md#the-order-of-mods) and [Two mods on one card or one field](../MODS.md#two-mods-on-one-card-or-one-field).

**Two mods with the same card numbers** are no trouble. The Workshop numbers the cards of every mod from 366, so your card 366 and
another mod's card 366 will often meet in one game. Each mod's numbers are its own: both cards play, and your arrows always lead to your own.
You never need to change a number because of someone else's mod. (A link from your mod to another mod's card is possible, but it is
written by hand in the mod's file: [When a mod is not played](../MODS.md#when-a-mod-is-not-played).)

### Saved games of a modded game

A game saved while playing a mod names the mod. It loads without the mod, with the plain things in the place of the mod's
(see **stand-in** in [chapter 7](07-new-things.md)), and with the mod, everything is back. A mod's own memory (values,
quests) is kept in a file beside the save. [MODS.md](../MODS.md#saved-games-of-a-modded-game) has the whole story.

## Sharing, and being shared with

* Put the zip anywhere a friend can get it. Put the **licence** you choose on the Overview: others can only use what you
  say they may.
* A zip you were given needs no Workshop: the launcher is enough. To learn from it, you can open its folder in the Workshop
  (**Open a mod…**) once it is unpacked into a `mods` folder.
* Report something that does not work with **…** › **Report a problem…**. It gathers a zip for you to attach to the report
  form; nothing is sent by itself.

Next: [Translating the game](12-translating.md).
