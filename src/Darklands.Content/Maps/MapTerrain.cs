using System.Buffers.Binary;
using Darklands.Core.World;

namespace Darklands.Content.Maps;

/// <summary>
/// The land of a mod's map: a text file with one letter a square and one line a row, turned into the terrain codes of the game
/// (<see cref="Terrain"/>) and into the form of the game's own map file.
/// </summary>
// Not in the original: the 1.3 mods' second map.
public sealed class MapTerrain
{
    /// <summary>The smallest map: the game's view is 19 squares wide and 50 rows high, and the party's figure keeps clear of the rim.</summary>
    public const int LeastColumns = 24, LeastRows = 60;

    /// <summary>
    /// How many rows the travel map always reads at once (<c>RowBuffer</c>). A map with fewer is lengthened with sea to the south; no square moves.
    /// </summary>
    public const int RowsReadAtOnce = 0x83;

    /// <summary>The bytes one row may take when packed: the room the travel map has for a row (<c>RowBuffer</c>).</summary>
    public const int MostRowBytes = 0xD2;

    // the most squares one byte of a packed row stands for
    private const int LongestStretch = 7;

    /// <summary>The widest map: a row of one land all along just fits into <see cref="MostRowBytes"/>.</summary>
    public const int MostColumns = MostRowBytes * LongestStretch;

    /// <summary>The letter of each terrain code, in the codes' order from 0; a space where the game has a code no map file names.</summary>
    private const string Letters = "_~=-m%gl.;,:sStTwWrRcCaA+f H *";

    private readonly byte[] _codes;

    private MapTerrain(int columns, int rows, byte[] codes) => (Columns, Rows, _codes) = (columns, rows, codes);

    /// <summary>How many squares the map is wide.</summary>
    public int Columns { get; }

    /// <summary>How many rows the author drew.</summary>
    public int Rows { get; }

    /// <summary>The terrain code of a square.</summary>
    public int this[int column, int row] => _codes[row * Columns + column];

    /// <summary>Whether the square is one of the map's.</summary>
    public bool Has(int column, int row) => column >= 0 && column < Columns && row >= 0 && row < Rows;

    /// <summary>
    /// Reads the terrain file's text. Null when it cannot be a map, with the reason added to <paramref name="problems"/>: the first one
    /// only, for a file with one wrong letter often has a thousand.
    /// </summary>
    public static MapTerrain? Parse(string text, List<string> problems)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(problems);
        var rows = text.TrimStart('\uFEFF').ReplaceLineEndings("\n").TrimEnd('\n').Split('\n');
        MapTerrain? Refused(string why)
        {
            problems.Add(why);
            return null;
        }
        var columns = rows[0].Length;
        var uneven = Array.FindIndex(rows, r => r.Length != columns);
        if (uneven >= 0)
        {
            return Refused($"terrain row {uneven} has {rows[uneven].Length} letters, row 0 has {columns}; all rows must be the same length");
        }
        if (columns < LeastColumns || rows.Length < LeastRows)
        {
            return Refused($"the map is {columns} by {rows.Length} squares; it needs at least {LeastColumns} by {LeastRows}");
        }
        if (columns > MostColumns || rows.Length > ClosedPlace.LargestMap)
        {
            return Refused($"the map is {columns} by {rows.Length} squares; it can have at most {MostColumns} by {ClosedPlace.LargestMap}");
        }
        var codes = new byte[columns * rows.Length];
        for (var row = 0; row < rows.Length; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                var letter = rows[row][column];
                var code = letter == ' ' ? -1 : Letters.IndexOf(letter, StringComparison.Ordinal);
                if (code < 0)
                {
                    return Refused($"terrain row {row}, column {column}: \"{letter}\" is no kind of land");
                }
                codes[row * columns + column] = (byte)code;
            }
        }
        var terrain = new MapTerrain(columns, rows.Length, codes);
        for (var row = 0; row < rows.Length; row++)
        {
            var bytes = terrain.Pack(row).Count;
            if (bytes > MostRowBytes)
            {
                return Refused($"terrain row {row} changes too often from one kind of land to another for the game's map ({bytes} of {MostRowBytes}); "
                    + "make some stretches of the same land longer");
            }
        }
        return terrain;
    }

    /// <summary>One row packed as the game's map file has it: a byte for each stretch of up to seven squares of one land, its length in the upper three bits.</summary>
    private List<byte> Pack(int row)
    {
        var packed = new List<byte>();
        for (var column = 0; column < Columns;)
        {
            var code = this[column, row];
            var length = 1;
            while (length < LongestStretch && column + length < Columns && this[column + length, row] == code)
            {
                length++;
            }
            packed.Add(Stretch(length, code));
            column += length;
        }
        return packed;
    }

    private static byte Stretch(int length, int code) => (byte)(length << 5 | code);

    // one packed row of nothing but sea
    private List<byte> PackSea()
    {
        var packed = new List<byte>();
        for (var left = Columns; left > 0; left -= LongestStretch)
        {
            packed.Add(Stretch(Math.Min(left, LongestStretch), Terrain.Ocean));
        }
        return packed;
    }

    /// <summary>
    /// The land as a map file of the game (DARKLAND.MAP): width and height, where each row starts, then the packed rows one after another,
    /// which the travel map counts on: it finds the first row it wants and reads on from there. A low map gets its rows of sea here.
    /// </summary>
    public byte[] ToMapFile()
    {
        var height = Math.Max(Rows, RowsReadAtOnce);
        var sea = PackSea();
        const int Header = 4, RowStart = 4;
        var file = new List<byte>(new byte[Header + RowStart * height]);
        var starts = new int[height];
        for (var row = 0; row < height; row++)
        {
            starts[row] = file.Count;
            file.AddRange(row < Rows ? Pack(row) : sea);
        }
        var bytes = file.ToArray();
        BinaryPrimitives.WriteUInt16BigEndian(bytes, (ushort)Columns);
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(2), (ushort)height);
        for (var row = 0; row < height; row++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(Header + RowStart * row), starts[row]);
        }
        return bytes;
    }
}
