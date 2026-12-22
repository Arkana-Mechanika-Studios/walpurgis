# Pictures and sounds

A mod may carry its own pictures for its cards and its own music and sounds. They live in two parts of the sidebar,
**Pictures** and **Sounds**, under **Pictures and sounds**. A card uses them from its settings ([chapter 5](05-storyboard.md)).

## Pictures

The **Pictures** page lists the PNG files in your mod's `pictures` folder at the left. The one you choose shows at the right.

![The Pictures page](images/09-pictures.png)

* **Import a picture…** copies a PNG from your disk into the mod (it asks for the file). A message says the line a card uses
  to show it.
* For the chosen picture the page shows:
  * **The card window**: the picture as the game draws it on a card, under the first text that shows it;
  * **The 320x200 picture the game makes**: the small version the game also uses (the replay, plain screenshots and the
    Matched setting show it);
  * the **picture as made**: the large one (the *Full* setting draws it over the small one; the party column covers its
    left 3/16);
  * **In the mod's cards**: which cards show it, the game's picture each falls back on, a hand-made 320x200 picture if you
    gave one, and whether the card's text is white or black;
  * a **Copy** button for the line that names the picture in the mod's files, and the check's findings: **Nothing to
    fix.**, or lines starting **Note:**.

### The size to aim for

**1280 by 800** pixels: four times the original 320 by 200. A picture of another size works if it has the same
proportions (16:10); the game stretches a picture of other proportions over the card, and the page says it will look
*squeezed* or *stretched* sideways. A picture the game cannot read is a mistake when a card uses it, and a note when none
does. A hand-made small picture for a card (`smallPicture`) must be exactly 320 by 200.

Pictures in a mod are plain PNGs. For artists, the packs' picture rules are in
[GRAPHICS.md](../modding/GRAPHICS.md), and the numbers of the game's own pictures, for the fallback, in
[PICTURE-NUMBERS.md](../modding/PICTURE-NUMBERS.md).

A picture for the travel map is another matter: 16 by 12 pixels, on a transparent background ([chapter 7](07-new-things.md#a-picture-of-your-own)). The
page lists it too, and says which place or mark shows it.

### Choosing it on a card

On a card's settings, **Choose a picture…** opens the picker. The first group is **This mod's pictures**, your files; **Use a
picture of my own…** takes a PNG from your disk. **If the picture is missing, show** names the game's picture to
show if yours cannot be loaded, so a card never shows a blank. The rules for each field are in
[MODS.md](../MODS.md#pictures-picture-of-the-mods-own).

## Sounds

The **Sounds** page is the same, for music and sound effects.

![The Sounds page](images/09-sounds.png)

* **Import a sound…**: an `.ogg`, a `.wav` or a MIDI file (`.mid`, `.midi`).
* For the chosen sound: its length and size, where cards play it, the lines a card needs to play it (as music, or as a sound
  once), and the check's findings. **Play** opens it in your computer's own player.
* A sound over 200 MB, or a file longer than 30 minutes, is refused. A MIDI file plays only with the player's SoundFont;
  without one the game's own music plays, and the page says so.
* A file no card plays is a note, not a mistake.

A card plays music from its settings (**Music**). A page or a choice plays a sound once with the effect **Play a sound of the
mod** (under **Sound** in **Add an effect**). The fine details are in [AUDIO.md](../modding/AUDIO.md) and
[MODS.md, Music](../MODS.md#music-music).

Next: [Trying it in the game](10-trying.md).
