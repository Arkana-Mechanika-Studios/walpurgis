using Darklands.Core.Events;
using Darklands.Core.Rules;
using Darklands.Core.Time;
using Darklands.Core.World;

namespace Darklands.Core.Lands;

/// <summary>
/// What happened in a land while the party was away, done when it comes back: the land's deadlines ran out one after the other, each on its
/// own day, and robber knights took ruined castles again. Nothing new began there: no dragon, no trouble at a mine, no sabbat of a new month
/// (REGION-7: the land waits).
/// </summary>
// Not in the original: the 1.3 mods' second map.
public static class CatchUp
{
    /// <summary>
    /// The most ends of one return. A sabbat's nights follow one another for as long as the party was away, about sixteen ends in a year;
    /// what is beyond the limit ends at the next hour, as the game ends it.
    /// </summary>
    public const int MostEnds = 2000;

    /// <summary>The most robber knights' castles rebuilt at one return: a year of the game's own.</summary>
    public const int MostCastles = 4;

    /// <summary>
    /// Catches up from <paramref name="leftOn"/> to today, with the land's own places and events in the state and nobody of the party there.
    /// <paramref name="arrival"/> is where the party arrives: the search for a ruined castle starts there. Returns the messages the game
    /// would have shown at the ends; they are for the log, not for the player, who was not there.
    /// </summary>
    public static IReadOnlyList<GameMessage> Run(GameState s, GameDate leftOn, MapPosition arrival)
    {
        ArgumentNullException.ThrowIfNull(s);
        var (today, place, messages) = (s.Date, s.CurrentLocation, s.Messages);
        var unseen = new GameMessageLog();
        try
        {
            s.Messages = unseen;
            s.CurrentLocation = GameState.Wilderness;
            for (var ends = 0; ends < MostEnds && FirstEnd(s, today) is { } slot; ends++)
            {
                var e = s.Events[slot]!;
                s.Date = Later(leftOn, OnTheCalendar(e.End));
                // the day after an appointment (kind 0x3B) is noted where the party is: here, where the appointment was
                s.CurrentLocation = e.ExpiryHandler == ExpiryHandler.FollowUp ? e.Location : GameState.Wilderness;
                EventExpiry.End(s, slot);
                s.CurrentLocation = GameState.Wilderness;
                QuestJournals.Find(s)?.Follow(s, withoutTheParty: true);
            }
            s.Date = today;
            for (var castles = Math.Min(MostCastles, CastleMonths(leftOn, today)); castles > 0; castles--)
            {
                MonthlyUpdate.RebuildRobberCastle(s, arrival);
            }
        }
        finally
        {
            (s.Date, s.CurrentLocation, s.Messages) = (today, place, messages);
        }
        return unseen.Posted;
    }

    /// <summary>The slot of the event whose end came first, of those that have ended by <paramref name="today"/>; null when none has.</summary>
    private static int? FirstEnd(GameState s, GameDate today) => s.Events.All()
        .Where(e => Compare(e.Event.End, today) <= 0)
        .OrderBy(e => Key(e.Event.End)).ThenBy(e => e.Slot)
        .Select(e => (int?)e.Slot).FirstOrDefault();

    /// <summary>
    /// How many times between the two dates the month came in which the game rebuilds a castle: April, July, October and January
    /// (<see cref="MonthlyUpdate.Run"/>: every month whose number, from 0, divides by three).
    /// </summary>
    internal static int CastleMonths(GameDate from, GameDate to)
    {
        // whole months since the year 0; a month's number divides by three when the count does
        var (first, last) = (from.Year * GameDate.MonthsPerYear + from.Month, to.Year * GameDate.MonthsPerYear + to.Month);
        return Math.Max(0, last / 3 - first / 3);
    }

    // The end of the game's "for ever" events is written as the 31st of a thirteenth month of 1499: on the calendar, the first of the new year.
    private static GameDate OnTheCalendar(GameDate date) =>
        date.Month >= GameDate.MonthsPerYear ? new GameDate(0, 1, 0, (short)(date.Year + 1)) : date;

    private static GameDate Later(GameDate a, GameDate b) => Compare(a, b) >= 0 ? a : b;

    // year, month, day, hour, as the game compares two dates (EventLog.HasEnded)
    private static (short, short, short, short) Key(GameDate date) => (date.Year, date.Month, date.Day, date.Hour);

    /// <summary>Which of two dates comes first, compared as the game compares them.</summary>
    internal static int Compare(GameDate a, GameDate b) => Key(a).CompareTo(Key(b));
}
