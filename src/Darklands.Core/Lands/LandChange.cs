using Darklands.Core.Events;
using Darklands.Core.World;

namespace Darklands.Core.Lands;

/// <summary>
/// The party goes from one land to another: the one step behind a ship's passage, a border crossed on foot, a saved game taken up on a map,
/// and a new game begun on one. The land it leaves is put away whole (<see cref="LandAway"/>), the other is brought in, and what happened
/// there meanwhile is caught up (<see cref="CatchUp"/>). The party itself, its goods and its own events (<see cref="TravellingEvents"/>) go
/// with it.
/// </summary>
// Not in the original: the 1.3 mods' second map.
public static class LandChange
{
    /// <summary>
    /// Brings the party into the city numbered <paramref name="city"/> of another land. <paramref name="to"/> are that land's files: its
    /// places are read from them on the first visit only. Returns the messages of what ended there while the party was away, for the log.
    /// If anything goes wrong the party is where it was, with everything as it was, and the error goes to the caller.
    /// </summary>
    /// <param name="homeHarbour">When it leaves home from another spot than a harbour (a card's <c>sail</c>): the city there it counts as
    /// having left from.</param>
    public static IReadOnlyList<GameMessage> Sail(GameState s, LandFiles to, int city, int? homeHarbour = null)
    {
        ArgumentNullException.ThrowIfNull(to);
        if (city < 0 || city >= (to.Data.Map?.CityCount ?? Location.CityCount))
        {
            throw new ArgumentOutOfRangeException(nameof(city), city, "no such city there");
        }
        return Go(s, to, city, null, homeHarbour);
    }

    /// <summary>
    /// Brings the party on foot to a square of the travel map of another land, in no place. All else is as by ship (<see cref="Sail"/>): at
    /// home the party counts as having left from the city nearest to where it stood, and as having come back to the one nearest to the
    /// square.
    /// </summary>
    public static IReadOnlyList<GameMessage> Walk(GameState s, LandFiles to, MapPosition square)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(to);
        return Go(s, to, GameState.Wilderness, square, s.Data.Map is null ? Rules.LocationRules.NearestCity(s, s.MapPosition.X, s.MapPosition.Y) : null);
    }

    // into the city of that number, or onto the square on the road
    private static IReadOnlyList<GameMessage> Go(GameState s, LandFiles to, int city, MapPosition? onTheRoad, int? homeHarbour)
    {
        ArgumentNullException.ThrowIfNull(s);
        var map = to.Data.Map;
        if (map?.FullName == s.Data.Map?.FullName)
        {
            throw new ArgumentException($"the party is in {map?.FullName ?? "the game's own lands"} already", nameof(to));
        }
        // everything that is read from files is read before anything is changed
        var known = s.Lands.Of(map?.FullName);
        var next = known ?? LandAway.Fresh(to, s.Date, map is null ? [] : ModStates.TakeAhead(s, map));
        var arrival = onTheRoad ?? next.Places[city].Position;
        var left = LandAway.Of(s);
        var (log, date, record) = (s.Events.Contents(), s.Date, s.City);
        var putBack = known?.Remember() + Remember(s);
        IReadOnlyList<GameMessage> unseen = [];
        try
        {
            var party = PartysOwn(s);
            next.BringInto(s);
            if (known is not null)
            {
                unseen = CatchUp.Run(s, known.LeftOn, arrival);
            }
            TakeAlong(s, party);
            (s.CurrentLocation, s.MapPosition) = (city, arrival);
        }
        catch
        {
            left.BringInto(s);
            s.Events.PutBack(log);
            (s.Date, s.City) = (date, record);
            putBack();
            throw;
        }
        if (map is null)
        {
            left.Harbour = city >= 0 ? city : Rules.LocationRules.NearestCity(s, arrival.X, arrival.Y);
        }
        else if (left.Map is not null)
        {
            // from one mod's map to another: home is as far as before
            left.Harbour = s.Lands.Home!.Place;
        }
        else if (homeHarbour is { } quay)
        {
            (left.Place, left.Square) = (quay, left.Places[quay].Position);
        }
        if (map is not null)
        {
            ModStates.DropAhead(s, map.FullName);
        }
        s.Lands.Remove(map?.FullName);
        s.Lands.Put(left);
        return unseen;
    }

    // what a voyage changes of the party's own: the places its events name, those that wait for room, and the journal's groups
    private static Action Remember(GameState s)
    {
        var places = PartysOwn(s).Select(e => (e.Event, e.Event.Location)).ToList();
        List<TimedEvent> waiting = [.. s.Lands.EventsWaiting];
        var journal = (QuestJournals.Find(s)?.Entries ?? []).Select(e => (Entry: e, e.Group, e.Ending, e.Until)).ToList();
        return () =>
        {
            places.ForEach(p => p.Event.Location = p.Location);
            s.Lands.EventsWaiting.Clear();
            s.Lands.EventsWaiting.AddRange(waiting);
            journal.ForEach(e => (e.Entry.Group, e.Entry.Ending, e.Entry.Until) = (e.Group, e.Ending, e.Until));
        };
    }

    /// <summary>
    /// Takes a saved game up on the map it was saved on: the game has been read as at home (<see cref="AsAtHome"/>), and
    /// <paramref name="there"/> is the map as it was, with the party's place in it. Home is put away as left on <paramref name="leftOn"/>.
    /// Nothing is caught up and nothing drawn: no time has passed.
    /// </summary>
    public static void TakeUp(GameState s, LandAway there, Time.GameDate leftOn)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(there);
        var home = LandAway.Of(s, leftOn);
        var party = PartysOwn(s);
        there.BringInto(s);
        TakeAlong(s, party);
        s.Lands.Remove(there.Map);
        s.Lands.Put(home);
    }

    /// <summary>
    /// Whether a game with these rules may be on a mod's map: never with the Original rules, nor with a custom set made from them, nor as
    /// the testers' faithful game. Those are the game of 1992, and it knows one world.
    /// </summary>
    public static bool AllowedWith(OriginalBehaviour rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return rules.Preset is not (RulePreset.Original or RulePreset.Faithful);
    }

    /// <summary>The party's own events, with the slots they have.</summary>
    internal static List<(int Slot, TimedEvent Event)> PartysOwn(GameState s) => [.. s.Events.All().Where(e => TravellingEvents.Travels(e.Event))];

    /// <summary>
    /// Adds the party's own events to those of the land it has come to. Each takes the slot it had when that is free, so that a voyage out
    /// and back leaves the log as it was. With more than the log holds, those that end soonest wait (<see cref="LandsAway.EventsWaiting"/>).
    /// </summary>
    internal static void TakeAlong(GameState s, List<(int Slot, TimedEvent Event)> party)
    {
        var room = EventLog.Capacity - s.Events.InUse;
        // (those that end together by what they are, not by their slots, which a saved game gives them anew)
        var bySoonestLast = party.OrderByDescending(e => (e.Event.End.Year, e.Event.End.Month, e.Event.End.Day, e.Event.End.Hour))
            .ThenBy(e => (e.Event.Kind, e.Event.Type, e.Event.Owner, e.Event.Value, e.Event.Extra)).ToList();
        var goIn = bySoonestLast.Take(room).OrderBy(e => e.Slot).ToList();
        var noSlot = new Queue<TimedEvent>();
        foreach (var (slot, e) in goIn)
        {
            // the place it names is a place of the land left; no reader of these kinds asks for it
            e.Location = GameState.Wilderness;
            if (s.Events[slot] is null)
            {
                s.Events.Put(slot, e);
            }
            else
            {
                noSlot.Enqueue(e);
            }
        }
        for (var slot = 0; noSlot.Count > 0; slot++)
        {
            if (s.Events[slot] is null)
            {
                s.Events.Put(slot, noSlot.Dequeue());
            }
        }
        foreach (var (_, e) in bySoonestLast.Skip(room))
        {
            e.Location = GameState.Wilderness;
            s.Lands.EventsWaiting.Add(e);
        }
    }
}
