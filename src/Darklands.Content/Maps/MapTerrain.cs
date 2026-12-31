using System.Buffers;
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

    // the code of each letter, by the letter; 0xFF for one that is no land
    private static readonly byte[] CodeOfLetter =
        [.. Enumerable.Range(0, 128).Select(c => c == ' ' ? (byte)0xFF : (byte)Letters.IndexOf((char)c, StringComparison.Ordinal))];

    // what .NET takes for the end of a line ("\r\n" is one)
    private static readonly SearchValues<char> LineEnds = SearchValues.Create("\r\n\f\u0085\u2028\u2029");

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

    /// <summary>The terrain code a letter of the land's file stands for, or -1: it is no kind of land.</summary>
    public static int CodeOf(char letter) => letter < CodeOfLetter.Length && CodeOfLetter[letter] is not 0xFF and var code ? code : -1;

    /// <summary>
    /// The bytes a row of these letters takes in the game's map, where it has room for <see cref="MostRowBytes"/>: one for each stretch of up
    /// to seven squares of one land.
    /// </summary>
    public static int RowBytes(ReadOnlySpan<char> letters)
    {
        var bytes = 0;
        for (var column = 0; column < letters.Length; bytes++)
        {
            var end = Math.Min(letters.Length, column + LongestStretch);
            var letter = letters[column++];
            while (column < end && letters[column] == letter)
            {
                column++;
            }
        }
        return bytes;
    }

    // where each line of a text begins and how long it is, without its end; empty lines at the end are none
    private static List<(int Start, int Length)> LinesOf(string text)
    {
        var lines = new List<(int Start, int Length)>();
        var at = 0;
        while (at < text.Length && text[at] == '\uFEFF')
        {
            at++;
        }
        while (true)
        {
            var length = text.AsSpan(at).IndexOfAny(LineEnds);
            if (length < 0)
            {
                lines.Add((at, text.Length - at));
                break;
            }
            lines.Add((at, length));
            at += length;
            at += text[at] == '\r' && at + 1 < text.Length && text[at + 1] == '\n' ? 2 : 1;
        }
        while (lines.Count > 1 && lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }
        return lines;
    }

    /// <summary>
    /// Reads the terrain file's text. Null when it cannot be a map, with the reason added to <paramref name="problems"/>: the first one
    /// only, for a file with one wrong letter often has a thousand.
    /// </summary>
    public static MapTerrain? Parse(string text, List<string> problems)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(problems);
        var rows = LinesOf(text);
        MapTerrain? Refused(string why)
        {
            problems.Add(why);
            return null;
        }
        var columns = rows[0].Length;
        var uneven = rows.FindIndex(r => r.Length != columns);
        if (uneven >= 0)
        {
            return Refused($"terrain row {uneven} has {rows[uneven].Length} letters, row 0 has {columns}; all rows must be the same length");
        }
        if (columns < LeastColumns || rows.Count < LeastRows)
        {
            return Refused($"the map is {columns} by {rows.Count} squares; it needs at least {LeastColumns} by {LeastRows}");
        }
        if (columns > MostColumns || rows.Count > ClosedPlace.LargestMap)
        {
            return Refused($"the map is {columns} by {rows.Count} squares; it can have at most {MostColumns} by {ClosedPlace.LargestMap}");
        }
        var codes = new byte[columns * rows.Count];
        for (var row = 0; row < rows.Count; row++)
        {
            var letters = text.AsSpan(rows[row].Start, columns);
            for (var column = 0; column < columns; column++)
            {
                var code = CodeOf(letters[column]);
                if (code < 0)
                {
                    return Refused($"terrain row {row}, column {column}: \"{letters[column]}\" is no kind of land");
                }
                codes[row * columns + column] = (byte)code;
            }
        }
        for (var row = 0; row < rows.Count; row++)
        {
            var bytes = RowBytes(text.AsSpan(rows[row].Start, columns));
            if (bytes > MostRowBytes)
            {
                return Refused($"terrain row {row} changes too often from one kind of land to another for the game's map ({bytes} of {MostRowBytes}); "
                    + "make some stretches of the same land longer");
            }
        }
        return new MapTerrain(columns, rows.Count, codes);
    }

    // one row packed as the game's map file has it, added to it: a byte for each stretch of up to seven squares of one land, its length in
    // the upper three bits
    private void Pack(int row, List<byte> file)
    {
        var codes = _codes.AsSpan(row * Columns, Columns);
        for (var column = 0; column < codes.Length;)
        {
            var code = codes[column];
            var length = 1;
            while (length < LongestStretch && column + length < codes.Length && codes[column + length] == code)
            {
                length++;
            }
            file.Add(Stretch(length, code));
            column += length;
        }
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
            if (row < Rows)
            {
                Pack(row, file);
            }
            else
            {
                file.AddRange(sea);
            }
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
