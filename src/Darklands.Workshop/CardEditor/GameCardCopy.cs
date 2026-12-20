using System.Globalization;
using System.Text.Json.Nodes;
using Darklands.Cards;
using Darklands.Workshop.Cards;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// "Copy into my mod" of the game's cards (WSUI-7, WORKSHOP-1 step 3): one of the game's cards copied into the mod as a new card
/// of its own, by its shape only. Each text block of the card becomes a page (its id <c>block&lt;n&gt;</c> after the block's number),
/// each option line an option, the picture the card shows is kept by its number, and saved games record the new card as the game's
/// card it was copied from. The game's words are never copied: every text and option line is a placeholder for the modder to write
/// (the game's texts are the player's, read from their own files; neither the mod nor the Workshop's sources carry them). Where an
/// option leads is copied only when the card has one menu and the scripts say where each of its lines goes; otherwise it leads back
/// where the party came from, to choose.
/// </summary>
// Not in the original: the Workshop's card editor.
internal static class GameCardCopy
{
    /// <summary>The start of a copied page's placeholder text (the editor marks a page still holding it).</summary>
    public const string PageWords = "Write this page's text: the game's card shows its text block ";

    /// <summary>The end of a copied option's placeholder line.</summary>
    public const string OptionWords = ": write your own.";

    /// <summary>The most pages a copy takes (a card of the game with more blocks gets its first ones).</summary>
    public const int MostPages = 40;

    /// <summary>
    /// The new card <paramref name="number"/> with the shape of the game's card <paramref name="card"/>, and a sentence saying what was
    /// copied and what was not.
    /// </summary>
    public static (JsonObject Card, string Said) Copy(CardDatabase db, CardRow card, int number)
    {
        var blocks = db.BlocksOf(db.OwnFile(card)).OrderBy(b => b.Index).Take(MostPages).ToList();
        var menus = blocks.Count(b => b.Options.Count > 0);
        var pages = new JsonArray();
        var led = 0;
        foreach (var block in blocks)
        {
            var page = new JsonObject
            {
                ["id"] = "block" + N(block.Index),
                ["text"] = PageWords + N(block.Index) + " here.",
            };
            if (block.Options.Count > 0)
            {
                var options = new JsonArray();
                for (var i = 0; i < Math.Min(block.Options.Count, CardEdits.MostOptions); i++)
                {
                    var to = menus == 1 ? OnlyTarget(db, card.Number, i) : null;
                    led += to is null ? 0 : 1;
                    options.Add(new JsonObject
                    {
                        ["text"] = "...choice " + N(i + 1) + OptionWords,
                        ["next"] = to is int t ? t : "previous",
                    });
                }
                page["options"] = options;
            }
            else
            {
                page["next"] = "previous";
            }
            pages.Add(page);
        }
        if (pages.Count == 0)
        {
            pages.Add(new JsonObject { ["id"] = "start", ["text"] = CardEdits.PlaceholderText, ["next"] = "previous" });
        }
        var copy = new JsonObject
        {
            ["number"] = number,
            ["name"] = "$Mod" + N(number),
            ["savesAs"] = CardWords.IsGameCardForSaves(card.Number) ? card.Number : CardWords.TravelMap,
        };
        if (card.Pictures.Count > 0 && Array.FindIndex(PictureNames.All, p => string.Equals(p, card.Pictures[0], StringComparison.OrdinalIgnoreCase)) is >= 0 and var picture)
        {
            copy["picture"] = picture;
        }
        copy["pages"] = pages;
        var said = $"Copied the shape of the game's card {N(card.Number)} into card {N(number)}: {N(pages.Count)} page{(pages.Count == 1 ? "" : "s")}"
            + (menus > 0 ? " and their choices" : "") + ", each with words of yours to write (the game's own words are not copied)."
            + (led > 0 ? $" {N(led)} choice{(led == 1 ? " leads" : "s lead")} where the game's does." : menus > 0 ? " Choose where each choice leads: they lead back where the party came from for now." : "")
            + (blocks.Count > 1 ? " The pages lead back where the party came from: link them as your card needs." : "");
        return (copy, said);
    }

    // the one game card menu line <paramref name="line"/> of card <paramref name="from"/> leads to, or null (none, several, itself)
    private static int? OnlyTarget(CardDatabase db, int from, int line)
    {
        var targets = db.Exits.Where(e => e.From == from && e.MenuLine == line && e.To is int).Select(e => e.To!.Value).Distinct().ToList();
        return targets.Count == 1 && targets[0] != from && targets[0] is >= 0 and < CardWords.FirstNewCard ? targets[0] : null;
    }

    /// <summary>A text still the copy's placeholder (the editor asks for words of the modder's own).</summary>
    public static bool IsPlaceholder(string? text) =>
        text is not null && (text.StartsWith(PageWords, StringComparison.Ordinal) || (text.StartsWith("...choice ", StringComparison.Ordinal) || text.StartsWith("...option ", StringComparison.Ordinal)) && text.EndsWith(OptionWords, StringComparison.Ordinal)
            || text == CardEdits.OlderPlaceholderOption);

    private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);
}
