using Darklands.Content;
using Darklands.Core.World;
using Darklands.Simulation.Overland;

namespace Darklands.Workshop.MapPicker;

/// <summary>
/// The words for a square of the travel map ("Woods, about a day north-east of Ulm"), so that a modder never has to read its column and row.
/// How far and which way is worked out as the game does for a quest's spot (<see cref="SpotLook"/>).
/// </summary>
// Not in the original: the Workshop's map picker.
internal static class SpotWords
{
    /// <summary>The squares of <paramref name="game"/>'s map, with the places where that data has them.</summary>
    public static MapSquares Squares(GameData game) => MapSquares.For(game);

    /// <summary>What the ground of a terrain is, in a word or two.</summary>
    public static string Ground(int terrain) => terrain switch
    {
        Terrain.Plains => "plains",
        Terrain.Ocean => "the sea",
        Terrain.MajorRiver => "a great river",
        Terrain.MinorRiver => "a small river",
        Terrain.TidalMarsh => "tidal marsh",
        Terrain.Marsh => "marsh",
        Terrain.Geest => "geest",
        Terrain.LightGeest => "light geest",
        >= 8 and <= 11 => "open country",
        _ when Terrain.IsWoods(terrain) => "woods",
        >= 18 and <= 21 => "hills",
        22 or 23 => "mountains",
        Terrain.Road => "a road",
        Terrain.Ford => "a ford",
        Terrain.Bridge => "a bridge",
        Terrain.City => "a city's ground",
        _ when Terrain.CanEnterPlace(terrain) => "a place",
        _ => "open country",
    };

    /// <summary>
    /// The square in words: its ground, and how far and which way from the nearest city it lies. A place's own square is said by its name;
    /// where <paramref name="standing"/> stands (the place a form edits), by that name, whatever else shares the square.
    /// </summary>
    public static string Of(MapSquares squares, GameData game, int column, int row, string? standing = null) =>
        Of(squares.Map, game.World.CreateLocations(), column, row, standing);

    /// <summary>The same on any map with <paramref name="places"/> on it.</summary>
    public static string Of(WorldMap map, IReadOnlyList<Location> places, int column, int row, string? standing = null)
    {
        var ground = Ground(map.TerrainAt(column, row));
        ground = standing ?? places.FirstOrDefault(p => (p.X, p.Y) == (column, row))?.Name ?? char.ToUpperInvariant(ground[0]) + ground[1..];
        var look = SpotLook.Of(map, places, column, row);
        // (a map none of whose towns can be read has them all far off it)
        if (look.City < 0 || places[look.City].X >= ClosedPlace.X)
        {
            return ground;
        }
        var from = $"{Way(look.Way)} of {places[look.City].Name}";
        return look.Walk switch
        {
            SpotWalk.Short => $"{ground}, a short walk {from}",
            SpotWalk.HalfDay => $"{ground}, about half a day {from}",
            SpotWalk.Day => $"{ground}, about a day {from}",
            _ => $"{ground}, about {look.Days} days {from}",
        };
    }

    private static string Way(SpotWay way) => way switch
    {
        SpotWay.East => "east",
        SpotWay.SouthEast => "south-east",
        SpotWay.South => "south",
        SpotWay.SouthWest => "south-west",
        SpotWay.West => "west",
        SpotWay.NorthWest => "north-west",
        SpotWay.North => "north",
        _ => "north-east",
    };
}
