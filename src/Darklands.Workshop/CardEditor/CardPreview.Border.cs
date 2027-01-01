using System.Text.Json.Nodes;
using Darklands.Content.Formats.Text.Strings;
using Darklands.Presentation;
using Darklands.Workshop.Cards;

namespace Darklands.Workshop.CardEditor;

/// <content>The small card at a border between two lands (docs/MODS.md "Borders between the lands"), for the page of maps.</content>
internal sealed partial class CardPreview
{
    /// <summary>
    /// The program's own words of a text, as the player reads them in English; <paramref name="words"/> are its <c>$</c>-words.
    /// </summary>
    public static string Say(string id, params (string Name, object Value)[] words) => OriginalMessageText.OwnWords(Core.GameText.Of(id, words)) ?? id;

    /// <summary>
    /// The card as the player sees it who steps onto the border's square, both lines under its text; what <paramref name="card"/> does not
    /// say is the program's. Null without a game folder, or with a word the game cannot show.
    /// </summary>
    /// <param name="folder">The mod's folder.</param>
    /// <param name="id">The mod's id.</param>
    /// <param name="card">The <c>card</c> or <c>cardBack</c> of the border, or null: the author wrote none.</param>
    /// <param name="beyond">The name of the land beyond, as the player reads it.</param>
    /// <param name="night">The party comes there by night.</param>
    public ArgbImage? DrawBorder(string folder, string id, JsonObject? card, string beyond, bool night)
    {
        string Words(string word, string program) => CardPhrases.Str(card?[word]) is { Length: > 0 } own ? own.Replace("$land", beyond, StringComparison.OrdinalIgnoreCase)
            : Say(program, ("land", beyond));
        const int Number = 366;
        const string Page = "border";
        // (the lines of a card lead somewhere)
        static JsonObject Line(string text) => new() { ["text"] = text, ["next"] = Page };
        // a card of the mod with the same words and lines: the card screen draws both the same way
        var shown = new JsonObject
        {
            ["number"] = Number, ["savesAs"] = 12, ["picture"] = card?["picture"]?.DeepClone() ?? JsonValue.Create(night ? BorderQuestion.ByNight : BorderQuestion.ByDay),
            ["pages"] = new JsonArray(new JsonObject
            {
                ["id"] = Page, ["text"] = Words("text", BorderQuestion.Text),
                ["options"] = new JsonArray(Line(Words("cross", BorderQuestion.Cross)), Line(Words("stay", BorderQuestion.Stay))),
            }),
        };
        if (CardPhrases.Bool(card?["lightText"]))
        {
            shown["lightText"] = true;
        }
        if (CardPhrases.Str(card?["picture"])?.StartsWith("mod:", StringComparison.Ordinal) == true)
        {
            shown["pictureFallback"] = "";
        }
        return Draw(folder, id, null, [shown], Number, Page).Image;
    }
}
