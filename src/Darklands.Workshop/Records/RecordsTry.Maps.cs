using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Core.World;
using Darklands.Simulation;
using Darklands.Simulation.Overland;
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
        // the town the party set out from: the nearest it can have walked from, or the nearest when it can have walked from none
        Place = squares.Places.Take(Location.CityCount).OrderBy(p => Math.Abs(p.X - at.Column) * 4 + Math.Abs(p.Y - at.Row)).Where(p => p.X < squares.Width).ToList() is var towns
            ? (towns.FirstOrDefault(p => squares.CanWalkTo(at.Column, at.Row, MapSquares.ExitOf(world, p.Index))) ?? towns[0]).Index : null,
        MapSquare = [at.Column, at.Row],
        Hour = time.Hour,
        DayOfYear = time.DayOfYear,
        Notes = ["Started by the Workshop (Try): a new game with the party already on the map, on the square you chose."],
    };

    /// <summary>Why the party cannot stand on a square of a map, or null: it can.</summary>
    public static string? CannotStand(MapSquares squares, int column, int row) => squares.KindOf(column, row) switch
    {
        SquareKind.Land or SquareKind.BesidePlace or SquareKind.SmallRiver or SquareKind.Crossing => null,
        var kind => MapSquares.Words(kind),
    };
}
