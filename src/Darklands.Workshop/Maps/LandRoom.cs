using System.Globalization;
using Darklands.Content.Maps;

namespace Darklands.Workshop.Maps;

/// <summary>
/// How many more changes from one land to another each row of a map can take. The game has so much room for a row
/// (<see cref="MapTerrain.MostRowBytes"/>): each stretch of up to seven squares of one land takes one part of it. So a map no wider than that
/// many squares is never full, and the wider a map is, the less it can change along a row.
/// </summary>
// Not in the original: the Workshop's page of maps.
internal sealed class LandRoom
{
    /// <summary>A row with room for no more than so many changes is nearly full.</summary>
    public const int Few = 12;

    /// <summary>A row with room for no more than so many is full: a single square of another land may take two.</summary>
    public const int None = 1;

    private readonly LandText _land;
    private readonly int[] _left;

    private LandRoom(LandText land, int columns, int[] left)
    {
        (_land, Columns, _left) = (land, columns, left);
        Full = left.Count(l => l <= None);
        NearlyFull = left.Count(l => l is > None and <= Few);
    }

    /// <summary>How many squares the map is wide.</summary>
    public int Columns { get; }

    /// <summary>How many rows are full, and how many nearly.</summary>
    public int Full { get; }

    /// <summary>How many rows are nearly full.</summary>
    public int NearlyFull { get; }

    /// <summary>A row of a map so wide may change its land at every square: it is never full.</summary>
    public static bool IsFree(int columns) => columns <= MapTerrain.MostRowBytes;

    /// <summary>The changes a row of one land can take, on a map so wide.</summary>
    public static int Most(int columns) => MapTerrain.MostRowBytes - MapTerrain.RowBytes(new string(LandBrush.Sea, columns));

    /// <summary>The room of <paramref name="land"/>; what is known of <paramref name="before"/> is not counted again.</summary>
    public static LandRoom Of(LandText land, int columns, int rows, LandRoom? before = null)
    {
        var known = before is not null && before.Columns == columns && before._left.Length == rows ? before : null;
        var left = new int[rows];
        for (var row = 0; row < rows; row++)
        {
            left[row] = known is not null && ReferenceEquals(known._land.Row(row), land.Row(row)) ? known._left[row] : LeftOf(land.Row(row).AsSpan(0, columns));
        }
        return new LandRoom(land, columns, left);
    }

    /// <summary>The changes a row of these letters can still take.</summary>
    public static int LeftOf(ReadOnlySpan<char> letters) => Math.Max(0, MapTerrain.MostRowBytes - MapTerrain.RowBytes(letters));

    /// <summary>The changes a row can still take.</summary>
    public int this[int row] => _left[row];

    // ---- in words ----

    /// <summary>What a river costs: it changes the land where it begins and where it ends, as all that lies across a row does.</summary>
    private const string Twice = "a river, a road or a wood across it takes two";

    /// <summary>What there is to know before one paints on the map, or "": there is room for anything.</summary>
    public string Words => IsFree(Columns) ? ""
        : Full + NearlyFull == 0 ? $"This map is {N(Columns)} squares wide: even its fullest row can take about {About(_left.Min())} more changes of land; {Twice}."
        : $"{Rows()}, marked at the left edge of the map: there paint long stretches of one land.";

    private string Rows()
    {
        var parts = new List<string>();
        if (Full > 0)
        {
            parts.Add($"{Counted.Of(Full, "row")} can take no more changes of land (red)");
        }
        if (NearlyFull > 0)
        {
            parts.Add($"{Counted.Of(NearlyFull, "row")} only a few more (yellow)");
        }
        return string.Join(", ", parts);
    }

    /// <summary>What a row can still take, once that is little; "" while there is room.</summary>
    public static string RowWords(int left) => left <= None ? "This row can take no more changes of land."
        : left <= Few ? $"This row can take about {N(left)} more {(left == 1 ? "change" : "changes")} of land." : "";

    /// <summary>What one can paint on a new map so wide, in words.</summary>
    public static string WordsFor(int columns) => IsFree(columns) ? "Paint it as you like: a row this short is never full."
        : $"Each row can take about {About(Most(columns))} changes of land; {Twice}" + (Most(columns) switch
        {
            > 120 => ": room for almost anything.",
            > 70 => ": keep woods and hills in good stretches.",
            _ => ": only large, simple lands. A narrower map can be painted more freely.",
        });

    // round words for a large number: the exact one would promise too much
    private static string About(int number) => N(number < 20 ? number : number / 10 * 10);

    private static string N(int number) => number.ToString(CultureInfo.InvariantCulture);
}
