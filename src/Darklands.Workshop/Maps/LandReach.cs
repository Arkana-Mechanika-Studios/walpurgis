using System.Text.RegularExpressions;
using Darklands.Content.Maps;
using Darklands.Simulation.Overland;

namespace Darklands.Workshop.Maps;

/// <summary>
/// What a stroke of the brush did to the map as a whole: what the game's own check says of it now and did not say before, such as a town the
/// party can no longer come to, and the harbours that lie dry, of which the check knows nothing.
/// </summary>
// Not in the original: the Workshop's page of maps.
internal static partial class LandReach
{
    /// <summary>How near a harbour's water must be, in columns.</summary>
    private const int HarbourReach = 3;

    // a name in quotes, which stays, or a number, which may be another after the stroke though the mistake is the same
    [GeneratedRegex("""
        "[^"]*"|\d+
        """)]
    private static partial Regex Numbers();

    /// <summary>
    /// The findings of the check in <paramref name="now"/> that were not among those <paramref name="before"/>, the mistakes first. One that
    /// only counts or stands otherwise is not new.
    /// </summary>
    public static IReadOnlyList<MapFinding> New(IEnumerable<MapFinding> before, IEnumerable<MapFinding> now)
    {
        static (int?, bool, string) Key(MapFinding found) => (found.Place, found.IsProblem, Numbers().Replace(found.Words, m => m.Value[0] == '"' ? m.Value : "#"));
        var known = before.Select(Key).ToHashSet();
        return [.. now.Where(f => !known.Contains(Key(f))).OrderByDescending(f => f.IsProblem)];
    }

    /// <summary>
    /// The towns whose ships had water near on <paramref name="map"/> and have none any more after <paramref name="stroke"/>.
    /// </summary>
    public static IReadOnlyList<MapFinding> Dried(OwnMap map, LandStroke stroke) => !stroke.Dries() ? []
        : [.. map.Spots.Where(s => s is { IsTown: true, At: not null } && MapEdits.ShipsFrom(map, s) > 0
            && AtWater(map, s.At!.Value, (c, r) => map.Draft.Land![c, r]) && !AtWater(map, s.At.Value, (c, r) => stroke[c, r]))
            .Select(town => new MapFinding($"ships sail from {town.Name}, and there is no water near it any more", false, town.Number))];

    private static bool AtWater(OwnMap map, (int Column, int Row) at, Func<int, int, char> letter)
    {
        const int Rows = HarbourReach * WorldMap.TileWidth / WorldMap.RowHeight;
        for (var row = Math.Max(0, at.Row - Rows); row <= Math.Min(map.Land!.Rows - 1, at.Row + Rows); row++)
        {
            for (var column = Math.Max(0, at.Column - HarbourReach - 1); column <= Math.Min(map.Land.Columns - 1, at.Column + HarbourReach + 1); column++)
            {
                if (LandBrush.IsDeep(letter(column, row)) && MapSquares.Within(at.Column, at.Row, column, row, HarbourReach))
                {
                    return true;
                }
            }
        }
        return false;
    }
}
