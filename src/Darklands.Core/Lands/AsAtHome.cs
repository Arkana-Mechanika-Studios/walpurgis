using Darklands.Core.Events;
using Darklands.Core.World;

namespace Darklands.Core.Lands;

/// <summary>
/// The game as its saved file must show it while the party is on a mod's map: the game's own lands as the party left them, and the party in
/// the harbour it sailed from, today, with all it carries. The original's saved game has no room for a second land, so the .SAV always
/// holds this one. The state itself is changed to it for the time of the writing, so that the same code writes every saved game; disposing
/// of this puts back every part exactly as it was. Those the party left on a map are not changed: whoever writes their records asks
/// <see cref="LandsAway.HarbourOf"/>.
/// </summary>
// Not in the original: the 1.3 mods' second map.
public sealed class AsAtHome : IDisposable
{
    /// <summary>The docks of a city, by day and by night: the card of the saved game. In a city without docks, its main street.</summary>
    private const int DocksByDay = 0x1F, DocksByNight = 0x20, StreetByDay = 0x06, StreetByNight = 0x08;

    private readonly GameState _state;
    private readonly object _log;
    private readonly CityRecord _city;
    private readonly (int Card, int Previous, int Saved, int Saved2, bool Resume) _cards;
    private readonly List<TimedEvent> _waiting;
    private readonly (Battles.Dungeons.DungeonVisit? Dungeon, InterruptedMenu? Menu, bool Encounter) _underWay;

    /// <summary>Shows <paramref name="s"/>, a game on a mod's map, as at home. While a battle runs the events are taken from its work file first.</summary>
    public AsAtHome(GameState s)
    {
        ArgumentNullException.ThrowIfNull(s);
        var home = s.Lands.Home ?? throw new InvalidOperationException("the party is not away from home");
        _state = s;
        _log = s.Events.Contents();
        _city = s.City;
        _cards = (s.CurrentCard, s.PreviousCard, s.SavedCard, s.SavedCard2, s.ResumeBattle);
        _waiting = [.. s.Lands.EventsWaiting];
        _underWay = (ModStates.Dungeon(s), ModStates.Interrupted(s), ModStates.EncounterUnderWay(s));
        if (s.Events.InBattle)
        {
            s.Events.Reload(s.Behaviour);
        }
        // the tasks of this land by its own events, before others are there
        QuestJournals.Find(s)?.Follow(s);
        Here = LandAway.Of(s);
        try
        {
            // the party's events are shown as copies: the live ones keep the place they name
            var party = LandChange.PartysOwn(s).Select(e => (e.Slot, e.Event.Copy())).ToList();
            home.BringInto(s);
            s.Lands.EventsWaiting.Clear();
            LandChange.TakeAlong(s, party);
            s.Lands.EventsWaiting.AddRange(_waiting);
            NotFitting = [.. s.Lands.EventsWaiting];
            s.CurrentCard = MenuOf(s, home.Place, docks: true);
            s.ResumeBattle = false;
            SetUnderWay((null, null, false));
        }
        catch
        {
            // nobody can dispose of what was never made
            Dispose();
            throw;
        }
    }

    /// <summary>The menu a party stands at in a city of the land it is in, by day or by night: the docks where there are any (or not asked for), else the main street.</summary>
    public static int MenuOf(GameState s, int city, bool docks)
    {
        ArgumentNullException.ThrowIfNull(s);
        var atTheQuay = docks && (s.Data.LoadCity(city).Contents & (int)CityContents.Docks) != 0;
        return s.Date.IsDaylight ? atTheQuay ? DocksByDay : StreetByDay : atTheQuay ? DocksByNight : StreetByNight;
    }

    /// <summary>The land the party is in, as it is (in a battle: as it is when the battle is over).</summary>
    public LandAway Here { get; }

    /// <summary>The party's own events that the saved game has no room for.</summary>
    public IReadOnlyList<TimedEvent> NotFitting { get; }

    /// <summary>Puts the game back on the map, every part as it was.</summary>
    public void Dispose()
    {
        Here.BringInto(_state);
        _state.Events.PutBack(_log);
        _state.City = _city;
        (_state.CurrentCard, _state.PreviousCard, _state.SavedCard, _state.SavedCard2, _state.ResumeBattle) = _cards;
        _state.Lands.EventsWaiting.Clear();
        _state.Lands.EventsWaiting.AddRange(_waiting);
        SetUnderWay(_underWay);
    }

    // a mod's dungeon, its event on a date and its encounter on the road happen on the map: at home none is under way
    private void SetUnderWay((Battles.Dungeons.DungeonVisit? Dungeon, InterruptedMenu? Menu, bool Encounter) what)
    {
        ModStates.SetDungeon(_state, what.Dungeon);
        ModStates.SetInterrupted(_state, what.Menu);
        ModStates.SetEncounterUnderWay(_state, what.Encounter);
    }
}
