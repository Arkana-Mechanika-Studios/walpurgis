using Avalonia.Media;
using Darklands.Content.Records;

namespace Darklands.Workshop.Shell;

/// <summary>
/// How much a message of a page matters (WSUI-1): a quiet one goes to the status bar; a mistake, a warning or a note is a problem,
/// listed in the problems panel and marked beside what it concerns; a listing line (what the check read: the mod's state values, its
/// card lines) belongs to the Overview page, not to the problems.
/// </summary>
internal enum MessageLevel
{
    /// <summary>A plain report ("Saved 14:02", "Opened …"): the status bar.</summary>
    Quiet,

    /// <summary>Something done as asked ("Packed: …", "Added the new item …"): the status bar, in green.</summary>
    Done,

    /// <summary>Worth knowing, nothing to fix: a note in the problems panel.</summary>
    Note,

    /// <summary>The game plays the mod, but something is probably not what the modder wants: a warning.</summary>
    Warning,

    /// <summary>The game would not play the mod, or an action was refused: a mistake.</summary>
    Mistake,

    /// <summary>A line of what the check read (not a problem): the Overview page's listing.</summary>
    Listing,
}

/// <summary>
/// Where a problem is, as the shell can go there: a part of the mod (its sidebar entry), and in it a record (by number) or one of
/// the mod's new things (by id), and a field. Null members: the part itself.
/// </summary>
/// <param name="Part">The sidebar part ("overview", "new:item", "kind:enemy", "pictures" …: <see cref="ShellPart.Key"/>).</param>
internal sealed record ProblemPlace(string Part, int? Record = null, string? NewId = null, string? Field = null)
{
    /// <summary>
    /// For the page of maps: the map's code. <see cref="Record"/> is then the number of the town (from 0) or place (from 92) on it.
    /// </summary>
    public string? Map { get; init; }

    /// <summary>For the page of maps: a square of the map, when the problem is about no town or place.</summary>
    public (int Column, int Row)? Square { get; init; }

    /// <summary>
    /// Where a finding of the game's check is, from the file it names and its "where" (the check's own words: "item 20, value",
    /// "wayside-shrine:pilgrim-staff, damage", "card 367, page \"fight\""). A record file's finding goes to its kind, or to the mod's
    /// new things of that kind when it names one of them by id; pictures, sounds and cards to their pages; anything else to the
    /// Overview.
    /// </summary>
    public static ProblemPlace Of(RecordFinding finding, string modId)
    {
        if (finding is { Map: { } map, OnMap: { } onMap })
        {
            return new ProblemPlace(ShellPart.MapsKey, onMap.Place) { Map = map, Square = onMap.Square };
        }
        var file = finding.File.Replace('\\', '/');
        var name = Path.GetFileName(file);
        var newId = NewIdIn(finding.Where, modId) ?? NewIdIn(finding.Message, modId);
        // a new place, as the check names it: place "mill" (its key in mod.json)
        if (System.Text.RegularExpressions.Regex.Match(finding.Message, "^place \"([a-z0-9-]+)\"") is { Success: true } place)
        {
            return new ProblemPlace("new:place", NewId: $"{modId}:{place.Groups[1].Value}");
        }
        if (file.StartsWith("pictures/", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            return new ProblemPlace(ShellPart.PicturesKey);
        }
        if (file.StartsWith("sound/", StringComparison.OrdinalIgnoreCase) || file.StartsWith("music/", StringComparison.OrdinalIgnoreCase))
        {
            return new ProblemPlace(ShellPart.SoundsKey);
        }
        if (finding.Where.StartsWith("card ", StringComparison.Ordinal) || file.StartsWith("cards/", StringComparison.OrdinalIgnoreCase))
        {
            // the card editor goes to the card and the page named ("card 367, page \"fight\"")
            return new ProblemPlace(ShellPart.CardsKey, FirstNumber(finding.Where), Field: PageIn(finding.Where));
        }
        if (RecordCatalogue.Kinds.FirstOrDefault(k => k.File is { } f && string.Equals(f.PatchFile, name, StringComparison.OrdinalIgnoreCase)) is { } kind)
        {
            if (newId is not null && ShellPart.NewKeyOf(kind.Word) is { } newPart)
            {
                return new ProblemPlace(newPart, NewId: newId, Field: HelpIn(finding.Where) ?? FieldIn(finding.Where, kind));
            }
            return new ProblemPlace(ShellPart.KindKey(kind.Word), FirstNumber(finding.Where), Field: FieldIn(finding.Where, kind));
        }
        return new ProblemPlace(ShellPart.OverviewKey);
    }

    // "wayside-shrine:pilgrim-staff" in a finding's words, when it names one of the mod's own things
    private static string? NewIdIn(string words, string modId)
    {
        var at = words.IndexOf(modId + ":", StringComparison.Ordinal);
        if (at < 0)
        {
            return null;
        }
        var end = at + modId.Length + 1;
        while (end < words.Length && (char.IsAsciiLetterOrDigit(words[end]) || words[end] == '-'))
        {
            end++;
        }
        return words[at..end];
    }

    /// <summary>
    /// The part of a new saint's help a finding's "where" names (SAINTS-1): a block, as <c>help[2].else[0]</c>, or the help as a whole,
    /// <c>help</c>; null when it names none. The saint's page marks the block, and the problems panel goes to its Help tab.
    /// </summary>
    public static string? HelpIn(string where)
    {
        if (Darklands.Workshop.RecordsPage.HelpPath.Parse(where) is { } path)
        {
            return path.ToString();
        }
        return where.EndsWith(" help", StringComparison.Ordinal) || where == "help" ? "help" : null;
    }

    // the page a card's finding names ("card 367, page \"fight\"" → fight), or null
    private static string? PageIn(string words)
    {
        var at = words.IndexOf("page \"", StringComparison.Ordinal);
        if (at < 0)
        {
            return null;
        }
        var start = at + 6;
        var end = words.IndexOf('"', start);
        return end > start ? words[start..end] : null;
    }

    // the first whole number of a finding's "where" (the record's number), or null
    private static int? FirstNumber(string words)
    {
        var digits = new string([.. words.SkipWhile(c => !char.IsAsciiDigit(c)).TakeWhile(char.IsAsciiDigit)]);
        return digits.Length is > 0 and < 7 ? int.Parse(digits, System.Globalization.CultureInfo.InvariantCulture) : null;
    }

    // a field of the kind that the finding's "where" names, by its file name ("value") or its label ("Value"), or null
    private static string? FieldIn(string words, RecordKind kind) =>
        kind.Fields.Where(f => f.CanPatch).OrderByDescending(f => f.Name.Length)
            .FirstOrDefault(f => words.Contains(f.Name, StringComparison.Ordinal) || words.Contains(f.Label, StringComparison.OrdinalIgnoreCase))?.Name;
}

/// <summary>One message of a page: its words, how much it matters, and for a problem where it is and its source (a field, a card).</summary>
internal sealed record ShellMessage(string Text, MessageLevel Level, ProblemPlace? Place = null, string Source = "")
{
    /// <summary>A mistake, a warning or a note: listed in the problems panel.</summary>
    public bool IsProblem => Level is MessageLevel.Mistake or MessageLevel.Warning or MessageLevel.Note;

    /// <summary>
    /// The level of a line the pages said in their colours before the shell (Say: green done, red refused or wrong, amber a warning or
    /// a "Note:", grey quiet; a grey line indented by two spaces is a listing).
    /// </summary>
    public static MessageLevel LevelOf(string text, Color colour) =>
        colour == WorkshopTheme.Bad ? MessageLevel.Mistake
        : colour == WorkshopTheme.Warn ? text.StartsWith("Note: ", StringComparison.Ordinal) ? MessageLevel.Note : MessageLevel.Warning
        : colour == WorkshopTheme.Ok ? MessageLevel.Done
        : text.StartsWith("  ", StringComparison.Ordinal) ? MessageLevel.Listing
        : MessageLevel.Quiet;

    /// <summary>The colour the level is drawn in (the marks, the status bar's words).</summary>
    public static Color ColourOf(MessageLevel level) => level switch
    {
        MessageLevel.Mistake => WorkshopTheme.Bad,
        MessageLevel.Warning => WorkshopTheme.Warn,
        MessageLevel.Note => WorkshopTheme.Info,
        MessageLevel.Done => WorkshopTheme.Ok,
        _ => WorkshopTheme.Muted,
    };
}

/// <summary>
/// What a page said in one go (WSUI-1): the first line for the status bar, the problems for the panel, the listing for the Overview.
/// <see cref="IsCheck"/>: the whole of a check, which replaces the panel's list even when it found nothing.
/// </summary>
internal sealed record ShellReport(IReadOnlyList<ShellMessage> Messages, bool IsCheck = false)
{
    /// <summary>The line for the status bar: the first that is not a problem or a listing, else the first.</summary>
    public ShellMessage? Headline => Messages.FirstOrDefault(m => !m.IsProblem && m.Level != MessageLevel.Listing) ?? Messages.FirstOrDefault();

    /// <summary>The problems, in the order said.</summary>
    public IReadOnlyList<ShellMessage> Problems => [.. Messages.Where(m => m.IsProblem && !ReferenceEquals(m, Headline))];

    /// <summary>The listing lines (what the check read).</summary>
    public IReadOnlyList<string> Listing => [.. Messages.Where(m => m.Level == MessageLevel.Listing).Select(m => m.Text.Trim())];
}
