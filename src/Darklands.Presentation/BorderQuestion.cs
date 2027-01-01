using Darklands.Cards;
using Darklands.Content;
using Darklands.Core;
using Darklands.Presentation.Graphics;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Mods;

namespace Darklands.Presentation;

/// <summary>
/// The small card that asks whether the party crosses a border into another land (docs/MODS.md "Borders between the lands"): it names the
/// land beyond, with two lines, cross or stay. It is a menu in the card window with the party beside it, so the keys, the mouse and the
/// translations are those of every other menu of the game, and a click on a portrait opens the character sheet. It changes nothing of the
/// game itself.
/// </summary>
// Not in the original: the 1.3 mods' borders between lands. Without a mod's border nothing is asked.
public sealed class BorderQuestion(GameUi ui)
{
    /// <summary>The program's own words, for what the author of the border wrote none for.</summary>
    public const string Text = "id:rw.border.text", Cross = "id:rw.border.cross", Stay = "id:rw.border.stay";

    /// <summary>The pictures behind it when its author chose none: open country up to far mountains, and a wooded horizon by night.</summary>
    public const string ByDay = "xmtrange", ByNight = "xhunt";

    /// <summary>The name its text is found by; no file of the game has it.</summary>
    private const string TextName = "$Border";

    /// <summary>The word of its texts that stands for the name of the land beyond.</summary>
    private const string Land = "land";

    /// <summary>Asks the player. True: the party crosses.</summary>
    /// <param name="state">The game, read for the party's pictures.</param>
    /// <param name="world">The land the party is in.</param>
    /// <param name="asked">The side of the border the party comes to, with what its author wrote.</param>
    /// <param name="beyond">The name of the land beyond, as the player reads it.</param>
    /// <param name="screens">The game's screens, for the character sheets the portraits open.</param>
    public bool Ask(GameState state, WorldData world, BorderSide asked, string beyond, IGameScreens screens)
    {
        ArgumentNullException.ThrowIfNull(asked);
        var card = asked.Card;
        // the words with the key a translation finds them by: the author's in the mod's own, else the program's
        (byte[] Words, string Key) Said(string? own, string line, string program) => own is not null
            ? (TextPainter.Encode(own), asked.Key + line) : (TextPainter.Encode(ui.Assets.MessageText.Text(GameText.Of(program, (Land, "$" + Land)))), program);
        string? Word(string name) => string.Equals(name, Land, StringComparison.OrdinalIgnoreCase) ? beyond : null;
        var text = Said(card.Text, "", Text);
        ui.Assets.AddMessages(new MessageFile(TextName, [new MessageBlock(ModFolder.DefaultX, ModFolder.DefaultY, ModFolder.DefaultWidth, text.Words)])
        {
            TextKeys = [[text.Key]],
        });
        CardContext? context = null;
        var screen = new CardScreen(ui, () => context!, new PartyPanel(ui));
        AttachedLine Line((byte[] Words, string Key) said, string hint) => new(said.Words, said.Key, 0, OptionHint.Say(hint)) { ModWord = Word };
        context = new CardContext(state, world, screen)
        {
            ModWord = Word, Screens = screens,
            AttachedLines = [Line(Said(card.Cross, "-cross", Cross), "id:rw.border.cross.hint"), Line(Said(card.Stay, "-stay", Stay), "id:rw.border.stay.hint")],
        };
        var lines = context.AttachedLines;
        screen.Show(TextName, card.Picture ?? (Core.Time.TimeOfDay.IsDaylight(state.Date.Hour) ? ByDay : ByNight));
        return screen.Choose(0, [.. lines.Select(_ => OptionState.Enabled)], line => lines[line].Hint) == 0;
    }
}
