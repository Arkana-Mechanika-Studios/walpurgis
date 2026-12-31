using Darklands.Content.Maps;
using Darklands.Core.World;
using Darklands.Simulation.Overland;

namespace Darklands.Workshop.Maps;

/// <summary>
/// A kind of land with its pictures, as the page of a map's tiles lists them: its number is the game's (0 the plain, 24 a road), its letter
/// the one the map files write it with.
/// </summary>
/// <param name="Code">The game's number of it, which is also its row on the two sheets.</param>
/// <param name="Letter">Its letter in a map's land; empty for the icons of the places, which no land has.</param>
/// <param name="Words">What it is.</param>
// Not in the original: the Workshop's page of a map's tiles.
internal sealed record TileKind(int Code, string Letter, string Words)
{
    /// <summary>The row of the icons of the places: its sixteen pictures are not one kind of land as it joins, but one icon each.</summary>
    public const int Places = 28;

    /// <summary>The kinds the game draws, in the order of their sheets, the icons of the places last.</summary>
    public static readonly IReadOnlyList<TileKind> All =
    [
        new(0, "_", "Plain"), new(1, "~", "Sea, lake"), new(2, "=", "Great river"), new(3, "-", "Small river"), new(4, "m", "Tidal marsh"),
        new(5, "%", "Marsh"), new(6, "g", "Heath"), new(7, "l", "Light heath"), new(8, ".", "Fields"), new(9, ";", "Fields, the second kind"),
        new(10, ",", "Fields and woods"), new(11, ":", "Fields and woods, the second kind"), new(12, "s", "Light woods"),
        new(13, "S", "Light woods, the second kind"), new(14, "t", "Woods"), new(15, "T", "Woods, the second kind"), new(16, "w", "Other woods"),
        new(17, "W", "Other woods, the second kind"), new(18, "r", "Rock"), new(19, "R", "Rock, the second kind"), new(20, "c", "Rock, the third kind"),
        new(21, "C", "Rock, the fourth kind"), new(22, "a", "High mountains"), new(23, "A", "High mountains, the second kind"), new(24, "+", "Road"),
        new(25, "f", "Ford"), new(27, "H", "Bridge"), new(29, "*", "A city's ground, a village"), new(Places, "", "Icons of places"),
    ];

    /// <summary>The kind of this number, or null: the game draws nothing by it.</summary>
    public static TileKind? Of(int code) => All.FirstOrDefault(k => k.Code == code);

    /// <summary>The icons of the places by their columns, each with what stands under it; the game shows the others nowhere.</summary>
    public static readonly IReadOnlyList<(int Column, string Words)> Icons =
        [.. MapPlaceKind.All.Select(k => (Column: ColumnOf(Terrain.PlaceIconCode(k.Icon)), k.Word)).Where(k => k.Column is >= 0 and < MapTileFiles.Sheet)
            .GroupBy(k => k.Column).OrderBy(g => g.Key).Select(g => (g.Key, string.Join(", ", g.Select(k => MapWords.Kind(k.Word)))))];

    // where the game finds what stands on a place's square: the codes from 50 on are the row of the icons, one after the other; a castle is a
    // land of its own by its code, which is that of the same row, and as no other castle is beside it, the first picture. (A village is one
    // as well, and has the row of a city's ground)
    private static int ColumnOf(int code) => code == Terrain.Castle ? 0 : code - Terrain.FirstPlaceIcon;

    /// <summary>The columns of its row that are ever seen: all sixteen, or those of the icons.</summary>
    public IReadOnlyList<int> Masks => Code == Places ? [.. Icons.Select(i => i.Column)] : [.. Enumerable.Range(0, MapTileFiles.Sheet)];

    /// <summary>
    /// The corners at which the land goes on, in words: "below on the left and on the right". For the icons of places what the icon is.
    /// </summary>
    public string MaskWords(int mask)
    {
        if (Code == Places)
        {
            return Icons.FirstOrDefault(i => i.Column == mask).Words ?? "no place";
        }
        string Row(string where, int left, int right) => ((mask & left) != 0, (mask & right) != 0) switch
        {
            (true, true) => $"{where} on both sides",
            (true, false) => $"{where} on the left",
            (false, true) => $"{where} on the right",
            _ => "",
        };
        var rows = new[] { Row("above", 1, 2), Row("below", 4, 8) }.Where(r => r.Length > 0).ToList();
        return rows.Count == 0 ? "stands alone" : mask == 15 ? "goes on all round" : "goes on " + string.Join(" and ", rows);
    }
}

/// <summary>
/// A small land made up for one kind, on which each of its sixteen pictures stands somewhere: a patch of it, whole in the middle and ragged
/// at its edge, on the plain, with a wood or fields beside it. For the icons of the places the plain with one of each. It is the same each
/// time.
/// </summary>
// Not in the original: the Workshop's page of a map's tiles.
internal sealed class SampleLand
{
    /// <summary>Its size in squares.</summary>
    public const int Columns = 11, Rows = 36;

    private readonly int[] _cells;

    private SampleLand(int[] cells) => _cells = cells;

    /// <summary>What stands on a square, by the game's number; past the edge the plain goes on.</summary>
    public int Cell(int column, int row) => column is >= 0 and < Columns && row is >= 0 and < Rows ? _cells[row * Columns + column] : 0;

    /// <summary>Which of its neighbours continue a square, as the game reckons it.</summary>
    public int Mask(int column, int row) => WorldMap.NeighbourMask(column, row, Cell);

    /// <summary>The picture on a square: its kind and which of the sixteen.</summary>
    public (int Code, int Mask) Picture(int column, int row) => Cell(column, row) is >= Terrain.FirstPlaceIcon and var icon
        ? (TileKind.Places, icon - Terrain.FirstPlaceIcon) : (Cell(column, row), Mask(column, row));

    /// <summary>The land for a kind.</summary>
    public static SampleLand Of(int code)
    {
        if (code == TileKind.Places)
        {
            return OfIcons();
        }
        // the first of the lands tried on which all sixteen are found: a few tries are enough, and the tests try every kind
        for (var seed = 1; ; seed++)
        {
            var land = Tried(code, new Random(seed));
            var seen = new HashSet<int>();
            for (var i = 0; i < land._cells.Length; i++)
            {
                if (land._cells[i] == code)
                {
                    seen.Add(land.Mask(i % Columns, i / Columns));
                }
            }
            if (seen.Count == MapTileFiles.Sheet || seed == MostTries)
            {
                return land;
            }
        }
    }

    private const int MostTries = 10_000;

    private static SampleLand Tried(int code, Random random)
    {
        // the other kind: fields beside a wood, a wood beside all else
        var other = code is >= 12 and <= 17 ? 8 : 14;
        var ground = code == 0 ? other : 0;
        var cells = new int[Columns * Rows];
        for (var i = 0; i < cells.Length; i++)
        {
            var (column, row) = (i % Columns, i / Columns);
            // how far out of the patch's middle, 1 at its edge (a square is four times as wide as a row is high)
            var (across, down) = ((column + (row % 2 == 1 ? 0.5 : 0) - 4.4) / 4.4, (row - 17.5) / 16.5);
            var far = Math.Sqrt(across * across + down * down);
            var here = random.NextDouble() < Math.Clamp(1.55 - 1.45 * far, 0, 1);
            var beside = column >= 8 && Math.Abs(row - 8) + 3 * (Columns - 1 - column) < 9;
            cells[i] = here && column < Columns - 1 && row is > 0 and < Rows - 1 ? code : beside && code != 0 ? other : ground;
        }
        return new SampleLand(cells);
    }

    // one icon of each kind, with room between them for their pictures
    private static SampleLand OfIcons()
    {
        var cells = new int[Columns * Rows];
        for (var i = 0; i < TileKind.Icons.Count; i++)
        {
            // (the castle by the code the game has for it)
            var column = TileKind.Icons[i].Column;
            cells[(4 + i / 4 * 9) * Columns + 1 + i % 4 * 3 - i / 4 % 2] = column == 0 ? Terrain.Castle : Terrain.FirstPlaceIcon + column;
        }
        return new SampleLand(cells);
    }
}
