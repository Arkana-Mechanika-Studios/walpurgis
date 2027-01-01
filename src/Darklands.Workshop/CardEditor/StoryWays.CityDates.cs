using System.Text.Json.Nodes;
using Darklands.Core.Time;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.CardEditor;

/// <content>
/// The edits of a city state's days by the calendar: <c>dates</c>, the spans of days it is on, and <c>in</c>, the places (docs/MODS.md "City
/// states"). The two go together: the first place brings a first span, and the last span taken out takes the places along.
/// </content>
internal static partial class StoryWays
{
    /// <summary>How a day of the year is said: a day and month, a saint's day, or so many days from Easter.</summary>
    public static readonly IReadOnlyList<(string Kind, string Words)> DayKinds = [("day", "the day"), ("feast", "the day of a saint"), ("easter", "around Easter")];

    /// <summary>The spans of days a city state is on by the calendar, in the file's order.</summary>
    public static IReadOnlyList<JsonObject> CitySpans(JsonObject? state) => [.. (state?["dates"] as JsonArray ?? []).OfType<JsonObject>()];

    /// <summary>The places a city state is on at in those days; the file may name one alone, without a list.</summary>
    public static IReadOnlyList<string> CityStatePlaces(JsonObject? state) => state?["in"] switch
    {
        JsonArray list => [.. list.Select(CardPhrases.Str).OfType<string>()],
        { } one when CardPhrases.Str(one) is { } place => [place],
        _ => [],
    };

    /// <summary>Which of <see cref="DayKinds"/> a day is (<c>from</c> or <c>until</c> of a span).</summary>
    public static string DayKind(JsonObject? day) => day?.ContainsKey("feast") == true ? "feast" : day?.ContainsKey("easter") == true ? "easter" : "day";

    /// <summary>
    /// Lets the state come by the calendar at <paramref name="place"/>: in May of every year, until the modder says otherwise.
    /// </summary>
    public static StoryEdit StartCityDates(JsonObject story, string id, string place) => EditCityState(story, id, state =>
    {
        state["dates"] = new JsonArray(MaySpan());
        state["in"] = new JsonArray(place);
    });

    /// <summary>One more place the state is on at in its days; one it has already is not named twice.</summary>
    public static StoryEdit AddCityStatePlace(JsonObject story, string id, string place) => EditCityState(story, id, state =>
        state["in"] = PlaceList(CityStatePlaces(state).Where(p => p != place).Append(place)));

    /// <summary>A place taken out; the last one stays, for the days need a place.</summary>
    public static StoryEdit RemoveCityStatePlace(JsonObject story, string id, string place) => CityStatePlaces(CityState(story, id)).All(p => p == place)
        ? StoryEdit.No("The days need a place: add another one first, or take the days out.")
        : EditCityState(story, id, state => state["in"] = PlaceList(CityStatePlaces(state).Where(p => p != place)));

    /// <summary>One more span of days, after the others.</summary>
    public static StoryEdit AddCitySpan(JsonObject story, string id) => CitySpans(CityState(story, id)).Count >= CityStateDates.MaxSpans
        ? StoryEdit.No($"A state has at most {N(CityStateDates.MaxSpans)} spans of days.")
        : EditCityState(story, id, state => List(state, "dates").Add(MaySpan()));

    /// <summary>A span of days taken out; with the last one the places go too, and the state comes by a card alone.</summary>
    public static StoryEdit RemoveCitySpan(JsonObject story, string id, int index) => EditCityState(story, id, state =>
    {
        if (CitySpans(state).ElementAtOrDefault(index) is { } span)
        {
            List(state, "dates").Remove(span);
        }
        if (CitySpans(state).Count == 0)
        {
            state.Remove("dates");
            state.Remove("in");
        }
    });

    /// <summary>
    /// The first day of a span (<paramref name="key"/> is <c>from</c>) or the day it is over (<c>until</c>, which takes the place of a number
    /// of days). The span keeps its year.
    /// </summary>
    /// <param name="lastYear">The year it is over in, when that is later than the first such day after its first
    /// (<see cref="CitySpanDays.LaterEnd"/>).</param>
    public static StoryEdit SetCitySpanDay(JsonObject story, string id, int index, string key, JsonObject day, int? lastYear = null) => EditCitySpan(story, id, index, span =>
    {
        var year = CitySpanYear(span);
        span[key] = day.DeepClone();
        if (key == "until")
        {
            span.Remove("days");
        }
        SetYears(span, year, lastYear);
    });

    /// <summary>How many days a span lasts, in place of the day it is over.</summary>
    public static StoryEdit SetCitySpanDays(JsonObject story, string id, int index, int days) => EditCitySpan(story, id, index, span =>
    {
        span.Remove("until");
        span["days"] = days;
    });

    /// <summary>The one year a span begins in, or null: it comes every year.</summary>
    /// <param name="lastYear">The year it is over in, as for <see cref="SetCitySpanDay"/>.</param>
    public static StoryEdit SetCitySpanYear(JsonObject story, string id, int index, int? year, int? lastYear = null) => EditCitySpan(story, id, index, span =>
    {
        // from a day until the same day of the next year: said of every year, it would begin and end on one day
        var (from, until) = (span["from"] as JsonObject, span["until"] as JsonObject);
        var first = CitySpanYear(span);
        SetYears(span, year, lastYear);
        if (year is null && first is { } once && until is not null && JsonNode.DeepEquals(from, until))
        {
            span.Remove("until");
            span["days"] = DayKind(from) == "easter" ? GameDate.DaysPerYear + EventDay.AroundEaster.EasterOf(once + 1) - EventDay.AroundEaster.EasterOf(once)
                : GameDate.DaysPerYear;
        }
    });

    /// <summary>The one year a span comes in, or null.</summary>
    public static int? CitySpanYear(JsonObject span) => CardPhrases.Int((span["from"] as JsonObject)?["year"]);

    // the year stands with the first day alone when it can: the game then takes the first such day after it for the end, which is what is
    // meant, also over New Year; a year written beside the last day would have to be moved along at every change
    private static void SetYears(JsonObject span, int? year, int? lastYear)
    {
        if (span["until"] is JsonObject until)
        {
            var last = year is null ? null : lastYear;
            Put(until, "year", last, last is null);
        }
        if (span["from"] is JsonObject from)
        {
            Put(from, "year", year, year is null);
        }
    }

    // 1 May until 1 June, every year
    private static JsonObject MaySpan() =>
        new() { ["from"] = new JsonObject { ["day"] = 1, ["month"] = 5 }, ["until"] = new JsonObject { ["day"] = 1, ["month"] = 6 } };

    private static JsonArray PlaceList(IEnumerable<string> places) => new([.. places.Distinct().Select(p => JsonValue.Create(p))]);

    private static StoryEdit EditCitySpan(JsonObject story, string id, int index, Action<JsonObject> change) =>
        CitySpans(CityState(story, id)).ElementAtOrDefault(index) is null ? StoryEdit.No("Those days are not in the state any more.")
            : EditCityState(story, id, state => change(CitySpans(state)[index]));
}
