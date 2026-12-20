# Translating the game

The Workshop's other door, **Translate the game**, makes the game speak another language. It is a different job from making a
mod, with its own guide, and this chapter only shows you the way there.

![The Translate the game door](images/12-translate-door.png)

## What the door holds

* **New language pack…**: makes a language pack, a folder that holds the game's texts in your language, and opens it.
* **Open a pack…**: opens a pack you have.
* A **filter** and the list of the packs you have.
* **Samples**: short excerpts of the opening in several languages, so you can see what a finished translation looks like.
  **Play** starts the game with a sample; **Start from this sample** makes your own pack from it.
* A link, **New to translating? Read the translator's guide**.

## Where to read next

* **[Translating Darklands with the Workshop](../TRANSLATING.md)** is the translator's guide: it takes you from nothing to a
  translation you can play and share, with pictures. It covers the editor, the glossary and variables, the check, *Play in
  game*, the Cards page, fonts for other alphabets, and sharing a pack.
* **[LOCALISATION.md](../LOCALISATION.md)** has every detail.

## Translating a mod

A mod made with the Workshop can be translated too. Every text of its cards has a key, made from the mod's id, the card's
number and the page's title. The title is what keeps the key steady, so it holds only letters, digits, `-`
and `_`. A title with a space or another sign shows a warning in the page's drawer with a **Make it safe** button, and Check lists it.

* In the mod window, **…** › **Copy the cards' text keys** copies every text of the mod as a file in English, ready to paste
  into `text/<language>/cards.ftl` in the mod's folder and to translate.
* **Check** lists, for each language folder of the mod, the texts not translated yet and the keys no page has any more.

The rules, and where a language pack's version of a text wins over the mod's, are in
[Translating a mod](../MODS.md#translating-a-mod).

Next: [Questions and troubles](13-questions.md).
