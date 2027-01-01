using Darklands.Content.Maps;
using Darklands.Core.World;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;

namespace Darklands.Simulation.Maps;

/// <summary>
/// What the check of a map has to know of the other lands: the borders of all the mods that are read together, their maps, and the squares of
/// each land. The game's own lands are null here, as everywhere.
/// </summary>
/// <param name="Borders">The borders of all these mods, whichever map's file has them.</param>
/// <param name="Maps">Their maps.</param>
/// <param name="Squares">The squares of a land, or null: it is not known here, and nothing is said of it.</param>
// Not in the original: the 1.3 mods' borders between lands.
public sealed record LandsAround(IReadOnlyList<LandBorder> Borders, IReadOnlyList<ModMap> Maps, Func<string?, MapSquares?> Squares)
{
    /// <summary>
    /// Whether the party can come to a map over its borders: from the game's own lands, or from a map it can come to in another way (a ship,
    /// a new game, a card of <paramref name="voyages"/>). Two maps joined only to each other are out of its reach.
    /// </summary>
    public bool ComesTo(string map, IReadOnlyList<CardAction.Sail> voyages) =>
        Meets(map, other => other.Crossings.Count > 0 || other.NewGame is not null || voyages.Any(v => v.Map == other.FullName));

    /// <summary>Whether the borders lead from a map to the game's own lands, or to a map from which a ship sails there.</summary>
    public bool LeadsHome(string map) => Meets(map, other => other.Crossings.Count > 0);

    // whether the borders lead from a map, over others, to the game's own lands or to a map of which that holds
    private bool Meets(string map, Func<ModMap, bool> holds)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal) { map };
        var open = new Queue<string>(seen);
        while (open.TryDequeue(out var land))
        {
            foreach (var next in Borders.SelectMany(b => b.Ways).Where(w => w.From.Land == land).Select(w => w.To.Land))
            {
                // (a map that is not among those read is another mod's, which has seen to its own way in)
                if (next is null || Maps.FirstOrDefault(m => m.FullName == next) is not { } other || holds(other))
                {
                    return true;
                }
                if (seen.Add(next))
                {
                    open.Enqueue(next);
                }
            }
        }
        return false;
    }
}

/// <summary>What is wrong with a square as one of the two sides of a border, in the words of the check of maps.</summary>
// Not in the original: the 1.3 mods' borders between lands.
public static class BorderSquare
{
    /// <summary>
    /// Why there can be no border at a square, in words that follow "the square [3, 9] is", or null: there can. <paramref name="others"/> are
    /// the other border squares of that land.
    /// </summary>
    public static string? WhyNot(MapSquares squares, int column, int row, IReadOnlySet<(int Column, int Row)> others)
    {
        ArgumentNullException.ThrowIfNull(squares);
        if (column < 0 || row < 0 || column >= squares.Width || row >= squares.Height)
        {
            return $"off the map, which has {squares.Width} by {squares.Height} squares, counted from 0";
        }
        if (!squares.CanStand(column, row))
        {
            return MapSquares.Words(squares.KindOf(column, row));
        }
        return LandBorders.ComesOut(squares, (column, row), others) is null
            ? $"hemmed in: there is no free land within {LandBorders.MostSteps} steps for the party to come out on" : null;
    }

    /// <summary>A square as the check names it: <c>[152, 410] of the game's own lands</c>.</summary>
    public static string Name(string? land, int column, int row) => $"[{column}, {row}] of {(land is null ? "the game's own lands" : $"\"{land}\"")}";
}
