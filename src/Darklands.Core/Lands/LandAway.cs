using Darklands.Core.Battles;
using Darklands.Core.Events;
using Darklands.Core.Items;
using Darklands.Core.Time;
using Darklands.Core.World;

namespace Darklands.Core.Lands;

/// <summary>A land the party has not been to: what the game reads there, and its places as its author made them, fresh at every call.</summary>
// Not in the original: the 1.3 mods' second map.
public sealed record LandFiles(IGameData Data, Func<List<Location>> Places)
{
    /// <summary>
    /// Whether the party can stand on a square of the travel map: a saved game asks, as the author may have put the sea there since. Without
    /// it every square inside the map is taken to be land.
    /// </summary>
    public Func<int, int, bool>? CanStand { get; init; }
}

/// <summary>
/// A land as the party left it: everything of <see cref="GameState"/> that belongs to a land and not to the party. The state holds the land
/// the party is in; the others wait here, unchanged, until the party comes back (<see cref="LandChange"/>). Which part of the state is whose
/// is listed, and held complete, by the tests (StateOwnershipTests).
/// </summary>
/// <remarks>
/// The places and events are the game's own objects, not copies. While a land is away nothing else holds them, so nothing changes them.
/// </remarks>
// Not in the original: the 1.3 mods' second map. The original knows one world.
public sealed class LandAway
{
    /// <summary>What the game reads there. Its <see cref="IGameData.Map"/> tells which land it is.</summary>
    public required IGameData Data { get; init; }

    /// <summary>The land's name: a mod's map by its full name, or null, the game's own lands.</summary>
    public string? Map => Data.Map?.FullName;

    /// <summary>Its places, by their numbers.</summary>
    public required List<Location> Places { get; init; }

    /// <summary>The events that stay with it (<see cref="TravellingEvents"/>), each with the slot it had.</summary>
    public List<(int Slot, TimedEvent Event)> Events { get; init; } = [];

    /// <summary>The things left at its places (<see cref="ItemStores.Contents"/>).</summary>
    public object Stores { get; init; } = new ItemStores().Contents();

    /// <summary>What the mods hold for its places (<see cref="ModStates.PlaceValuesOf"/>).</summary>
    public Dictionary<string, ModPlaceValues> ModValues { get; init; } = new(StringComparer.Ordinal);

    /// <summary>The states the mods declare for its cities; null for a land the party has not been to in this run of the program.</summary>
    public CityStates? CityStates { get; init; }

    /// <summary>The place of the last battle there, the levels of it that are cleared, and the battles fought (<see cref="GameState.Battlefield"/>).</summary>
    public (int LastLocation, int ClearedLevels, int BattlesFought) Battlefield { get; init; }

    /// <summary>The last battle there, as a saved game keeps it (<see cref="GameState.BattleFile"/>).</summary>
    public BattleFile? BattleFile { get; init; }

    /// <summary>The progress in the last castle there (<see cref="GameState.LastCastleFlags"/>).</summary>
    public int LastCastleFlags { get; init; }

    /// <summary>The terrain under the party and how it last left the travel map (<see cref="GameState.PartyTerrain"/>, <see cref="GameState.MapLeaveMode"/>).</summary>
    public (int Terrain, int LeaveMode) OnTheMap { get; init; }

    /// <summary>The place the party was in when it left, normally the harbour it sailed from.</summary>
    public int Place { get; set; } = GameState.Wilderness;

    /// <summary>The square the party stood on.</summary>
    public MapPosition Square { get; set; }

    /// <summary>
    /// For a mod's map: the city at home the party last sailed to from it, where a saved game has those it left on the map. Not asked while
    /// the party is on that map (<see cref="LandsAway.HarbourOf"/>).
    /// </summary>
    public int Harbour { get; set; } = GameState.Wilderness;

    /// <summary>When the party left. The land's deadlines are dates of the one calendar, so nothing else needs to be kept of time.</summary>
    public GameDate LeftOn { get; init; }

    /// <summary>The land the party is in, as it is now. Nothing is changed. <paramref name="leftOn"/>: the day it was left, today if not said.</summary>
    public static LandAway Of(GameState s, GameDate? leftOn = null)
    {
        ArgumentNullException.ThrowIfNull(s);
        return new()
        {
            Data = s.Data,
            Places = [.. s.Locations],
            Events = [.. s.Events.All().Where(e => !TravellingEvents.Travels(e.Event))],
            Stores = s.ItemStores.Contents(),
            ModValues = ModStates.PlaceValuesOf(s),
            CityStates = s.CityStates,
            Battlefield = (s.Battlefield.LastLocation, s.Battlefield.ClearedLevels, s.Battlefield.BattlesFought),
            BattleFile = s.BattleFile,
            LastCastleFlags = s.LastCastleFlags,
            OnTheMap = (s.PartyTerrain, s.MapLeaveMode),
            Place = s.CurrentLocation,
            Square = s.MapPosition,
            LeftOn = leftOn ?? s.Date,
        };
    }

    /// <summary>
    /// Remembers what the catching-up of this land may change of its places and events, which are the game's own objects; what is returned
    /// puts it back, for a voyage that fails.
    /// </summary>
    internal Action Remember()
    {
        var places = Places.Select(p => (Place: p, p.Icon, p.ArrivalCard, p.EncounterCard, p.NoticeRange, p.Reputation, p.Flags, p.CacheHandle, p.Mark,
            Values: (int[])p.LocalValues.Clone(), Recorded: (int[])p.Recorded.Clone())).ToList();
        var events = Events.Select(e => (e.Slot, e.Event.Copy())).ToList();
        return () =>
        {
            foreach (var was in places)
            {
                var p = was.Place;
                (p.Icon, p.ArrivalCard, p.EncounterCard, p.NoticeRange) = (was.Icon, was.ArrivalCard, was.EncounterCard, was.NoticeRange);
                (p.Reputation, p.Flags, p.CacheHandle, p.Mark) = (was.Reputation, was.Flags, was.CacheHandle, was.Mark);
                was.Values.CopyTo(p.LocalValues, 0);
                was.Recorded.CopyTo(p.Recorded, 0);
            }
            Events.Clear();
            Events.AddRange(events);
        };
    }

    /// <summary>
    /// A land the party has never been to. Its files are read here, so whatever is wrong with them is known before the party leaves.
    /// <paramref name="values"/>: what the mods' cards have set for its places already (<see cref="ModStates.TakeAhead"/>).
    /// </summary>
    public static LandAway Fresh(LandFiles files, GameDate today, Dictionary<string, ModPlaceValues>? values = null)
    {
        ArgumentNullException.ThrowIfNull(files);
        return new() { Data = files.Data, Places = files.Places(), LeftOn = today, ModValues = values ?? new(StringComparer.Ordinal) };
    }

    /// <summary>
    /// Makes this the land the party is in, exactly as it was left: every part of the state that is a land's is replaced. Of the event log
    /// only this land's events are there afterwards; whoever calls adds the party's own.
    /// </summary>
    public void BringInto(GameState s)
    {
        ArgumentNullException.ThrowIfNull(s);
        s.Data = Data;
        s.Locations.Clear();
        s.Locations.AddRange(Places);
        s.Events.Clear();
        foreach (var (slot, e) in Events)
        {
            s.Events.Put(slot, e);
        }
        s.ItemStores.PutBack(Stores);
        ModStates.SetPlaceValues(s, ModValues);
        s.CityStates = CityStates;
        (s.Battlefield.LastLocation, s.Battlefield.ClearedLevels, s.Battlefield.BattlesFought) = Battlefield;
        s.BattleFile = BattleFile;
        s.LastCastleFlags = LastCastleFlags;
        (s.PartyTerrain, s.MapLeaveMode) = OnTheMap;
        s.CurrentLocation = Place;
        s.MapPosition = Square;
    }
}

/// <summary>The lands the party is not in, and the party's own events that found no room in the log.</summary>
// Not in the original: the 1.3 mods' second map.
public sealed class LandsAway
{
    private readonly Dictionary<string, LandAway> _lands = new(StringComparer.Ordinal);

    /// <summary>The lands away of a game with this roster: their events that name a character by number follow when one leaves the roster for good.</summary>
    public LandsAway(Characters.CharacterRoster roster)
    {
        ArgumentNullException.ThrowIfNull(roster);
        roster.Forgotten += Forget;
    }

    /// <summary>The lands away, in the order of their names; home, when it is away, comes first.</summary>
    public IReadOnlyList<LandAway> All => [.. _lands.OrderBy(l => l.Key, StringComparer.Ordinal).Select(l => l.Value)];

    /// <summary>The game's own lands while the party is on a mod's map, else null. The party stands in the harbour it sailed from there.</summary>
    public LandAway? Home => Of(null);

    /// <summary>The land of that name (null: the game's own), or null when the party is in it or has never been to it.</summary>
    public LandAway? Of(string? map) => _lands.GetValueOrDefault(map ?? "");

    /// <summary>
    /// The city at home where the game of 1992, and this one without the mod, finds those the party left on that map: the harbour it sailed
    /// from, or, once it is back, the one it came to.
    /// </summary>
    public int HarbourOf(string map) => Of(map)?.Harbour ?? Home?.Place ?? GameState.Wilderness;

    /// <summary>Puts a land away.</summary>
    public void Put(LandAway land)
    {
        ArgumentNullException.ThrowIfNull(land);
        _lands[land.Map ?? ""] = land;
    }

    /// <summary>The land is away no longer.</summary>
    public void Remove(string? map) => _lands.Remove(map ?? "");

    /// <summary>
    /// The party's own events that found no free slot when it changed lands, soonest end last. The game's log holds 300, and one more would
    /// write past it in a saved game. They go in as soon as there is room; no game seen so far has come near it.
    /// </summary>
    public List<TimedEvent> EventsWaiting { get; } = [];

    /// <summary>Puts waiting events into the log while it has room (<see cref="EventsWaiting"/>).</summary>
    public void PutWaitingEvents(GameState s)
    {
        ArgumentNullException.ThrowIfNull(s);
        for (var slot = 0; slot < EventLog.Capacity && EventsWaiting.Count > 0; slot++)
        {
            if (s.Events[slot] is null)
            {
                s.Events.Put(slot, EventsWaiting[0]);
                EventsWaiting.RemoveAt(0);
            }
        }
    }

    private void Forget(int entry)
    {
        foreach (var land in _lands.Values)
        {
            land.Events.RemoveAll(e => TravellingEvents.NamesACharacter(e.Event) && e.Event.Type == entry);
            foreach (var (_, e) in land.Events.Where(e => TravellingEvents.NamesACharacter(e.Event) && e.Event.Type > entry))
            {
                e.Type--;
            }
        }
    }
}
