using System.Text.Json.Nodes;
using Darklands.Core.Time;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// What a span of days in mod.json comes to in one year, reckoned by the game's own <see cref="CityStateSpan"/>: the form of a city state has
/// no reckoning of its own, so it never says another day than the game plays.
/// </summary>
// Not in the original: the Workshop's city states.
internal static class CitySpanDays
{
    /// <summary>
    /// The first day of a span that begins in <paramref name="year"/>, as a day of that year (1: 1 January), and how many days it lasts; each
    /// null when it is not known here, for a saint of another mod.
    /// </summary>
    public static (int? First, int? Days) In(JsonObject span, int year, SaintsYear saints)
    {
        var from = Day(span["from"] as JsonObject, saints);
        var first = from?.Of(year, saints.Game.World);
        if (CardPhrases.Int(span["days"]) is { } days)
        {
            return (first, days);
        }
        var until = span["until"] as JsonObject;
        if (from is null || Day(until, saints) is not { } last)
        {
            return (first, null);
        }
        var (start, end) = new CityStateSpan(from, year, last, CardPhrases.Int(until?["year"]), null).In(year, saints.Game.World);
        return (first, (end - start) / GameDate.HoursPerDay);
    }

    // a day as the game holds it, or null: a saint whose day is not known here
    private static EventDay? Day(JsonObject? day, SaintsYear saints) => StoryWays.DayKind(day) switch
    {
        "feast" => saints.NumberOf(CardPhrases.Str(day!["feast"]) ?? "") is { } saint ? new EventDay.Feast(saint) : null,
        "easter" => new EventDay.AroundEaster(CardPhrases.Int(day!["easter"]) ?? 0),
        _ => new EventDay.Fixed(CardPhrases.Int(day?["day"]) ?? 1, Math.Clamp(CardPhrases.Int(day?["month"]) ?? 1, 1, 12)),
    };
}
