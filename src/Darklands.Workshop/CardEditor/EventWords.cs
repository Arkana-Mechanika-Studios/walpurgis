using System.Globalization;
using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Core.Time;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// An event on a date (docs/MODS.md "Events on a date") in plain words, as the card editor, the story map and the road page say it:
/// "on 24 June", "2 days before Easter", "5 days after the quest “A debt” is started".
/// </summary>
// Not in the original: the Workshop's card editor.
internal static class EventWords
{
    private static readonly string[] MonthNames = ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];

    /// <summary>The month's name (1: January).</summary>
    public static string Month(int month) => month is >= 1 and <= 12 ? MonthNames[month - 1] : "?";

    /// <summary>A day of the game's year in words (1: "1 January", 365: "31 December").</summary>
    public static string Day(int dayOfYear)
    {
        var (day, month) = DayAndMonth(dayOfYear);
        return $"{N(day)} {Month(month)}";
    }

    /// <summary>The day and the month (1 to 12) of a day of the game's year.</summary>
    public static (int Day, int Month) DayAndMonth(int dayOfYear)
    {
        var left = Math.Clamp(dayOfYear, 1, GameDate.DaysPerYear);
        var month = 0;
        while (left > GameDate.DaysInMonth(month))
        {
            left -= GameDate.DaysInMonth(month++);
        }
        return (left, month + 1);
    }

    /// <summary>The days around Easter with a name of their own, as the form's list offers them.</summary>
    public static readonly IReadOnlyList<(int Days, string Words)> AroundEaster =
    [
        (-46, "Ash Wednesday"), (-7, "Palm Sunday"), (-3, "Maundy Thursday"), (-2, "Good Friday"), (0, "Easter Sunday"), (1, "Easter Monday"),
        (39, "Ascension Day"), (49, "Whit Sunday (Pentecost)"), (60, "Corpus Christi"),
    ];

    /// <summary>So many days from Easter in words: "on Good Friday", "10 days before Easter".</summary>
    public static string Easter(int days) =>
        AroundEaster.FirstOrDefault(d => d.Days == days).Words is { } named ? "on " + named : $"{N(Math.Abs(days))} day{(Math.Abs(days) == 1 ? "" : "s")} {(days < 0 ? "before" : "after")} Easter";

    /// <summary>When the event comes, in words.</summary>
    /// <param name="e">The event as mod.json writes it.</param>
    /// <param name="questTitle">The title of a quest by its id, or null.</param>
    /// <param name="saintName">The name of a saint by its id, or null.</param>
    public static string When(JsonObject e, Func<string, string?>? questTitle = null, Func<string, string?>? saintName = null)
    {
        string Quest(JsonNode? id) => $"the quest “{(CardPhrases.Str(id) is { } q ? questTitle?.Invoke(q) ?? q : "?")}”";
        var on = e["on"] as JsonObject;
        var year = CardPhrases.Int(on?["year"]) is { } once ? $" {N(once)}" : "";
        return StoryWays.EventKind(e) switch
        {
            "quest" => $"{CardPhrases.Str((e["after"] as JsonObject)?["days"])} days after {Quest((e["after"] as JsonObject)?["quest"])} is started",
            "deadline" => $"when the deadline of {Quest(e["deadline"])} passes",
            "asked" => "when another card asks for it",
            "feast" => CardPhrases.Str(on!["feast"]) is { Length: > 0 } saint ? $"on the day of {saintName?.Invoke(saint) ?? saint}{Of(year)}" : "on a saint's day still to choose",
            "easter" => Easter(CardPhrases.Int(on!["easter"]) ?? 0) + Of(year),
            _ => $"on {CardPhrases.Str(on!["day"])} {Month(CardPhrases.Int(on["month"]) ?? 0)}{year}",
        };

        static string Of(string year) => year.Length > 0 ? " of" + year : "";
    }

    /// <summary>Where the party must be, in words, or "" for anywhere: ", on the travel map".</summary>
    public static string Where(JsonObject e) => CardPhrases.Str(e["where"]) switch
    {
        "road" => ", on the travel map",
        "city" => ", in a city",
        "village" => ", in a village",
        _ => "",
    };

    /// <summary>
    /// The day of the year the event comes on in <paramref name="year"/>, by the player's own game with the mod's changes; null for one that
    /// waits for a quest or a card, or whose saint is not chosen yet.
    /// </summary>
    public static int? DayOfYear(EventTrigger trigger, int year, GameData game) => trigger is not EventTrigger.OnDay { Day: var day } ? null : day switch
    {
        EventDay.Fixed f => new GameDate(0, (short)f.Day, (short)(f.Month - 1), 0).DayOfYear,
        EventDay.AroundEaster a => EventDay.AroundEaster.EasterOf(year) + a.Days,
        EventDay.Feast f when f.Saint >= 0 && f.Saint < game.Saints.Count => game.Saints[f.Saint].FeastDay,
        _ => null,
    };

    /// <summary>The cards of the mod that ask for the event named <paramref name="id"/> with a <c>later</c>: the card, its page, the choice or null, and how long after, in words.</summary>
    public static IEnumerable<(ModCard Card, ModPage Page, int? Option, string Id, string In)> Asked(IReadOnlyList<ModCard> cards, string? id = null)
    {
        foreach (var card in cards)
        {
            foreach (var page in card.Pages)
            {
                foreach (var (option, effects) in page.Options.Select((o, i) => ((int?)i, o.Json["do"])).Prepend((null, page.Json["do"])))
                {
                    foreach (var o in CardPhrases.Objects(effects).Where(o => CardPhrases.Str(o["later"]) is { } named && (id is null || named == id)))
                    {
                        yield return (card, page, option, CardPhrases.Str(o["later"])!, Time(o["in"]));
                    }
                }
            }
        }
    }

    /// <summary>A length of time as mod.json writes it, in words: "5 days", "1 hour".</summary>
    public static string Time(JsonNode? time)
    {
        var o = time as JsonObject;
        var (count, unit) = CardPhrases.Int(o?["hours"]) is { } hours ? (hours, "hour") : (CardPhrases.Int(o?["days"]) ?? 0, "day");
        return $"{N(count)} {unit}{(count == 1 ? "" : "s")}";
    }

    private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);
}
