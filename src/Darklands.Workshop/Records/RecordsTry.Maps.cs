using Darklands.Cards;
using Darklands.Cards.Scripts;
using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Core;
using Darklands.Core.Time;
using Darklands.Core.World;
using Darklands.Presentation;
using Darklands.Simulation;
using Darklands.Simulation.Maps;
using Darklands.Simulation.Overland;
using Darklands.Workshop.MapPicker;
using Darklands.Workshop.Maps;

namespace Darklands.Workshop.RecordsPage;

/// <summary>When a Try on a map begins: by day or at night, and the day of the year (null: the Try's usual one).</summary>
internal sealed record MapTryTime(bool Night = false, int? DayOfYear = null)
{
    /// <summary>The hour the game opens at.</summary>
    public int Hour => Night ? 22 : 12;
}

/// <summary>
/// The Try on a map of the mod's own: a new game with the party already there, at a town's gate or docks, beside a place, or on any square of
/// the land. The scenario's numbers of places and squares count on that map (<see cref="GameScenario.Map"/>).
/// </summary>
// Not in the original: the Workshop's page of maps.
internal static partial class RecordsTry
{
    // the game's cards of a town: its gate and its docks, by day and at night
    private const int GateByDay = 0x02, GateAtNight = 0x03, DocksByDay = 0x1F, DocksAtNight = 0x20;

    /// <summary>Whether a town of a map has docks: its own ships sail, or one from or to the game's lands.</summary>
    public static bool HasDocks(ModMap map, int town) => map.Cities[town].Docks.Count > 0 || map.Crossings.Any(c => c.City == town);

    /// <summary>
    /// <paramref name="docks"/>, a Try at the docks of a town, on a day when the ship it is for sails: the first from the Try's usual day on.
    /// A day the author chose stays. So does the usual one when no such ship sails all year: no line of the docks is free for it, or what
    /// the story asks for does not hold.
    /// </summary>
    /// <param name="docks">The scenario, at home or on a map.</param>
    /// <param name="game">The game with the mod's maps.</param>
    /// <param name="passages">What the story asks before ships sail to a map.</param>
    /// <param name="to">The map the ship goes to, by its full name; null: any ship of the town, which is then one of a map.</param>
    /// <remarks>
    /// The docks themselves are asked, in the very game the Try begins (always the same party, so the same days). Each ship sails every third
    /// day.
    /// </remarks>
    public static GameScenario WhenAShipSails(GameScenario docks, GameData game, IReadOnlyList<PassageEntry> passages, string? to = null)
    {
        if (docks.DayOfYear is not null)
        {
            return docks;
        }
        var state = StartAt.FromScenario(docks with { DayOfYear = FirstDayOfYear }).NewState(game.World, onMap: made =>
        {
            if (docks.Map is { } map)
            {
                MapStart.Put(made, game.MapWorld(map)!, docks.Place);
            }
        });
        // (the passages are there in every rule set that plays a map)
        state.Behaviour = OriginalBehaviour.Of(RulePreset.Fixed);
        // what a passage waits for is read from the game alone: nothing is shown, so there is no screen
        var context = new CardContext(state, (WorldData)state.Data, null!);
        var ports = to is null ? game.ModMaps.First(m => m.FullName == docks.Map).Cities[docks.Place!.Value].Docks.Count : 0;
        for (var day = 0; day < GameDate.DaysPerYear; day++)
        {
            // (asked each day: a passage may wait for a month)
            var passing = Crossings.At(state, game, open: map => ModArrivals.IsOpen(passages, context, map))
                .Where(c => to is null || c.To.Data.Map?.FullName == to).Select(c => c.Line);
            if (Enumerable.Range(0, ports).Concat(passing).Any(line => Docks.SailsToday(state, line)))
            {
                return docks with { DayOfYear = state.Date.DayOfYear };
            }
            state.Date = state.Date.AddHours(GameDate.HoursPerDay);
        }
        return docks;
    }

    /// <summary>The scenario of a town of a map: before its gate, or at its docks.</summary>
    public static GameScenario MapTown(OwnMap map, OwnSpot town, bool docks, MapTryTime time, string mod) => new()
    {
        Title = $"{(docks ? "the docks" : "the gate")} of {town.Name} on the map {map.Name}, with the mod {mod}",
        Card = docks ? time.Night ? DocksAtNight : DocksByDay : time.Night ? GateAtNight : GateByDay,
        Map = $"{mod}:{map.Id}",
        Place = town.Number,
        Hour = time.Hour,
        DayOfYear = time.DayOfYear,
        Notes = ["Started by the Workshop (Try): a new game with the party already on the map; how it came there was skipped."],
    };

    /// <summary>The scenario of the travel map a few steps beside a place of a map.</summary>
    public static GameScenario MapPlace(OwnMap map, WorldData world, MapSquares squares, OwnSpot place, MapTryTime time, string mod)
    {
        var (column, row) = place.At!.Value;
        return OnMapSquare(map, world, squares, Beside(squares, column, row, 1), time, mod) with
        {
            Title = $"beside {place.Name} on the map {map.Name}, with the mod {mod}",
            Notes = ["Started by the Workshop (Try): the party stands a few steps from the place; walk onto it to arrive."],
        };
    }

    /// <summary>The scenario of a square of a map: the travel map with the party on it.</summary>
    public static GameScenario OnMapSquare(OwnMap map, WorldData world, MapSquares squares, (int Column, int Row) at, MapTryTime time, string mod) => new()
    {
        Title = $"the map {map.Name} at column {at.Column}, row {at.Row}, with the mod {mod}",
        Card = CardDispatcher.OverlandMap,
        Map = $"{mod}:{map.Id}",
        Place = CameFrom(squares, at, town => MapSquares.ExitOf(world, town)),
        MapSquare = [at.Column, at.Row],
        Hour = time.Hour,
        DayOfYear = time.DayOfYear,
        Notes = ["Started by the Workshop (Try): a new game with the party already on the map, on the square you chose."],
    };

    /// <summary>
    /// The scenario of a border: the travel map of the land <paramref name="from"/>, by its code, with the party a few steps before the
    /// border's square, from where it can walk onto it.
    /// </summary>
    public static GameScenario AtBorder(RecordsProject project, MapGround ground, string from, string fromName, (int Column, int Row) at, string beyond, MapTryTime time) =>
        MapEventIn(project, from, at, 0, time.Night, from == CardEditor.PlaceLand.Home ? CameFrom(ground.Squares, at, ground.Squares.OutsideCity) : 0)! with
        {
            Title = $"before the border between {fromName} and {beyond}, with the mod {project.Id}",
            DayOfYear = time.DayOfYear,
            Notes = ["Started by the Workshop (Try): the party stands a few steps from the border; walk onto its square, and the game asks whether it crosses."],
        };

    /// <summary>
    /// The scenario of the crossing: the docks of a harbour at home, by day, from which ships sail to <paramref name="map"/>;
    /// <paramref name="passage"/>, what the story asks before they do, is made to hold (<see cref="Holding"/>).
    /// </summary>
    public static GameScenario FromHome(OwnMap map, int home, string harbour, System.Text.Json.Nodes.JsonNode? passage, MapTryTime time, string mod) => Holding(new()
    {
        Title = $"the docks of {harbour}, from which ships sail to the map {map.Name}, with the mod {mod}",
        Card = DocksByDay,
        Place = home,
        Hour = new MapTryTime().Hour,
        DayOfYear = time.DayOfYear,
        Notes = [$"Started by the Workshop (Try): choose the ship to {map.Name}; what your condition for the ships asks for is set, as if it had happened."],
    }, passage, mod);

    // the town the party set out from: the nearest it can have walked from, or the nearest when it can have walked from none
    private static int CameFrom(MapSquares squares, (int Column, int Row) at, Func<int, (int, int)> exit)
    {
        var towns = squares.Places.Take(Location.CityCount).OrderBy(p => Math.Abs(p.X - at.Column) * 4 + Math.Abs(p.Y - at.Row)).Where(p => p.X < squares.Width).ToList();
        return (towns.FirstOrDefault(p => squares.CanWalkTo(at.Column, at.Row, exit(p.Index))) ?? towns.FirstOrDefault())?.Index ?? 0;
    }

    /// <summary>
    /// <paramref name="scenario"/>, which opens on the travel map at a square, on a map of the mod: its squares and places count there.
    /// </summary>
    public static GameScenario OnMap(GameScenario scenario, MapGround ground, string map, string mod) => scenario with
    {
        Title = $"{scenario.Title}, on the map {map}",
        Map = $"{mod}:{map}",
        Place = scenario.MapSquare is [var column, var row] ? CameFrom(ground.Squares, (column, row), ground.Squares.OutsideCity) : scenario.Place,
    };

    /// <summary>
    /// The scenario of a map event on any land of the mod (<see cref="MapEvent"/>), <paramref name="land"/> by its code; at home the party
    /// came from
    /// <paramref name="city"/>. Null while the land cannot be read.
    /// </summary>
    public static GameScenario? MapEventIn(RecordsProject project, string land, (int Column, int Row) at, int within, bool night, int city) =>
        project.GroundOf(land) is not { } ground ? null
            : land == CardEditor.PlaceLand.Home ? MapEvent(ground.Squares, at.Column, at.Row, within, night, city, project.Id)
            : OnMap(MapEvent(ground.Squares, at.Column, at.Row, within, night, 0, project.Id), ground, land, project.Id);

    /// <summary>
    /// The scenario of coming to a town or place of a map: the travel map with the party a few steps from it. The square of a town is its
    /// own; its gate card, or the mod's card on arriving, comes as the party walks onto it.
    /// </summary>
    public static GameScenario Arrival(RecordsProject project, OwnMap map, OwnSpot spot, (int Column, int Row) at) =>
        MapEventIn(project, map.Id, at, 1, night: false, 0)! with
        {
            Title = $"beside {spot.Name} on the map {map.Name}, with the mod {project.Id}",
            Notes = ["Started by the Workshop (Try): the party stands a few steps from the place; walk onto it to arrive."],
        };

    /// <summary>
    /// <paramref name="scenario"/> begun in <paramref name="start"/>: on a map of the mod its number of a place counts there.
    /// </summary>
    public static GameScenario On(TryStart start, RecordsProject project, GameScenario scenario) => scenario with
    {
        Place = start.Place,
        Map = start.IsHome ? null : $"{project.Id}:{start.Land}",
        // (one that names no place yet has the start's name in its title)
        Title = start.IsHome || scenario.Place is null ? scenario.Title : $"{scenario.Title} ({start.Place} is {project.StartWords(start)})",
    };

    /// <summary>The places of the land a scenario opens in, by their numbers.</summary>
    public static IReadOnlyList<Core.World.Location> PlacesOf(GameScenario scenario, RecordsProject project) =>
        scenario.Map is { } map && project.GroundOf(map[(map.LastIndexOf(':') + 1)..]) is { } ground ? ground.Places : project.Game.World.CreateLocations();

    /// <summary>
    /// The scenario of an event on a date (<see cref="Event"/>) in any land of the mod. On a map one that waits for a village's or another
    /// place's own square opens on the map beside it, as one that waits for a new place at home does; any other as at home.
    /// </summary>
    public static GameScenario EventIn(RecordsProject project, Simulation.Mods.EventEntry entry, TryStart start)
    {
        if (start.IsHome || project.GroundOf(start.Land) is not { } ground || project.MapWorld(start.Land) is not { } world)
        {
            return Event(project.Layered, entry, start.Place, project.PlaceOfEvent(entry.Id));
        }
        var there = ground.Places[start.Place];
        var waits = entry.Where == Simulation.Mods.EventGround.Road && start.Place >= Location.CityCount
            && CardEditor.CardPhrases.OwnPlaceAsked(project.ConditionOfEvent(entry.Id)) is { } named && project.StartOf(named) == start;
        var scenario = waits ? EventBeside(project.Layered, entry, MapEventIn(project, start.Land, (there.X, there.Y), 1, night: false, 0)!, there.Name)
            : EventAt(project.Layered, world, ground.Squares, entry, start.Place);
        return scenario with { Map = $"{project.Id}:{start.Land}", Title = $"{scenario.Title}, on the map {start.Land}" };
    }

    /// <summary>Why the party cannot stand on a square of a map, or null: it can.</summary>
    public static string? CannotStand(MapSquares squares, int column, int row) => squares.KindOf(column, row) switch
    {
        SquareKind.Land or SquareKind.BesidePlace or SquareKind.SmallRiver or SquareKind.Crossing => null,
        var kind => MapSquares.Words(kind),
    };
}
