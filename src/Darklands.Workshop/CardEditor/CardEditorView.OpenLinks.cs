using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Layout;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardEditor;

// "Open" links beside what a card picks by name (CARDS-10): the item, saint, formula, enemy type or city a phrase names, the mod's own
// new records, a sound or a picture of the mod. The link asks the shell to open the thing's page, so a card's author can go and see or
// change what the card refers to.
internal sealed partial class CardEditorView
{
    private static readonly Regex GameRecord = new(@"^(item|saint|formula|enemy|city):(\d+)$", RegexOptions.CultureInvariant);

    /// <summary>The shell is asked to open a page of the Workshop (a record, a new thing of the mod, the Pictures or Sounds page).</summary>
    public event Action<ProblemPlace>? OpenPlace;

    /// <summary>
    /// What stands before a companion's id where a page is asked for by a word: the ids of the mod's people are no records' ids.
    /// </summary>
    internal const string CompanionWord = "companion:";

    /// <summary>
    /// Where the page of what <paramref name="value"/> names is, as mod.json writes it ("item:58", "wayside-shrine:pilgrim-badge",
    /// "mod:wayside-shrine/sound/bell.wav"); null when it names no page (a flag, "here", a value of the mod's state).
    /// </summary>
    internal ProblemPlace? PlaceOf(string value)
    {
        if (value.StartsWith(CompanionWord, StringComparison.Ordinal))
        {
            // (somebody known by a name alone has no form)
            return _names.Companions.Any(c => CompanionWord + c.Value == value) ? new ProblemPlace(ShellPart.StateKey, Field: value) : null;
        }
        if (GameRecord.Match(value) is { Success: true } game)
        {
            return new ProblemPlace("kind:" + game.Groups[1].Value, int.Parse(game.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture));
        }
        if (value.StartsWith("mod:", StringComparison.Ordinal))
        {
            return value.Contains("/sound/", StringComparison.Ordinal) ? new ProblemPlace(ShellPart.SoundsKey)
                : value.Contains("/pictures/", StringComparison.Ordinal) ? new ProblemPlace(ShellPart.PicturesKey) : null;
        }
        // the mod's own new records are named by their id
        return _project.AddedItems.Any(i => i.Id == value) ? new ProblemPlace("new:item", NewId: value)
            : _project.AddedPlaces.Any(p => p.Id == value) ? new ProblemPlace("new:place", NewId: value)
            : _project.AddedSaints.Any(s => s.Id == value) ? new ProblemPlace("new:saint", NewId: value)
            : _project.AddedEnemies.Any(e => e.Id == value) ? new ProblemPlace("new:enemy", NewId: value)
            : _project.AddedPotions.Any(p => p.Id == value) ? new ProblemPlace("new:formula", NewId: value)
            : null;
    }

    /// <summary>What a place is called in a tip: "this item's page", "the Sounds page".</summary>
    internal static string PlaceWords(ProblemPlace place) => place.Part switch
    {
        ShellPart.SoundsKey => "the Sounds page",
        ShellPart.PicturesKey => "the Pictures page",
        ShellPart.StateKey => "this companion's form (woman or man, age, attributes, skills)",
        var part => "this " + (part[(part.IndexOf(':', StringComparison.Ordinal) + 1)..] switch { "enemy" => "enemy type", "formula" => "formula", var word => word }) + "'s page",
    };

    /// <summary>The small "Open" link for what <paramref name="value"/> names, or null when it names no page.</summary>
    internal Control? OpenLink(string value)
    {
        if (PlaceOf(value) is not { } place)
        {
            return null;
        }
        var link = Small("Open ▸", $"Opens {PlaceWords(place)} in the Workshop, where you can see or change it.", () => OpenPlace?.Invoke(place));
        link.Tag = "open-link";
        link.FontSize = 12;
        link.Foreground = B(WorkshopTheme.Accent);
        return link;
    }

    // a list with the "Open" link of what is picked in it right behind it, on the same line: it is the list's, no word of the sentence
    private Control WithOpenLink(Control list, string value) => OpenLink(value) is not { } link ? list
        : new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, Children = { list, link } };
}
