using Darklands.Core;
using Darklands.Core.World;

namespace Darklands.Simulation.Overland;

/// <summary>What the ground of a square looks like, as a traveller would say it.</summary>
public enum SpotGround
{
    /// <summary>Plains and open country.</summary>
    Open,

    /// <summary>Woods of any kind.</summary>
    Woods,

    /// <summary>Marsh and tidal marsh.</summary>
    Marsh,

    /// <summary>Geest, the sandy heath of the north.</summary>
    Heath,

    /// <summary>Hills.</summary>
    Hills,

    /// <summary>Mountains.</summary>
    Mountains,

    /// <summary>A road.</summary>
    Road,
}

/// <summary>One of the eight ways of the compass, from the east round by the south.</summary>
public enum SpotWay
{
    East,
    SouthEast,
    South,
    SouthWest,
    West,
    NorthWest,
    North,
    NorthEast,
}

/// <summary>How long a walk is, in the round words people use.</summary>
public enum SpotWalk
{
    /// <summary>A few hours at most.</summary>
    Short,

    /// <summary>About half a day.</summary>
    HalfDay,

    /// <summary>About a day.</summary>
    Day,

    /// <summary>Two days and more (<see cref="SpotLook.Days"/>).</summary>
    Days,
}

/// <summary>
/// Where a square of the travel map is, as people say it: how far and which way from the nearest city, and on what ground. The
/// Workshop's map picker ("Woods, about a day north-east of Ulm") and a quest that leads to a spot ("a spot in the forest, two days
/// north of Ulm") both say it from here, each in its own words.
/// </summary>
/// <param name="Ground">What the square's ground looks like.</param>
/// <param name="City">The nearest city's number, or −1 without one, or when the square is a city's own.</param>
/// <param name="Way">Which way the square lies from that city.</param>
/// <param name="Walk">How long the walk from it is.</param>
/// <param name="Days">The days of that walk, 2 and more; 0 for a shorter one.</param>
// Not in the original.
public sealed record SpotLook(SpotGround Ground, int City, SpotWay Way, SpotWalk Walk, int Days)
{
    /// <summary>The minutes of a step over open country (<see cref="Terrain.MinutesPerStep"/>): woods and hills take longer, a road less.</summary>
    private const int OpenCountryStep = 10;

    /// <summary>Square (<paramref name="column"/>, <paramref name="row"/>) of a map with <paramref name="places"/> on it.</summary>
    public static SpotLook Of(WorldMap map, IReadOnlyList<Location> places, int column, int row)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(places);
        var ground = GroundOf(map.TerrainAt(column, row));
        var (x, y) = WorldMap.PixelOf(column, row);
        var (nearest, best, dx, dy) = (-1, double.MaxValue, 0, 0);
        foreach (var city in places.Take(Location.CityCount))
        {
            var (cx, cy) = WorldMap.PixelOf(city.X, city.Y);
            var distance = Math.Sqrt((double)(cx - x) * (cx - x) + (double)(cy - y) * (cy - y));
            if (distance < best)
            {
                (nearest, best, dx, dy) = (city.Index, distance, x - cx, y - cy);
            }
        }
        if (nearest < 0 || best == 0)
        {
            return new SpotLook(ground, -1, default, SpotWalk.Short, 0);
        }
        var hours = Hours(dx, dy);
        var walk = hours < 5 ? SpotWalk.Short : hours < 17 ? SpotWalk.HalfDay : hours < 36 ? SpotWalk.Day : SpotWalk.Days;
        return new SpotLook(ground, nearest, WayOf(dx, dy), walk, walk == SpotWalk.Days ? (int)Math.Round(hours / 24) : 0);
    }

    private static SpotGround GroundOf(int terrain) => terrain switch
    {
        Terrain.TidalMarsh or Terrain.Marsh => SpotGround.Marsh,
        Terrain.Geest or Terrain.LightGeest => SpotGround.Heath,
        _ when Terrain.IsWoods(terrain) => SpotGround.Woods,
        >= 18 and <= 21 => SpotGround.Hills,
        22 or 23 => SpotGround.Mountains,
        Terrain.Road => SpotGround.Road,
        _ => SpotGround.Open,
    };

    // the rows grow southwards, so the angle runs from the east round by the south, as SpotWay does
    private static SpotWay WayOf(int dx, int dy) => (SpotWay)(((int)Math.Round(Math.Atan2(dy, dx) / (Math.PI / 4)) + 8) % 8);

    // the hours of a straight walk over open country: a step takes the party a pixel across, and a pixel down every second step
    private static double Hours(int dx, int dy) => Math.Max(Math.Abs(dx), 2 * Math.Abs(dy)) * OpenCountryStep / 60.0;
}
