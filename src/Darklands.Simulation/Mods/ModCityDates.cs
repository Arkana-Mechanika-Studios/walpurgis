using Darklands.Core;
using Darklands.Core.Time;
using Darklands.Core.World;

namespace Darklands.Simulation.Mods;

/// <summary>
/// A span of days a city state lasts (docs/MODS.md "City states", <c>dates</c>): from the first hour of <paramref name="From"/> to the last before
/// <paramref name="Until"/>, or for <paramref name="Days"/> days. Without a year it comes back every year, also over New Year.
/// </summary>
/// <param name="From">Its first day.</param>
/// <param name="FromYear">The one year it begins in, or null: every year.</param>
/// <param name="Until">The day it is over, no longer part of it; null when <paramref name="Days"/> says how long it is.</param>
/// <param name="UntilYear">The year of that day, or null: the first such day after <paramref name="From"/>.</param>
/// <param name="Days">How many days it lasts, or null.</param>
public sealed record CityStateSpan(EventDay From, int? FromYear, EventDay? Until, int? UntilYear, int? Days)
{
    /// <summary>The most days a span may have: a year of the game.</summary>
    public const int MaxDays = GameDate.DaysPerYear;

    /// <summary>Its first hour and the hour it is over (<see cref="ModStates.HourNumber"/>), for the span that begins in <paramref name="year"/>.</summary>
    /// <param name="data">The game's records, whose table has the saints' feasts; a span without one needs none.</param>
    public (int Start, int End) In(int year, IGameData? data)
    {
        int Day(EventDay day, int of) => of * GameDate.DaysPerYear + day.Of(of, data!);
        var start = Day(From, year);
        var end = Days is { } days ? start + days
            : UntilYear is { } last ? Day(Until!, last)
            : Day(Until!, year) is var same && same > start ? same : Day(Until!, year + 1);
        return (start * GameDate.HoursPerDay, end * GameDate.HoursPerDay);
    }

    /// <summary>Whether it is on at <paramref name="hour"/>, and began after the hour <paramref name="ended"/> at which a card ended the state (null: none did).</summary>
    public bool IsOn(int hour, int? ended, GameState state)
    {
        // (the days of a year are counted from 1, so the last day of one is a whole multiple of 365)
        var now = (hour / GameDate.HoursPerDay - 1) / GameDate.DaysPerYear;
        foreach (var year in FromYear is { } once ? [once] : new[] { now, now - 1 })
        {
            if (In(year, state.Data) is var (start, end) && hour >= start && hour < end && !(start <= ended))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// The years of the game in which it lasts into the year after though in others it does not: from 1 April until Easter, say, when Easter falls in March. It is then
    /// nearly a year long, which nobody means. Empty for a span that is always over New Year, for one with both years, and for one by a saint's feast, whose
    /// day the mod alone does not know.
    /// </summary>
    public IReadOnlyList<int> YearsItGoesRound()
    {
        if (ByAFeast || Until is null || UntilYear is not null)
        {
            return [];
        }
        bool GoesRound(int year) => Until.Of(year, null!) <= From.Of(year, null!);
        var years = Enumerable.Range(1400, 100).ToList();
        var round = years.Where(GoesRound).ToList();
        return round.Count == years.Count ? [] : FromYear is { } once ? [.. round.Where(y => y == once)] : round;
    }

    /// <summary>
    /// What is wrong with a span that has both its years: it ends before it begins, or lasts longer than a year. Null: nothing is.
    /// </summary>
    /// <param name="data">The game's records; null: one with a saint's feast is judged by its years alone.</param>
    public string? WrongYears(IGameData? data)
    {
        if (FromYear is not { } first || UntilYear is not { } last)
        {
            return null;
        }
        var days = ByAFeast && data is null ? (int?)null : In(first, data) is var (start, end) ? (end - start) / GameDate.HoursPerDay : null;
        return last < first || days <= 0 ? "ends before it begins"
            : last > first + 1 || days > MaxDays ? "is longer than a year; write it as two spans, one after the other" : null;
    }

    /// <summary>Whether it needs the game's table of the saints to know its days.</summary>
    public bool ByAFeast => From is EventDay.Feast || Until is EventDay.Feast;
}

/// <summary>
/// The days a city state lasts by the calendar, and where (<c>dates</c> and <c>in</c>): on there and then, wherever the party is, without a card.
/// </summary>
/// <remarks>
/// New code (no original). Nothing of it is saved, for the date says all; only where a card ended the state before its day is
/// (<see cref="ModState.EndedStates"/>). Made as the mod's states are declared and filled when they are read, so that a condition may ask for it.
/// </remarks>
/// <param name="mod">The mod's id.</param>
/// <param name="state">The city state's name.</param>
public sealed class CityStateDates(string mod, string state)
{
    /// <summary>The most spans of days one state may have.</summary>
    public const int MaxSpans = 16;

    /// <summary>The spans of days, in the order written.</summary>
    public IReadOnlyList<CityStateSpan> Spans { get; internal set; } = [];

    /// <summary>The places: cities and villages of the game's own map, new places of the played mods, and places of the mods' maps.</summary>
    public IReadOnlyList<CardPlace> Places { get; internal set; } = [];

    /// <summary>
    /// Whether the state is on by the calendar at the place numbered <paramref name="place"/> of the land the party is in, and no card has
    /// ended it there.
    /// </summary>
    public bool AreOn(GameState game, int place) => At(game, place) is { } named && IsOn(game, named);

    /// <summary>The same for a place by its name, in whatever land.</summary>
    public bool AreOn(GameState game, CardPlace place) => Places.Contains(place) && IsOn(game, place);

    /// <summary>
    /// The one of its places that has a number in the land the party is in, or null: in another land the same number is another town.
    /// </summary>
    public CardPlace? At(GameState game, int place) => Places.FirstOrDefault(p => p.InItsLand is var there && there.IsHere(game) && there.NumberIn(game.Data) == place);

    /// <summary>
    /// Whether another state is on at one of these places on one of these days: for the author, who may not have meant it. Days that hang on a saint's
    /// feast are left out, since the mod alone does not know them.
    /// </summary>
    public bool MeetsWith(CityStateDates other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (!Places.Select(p => p.ToString()).Intersect(other.Places.Select(p => p.ToString())).Any())
        {
            return false;
        }
        // (what comes every year is looked at in the years the other names, and in one more so that a span over New Year is met)
        var years = Spans.Concat(other.Spans).Select(s => s.FromYear).OfType<int>().DefaultIfEmpty(1401).SelectMany(y => new[] { y - 1, y, y + 1 }).Distinct().ToList();
        IEnumerable<(int Start, int End)> Hours(CityStateDates dates) =>
            dates.Spans.Where(s => !s.ByAFeast).SelectMany(s => s.FromYear is { } once ? [s.In(once, null)] : years.Select(y => s.In(y, null)));
        return Hours(this).Any(a => Hours(other).Any(b => a.Start < b.End && b.Start < a.End));
    }

    /// <summary>
    /// What is wrong with the years of the spans that hang on a saint's feast, each a warning for the author: the reader cannot know, as it
    /// has no table of the saints. The mod is played, and the state is never on, or longer than was meant.
    /// </summary>
    public static IEnumerable<string> WrongYears(ModFolder mod, IGameData data)
    {
        ArgumentNullException.ThrowIfNull(mod);
        foreach (var one in mod.CityStates.Where(s => s.Dates is not null))
        {
            foreach (var (span, n) in one.Dates!.Spans.Select((s, i) => (s, i + 1)).Where(s => s.s.ByAFeast))
            {
                // (a saint no played mod adds has no number)
                if (!new[] { span.From, span.Until }.OfType<EventDay.Feast>().All(f => f.Saint >= 0 && f.Saint < data.SaintCount))
                {
                    continue;
                }
                if (span.WrongYears(data) is { } wrong)
                {
                    yield return $"city state \"{one.Id}\", \"dates\" {n.ToString(System.Globalization.CultureInfo.InvariantCulture)} {wrong}";
                }
            }
        }
    }

    /// <summary>
    /// Whether any span of the mod has both its years and a saint's feast: only then <see cref="WrongYears"/> has to be asked.
    /// </summary>
    public static bool NeedsTheSaints(ModFolder mod) =>
        mod?.CityStates.Any(s => s.Dates?.Spans.Any(d => d is { ByAFeast: true, UntilYear: not null }) == true) == true;

    /// <summary>Ends the state at a place, if it is on there by the calendar: it comes back with the next span of days that begins.</summary>
    public void End(GameState game, CardPlace place)
    {
        if (Places.Contains(place) && IsOn(game, place))
        {
            var ended = ModStates.Of(game, mod).EndedStates;
            if (!ended.TryGetValue(state, out var places))
            {
                ended[state] = places = new Dictionary<string, int>(StringComparer.Ordinal);
            }
            places[KeyOf(place)] = ModStates.HourNumber(game.Date);
        }
    }

    // whether one of the spans is on at one of the places now, begun after the hour a card last ended the state there
    private bool IsOn(GameState game, CardPlace place)
    {
        int? ended = ModStates.All(game).TryGetValue(mod, out var memory) && memory.EndedStates.TryGetValue(state, out var places)
            && places.TryGetValue(KeyOf(place), out var hour) ? hour : null;
        var now = ModStates.HourNumber(game.Date);
        return Spans.Any(s => s.IsOn(now, ended, game));
    }

    // a place as the companion file names it: the game's by its number, a mod's new one by its id, one of a map by the map's full name and
    // its id there
    private static string KeyOf(CardPlace place) => place.NewPlaceId ?? (place.Map is not null ? place.ToString() : null)
        ?? place.Index.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
