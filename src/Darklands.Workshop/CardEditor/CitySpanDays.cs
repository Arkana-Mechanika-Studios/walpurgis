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
    /// null when it is not known here, for a saint of another mod, or not written.
    /// </summary>
    public static (int? First, int? Days) In(JsonObject span, int year, SaintsYear saints)
    {
        var first = Day(span["from"] as JsonObject, saints)?.Of(year, saints.Game.World);
        if (CardPhrases.Int(span["days"]) is { } days)
        {
            return (first, days);
        }
        if (UntilADay(span, year, saints) is not { } whole)
        {
            return (first, null);
        }
        var (start, end) = whole.In(year, saints.Game.World);
        return (first, (end - start) / GameDate.HoursPerDay);
    }

    /// <summary>
    /// What is wrong with a span that has both its years, in the check's words (<see cref="CityStateSpan.WrongYears"/>), or null.
    /// </summary>
    public static string? Wrong(JsonObject span, SaintsYear saints) =>
        StoryWays.CitySpanYear(span) is { } year ? UntilADay(span, year, saints)?.WrongYears(saints.Game.World) : null;

    // a span that ends on a day, as the game holds it; null while one of its days is not known or not written
    private static CityStateSpan? UntilADay(JsonObject span, int year, SaintsYear saints) =>
        span["until"] is JsonObject until && Day(span["from"] as JsonObject, saints) is { } first && Day(until, saints) is { } last
            ? new CityStateSpan(first, year, last, CardPhrases.Int(until["year"]), null) : null;

    // a day as the game holds it, or null: none is written, or a saint whose day is not known here
    private static EventDay? Day(JsonObject? day, SaintsYear saints) => day is null ? null : StoryWays.DayKind(day) switch
    {
        "feast" => saints.NumberOf(CardPhrases.Str(day["feast"]) ?? "") is { } saint ? new EventDay.Feast(saint) : null,
        "easter" => new EventDay.AroundEaster(CardPhrases.Int(day["easter"]) ?? 0),
        _ => new EventDay.Fixed(CardPhrases.Int(day["day"]) ?? 1, Math.Clamp(CardPhrases.Int(day["month"]) ?? 1, 1, 12)),
    };
}
