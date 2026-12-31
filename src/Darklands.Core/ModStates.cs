using System.Runtime.CompilerServices;
using Darklands.Core.Time;

namespace Darklands.Core;

/// <summary>
/// The state one mod keeps in a game (docs/MODS.md "Mod state"): its declared flags, counters and dates, for the whole game or one
/// value per location, and the hours at which values set "for" a time go back to their defaults. Values are whole numbers (a flag 1
/// or 0, a date a day number); a value at its default is not held. Also its quests (docs/MODS.md "Quests", release 1.3 V6): each
/// started quest's status, start, deadline and journal entries.
/// </summary>
/// <remarks>
/// New code (no original). It lives beside the game, never in it: the .SAV and the game's 300-slot event log stay the original's
/// (the user's decision, Q16 of the data-seam design note), and the companion file (<c>DKSAVEn.MODS.JSON</c>) keeps it.
/// </remarks>
public sealed class ModState
{
    /// <summary>The largest counter, either way.</summary>
    public const int MaxCounter = 999999;

    /// <summary>The mod's version that last wrote the state (shown in the log when an update drops a value; nothing depends on it).</summary>
    public string Version { get; set; } = "";

    /// <summary>The game-wide values by name.</summary>
    public Dictionary<string, int> Game { get; } = new(StringComparer.Ordinal);

    /// <summary>The values held per location: location number, then name.</summary>
    public Dictionary<int, Dictionary<string, int>> Places { get; } = [];

    /// <summary>The absolute hour (<see cref="ModStates.HourNumber"/>) a value set "for" a time ends at, by <see cref="Key"/>.</summary>
    public Dictionary<string, int> Until { get; } = new(StringComparer.Ordinal);

    /// <summary>The key of a value in <see cref="Until"/> and the companion file: <c>game/name</c> or <c>places/41/name</c>.</summary>
    public static string Key(string name, int? place) =>
        place is { } p ? $"places/{p.ToString(System.Globalization.CultureInfo.InvariantCulture)}/{name}" : $"game/{name}";

    /// <summary>The quests the mod started in this game, by the quest's id (a quest never started, or forgotten, is not held).</summary>
    public Dictionary<string, ModQuest> Quests { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The absolute hour (<see cref="ModStates.HourNumber"/>) each of the mod's encounters with a <c>notAgainDays</c> was last met,
    /// by the card it starts (release 1.3 V7, docs/MODS.md "Encounters"): kept by the engine, never by a card. Empty until one is met.
    /// </summary>
    public Dictionary<int, int> EncountersMet { get; } = [];

    /// <summary>
    /// What the game remembers of the mod's events on the travel map, by the event's id (docs/MODS.md "Map events"): kept by the engine,
    /// never by a card. Empty until the party comes to one.
    /// </summary>
    public Dictionary<string, MapEventMemory> MapEvents { get; } = new(StringComparer.Ordinal);

    /// <summary>What the game remembers of the mod's events on a date (docs/MODS.md "Events on a date"). Empty for a mod without one.</summary>
    public ModEventMemory Events { get; } = new();

    /// <summary>The mod's dungeons the party has been in, as it left them, by <see cref="Battles.Dungeons.DungeonVisit.Key"/> (docs/MODS.md "Dungeons").</summary>
    public Dictionary<string, Battles.Dungeons.DungeonMemory> Dungeons { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The people the mod's cards let join the party (docs/MODS.md "Companions"), by the companion's id or full name: the mark on the event of the
    /// game that ends their time (<see cref="Rules.Companions"/>). One who has left or died may still be listed: the mark says whether anybody has it.
    /// </summary>
    public Dictionary<string, int> Companions { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Where a card ended a city state that lasts by the calendar (docs/MODS.md "City states"), by the state's name and the place (a place of the
    /// game's own map by its number, a mod's new place by its id): the absolute hour (<see cref="ModStates.HourNumber"/>) it did. The spans of days
    /// begun by then are over there, a later one is not.
    /// </summary>
    public Dictionary<string, Dictionary<string, int>> EndedStates { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The values cards set for places of a map the party has not been to yet, with the hour each ends at (null: it stays): a map's places
    /// have no numbers in this game before the party first comes there, and then the values are laid on them
    /// (<see cref="ModStates.TakeAhead"/>).
    /// </summary>
    // Not in the original: the 1.3 mods' second map.
    public Dictionary<ValueAhead, (int Value, int? Until)> Ahead { get; } = [];

    // a span of days is a year long at most, a little more when it hangs on Easter
    private const int EndKeptHours = 2 * GameDate.DaysPerYear * GameDate.HoursPerDay;

    /// <summary>
    /// Whether it holds nothing (every value at its default, no quest started, no encounter or map event met, no event on a date known, no dungeon entered,
    /// nobody taken into the party, no city state ended before its day, nothing set for a map not seen yet).
    /// </summary>
    public bool IsEmpty => Game.Count == 0 && Places.Values.All(p => p.Count == 0) && Quests.Count == 0 && EncountersMet.Count == 0 && MapEvents.Count == 0
        && Events.IsEmpty && Dungeons.Count == 0 && Companions.Count == 0 && EndedStates.Count == 0 && Ahead.Count == 0;

    /// <summary>The value now: its default (0) when not held, or when its time ran out at <paramref name="hour"/>.</summary>
    public int Read(string name, int? place, int hour)
    {
        if (place is { } p)
        {
            return new ModPlaceValues(Places, Until).Read(name, p, hour);
        }
        return Until.TryGetValue(Key(name, null), out var end) && hour >= end ? 0 : Game.GetValueOrDefault(name);
    }

    /// <summary>
    /// Sets a value (0 clears it), ending at the absolute hour <paramref name="until"/> (null: it stays). A value set again without a
    /// time loses its old end.
    /// </summary>
    public void Write(string name, int? place, int value, int? until)
    {
        if (place is { } p)
        {
            new ModPlaceValues(Places, Until).Write(name, p, value, until);
            return;
        }
        var key = Key(name, null);
        if (value == 0)
        {
            Game.Remove(name);
            Until.Remove(key);
            return;
        }
        Game[name] = value;
        if (until is { } end)
        {
            Until[key] = end;
        }
        else
        {
            Until.Remove(key);
        }
    }

    /// <summary>
    /// Drops the values whose time ran out at <paramref name="hour"/> and the ends of city states so long ago that no span of days they ended can still last, and marks as expired the
    /// quests whose deadline passed (before a save writes them: the companion file then says "expired", as the quest already reads).
    /// </summary>
    public void DropExpired(int hour)
    {
        foreach (var quest in Quests.Values)
        {
            quest.Status = quest.StatusAt(hour);
        }
        foreach (var key in Until.Where(u => hour >= u.Value).Select(u => u.Key).ToList())
        {
            var parts = key.Split('/');
            Write(parts[^1], parts.Length == 3 ? int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture) : null, 0, null);
            Until.Remove(key);
        }
        foreach (var ahead in Ahead.Where(a => hour >= a.Value.Until).Select(a => a.Key).ToList())
        {
            Ahead.Remove(ahead);
        }
        foreach (var (state, places) in EndedStates)
        {
            foreach (var place in places.Where(p => hour >= p.Value + EndKeptHours).Select(p => p.Key).ToList())
            {
                places.Remove(place);
            }
            if (places.Count == 0)
            {
                EndedStates.Remove(state);
            }
        }
    }
}

/// <summary>The values one mod holds per place of one land, and the hours they end at, as <see cref="ModState"/> keeps them.</summary>
public sealed record ModPlaceValues(Dictionary<int, Dictionary<string, int>> Places, Dictionary<string, int> Until)
{
    /// <summary>The value at a place now (<see cref="ModState.Read"/>).</summary>
    public int Read(string name, int place, int hour) =>
        Until.TryGetValue(ModState.Key(name, place), out var end) && hour >= end ? 0
        : Places.TryGetValue(place, out var values) ? values.GetValueOrDefault(name) : 0;

    /// <summary>Sets the value at a place (<see cref="ModState.Write"/>).</summary>
    public void Write(string name, int place, int value, int? until)
    {
        var key = ModState.Key(name, place);
        if (value == 0)
        {
            Until.Remove(key);
            if (Places.TryGetValue(place, out var held) && held.Remove(name) && held.Count == 0)
            {
                Places.Remove(place);
            }
            return;
        }
        if (!Places.TryGetValue(place, out var values))
        {
            Places[place] = values = new Dictionary<string, int>(StringComparer.Ordinal);
        }
        values[name] = value;
        if (until is { } end)
        {
            Until[key] = end;
        }
        else
        {
            Until.Remove(key);
        }
    }
}

/// <summary>Names a value a mod holds for a place of a map the party has not been to (<see cref="ModState.Ahead"/>).</summary>
/// <param name="Map">The map's name for good, "my-mod:northland".</param>
/// <param name="Place">What its author calls the place.</param>
/// <param name="Name">The value's name.</param>
public readonly record struct ValueAhead(string Map, string Place, string Name);

/// <summary>What a game remembers of one map event of a mod (docs/MODS.md "Map events").</summary>
/// <param name="MetHour">The absolute hour (<see cref="ModStates.HourNumber"/>) it last came up, or null: not yet.</param>
/// <param name="Resting">It had its turn and the party has not left its circle since: it waits until the party has gone and come back.</param>
public readonly record struct MapEventMemory(int? MetHour, bool Resting);

/// <summary>Where a mod's quest stands (docs/MODS.md "Quests").</summary>
public enum QuestStatus
{
    /// <summary>Never started in this game (or forgotten): the quest is not held.</summary>
    NotStarted,

    /// <summary>Started, not ended, its deadline (if any) not reached.</summary>
    Active,

    /// <summary>Ended by a card as done.</summary>
    Done,

    /// <summary>Ended by a card as failed.</summary>
    Failed,

    /// <summary>Still active when its deadline came: it reads as expired from that hour on, without a card running.</summary>
    Expired,
}

/// <summary>
/// One started quest of a mod (release 1.3 V6): its status, the hour it started, the hour its deadline comes (null: none), and the
/// journal entries it reached, in order (the last is the one shown). Entries are kept by name, never by text, so a translation or an
/// updated mod shows its own words.
/// </summary>
/// <remarks>New code (no original). Kept in the companion file under the mod's id, never in the game's event log (Q16).</remarks>
public sealed class ModQuest
{
    /// <summary>The most journal entries kept: the oldest go first beyond it.</summary>
    public const int MaxEntries = 64;

    /// <summary>The status as last written: <see cref="QuestStatus.Active"/> until a card ends the quest (see <see cref="StatusAt"/>).</summary>
    public QuestStatus Status { get; set; } = QuestStatus.Active;

    /// <summary>The absolute hour it started (<see cref="ModStates.HourNumber"/>).</summary>
    public int StartHour { get; set; }

    /// <summary>The absolute hour of its deadline, or null when it has none.</summary>
    public int? DeadlineHour { get; set; }

    /// <summary>The journal entries reached, by name, oldest first.</summary>
    public List<string> Entries { get; } = [];

    /// <summary>
    /// What was drawn and noted when it started: its giver, destination and reward (docs/MODS.md "Quest details"). Null for a quest
    /// that declares none, and for one started before its mod did.
    /// </summary>
    public ModQuestDetails? Details { get; set; }

    /// <summary>The journal entry shown now (the last reached), or null.</summary>
    public string? Entry => Entries.Count > 0 ? Entries[^1] : null;

    /// <summary>The status at <paramref name="hour"/>: an active quest whose deadline has come reads as expired.</summary>
    public QuestStatus StatusAt(int hour) =>
        Status == QuestStatus.Active && DeadlineHour is { } deadline && hour >= deadline ? QuestStatus.Expired : Status;

    /// <summary>
    /// The reward still waits: something was promised, it was not paid, and the quest did not fail or run out at <paramref name="hour"/>.
    /// </summary>
    public bool RewardWaits(int hour) => Details is { Reward: not null, Paid: false } && StatusAt(hour) is (QuestStatus.Active or QuestStatus.Done);

    /// <summary>Moves the journal to <paramref name="entry"/> (nothing when it is already the one shown).</summary>
    public void Reach(string entry)
    {
        if (Entry == entry)
        {
            return;
        }
        Entries.Add(entry);
        if (Entries.Count > MaxEntries)
        {
            Entries.RemoveAt(0);
        }
    }

    /// <summary>The status as the companion file and the Workshop write it: <c>active</c>, <c>done</c>, <c>failed</c>, <c>expired</c>.</summary>
    public static string Word(QuestStatus status) => status switch
    {
        QuestStatus.Active => "active",
        QuestStatus.Done => "done",
        QuestStatus.Failed => "failed",
        QuestStatus.Expired => "expired",
        _ => "not started",
    };

    /// <summary>The status a word names (<see cref="Word"/>), or null; "not started" is not a status a held quest has.</summary>
    public static QuestStatus? FromWord(string? word) => word switch
    {
        "active" => QuestStatus.Active,
        "done" => QuestStatus.Done,
        "failed" => QuestStatus.Failed,
        "expired" => QuestStatus.Expired,
        _ => null,
    };
}

/// <summary>
/// A page of a mod's card that waits for the player (<see cref="ModStates.PageShown"/>), or the game's own card to which one laid over it has
/// handed on.
/// </summary>
/// <param name="Mod">The id of the card's mod: of two that lie over one card of the game, the one whose page waits; "" for the game's own
/// card.</param>
/// <param name="Card">The card's number.</param>
/// <param name="Page">The page's id; "" for the game's own card.</param>
/// <param name="Fought">Whether the card has fought a battle: members who left the field come back at its end.</param>
/// <param name="Chosen">The slot of the member the card has chosen (<c>$ChosenOneName</c>).</param>
/// <param name="Item">The item the card has named (<c>$ItemName</c>).</param>
public sealed record CardPage(string Mod, int Card, string Page, bool Fought, int Chosen, int Item);

/// <summary>
/// The mods' state of each game being played (<see cref="ModState"/> by mod id), and the state of mods the game was played with
/// that are not loaded now, kept as the companion file had it so it comes back with the mod (the user's choice, 2026-12-12).
/// </summary>
/// <remarks>New code (no original). A game of the game's own cards only (Classic) has none.</remarks>
public static class ModStates
{
    private sealed class Store
    {
        public Dictionary<string, ModState> Mods { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, string> Dormant { get; } = new(StringComparer.Ordinal);

        public bool EncounterUnderWay { get; set; }

        public InterruptedMenu? Interrupted { get; set; }

        public bool CameByShip { get; set; }

        public bool ArrivalToCome { get; set; }

        public (int Card, string Page)? StartPage { get; set; }

        public CardPage? PageShown { get; set; }

        public Battles.Dungeons.DungeonVisit? Dungeon { get; set; }

        public List<string> PlacesFrom { get; } = [];
    }

    private static readonly ConditionalWeakTable<GameState, Store> Stores = new();

    /// <summary>The state of mod <paramref name="mod"/> in this game, made empty the first time it is asked for.</summary>
    public static ModState Of(GameState state, string mod)
    {
        var mods = Stores.GetValue(state, _ => new Store()).Mods;
        if (!mods.TryGetValue(mod, out var one))
        {
            one = new ModState();
            mods[mod] = one;
        }
        return one;
    }

    /// <summary>The mods with state in this game, by id (empty ones included until a save leaves them out).</summary>
    public static IReadOnlyDictionary<string, ModState> All(GameState state) =>
        Stores.TryGetValue(state, out var store) ? store.Mods : new Dictionary<string, ModState>();

    /// <summary>
    /// The state of mods not loaded now, by id, as the companion file wrote it (JSON text): it is written again into every later
    /// save, untouched, and read when the game is loaded with the mod again.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Dormant(GameState state) =>
        Stores.TryGetValue(state, out var store) ? store.Dormant : new Dictionary<string, string>();

    /// <summary>
    /// The values the mods hold per place, with the hours they end at. They are of the land the party is in: their numbers are other places
    /// in another one, so they are put away with it. <see cref="SetPlaceValues"/> brings them back.
    /// </summary>
    // Not in the original: the 1.3 mods' second map.
    public static Dictionary<string, ModPlaceValues> PlaceValuesOf(GameState state)
    {
        var values = new Dictionary<string, ModPlaceValues>(StringComparer.Ordinal);
        foreach (var (id, mod) in All(state))
        {
            var until = mod.Until.Where(u => IsOfAPlace(u.Key)).ToDictionary(StringComparer.Ordinal);
            if (mod.Places.Count > 0 || until.Count > 0)
            {
                values[id] = new(mod.Places.ToDictionary(), until);
            }
        }
        return values;
    }

    /// <summary>Gives the mods the values per place of another land in the stead of those they hold (<see cref="PlaceValuesOf"/>).</summary>
    public static void SetPlaceValues(GameState state, IReadOnlyDictionary<string, ModPlaceValues> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        foreach (var mod in All(state).Values)
        {
            mod.Places.Clear();
            foreach (var key in mod.Until.Keys.Where(IsOfAPlace).ToList())
            {
                mod.Until.Remove(key);
            }
        }
        foreach (var (id, one) in values)
        {
            var mod = Of(state, id);
            foreach (var (place, held) in one.Places)
            {
                mod.Places[place] = held;
            }
            foreach (var (key, hour) in one.Until)
            {
                mod.Until[key] = hour;
            }
        }
    }

    /// <summary>
    /// The values set ahead for the map the party now comes to for the first time (<see cref="ModState.Ahead"/>), by the numbers its places have, for
    /// <see cref="SetPlaceValues"/>. They stay as they are until <see cref="DropAhead"/>, so that a voyage that fails changes nothing.
    /// </summary>
    // Not in the original: the 1.3 mods' second map.
    public static Dictionary<string, ModPlaceValues> TakeAhead(GameState state, World.MapInfo map)
    {
        ArgumentNullException.ThrowIfNull(map);
        var values = new Dictionary<string, ModPlaceValues>(StringComparer.Ordinal);
        foreach (var (id, mod) in All(state))
        {
            var here = new ModPlaceValues([], new(StringComparer.Ordinal));
            foreach (var (ahead, set) in mod.Ahead.Where(a => a.Key.Map == map.FullName))
            {
                if (map.NumberOf(ahead.Place) is { } number)
                {
                    here.Write(ahead.Name, number, set.Value, set.Until);
                }
            }
            if (here.Places.Count > 0)
            {
                values[id] = here;
            }
        }
        return values;
    }

    /// <summary>The party has come to that map: nothing is set ahead for it any more.</summary>
    public static void DropAhead(GameState state, string map)
    {
        foreach (var mod in All(state).Values)
        {
            foreach (var ahead in mod.Ahead.Keys.Where(a => a.Map == map).ToList())
            {
                mod.Ahead.Remove(ahead);
            }
        }
    }

    private static bool IsOfAPlace(string key) => key.StartsWith("places/", StringComparison.Ordinal);

    /// <summary>
    /// Whether the cards running now were started by a mod's encounter on the road (release 1.3 V7): when they lead back to the map,
    /// the party is put in the wilderness first, as the game's own road cards do. False in a game without mod encounters.
    /// </summary>
    public static bool EncounterUnderWay(GameState state) => Stores.TryGetValue(state, out var store) && store.EncounterUnderWay;

    /// <summary>
    /// The menu a mod's event on a date came before, while the event's cards run (docs/MODS.md "Events on a date"), or null: none does.
    /// </summary>
    public static InterruptedMenu? Interrupted(GameState state) => Stores.TryGetValue(state, out var store) ? store.Interrupted : null;

    /// <summary>Remembers (or forgets, with null) the menu an event came before (<see cref="Interrupted"/>).</summary>
    public static void SetInterrupted(GameState state, InterruptedMenu? menu)
    {
        if (menu is not null || Stores.TryGetValue(state, out _))
        {
            Stores.GetValue(state, _ => new Store()).Interrupted = menu;
        }
    }

    /// <summary>
    /// The mods whose place changes this game was started with, by id (release 1.3 R6): a saved game keeps its own places, so a
    /// places mod reaches only the games started with it. Empty for a game started without one.
    /// </summary>
    public static IReadOnlyList<string> PlacesFrom(GameState state) =>
        Stores.TryGetValue(state, out var store) ? store.PlacesFrom : [];

    /// <summary>Records the mods whose place changes this game was started with (<see cref="PlacesFrom"/>): at a new game, and on load from the companion file.</summary>
    public static void SetPlacesFrom(GameState state, IEnumerable<string> mods)
    {
        var list = mods.Distinct(StringComparer.Ordinal).ToList();
        if (list.Count > 0 || Stores.TryGetValue(state, out _))
        {
            var kept = Stores.GetValue(state, _ => new Store()).PlacesFrom;
            kept.Clear();
            kept.AddRange(list);
        }
    }

    /// <summary>
    /// Opens mod card <paramref name="card"/> at its page <paramref name="page"/> the next time it runs, instead of its first (the Workshop's
    /// "Try from this page", WORKSHOP-1 step 4: a scenario's <c>cardPage</c>). Kept for that one run, never saved; null clears it.
    /// </summary>
    public static void SetStartPage(GameState state, int card, string? page)
    {
        if (page is not null || Stores.TryGetValue(state, out _))
        {
            Stores.GetValue(state, _ => new Store()).StartPage = page is null ? null : (card, page);
        }
    }

    /// <summary>
    /// The page mod card <paramref name="card"/> opens at this once (<see cref="SetStartPage"/>), or null for its first page; asking
    /// clears it, so the card runs from its first page again the next time.
    /// </summary>
    public static string? TakeStartPage(GameState state, int card)
    {
        if (!Stores.TryGetValue(state, out var store) || store.StartPage is not { } start || start.Card != card)
        {
            return null;
        }
        store.StartPage = null;
        return start.Page;
    }

    /// <summary>
    /// The mod's dungeon a card has sent the party into (docs/MODS.md "Dungeons"): from the card's order until the card takes its result.
    /// Null in a game without one.
    /// </summary>
    public static Battles.Dungeons.DungeonVisit? Dungeon(GameState state) => Stores.TryGetValue(state, out var store) ? store.Dungeon : null;

    /// <summary>Sets (or, with null, ends) the visit to a mod's dungeon (<see cref="Dungeon"/>).</summary>
    public static void SetDungeon(GameState state, Battles.Dungeons.DungeonVisit? visit)
    {
        if (visit is not null || Stores.TryGetValue(state, out _))
        {
            Stores.GetValue(state, _ => new Store()).Dungeon = visit;
        }
    }

    /// <summary>Marks (or clears) a mod's encounter as under way (<see cref="EncounterUnderWay"/>).</summary>
    public static void SetEncounterUnderWay(GameState state, bool underWay)
    {
        if (underWay || Stores.TryGetValue(state, out _))
        {
            Stores.GetValue(state, _ => new Store()).EncounterUnderWay = underWay;
        }
    }

    /// <summary>
    /// Whether the mod's cards running now met the party as it came by ship (docs/MODS.md "Arrivals"): what the place itself shows then is
    /// its wharf, not its gate. Until a card of the game's own runs.
    /// </summary>
    public static bool CameByShip(GameState state) => Stores.TryGetValue(state, out var store) && store.CameByShip;

    /// <summary>Remembers (or forgets) that the party came by ship (<see cref="CameByShip"/>).</summary>
    public static void SetCameByShip(GameState state, bool byShip)
    {
        if (byShip || Stores.TryGetValue(state, out _))
        {
            Stores.GetValue(state, _ => new Store()).CameByShip = byShip;
        }
    }

    /// <summary>
    /// Whether the river pirates came to the party's ship before a mod's arrival (docs/MODS.md "Arrivals") was shown: once their card is
    /// over, the arrival is still to come.
    /// </summary>
    public static bool ArrivalToCome(GameState state) => Stores.TryGetValue(state, out var store) && store.ArrivalToCome;

    /// <summary>Remembers (or forgets) that a mod's arrival is still to come (<see cref="ArrivalToCome"/>).</summary>
    public static void SetArrivalToCome(GameState state, bool toCome)
    {
        if (toCome || Stores.TryGetValue(state, out _))
        {
            Stores.GetValue(state, _ => new Store()).ArrivalToCome = toCome;
        }
    }

    /// <summary>
    /// The page of a mod's card that waits for the player now, when it is not simply the card's first one: a game saved there opens at it
    /// again. Null at any other time.
    /// </summary>
    public static CardPage? PageShown(GameState state) => Stores.TryGetValue(state, out var store) ? store.PageShown : null;

    /// <summary>Remembers (null: forgets) the page of a mod's card that waits for the player (<see cref="PageShown"/>).</summary>
    public static void SetPageShown(GameState state, CardPage? page)
    {
        if (page is not null || Stores.TryGetValue(state, out _))
        {
            Stores.GetValue(state, _ => new Store()).PageShown = page;
        }
    }

    /// <summary>Keeps a mod's state as the companion file has it (the mod is not loaded now).</summary>
    public static void KeepDormant(GameState state, string mod, string json) => Stores.GetValue(state, _ => new Store()).Dormant[mod] = json;

    /// <summary>
    /// The calendar day as a whole number (the year's days counted from the year 0, as the game's calendar has no leap years):
    /// <c>today</c> in a mod's expressions, and a date value. Not the game's 16-bit day number, which wraps.
    /// </summary>
    public static int DayNumber(Time.GameDate date) => date.Year * Time.GameDate.DaysPerYear + date.DayOfYear;

    /// <summary>The hour as a whole number (<see cref="DayNumber"/> × 24 + the hour): when a value set "for" a time ends.</summary>
    public static int HourNumber(Time.GameDate date) => DayNumber(date) * Time.GameDate.HoursPerDay + date.Hour;
}

/// <summary>
/// A value a mod declares, as the save folder knows it (the declaration's kind and scope, without the card layer's types): the
/// companion file records it beside the values, so a value whose declaration changed with an update of the mod is dropped.
/// </summary>
/// <param name="Kind">"flag", "counter" or "date".</param>
/// <param name="PerPlace">One value per place, else one for the whole game.</param>
public sealed record ModStateDeclaration(string Name, string Kind, bool PerPlace)
{
    /// <summary>How the companion file writes it: <c>counter</c>, <c>flag per place</c>.</summary>
    public string Word => PerPlace ? $"{Kind} per place" : Kind;
}

/// <summary>
/// A quest a mod declares, as the save folder knows it (release 1.3 V6): its id and the names of its journal entries. A saved quest
/// the mod no longer declares, or a saved entry it no longer has, is dropped when the game is loaded with an updated mod.
/// </summary>
public sealed record ModQuestDeclaration(string Id, IReadOnlyList<string> Entries);
