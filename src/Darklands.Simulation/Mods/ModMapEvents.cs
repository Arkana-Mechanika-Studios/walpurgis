using Darklands.Cards;
using Darklands.Core;
using Darklands.Core.Time;
using Darklands.Simulation.Overland;

namespace Darklands.Simulation.Mods;

/// <summary>
/// Where a map event is, asked anew at each step: a square of its own, or the spot a quest leads to, which each game decides for itself.
/// </summary>
public abstract record MapSpot
{
    /// <summary>The square the event is at in this game, or null when it is nowhere now.</summary>
    public abstract (int Column, int Row)? In(GameState state);

    /// <summary>
    /// The hour from which the spot is the one it is now (<see cref="ModStates.HourNumber"/>), or null: always. An event met before it was
    /// met at another spot, so it may come up again: a quest played anew has its event anew.
    /// </summary>
    public virtual int? Since(GameState state) => null;

    /// <summary>
    /// A square written in mod.json: <c>"at": [152, 410]</c>, or on a map of a mod's, <c>{ "world": "northland", "square": [30, 41] }</c>.
    /// </summary>
    public sealed record Square(int Column, int Row) : MapSpot
    {
        /// <summary>The map's full name, or null: the game's own lands.</summary>
        public string? Map { get; init; }

        /// <inheritdoc/>
        public override (int Column, int Row)? In(GameState state) => state.Data?.Map?.FullName == Map ? (Column, Row) : null;
    }

    /// <summary>A city or place of a mod's map: <c>"at": "northland:isle"</c>.</summary>
    public sealed record OnAMap(Core.Lands.LandPlace Place) : MapSpot
    {
        /// <inheritdoc/>
        public override (int Column, int Row)? In(GameState state) =>
            Place.IsHere(state) && Place.NumberIn(state.Data) is { } number ? (state.Locations[number].X, state.Locations[number].Y) : null;
    }

    /// <summary>
    /// The spot where a quest of the mod leads: <c>"at": { "quest": "delivery" }</c>. It is there while the quest is active, and nowhere
    /// before its start, after its end or its deadline, and in a game where the quest leads to no spot.
    /// </summary>
    public sealed record QuestDestination(string Mod, string Quest) : MapSpot
    {
        /// <inheritdoc/>
        public override (int Column, int Row)? In(GameState state) =>
            Active(state)?.Details?.Destination is ModQuestTarget.Square square && square.Map == state.Data?.Map?.FullName ? (square.Column, square.Row) : null;

        /// <inheritdoc/>
        public override int? Since(GameState state) => Active(state)?.StartHour;

        private ModQuest? Active(GameState state) => ModStates.All(state).TryGetValue(Mod, out var mod)
            && mod.Quests.TryGetValue(Quest, out var quest) && quest.StatusAt(ModStates.HourNumber(state.Date)) == QuestStatus.Active ? quest : null;
    }
}

/// <summary>
/// One entry of a mod's <c>mapEvents</c> (docs/MODS.md "Map events"): a mod card that comes up when the party walks near a square of the
/// travel map, at the time named, when its <c>if</c> holds.
/// </summary>
/// <param name="Mod">The mod's id.</param>
/// <param name="Id">The event's own id: what a saved game remembers it by.</param>
/// <param name="At">Where it is.</param>
/// <param name="Within">How near the party must come, in squares (0 to <see cref="MaxWithin"/>).</param>
/// <param name="Card">The mod card it starts (one of the mod's own new cards).</param>
/// <param name="Chance">How likely it is, in 100, each time the party comes near (100: certain, without a draw).</param>
/// <param name="AgainDays">Days after which it may come up again, or null: once in a game.</param>
/// <param name="If">What must hold (no random draw), or null.</param>
/// <param name="Mark">The travel map shows a mark there while the event can come up.</param>
public sealed record MapEventEntry(string Mod, string Id, MapSpot At, int Within, int Card, EncounterTime When, int Chance, int? AgainDays, CardCondition? If, bool Mark)
{
    /// <summary>The mod's own picture that marks it, or null: the red pennant.</summary>
    public ModPicture? MarkPicture { get; init; }

    /// <summary>The largest <see cref="Within"/>.</summary>
    public const int MaxWithin = 10;

    /// <summary>The longest wait a repeated event may ask for: a year of the game.</summary>
    public const int MaxAgainDays = EncounterEntry.MaxNotAgainDays;
}

/// <summary>
/// The played mods' events on the travel map: asked at every step the party takes on land (<see cref="OverlandTravel.Step"/>) after the
/// places near it and before the game's own dangers. Built only when a played mod has map events; without one nothing is asked, nothing
/// drawn and nothing shown.
/// </summary>
/// <remarks>
/// New code (no original). An event is <b>ready</b> while it can come up: never met, or met long enough ago. Each time the party comes near
/// a ready event at its hour with its <c>if</c> holding, it comes up (or, with a chance, one roll decides for this time). Then it rests
/// until the party has left its circle, so the way back to the map does not start it again. An event whose hour or <c>if</c> does not hold
/// yet stays ready: the party may wait there for the night.
/// </remarks>
public sealed class ModMapEvents(IReadOnlyList<MapEventEntry> entries, CardContext context)
{
    /// <summary>The events of all the played mods, in play order.</summary>
    public IReadOnlyList<MapEventEntry> Entries => entries;

    /// <summary>
    /// The event that comes up now that the party stands at (<paramref name="column"/>, <paramref name="row"/>), or null. Draws only for an
    /// event with a chance below 100, once each time the party comes near. When two are due the first in play order comes up, and the
    /// other at a later step. The event is remembered as met, and its cards as an encounter under way (<see cref="ModEncounters.AfterCard"/>).
    /// </summary>
    public MapEventEntry? At(int column, int row)
    {
        var state = context.State;
        foreach (var entry in entries)
        {
            var memory = ModStates.Of(state, entry.Mod).MapEvents;
            var known = memory.GetValueOrDefault(entry.Id);
            if (entry.At.In(state) is not { } spot || !MapSquares.Within(spot.Column, spot.Row, column, row, entry.Within))
            {
                // the party is out of the circle: coming back counts as coming near again
                if (known.Resting)
                {
                    Keep(memory, entry, known with { Resting = false });
                }
                continue;
            }
            if (known.Resting || !Ready(entry, known) || !AtItsHour(entry) || !HoldsOnTheRoad(context, entry.If))
            {
                continue;
            }
            if (entry.Chance < 100 && state.Random.Below(100) >= entry.Chance)
            {
                Keep(memory, entry, known with { Resting = true });
                continue;
            }
            Keep(memory, entry, new MapEventMemory(ModStates.HourNumber(state.Date), Resting: true));
            ModStates.SetEncounterUnderWay(state, true);
            return entry;
        }
        return null;
    }

    /// <summary>
    /// The squares the travel map marks now: of each event with a mark that is ready and whose <c>if</c> holds, whatever the hour (a
    /// mark that went out by day would say too much).
    /// </summary>
    public IReadOnlyList<(int Column, int Row)> Marks() => [.. Marked().Select(m => (m.Column, m.Row))];

    /// <summary>The same with the name of the mod's own picture of each mark (null: the pennant).</summary>
    public IReadOnlyList<(int Column, int Row, string? Picture)> Marked()
    {
        var state = context.State;
        List<(int, int, string?)>? marks = null;
        foreach (var entry in entries)
        {
            if (entry.Mark && entry.At.In(state) is { } spot && Ready(entry, ModStates.Of(state, entry.Mod).MapEvents.GetValueOrDefault(entry.Id))
                && entry.If?.Holds(context) != false)
            {
                (marks ??= []).Add((spot.Column, spot.Row, entry.MarkPicture?.Name));
            }
        }
        return marks ?? (IReadOnlyList<(int, int, string?)>)[];
    }

    // never met at this spot, or met as many days ago as it asks for
    private bool Ready(MapEventEntry entry, MapEventMemory known) => known.MetHour is not { } met || met < entry.At.Since(context.State)
        || entry.AgainDays is { } days && ModStates.HourNumber(context.State.Date) >= met + days * GameDate.HoursPerDay;

    /// <summary>
    /// An "if" asked where the party walks: the place the game names there is only the nearest one, as in an encounter under way
    /// (<see cref="QuestDetails.InAPlace"/>), so "at the destination" and "where it was given" are answered for the road.
    /// </summary>
    internal static bool HoldsOnTheRoad(CardContext context, CardCondition? condition)
    {
        if (condition is null)
        {
            return true;
        }
        var before = ModStates.EncounterUnderWay(context.State);
        ModStates.SetEncounterUnderWay(context.State, true);
        try
        {
            return condition.Holds(context);
        }
        finally
        {
            ModStates.SetEncounterUnderWay(context.State, before);
        }
    }

    private bool AtItsHour(MapEventEntry entry) => entry.When == EncounterTime.Any || entry.When == EncounterTime.Day == context.State.Date.IsDaylight;

    private static void Keep(Dictionary<string, MapEventMemory> memory, MapEventEntry entry, MapEventMemory now)
    {
        // an event never met whose circle the party has left is as one it never came near
        if (now == default)
        {
            memory.Remove(entry.Id);
        }
        else
        {
            memory[entry.Id] = now;
        }
    }

    // ---- the check, against the game's map ----

    /// <summary>
    /// What the check says of the events' squares on the map of <paramref name="game"/> (with the mod's own places): refusals for those
    /// that could never come up, warnings for those the author should know of (<see cref="MapSquares.ForEvent"/>).
    /// </summary>
    /// <param name="quests">The mod's quests: one that leads to a square of its own is refused when that square is not fit
    /// (<see cref="MapSquares.ForSpot"/>), since the player would be sent where nobody can go, or into a city.</param>
    public static (IReadOnlyList<string> Problems, IReadOnlyList<string> Warnings) Check(IEnumerable<MapEventEntry> entries, Content.GameData game,
        IEnumerable<QuestDeclaration>? quests = null)
    {
        var (problems, warnings) = (new List<string>(), new List<string>());
        foreach (var entry in entries)
        {
            if (entry.At is not MapSpot.Square(var column, var row) { Map: null })
            {
                continue;
            }
            var check = MapSquares.For(game).ForEvent(column, row, entry.Within);
            var where = $"{entry.Mod}: map event \"{entry.Id}\": the square [{column}, {row}] is ";
            if (check.Problem is { } problem)
            {
                problems.Add($"{where}{problem}: the event could never come up");
            }
            // (an event at a new place stands on the place's own ground, as its author means it)
            else if (check.Warning is { } warning && !MapSquares.For(game).Places.Skip(Core.World.Location.GameCount).Any(p => (p.X, p.Y) == (column, row)))
            {
                warnings.Add(where + warning);
            }
        }
        foreach (var quest in quests ?? [])
        {
            if (quest.Destination is { SquareMap: null, Square: var (column, row) } && MapSquares.For(game).ForSpot(column, row).Problem is { } problem)
            {
                problems.Add($"{quest.Mod}: quest \"{quest.Id}\": the square [{column}, {row}] it leads to is {problem}; choose free land the party can walk to");
            }
        }
        return (problems, warnings);
    }

    /// <summary>
    /// The same for the events' and the quests' squares on a map of the mod's own, whose finished world is <paramref name="world"/>; and a
    /// quest that leads to a random place of a kind the map has none of, where it might be begun.
    /// </summary>
    public static (IReadOnlyList<string> Problems, IReadOnlyList<string> Warnings) CheckOnMap(IEnumerable<MapEventEntry> entries,
        Content.WorldData world, IReadOnlyList<QuestDeclaration>? quests = null)
    {
        var found = FindOnMap(entries, world, quests);
        return ([.. found.Where(f => f.IsProblem).Select(f => f.Line)], [.. found.Where(f => !f.IsProblem).Select(f => f.Line)]);
    }

    /// <summary>
    /// The same as <see cref="CheckOnMap"/>, each line with the square it is about, for a page that shows the map; null: it is about none.
    /// </summary>
    public static IReadOnlyList<(string Line, bool IsProblem, (int Column, int Row)? Square)> FindOnMap(IEnumerable<MapEventEntry> entries,
        Content.WorldData world, IReadOnlyList<QuestDeclaration>? quests = null)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(world);
        var found = new List<(string, bool, (int, int)?)>();
        var squares = new Lazy<MapSquares>(() => MapSquares.OfMap(world));
        foreach (var entry in entries)
        {
            if (entry.At is MapSpot.Square(var column, var row) { Map: { } map } && map == world.Map!.FullName)
            {
                var where = $"{entry.Mod}: map event \"{entry.Id}\": the square [{column}, {row}] of {map} is ";
                if (squares.Value.ForEvent(column, row, entry.Within) is { Problem: { } problem })
                {
                    found.Add(($"{where}{problem}: the event could never come up", true, (column, row)));
                }
                else if (squares.Value.ForEvent(column, row, entry.Within) is { Warning: { } warning })
                {
                    found.Add((where + warning, false, (column, row)));
                }
            }
        }
        foreach (var quest in quests ?? [])
        {
            if (quest.Destination is { Square: var (column, row) } to && to.SquareMap == world.Map!.FullName && squares.Value.ForSpot(column, row).Problem is { } problem)
            {
                found.Add(($"{quest.Mod}: quest \"{quest.Id}\": the square [{column}, {row}] of {to.SquareMap} it leads to is {problem}; choose free land the party can walk to",
                    true, (column, row)));
            }
            else if (quest.Destination is { Kinds: { Count: > 0 } kinds }
                    && !world.CreateLocations().Any(p => kinds.Any(k => QuestDestination.KindIcons.TryGetValue(k, out var icon) && icon == p.Icon)))
            {
                found.Add(($"{quest.Mod}: quest \"{quest.Id}\": {world.Map!.FullName} has no {string.Join(" and no ", kinds)}: begun there, the quest leads nowhere", false, null));
            }
        }
        return found;
    }
}
